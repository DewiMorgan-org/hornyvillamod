using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using GreenT.HornyScapes.Characters;
using GreenT.HornyScapes.Characters.Skins;
using GreenT.HornyScapes.Dates.Models;
using GreenT.HornyScapes.Dates.Providers;
using GreenT.HornyScapes.Gallery;
using GreenT.HornyScapes.Meta;
using GreenT.HornyScapes.Lootboxes;
using GreenT.HornyScapes.Meta.Decorations;
using GreenT.HornyScapes.Relationships.Providers;
using GreenT.HornyScapes.Stories;
using GreenT.Localizations;
using GreenT.Types;
using StripClub.Messenger.Data;
using StripClub.Model;
using StripClub.Model.Cards;
using Zenject;

namespace HornyVillaPatches;

internal sealed partial class VillaPanel
{
    private void ExportCsv()
    {
        ClearPending();
        try
        {
            string name = $"VillaToolsPublic-{Table.Name}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.csv";
            string path = Path.Combine(BepInEx.Paths.ConfigPath, name);
            var current = Table.SelectRows(data.Read(tab));
            if (current.Count == 0) { Feedback("No matching entries to export."); return; }
            var records = data.Export(tab, current).ToArray();
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(file, new UTF8Encoding(true));
            foreach (var row in records) writer.WriteLine(string.Join(",", row.Select(CsvField)));
            Feedback("Saved in BepInEx/config    /    " + name);
        }
        catch (Exception ex) { Feedback("Export failed. " + ex.GetBaseException().Message); }
    }

    internal static string CsvField(string? value)
    {
        string text = value ?? "";
        string trimmed = text.TrimStart();
        if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]) &&
            !decimal.TryParse(trimmed, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _) &&
            !long.TryParse(trimmed, NumberStyles.Integer | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out _))
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}

internal sealed partial class PanelData
{
    private static List<Row> Overview(DiContainer c)
    {
        var rows = new List<Row>();
        void Count(string label, Func<(int done, int total)> read)
        {
            try
            {
                var (done, total) = read();
                string percent = total > 0 ? (100.0 * done / total).ToString("0.#", CultureInfo.CurrentCulture) + "%" : "—";
                rows.Add(new Row(label, $"{done} of {total}", percent, "Loaded records only. Totals may change as events or maps load.")
                    .Fields(done, total, total - done, percent));
            }
            catch (Exception) { rows.Add(new Row(label, "Unavailable", "—", "Collection unavailable.").Fields(null, null, null, null)); }
        }
        var cards = c.Resolve<CardsCollection>();
        var girls = cards.Collection.OfType<ICharacter>().ToArray();
        foreach (bool events in new[] { false, true })
            Count(events ? "Event characters" : "Main characters", () => {
                var group = girls.Where(g => g.ContentInfos.Any(i => i.Type == ContentType.Event) == events).ToArray();
                return (group.Count(g => cards.IsOwned(g)), group.Length);
            });
        Count("Skins", () => {
            var all = c.Resolve<SkinManager>().Collection.Where(s => s.ID != 0).ToArray();
            return (all.Count(s => s.IsOwned), all.Length);
        });
        Count("Decorations", () => {
            var all = c.Resolve<DecorationManager>().Collection.ToArray();
            return (all.Count(d => d.IsRewarded), all.Length);
        });
        Count("Stories", () => {
            var all = c.Resolve<StoryCluster>().Values.SelectMany(m => m.Collection).Distinct().ToArray();
            return (all.Count(s => s.IsComplete), all.Length);
        });
        Count("Album photos", () => (c.Resolve<IGallery>().Count(), c.Resolve<IMediaInfoCollection>().Count()));
        Count("Video Dates", () => {
            var dates = VideoDates(c, out int total);
            return (dates.Count, total);
        });
        Count("Chat milestones", () => {
            var ids = ChatKeys(c);
            var rels = c.Resolve<RelationshipProvider>();
            var maps = c.Resolve<RelationshipMapperProvider>();
            int done = 0, total = 0;
            foreach (var rel in rels.Collection)
            {
                var rewards = maps.Get(rel.ID)?.rewards;
                if (rewards == null) continue;
                for (int i = 0; i < Math.Min(rewards.Length, rel.Rewards.Count); i++)
                    if (ids.Contains(rel.ID + ":" + rewards[i]))
                    {
                        total++;
                        if (rel.Rewards[i].Any(r => r.IsRewarded)) done++;
                    }
            }
            return (done, total);
        });
        return rows;
    }

    private static HashSet<string> ChatKeys(DiContainer c)
    {
        var result = new HashSet<string>();
        foreach (var d in c.Resolve<DialogueConfigMapper.Manager>().Collection)
            for (int i = 0; i < (d.UnlockTypes?.Length ?? 0) && i < (d.UnlockValues?.Length ?? 0); i++)
                if (d.UnlockTypes![i] == UnlockType.RelationshipRewarded) result.Add(d.UnlockValues![i]);
        return result;
    }

