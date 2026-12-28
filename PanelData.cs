using System.Globalization;
using System;
using System.Collections.Generic;
using System.Linq;
using GreenT.HornyScapes;
using GreenT.HornyScapes.Events;
using GreenT.HornyScapes.Presents;
using GreenT.HornyScapes.BattlePassSpace;
using StripClub.Model;
using UnityEngine;
using Zenject;

namespace HornyVillaPatches;

internal sealed partial class PanelData
{
    internal sealed class Command
    {
        internal readonly string Text;
        internal readonly Func<string> Run;
        internal Command(string text, Func<string> run) { Text = text; Run = run; }
    }

    internal sealed class Row
    {
        internal readonly string Name, Description, Value, Help;
        private string[] fields;
        internal string SearchText;
        internal Func<string[]>? ReadStory;
        internal Preview? Media;
        internal string CollectionNumber = "", CurrentSkin = "";
        internal Func<bool>? ShowOnMap;
        internal string DisplayCell(int index, bool girls)
        {
            if (!girls) return Cell(index);
            return index == 0 ? CollectionNumber : Cell(index - 1);
        }

        internal string Cell(int index)
        {
            if (index == 0) return Name;
            if (index <= fields.Length) return fields[index - 1];
            return index == fields.Length + 1 ? ActionNames : "";
        }

        internal Row Fields(params object?[] values)
        {
            fields = Array.ConvertAll(values, v => v?.ToString() ?? "—");
            SearchText += " " + string.Join(" ", fields);
            return this;
        }
        internal string ActionNames = "";
        internal readonly Action? Change;
        internal Command[] Actions { get; private set; } = Array.Empty<Command>();
        internal Func<Sprite?>? Icon;
        internal Row With(params Command[] actions)
        {
            Actions = actions;
            ActionNames = actions.Length == 1 ? actions[0].Text : string.Join(" ", actions.Select(a => a.Text));
            return this;
        }

        internal Row(string name, string description, string value, string help, Action? change = null)
        {
            Name = name;
            Description = description;
            Value = value;
            fields = new[] { description, value };
            SearchText = name + " " + description + " " + value;
            Help = help;
            Change = change;
        }
    }

    private readonly Dictionary<string, int> baseline = new();
    private SceneContext? game;
    internal bool GameReady() => game && game.Container?.TryResolve<GameStarter>()?.IsGameActive.Value == true;
    internal void Reset() => baseline.Clear();

    internal bool ReadyForPanel()
    {
        if (!game) ReadContext();
        return GameReady();
    }

    private void ReadContext()
    {
        game = UnityEngine.Object.FindObjectsByType<SceneContext>(FindObjectsSortMode.None)
            .FirstOrDefault(c => c.ContractNames.Contains("Game"));
        Reset();
    }

    private static bool Live(CalendarModel? calendar) =>
        calendar?.IsUnlockedAndNotPassed?.Value == true && calendar.IsActiveTime &&
        (calendar.State.Value & (EntityStatus.InProgress | EntityStatus.Blocked | EntityStatus.ComingSoon))
            == EntityStatus.InProgress;

