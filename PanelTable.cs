using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using StripClub.Model.Cards;
using Row = HornyVillaPatches.PanelData.Row;

namespace HornyVillaPatches;

// One per tab. Keep the original rows and their commands together throughout sorting.
internal sealed class PanelTable : IComparer<Row>
{
    // Width zero lets the name use the remaining space. Keep schema indexes stable
    // even when a constant decoration column is hidden.
    internal readonly struct Heading
    {
        internal readonly string Title;
        internal readonly int Width;
        internal readonly bool Numeric;
        internal Heading(string title, int width = 0, bool numeric = false)
        { Title = title; Width = width; Numeric = numeric; }
    }

    internal readonly string Name;
    internal readonly Heading[] Columns;
    private PanelTable(string name, params Heading[] columns) { Name = name; Columns = columns; }

    internal static readonly PanelTable[] All = {
        new("Toggles", new("Name"), new("Effect", 490), new("Enabled", 142)),
        new("Balances", new("Name"), new("Wallet", 160), new("Change", 106, true), new("Balance", 105, true), new("Love per gift", 114, true), new("Actions", 130)),
        new("Events", new("Name"), new("Type", 116), new("ID", 80, true), new("Calendar", 104, true),
            new("Wallet", 102), new("Change", 105, true), new("Count / State", 120, true)),
        new("Overview", new("Collection"), new("Owned / done", 150, true), new("Total", 110, true), new("Remaining", 134, true), new("Progress", 137, true)),
        new("Girls", new("#", 39, true), new("Name"), new("ID", 69, true), new("Rank", 76), new("Level", 52, true),
            new("Love", 70, true), new("Souls", 70, true), new("Skins", 50, true), new("Total Skins", 63, true),
            new("Unlocked", 76), new("Actions", 96)),
        new("Skins", new("Name"), new("Skin ID", 104, true), new("Girl", 215), new("Girl ID", 104, true),
            new("Status", 127)),
        new("Decor", new("Name"), new("ID", 90, true), new("Location", 114), new("Room", 88, true),
            new("Object", 102, true), new("Status", 118), new("Actions", 96)),
        new("Rooms", new("Name"), new("Location", 143), new("ID", 82, true), new("Stages", 99, true),
            new("Total Stages", 124, true), new("Status", 129), new("Actions", 96)),
        new("Stories", new("Name"), new("Path", 347), new("Phrases", 102, true), new("Status", 139), new("Actions", 103)),
        new("Items", new("Name"), new("Collection", 152), new("Part", 67, true), new("Copies", 94, true),
            new("Sell", 66, true), new("Map", 122), new("Item ID", 104, true)),
        new("Gallery", new("Name"), new("Type", 132), new("ID", 98, true), new("Girl", 188), new("Actions", 174))
    };

    internal string Query = "";
    internal float Offset;
    internal int Column { get; private set; } = -1;
    internal bool Descending { get; private set; }

    internal string Preference => (Column < 0 ? "" : Columns[Column].Title) + "|" + Descending + "|" +
        Offset.ToString("R", CultureInfo.InvariantCulture);

    internal void Restore(string value)
    {
        var parts = value.Split('|');
        if (parts.Length != 3) return;
        Column = Array.FindIndex(Columns, c => c.Title == parts[0]);
        Descending = Column >= 0 && bool.TryParse(parts[1], out bool reverse) && reverse;
        if (float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
            && y >= 0 && !float.IsInfinity(y)) Offset = y;
    }

    internal bool Hidden(int index, List<Row> source) => Name == "Decor" && (index is 2 or 3) &&
        source.Count > 0 && source.TrueForAll(r => r.Cell(index) == source[0].Cell(index));

    internal void SortBy(int column)
    {
        Descending = Column == column && !Descending;
        Column = column;
        Offset = 0;
    }

    internal string Display(Row row, int index)
    {
        string value = row.DisplayCell(index, Name == "Girls");
        if (UiText.Language == "en") return value;
        // Game names and paths are already localized, even if a name matches a UI word.
        string heading = Columns[index].Title;
        if (heading is "Girl" or "Path" || (heading == "Name" && Name is not
            ("Toggles" or "Overview" or "Balances" or "Stories")))
            return value;
        return UiText.Hint(value);
    }

    internal List<Row> SelectRows(List<Row> rows)
    {
        string query = Query.Trim();
        var matches = query.Length == 0 ? rows : rows.FindAll(row =>
            row.SearchText.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            (UiText.Language != "en" && Enumerable.Range(0, Columns.Length).Any(i =>
                Display(row, i).Contains(query, StringComparison.OrdinalIgnoreCase))));
        // Stable ties keep the game's order, including when live balances refresh.
        return Column < 0 ? matches : matches.OrderBy(row => row, this).ToList();
    }

    private static decimal? Number(string text) =>
        decimal.TryParse(text.TrimEnd('%'), NumberStyles.Number, CultureInfo.CurrentCulture,
            out decimal n) ? n : null;

    public int Compare(Row? left, Row? right)
    {
        if (left == null || right == null) return (left != null).CompareTo(right != null);
        // Rarity names are translated for display. Compare the original enum keys.
        bool rank = Columns[Column].Title == "Rank";
        var a = rank ? left.DisplayCell(Column, Name == "Girls") : Display(left, Column);
        var b = rank ? right.DisplayCell(Column, Name == "Girls") : Display(right, Column);
        bool emptyA = a is "" or "—", emptyB = b is "" or "—";
        if (emptyA || emptyB) return emptyA.CompareTo(emptyB);
        int order;
        if (Columns[Column].Numeric)
        {
            var x = Number(a);
            var y = Number(b);
            if (x.HasValue != y.HasValue) return x.HasValue ? -1 : 1;
            order = x.HasValue ? Nullable.Compare(x, y) : CompareText(a, b);
        }
        else if (rank && Enum.TryParse<Rarity>(a, out var rankA)
                 && Enum.TryParse<Rarity>(b, out var rankB))
            order = rankA.CompareTo(rankB);
        else order = CompareText(a, b);
        return Descending ? -order : order;
    }

    // Compare digit runs by magnitude, including long IDs embedded in names or descriptions.
    private static int CompareText(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (Digit(a[i]) && Digit(b[j]))
            {
                int order = CompareDigits(a, ref i, b, ref j);
                if (order != 0) return order;
                continue;
            }
            int letter = char.ToUpperInvariant(a[i++]).CompareTo(char.ToUpperInvariant(b[j++]));
            if (letter != 0) return letter;
        }
        return (a.Length - i).CompareTo(b.Length - j);
    }

    private static int CompareDigits(string a, ref int i, string b, ref int j)
    {
        static (int start, int count) ReadDigits(string text, ref int cursor)
        {
            while (cursor < text.Length && text[cursor] == '0') cursor++;
            int start = cursor;
            while (cursor < text.Length && Digit(text[cursor])) cursor++;
            return (start, cursor - start);
        }

        var x = ReadDigits(a, ref i);
        var y = ReadDigits(b, ref j);
        int length = x.count.CompareTo(y.count);
        return length != 0 ? length : string.CompareOrdinal(a, x.start, b, y.start, x.count);
    }

    private static bool Digit(char c) => c >= '0' && c <= '9';
}