    internal IEnumerable<string[]> Export(int tab, List<Row> rows)
    {
        if (tab != 4)
        {
            var columns = PanelTable.All[tab].Columns;
            int count = columns.Length - (columns[^1].Title == "Actions" ? 1 : 0);
            yield return columns.Take(count).Select(c => c.Title).ToArray();
            foreach (var row in rows) yield return Enumerable.Range(0, count).Select(row.Cell).ToArray();
            yield break;
        }

        yield return new[] { "#", "Character name", "Current Skin", "Skins", "Total skins", "Unlocked", "Affection Locked",
            "Rank", "Current", "Lvl", "Received chats", "Video Dates", "Map", "Girl ID", "Love", "Souls", "Content", "Room", "X", "Y" };
        var c = game!.Container;
        var cards = c.Resolve<CardsCollection>();
        var girls = cards.Collection.OfType<ICharacter>().Where(g => cards.IsOwned(g))
            .GroupBy(g => g.ID).ToDictionary(g => g.Key, group => group.First());
        var rels = c.TryResolve<RelationshipProvider>();
        var maps = c.TryResolve<RelationshipMapperProvider>();
        var milestones = c.TryResolve<RelationshipRewardMapperProvider>();
        var localization = c.TryResolve<LocalizationService>();
        var unlockedDates = VideoDates(c, out _);
        var locations = c.TryResolve<LocationProvider>()?.GetLoadedLocations().ToArray();
        HashSet<string>? chats = null;
        try { chats = ChatKeys(c); } catch (Exception ex) { Plugin.Trace(ex.Message); }
        foreach (var row in rows)
        {
            var messages = new List<string>();
            string current = "", gate = "", map = "", content = "", room = "", x = "", y = "";
            var dates = new List<string>();
            if (!int.TryParse(row.Cell(1), out int id) || !girls.TryGetValue(id, out var girl)) continue;
            content = string.Join(" | ", girl.ContentInfos.Select(info => info.Type).Distinct());
            if (locations != null)
                foreach (var location in locations)
                    if (location.ObjectsHandler.TryGetCharacterObject(id, out var actor) && actor != null && actor.HasLoadedSkin)
                    {
                        map = location.SpaceType.ToString();
                        room = actor.Config.SubLocationID.ToString(CultureInfo.InvariantCulture);
                        var pos = actor.Position;
                        x = pos.x.ToString("0.##", CultureInfo.InvariantCulture);
                        y = pos.y.ToString("0.##", CultureInfo.InvariantCulture);
                        break;
                    }
            try
            {
                if (girl.RelationsipId > 0 && rels != null && rels.TryGet(girl.RelationsipId, out var rel) &&
                    maps?.Get(rel.ID)?.rewards is int[] rewards && milestones != null)
                {
                    int stage = 1, previous = int.MaxValue;
                    bool hasLove = int.TryParse(row.Cell(4), NumberStyles.Integer | NumberStyles.AllowThousands,
                        CultureInfo.CurrentCulture, out int love);
                    bool owned = int.TryParse(row.Cell(3), out int level);
                    if (owned && hasLove) gate = "no";
                    if (hasLove) current = Local(localization, "ui.datestatus.1", "Stage 1") + " 1";
                    for (int i = 0; i < Math.Min(rel.Rewards.Count, rewards.Length); i++)
                    {
                        var m = milestones.Get(rewards[i]);
                        if (m == null) continue;
                        if (m.status_number < previous) stage++;
                        previous = m.status_number;
                        string status = Local(localization, "ui.datestatus." + stage, "Stage " + stage) + " " + previous;
                        bool reached = hasLove && rel.GetRequiredPointsForReward(i) <= love;
                        if (reached) current = status;
                        // Show only the next unmet milestone's promotion gate, never a later one.
                        if (owned && hasLove && !reached && (i == 0 || rel.GetRequiredPointsForReward(i - 1) <= love)
                            && m.promote_to_unlock > level)
                            gate = m.promote_to_unlock.ToString(CultureInfo.InvariantCulture);
                        if (!reached) break;
                        var group = rel.Rewards[i];
                        if (chats?.Contains(rel.ID + ":" + rewards[i]) == true && group.Any(r => r.IsRewarded))
                            messages.Add(status);
                        if (group.Any(r => r.Content is DateLinkedContent entry && entry.Date != null && unlockedDates.ContainsKey(entry.Date.ID)))
                            dates.Add(status);
                    }
                }
            }
            catch (Exception ex) { Plugin.Trace(ex.Message); }
            yield return new[] { row.CollectionNumber, row.Name, row.CurrentSkin, row.Cell(6), row.Cell(7), row.Cell(8),
                gate, row.Cell(2), current, row.Cell(3), string.Join(", ", messages.Distinct()),
                string.Join(", ", dates.Distinct()), map, row.Cell(1), row.Cell(4), row.Cell(5), content, room, x, y };
        }
    }
}
