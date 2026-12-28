using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GreenT.Localizations;
using UnityEngine;
using Zenject;

namespace HornyVillaPatches;

// Keep internal identifiers, search data and spreadsheet columns independent of display language.
internal static partial class UiText
{
    private static Dictionary<string, string> words = new(StringComparer.Ordinal);
    internal static string Language { get; private set; } = "en";
    internal static string Code(string? language)
    {
        string key = (language ?? "").Trim().Replace('_', '-').ToLowerInvariant();
        if (key.Contains("traditional") || key.Contains("hant") || key.EndsWith("-tw", StringComparison.Ordinal) || key.EndsWith("-hk", StringComparison.Ordinal))
            return "zh-TW";
        if (key.StartsWith("spanish", StringComparison.Ordinal) || key.StartsWith("español", StringComparison.Ordinal)) return "es";
        if (key.StartsWith("portuguese", StringComparison.Ordinal) || key.StartsWith("brazil", StringComparison.Ordinal)) return "pt";
        return key.Split('-')[0] switch {
            "french" or "fr" => "fr", "german" or "de" => "de",
            "italian" or "it" => "it", "spanish" or "es" or "latam" => "es",
            "portuguese" or "pt" => "pt", "polish" or "pl" => "pl",
            "turkish" or "tr" => "tr", "russian" or "ru" => "ru",
            "zh" or "cn" or "chinese" or "chinesesimplified" or "schinese" => "zh",
            "tw" or "tchinese" => "zh-TW", _ => "en"
        };
    }

    internal static void Select(string? language)
    {
        var code = Code(language);
        if (code == Language) return;
        var next = new Dictionary<string, string>(StringComparer.Ordinal);
        if (code != "en")
        {
            var assembly = typeof(UiText).Assembly;
            foreach (var resource in assembly.GetManifestResourceNames())
            {
                if (!resource.EndsWith("." + code + ".txt", StringComparison.Ordinal)) continue;
                using var stream = assembly.GetManifestResourceStream(resource);
                if (stream == null) continue;
                using var reader = new StreamReader(stream);
                while (reader.ReadLine() is string line)
                {
                    int split = line.IndexOf('=');
                    if (split <= 0 || split == line.Length - 1) continue;
                    next[line.Substring(0, split)] = line.Substring(split + 1);
                }
            }
        }
        words = next;
        Language = code;
    }

    internal static string T(string text) => text != null && words.TryGetValue(text, out var translated)
        ? translated : text ?? "";

    private static readonly string[] prefixes = { "Battle Pass", "Story", "Gift" };

