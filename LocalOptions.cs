using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace HornyVillaPatches;

internal static class LocalOptions
{
    internal static string FileName => Path.Combine(Paths.ConfigPath, "VillaToolsPublic.ini");
    internal static bool AutoOpen { get; set; } = true;
    internal static bool FastReveals { get; set; } = true;
    internal static bool SkipTen { get; set; } = true;
    internal static int SelectedTab { get; private set; } = 3;

    internal static void SelectTab(int index) =>
        SelectedTab = index >= 0 && index < PanelTable.All.Length ? index : 3;

    internal static void Load() => LoadFrom(FileName);

    private static void LoadFrom(string path)
    {
        try
        {
            SkipTen = true;
            if (!File.Exists(path)) { SaveTo(path); return; }
            foreach (var line in File.ReadAllLines(path))
            {
                var pair = line.Split('=');
                if (pair.Length != 2) continue;
                string key = pair[0].Trim(), value = pair[1].Trim();
                if (key == "SelectedTab")
                {
                    if (value == "Rewards") value = "Balances";
                    SelectTab(Array.FindIndex(PanelTable.All, t => t.Name == value));
                    continue;
                }
                if (key.StartsWith("Table.", StringComparison.Ordinal))
                {
                    Array.Find(PanelTable.All, t => t.Name == key.Substring(6))?.Restore(value);
                    continue;
                }
                if (!bool.TryParse(value, out var on)) continue;
                switch (key)
                {
                    case "AutoOpen": AutoOpen = on; break;
                    case "FastReveals": FastReveals = on; break;
                    case "SkipTen": SkipTen = on; break;
                }
            }
        }
        catch (Exception ex) { Debug.LogWarning("Villa tools preferences: " + ex.Message); }
    }

    internal static void Save() => SaveTo(FileName);

    private static void SaveTo(string path)
    {
        var temp = path + ".tmp";
        var lines = new List<string> {
            "AutoOpen=" + AutoOpen,
            "FastReveals=" + FastReveals,
            "SkipTen=" + SkipTen,
            "SelectedTab=" + PanelTable.All[SelectedTab].Name
        };
        foreach (var table in PanelTable.All) lines.Add("Table." + table.Name + "=" + table.Preference);
        File.WriteAllLines(temp, lines);
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }
}