    internal List<Row> Read(int tab)
    {
        if (tab == 0) return Controls();

        var rows = new List<Row>();
        if (!game) ReadContext();
        var container = game ? game.Container : null;
        if (container?.TryResolve<GameStarter>()?.IsGameActive.Value != true)
            return rows;

        // Read existing dictionary entries directly. Currencies.Get can create a
        // missing currency and WalletProvider can register new tracking objects.
        var player = container.TryResolve<GreenT.HornyScapes.IPlayerBasics>();
        var balance = player?.Balance;
        if (tab == 3) return Overview(container);
        if (tab == 10) return GalleryRows(container);
        if (tab >= 4) return Catalog(container, tab, balance);
        if (tab == 1 && balance != null)
        {
            AddBattlePass(container, rows);
            var gifts = container.TryResolve<PresentsManager>()?.Collection
                .Where(g => g.Container != null && g.Container.Count > 0).ToArray();
            if (gifts != null)
                foreach (var gift in gifts)
                {
                    AddBalance(rows, "gift/" + gift.Id, gift.Id, "Gift", gift.Container.Count);
                    var row = rows[rows.Count - 1];
                    row.Fields(row.Cell(1), row.Cell(2), row.Cell(3), gift.LovePoints);
                    row.Icon = () => gift.Icon;
                }
            foreach (var pair in balance.CurrenciesDict.OrderBy(p => p.Key.CurrencyType)
                         .ThenBy(p => Id(p.Key.Identificator), StringComparer.Ordinal))
            {
                var type = pair.Key.CurrencyType;
                if (type is CurrencyType.LovePoints or CurrencyType.MiniEvent || pair.Value?.Count == null) continue;
                if (gifts?.Any(g => g.CurrencyType == type) == true) continue;
                var id = Id(pair.Key.Identificator);
                var amount = type == CurrencyType.Energy ? player!.Energy.Value : pair.Value.Count.Value;
                if (amount <= 0) continue;
                AddBalance(rows, "wallet/" + type + "/" + id, Label(type), id.Length == 0 ? "Main wallet" : "ID " + id, amount);
                SetWalletIcon(rows[rows.Count - 1], container, pair.Key);
            }
            var active = container.TryResolve<CalendarQueue>()?.ActiveCalendars
                .Where(Live).Select(c => c.EventMapper?.Bundle).Where(name => !string.IsNullOrEmpty(name)).ToArray();
            foreach (var pair in balance.EventCurrensiesDict.OrderBy(p => p.Key.EventType).ThenBy(p => p.Key.CurrencyType))
            {
                var key = pair.Key;
                if (key.CurrencyType == CurrencyType.LovePoints) continue;
                var value = pair.Value?.Count?.Value;
                if (value > 0 && active?.Contains(key.EventType) == true)
                    AddBalance(rows, "event/" + key.EventType + "/" + key.CurrencyType, Label(key.CurrencyType),
                        "Event wallet  /  " + key.EventType, value.Value);
            }
        }
        if (tab == 2)
        {
            var calendar = container.TryResolve<CalendarQueue>();
            if (calendar == null) return rows;
            var minis = container.TryResolve<MiniEventSettingsProvider>();
            var ratings = container.TryResolve<RatingControllerManager>();
            AppendNotices(rows, calendar, container, minis);
            foreach (var c in calendar.ActiveCalendars.OrderBy(c => c.EventType).ThenBy(c => c.UniqID))
            {
                if (!Live(c)) continue;
                var bundle = c.EventMapper?.Bundle;
                string title = string.IsNullOrWhiteSpace(bundle) ? $"{c.EventType} {c.BalanceId}" : bundle;
                if (ratings?.Collection.Any(r => r.CalendarId == c.UniqID) == true)
                    title = "Leaderboard  /  " + title;
                string info = $"{c.EventType}   /   ID {c.BalanceId}   /   Calendar {c.UniqID}";
                var mini = c.EventType == EventStructureType.Mini
                    ? minis?.Collection.FirstOrDefault(m => m.CalendarId == c.UniqID && m.EventId == c.BalanceId) : null;
                if (c.EventType == EventStructureType.Mini &&
                    (mini == null || !mini.IsSpawned.Value || !mini.IsAnyContentAvailable.Value)) continue;
                if (mini != null && balance != null)
                {
                    var key = new StripClub.Model.Data.SimpleCurrency.CurrencyKey(CurrencyType.MiniEvent, mini.CurrencyIdentificator);
                    if (balance.CurrenciesDict.TryGetValue(key, out var currency) && currency?.Count != null)
                    {
                        AddBalance(rows, "mini/" + c.UniqID, title, info + "   /   Wallet " + Id(mini.CurrencyIdentificator), currency.Count.Value,
                            c.EventType, c.BalanceId, c.UniqID, Id(mini.CurrencyIdentificator));
                        continue;
                    }
                }
                rows.Add(new Row(title, info, c.State.Value.ToString(), "Calendar state only. No matching mini-event balance was read.")
                    .Fields(c.EventType, c.BalanceId, c.UniqID, null, null, c.State.Value));
            }
        }
        return rows;
    }

    private static string Id(GreenT.Types.CompositeIdentificator id) =>
        id.Identificators == null ? "" : string.Join(".", id.Identificators);

    private static string Label(CurrencyType type) => type switch
    {
        CurrencyType.Star => "Stars", CurrencyType.Dynamite => "Marks",
        CurrencyType.Soft => "Coins", CurrencyType.Hard => "Premium currency",
        CurrencyType.BP => "Battle Pass points", CurrencyType.Event => "Event currency",
        CurrencyType.EventXP => "Event XP", CurrencyType.EventSeason => "Season currency",
        CurrencyType.EventEnergy => "Event energy", CurrencyType.MiniEvent => "Mini-event points",
        _ => type.ToString()
    };

    private void AddBalance(List<Row> rows, string key, string name, string description, int value, params object[] eventInfo)
    {
        if (!baseline.TryGetValue(key, out int start)) baseline[key] = start = value;
        long delta = (long)value - start;
        string change = delta.ToString("+#,0;-#,0;0", CultureInfo.CurrentCulture);
        string count = value.ToString("N0", CultureInfo.CurrentCulture);
        var row = new Row(name, description + "    /    Change " + change, count,
            "Compared with the first reading or last reset. Resetting the comparison only changes this display.");
        if (eventInfo.Length == 0) row.Fields(description, change, count, null);
        else row.Fields(eventInfo.Concat(new object[] { change, count }).ToArray());
        rows.Add(row);
    }

    private static Row Switch(string name, string description, bool on, string help, Action action) =>
        new(name, description, on ? "ON" : "OFF", help, action);

    private static List<Row> Controls() => new()
    {
        Switch("Open panel on startup", "Show Villa tools when the game is ready", LocalOptions.AutoOpen,
            "The first launch opens Overview. Later launches restore the most recent tab.", () => LocalOptions.AutoOpen = !LocalOptions.AutoOpen),
        Switch("Quick chest summary", "One summary for multiple chests or ten drops", LocalOptions.SkipTen,
            "Skips the reveal animations and combines the results. Buy and Continue stay manual.",
            () => LocalOptions.SkipTen = !LocalOptions.SkipTen),
        Switch("Fast reward reveals", "Shorten individual reward animations", LocalOptions.FastReveals,
            "Turn off for the original reveal effects.", () => LocalOptions.FastReveals = !LocalOptions.FastReveals)
    };
}