    // Some hints are longer in English. Use concise localized equivalents in narrow rows.
    internal static string Hint(string text)
    {
        if (Language == "en") return text;
        string? result = null;
        if (text.StartsWith("Saved locally", StringComparison.Ordinal)) return T("Settings saved locally");
        if (text.StartsWith("Saved in ", StringComparison.Ordinal)) return T("Saved") + " · " + text.Substring(9);
        if (text.StartsWith("Event wallet  /", StringComparison.Ordinal)) return T("Event wallet") + text.Substring(12);
        if (text.StartsWith("Could not read ", StringComparison.Ordinal)) return T("Unavailable") + " · " + T(text.Substring(15));
        if (text.StartsWith("Claimed ", StringComparison.Ordinal)) return T("Claimed") + " · " + string.Join(" / ", text.Split(' ').Where(s => int.TryParse(s, out _)));
        if (text.StartsWith("Changed for this session", StringComparison.Ordinal)) return T("Settings saved locally") + " · " + T("Failed");
        if (text.StartsWith("Preview unavailable. ", StringComparison.Ordinal) || text.StartsWith("Map focus unavailable. ", StringComparison.Ordinal))
            return T("Unavailable") + " · " + text.Substring(text.IndexOf(". ", StringComparison.Ordinal) + 2);
        if (words.TryGetValue(text, out var term)) return term;
        var prefix = Array.Find(prefixes, key => text.StartsWith(key + " ", StringComparison.Ordinal));
        if (prefix != null) return T(prefix) + text.Substring(prefix.Length);
        ExtraHint(text, ref result);
        if (result != null) return result;
        return text switch
        {
            "These preferences are saved on this computer." => T("Settings saved locally"),
            "Balances, gifts and claimable Battle Pass rewards. Reset comparison restarts tracking." =>
                T("Gift") + " / " + T("Battle Pass") + " / " + T("Changes since last reset"),
            "Current events and available actions." => T("Active events") + " / " + T("Actions"),
            "Totals cover loaded collections. Event characters are counted separately." => T("Loaded collections only"),
            "# follows Collections. Show locates a character on the current map." => "# " + T("Collection") + "    /    " + T("Show") + " · " + T("Current map only"),
            "Search owned skins by character name or ID." => T("Search name, status or ID"),
            "Placement of collected decorations depends on room progress." or "Placement depends on room progress." =>
                T("Decor") + " / " + T("Room") + " / " + T("Progress"),
            "Progress in rooms you have started." => T("Rooms") + " / " + T("In progress") + " / " + T("Complete"),
            "Read completed dialogue without changing progress." or "Read the loaded dialogue without starting quests or changing completion." or
                "Dialogue preview    /    Progress stays unchanged" => T("Read") + " · " + T("No changes to progress"),
            "Discovered items. The Copies column counts available pieces on the current board." => T("Copies") + " · " + T("On the current board"),
            "Browse with the arrow keys. Press F for fullscreen or click outside the arrows to exit." =>
                "← →    /    F · " + T("Fullscreen") + "    /    " + T("Click to exit"),
            "Click a heading to sort, click again to reverse.   /   Scroll or drag to browse." => T("Sort by heading") + " ↑ ↓",
            "The first launch opens Overview. Later launches restore the most recent tab." => T("Overview") + " → " + T("Restore the last tab"),
            "Skips the reveal animations and combines the results. Buy and Continue stay manual." => T("Manual purchase and confirmation"),
            "Turn off for the original reveal effects." => T("OFF") + " · " + T("Normal animations"),
            "Replay an unlocked Video Date using the game’s controls." => T("Play in the game"),
            "Original on the left, owned skin on the right. No outfit changes are saved." => "← " + T("Original") + "    " + T("Skin") + " →    /    " + T("No changes to progress"),
            "Use Fullscreen for a larger view. Press any key or click to return." => "F · " + T("Fullscreen") + "    /    " + T("Click to exit"),
            "Loaded records only. Totals may change as events or maps load." => T("Loaded collections only"),
            "Drops are listed in opening order." => T("Opening order"),
            "One-unit sale if eligible. The game checks for a spare when selected." => T("Sell") + " · 1 · " + T("If eligible"),
            "Base sale value in the board currency. Availability depends on the selected piece." => T("Base value in board currency") + " · " + T("If eligible"),
            "No sale value. The Copies column counts available pieces on the current board." => T("Sell") + " —    /    " + T("Copies") + " · " + T("On the current board"),
            "Compared with the first reading or last reset. Resetting the comparison only changes this display." => T("Changes since last reset") + " · " + T("No changes to progress"),
            "Uses normal collection for eligible rewards only. Cannot undo. Reward animations may open behind the panel." => T("Only earned rewards") + " · " + T("Cannot be undone"),
            "An unseen event, unviewed offer or available action." => T("Notice") + " · " + T("Pending"),
            "Calendar state only. No matching mini-event balance was read." => T("Calendar") + " · " + T("Balance") + " —",
            "Open the corresponding map and refresh." => T("Open the matching map") + " · " + T("Refresh"),
            "Game state changed. Please retry." or "The active pass changed." => T("Try again"),
            "Action interrupted. Check the result before repeating." or "Stopped early. Check your rewards before buying again." => T("Check your rewards before trying again"),
            "Nothing to show here yet." => T("No entries"),
            "Try a different search or press Clear." => T("Search name, status or ID") + " / " + T("Clear"),
            "See the BepInEx log and press Refresh." or "Check the BepInEx log for compatibility warnings." => "BepInEx/LogOutput.log · " + T("Refresh"),
            "No matching entries to export." => T("Export CSV") + " · " + T("No matches"),
            "Preview unavailable. Try loading the character in the game first." or "Unable to render this animation." => T("Unavailable") + " · " + T("Try again"),
            _ => T(text)
        };
    }

    static partial void ExtraHint(string text, ref string? result);

    private static Font? chinese;
    internal static Font PanelFont()
    {
        if (Language.StartsWith("zh", StringComparison.Ordinal))
        {
            if (chinese) return chinese;
            try
            {
                string[] preferred = { "Microsoft YaHei UI", "Microsoft JhengHei UI", "SimSun", "Noto Sans CJK SC", "Arial" };
                var installed = Font.GetOSInstalledFontNames();
                var fonts = preferred.Where(f => installed.Contains(f)).ToArray();
                if (fonts.Length > 0) chinese = Font.CreateDynamicFontFromOSFont(fonts, 18);
                if (chinese) return chinese;
            }
            catch (Exception ex) { Plugin.Trace(ex.Message); }
        }
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}

internal sealed partial class PanelData
{
    internal void SyncLanguage()
    {
        try
        {
            if (!game) ReadContext();
            if (game && game.Container?.TryResolve<LocalizationState>()?.CurrentLanguage is string language)
                UiText.Select(language);
        }
        catch (Exception ex) { Plugin.Trace(ex.Message); }
    }
}
