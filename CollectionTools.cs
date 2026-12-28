using System.Globalization;
using System;
using System.Collections.Generic;
using System.Linq;
using GreenT.HornyScapes;
using GreenT.HornyScapes.Characters;
using GreenT.HornyScapes.Characters.Skins;
using GreenT.HornyScapes.Meta.Decorations;
using GreenT.HornyScapes.Meta;
using GreenT.HornyScapes.Meta.Navigation;
using GreenT.HornyScapes.Relationships.Providers;
using RewardState = GreenT.HornyScapes.Events.EntityStatus;
using GreenT.HornyScapes.Meta.LocationSpace;
using GreenT.HornyScapes.StarShop;
using GreenT.HornyScapes.Stories;
using GreenT.Localizations;
using GreenT.Types;
using StripClub.Model;
using StripClub.Model.Cards;
using StripClub.Model.Data;
using Zenject;
using HarmonyLib;

namespace HornyVillaPatches;

internal sealed partial class PanelData
{
    private static string Local(LocalizationService? service, string key, string fallback)
    {
        if (service == null || string.IsNullOrWhiteSpace(key)) return fallback;
        // LocalizationService.Text returns the key itself for a missing translation.
        string text = service.Text(key);
        return string.IsNullOrWhiteSpace(text) || text == key ? fallback : text;
    }

    private List<Row> Catalog(DiContainer c, int tab, Currencies? balance)
    {
        if (tab == 9) return Items(c);
        var rows = new List<Row>();
        var locations = c.TryResolve<LocationProvider>();
        var camera = c.TryResolve<CameraSnapController>();
        var mapScreen = c.TryResolve<GreenT.HornyScapes.UI.MainScreenIndicator>();
        void MapButton(Row entry, Func<Location, CameraSnapController, bool, bool> focus)
        {
            bool Locate(bool move) => mapScreen && mapScreen.IsVisible.Value &&
                locations?.CurrentLocation is Location map && camera && camera.isActiveAndEnabled &&
                focus(map, camera, move);
            try { if (!Locate(false)) return; }
            catch (Exception ex) { Plugin.Trace(ex.Message); return; }
            entry.ShowOnMap = () => {
                if (!Locate(true)) return false;
                ShowVisibility.Follow(camera, locations!);
                return true;
            };
            entry.ActionNames = "Show";
        }

        if (tab == 6)
        {
            var resolver = c.TryResolve<DecorationConfigResolver>();
            var maps = c.TryResolve<LocationMapperProvider>();
            var localization = c.TryResolve<LocalizationService>();
            foreach (var d in c.Resolve<DecorationManager>().Collection.OrderBy(d => d.ID))
            {
                if (!d.IsRewarded) continue;
                var id = d.HouseObjectID;
                var location = (LocationSpaceType)id.LocationId;
                var row = new Row(Local(localization, "decoration." + d.ID, $"Decoration {d.ID}"),
                    $"{location}   /   ID {d.ID}   /   Room {id.SubLocationId}   /   Object {id.Number}",
                    "Owned", "Placement depends on room progress.")
                    .Fields(d.ID, location, id.SubLocationId, id.Number, "Owned");
                row.Icon = () => resolver != null && maps != null && maps.TryGetSilently(location, out _) &&
                    resolver.TryGetConfig(id, out var config) ? config.CardViewIcon : null;
                MapButton(row, (map, nav, move) => {
                    if (map.SpaceType != location || !map.TryGetRoomObject(id, out var target) || target == null) return false;
                    if (move) nav.SnapToObject(target);
                    return true;
                });
                rows.Add(row);
            }
            return rows;
        }
        if (tab == 7)
        {
            var maps = c.TryResolve<LocationMapperProvider>();
            var rooms = c.TryResolve<SubLocationsMapperManager>();
            foreach (var location in c.Resolve<StarShopCluster>().OrderBy(x => x.Key))
            {
                foreach (var room in location.Value.Collection.GroupBy(x => x.HouseObjectID.SubLocationId).OrderBy(x => x.Min(i => i.ID)))
                {
                    var steps = room.OrderBy(x => x.ID).ToList();
                    int done = steps.Count(x => x.State == GreenT.Merge.Meta.RoomObjects.EntityStatus.Rewarded);
                    if (done == 0) continue;
                    string info = $"{done} of {steps.Count} stages complete";
                    string? roomName = null;
                    if (maps != null && rooms != null && maps.TryGetSilently(location.Key, out var map))
                        roomName = rooms.Get(map.Name).FirstOrDefault(r => r.ID == room.Key)?.Name;
                    string status = done == steps.Count ? "Complete" : "In progress";
                    var row = new Row(string.IsNullOrWhiteSpace(roomName) ? $"Room {room.Key}" : roomName, info,
                        $"{done} / {steps.Count}", $"{location.Key} / Room {room.Key}    {info}")
                        .Fields(location.Key, room.Key, done, steps.Count, status);
                    MapButton(row, (map, nav, move) => {
                        if (map.SpaceType != location.Key) return false;
                        var target = map.SubLocations.FirstOrDefault(sub => sub.ID == room.Key);
                        if (target == null) return false;
                        if (move) nav.SnapToSubLocation(target);
                        return true;
                    });
                    rows.Add(row);
                }
            }
            return rows;
        }
        if (tab == 8)
        {
            var stories = new List<Story>();
            var cluster = c.TryResolve<StoryCluster>();
            if (cluster != null) foreach (var manager in cluster.Values) stories.AddRange(manager.Collection);
            var single = c.TryResolve<StoryManager>();
            if (single != null) stories.AddRange(single.Collection);
            var localization = c.TryResolve<LocalizationService>();
            // Native playback dequeues phrases and saves completion. Only read the original script.
            var script = AccessTools.Field(typeof(Story), "initPhrases");
            foreach (var story in stories.Distinct().OrderBy(s => s.ID))
            {
                if (!story.IsComplete) continue;
                var phrases = script?.GetValue(story) as StoryPhrase[] ?? story.Phrases.ToArray();
                const string status = "Complete";
                var row = new Row("Story " + story.ID, $"{story.ContentInfo}   /   {phrases.Length} phrases",
                    status, "Read the loaded dialogue without starting quests or changing completion.")
                    .Fields(story.ContentInfo, phrases.Length, status);
                if (phrases.Length > 0)
                {
                    row.ActionNames = "Read";
                    row.ReadStory = () => phrases.Select(p =>
                        Local(localization, p.Name, p.CharacterID > 0 ? "Girl " + p.CharacterID : "") +
                        "\n\n" + Local(localization, p.Text, p.Text)).ToArray();
                }
                rows.Add(row);
            }
            return rows;
        }

        var cards = c.Resolve<CardsCollection>();
        var characters = cards.Collection.OfType<ICharacter>().Where(g => cards.IsOwned(g));
        var names = c.TryResolve<LocalizationService>();
        var girls = characters.GroupBy(g => g.ID).ToDictionary(g => g.Key, g => g.First());
        string Name(int id) => girls.TryGetValue(id, out var girl)
            ? Local(names, girl.NameKey, "Girl " + id) : "Girl " + id;
        if (tab == 5)
        {
            var settings = c.TryResolve<CharacterSettingsManager>();
            foreach (var skin in c.Resolve<SkinManager>().Collection.OrderBy(s => s.GirlID).ThenBy(s => s.OrderNumber))
            {
                if (!skin.IsOwned || skin.ID == 0 || !girls.ContainsKey(skin.GirlID)) continue;
                var girl = settings?.Get(skin.GirlID);
                bool equipped = girl?.SkinID == skin.ID;
                string label = Local(names, skin.NameKey, "Skin " + skin.ID);
                var row = new Row(label, $"{Name(skin.GirlID)}   /   Girl {skin.GirlID}   /   Skin {skin.ID}",
                    equipped ? "Equipped" : "Owned",
                    "Owned outfit for " + Name(skin.GirlID))
                    .Fields(skin.ID, Name(skin.GirlID), skin.GirlID, equipped ? "Equipped" : "Owned");
                row.Icon = () => skin.IsDataEmpty ? null : skin.Data?.SquareIcon;
                rows.Add(row);
            }
            return rows;
        }
        var positions = CollectionOrder(cards, c.TryResolve<RelationshipProvider>());
        var outfits = c.TryResolve<CharacterSettingsManager>();
        var loadedMaps = locations?.GetLoadedLocations().ToArray() ?? Array.Empty<Location>();
        var events = c.TryResolve<StripClub.NewEvent.Data.EventProvider>();
        string Source(ContentInfo info)
        {
            if (info.Type != ContentType.Event)
                return info.LocationSpaceType == LocationSpaceType.None ? info.Type.ToString() : info.LocationSpaceType.ToString();
            string key = info.Key;
            if (!string.IsNullOrEmpty(key) && events != null && events.GetTupleByEventType(key, out var tuple))
            {
                var title = EventTitle(Local(names, tuple.@event.Bundle.TitleKeyLoc, key));
                if (!string.IsNullOrWhiteSpace(title)) return UiText.T("Event") + " / " + title;
            }
            return string.IsNullOrWhiteSpace(key) ? "Event" : UiText.T("Event") + " / " + key;
        }
        var skins = c.Resolve<SkinManager>().Collection;
        var byGirl = skins.ToLookup(s => s.GirlID);
        foreach (var girl in girls.Values.OrderBy(g => g.ID))
        {
            var p = cards.GetPromoteOrDefault(girl);
            if (p == null) continue;
            string title = Name(girl.ID);
            var variants = byGirl[girl.ID];
            // SkinArea inserts the original look before the alternates and pads the grid with dummies.
            bool hasPicker = variants.Any(s => s.ID != 0);
            int owned = hasPicker ? variants.Count(s => s.ID != 0 && s.IsOwned) + 1 : 0;
            int total = hasPicker ? variants.Count(s => s.ID != 0) + 1 : 0;
            var selected = outfits?.Get(girl.ID)?.SkinID ?? 0;
            var skin = variants.FirstOrDefault(s => s.ID == selected && s.IsOwned);
            string look = selected == 0 ? title : "";
            if (selected != 0 && skin != null) look = Local(names, skin.NameKey, "Skin " + selected);
            var sources = girl.ContentInfos.Select(Source).Distinct().ToList();
            foreach (var map in loadedMaps)
            {
                if (!map.ObjectsHandler.TryGetCharacterObject(girl.ID, out var actor) || actor == null) continue;
                sources.Remove("Main");
                sources.Remove(map.SpaceType.ToString());
                sources.Add($"{UiText.T(map.SpaceType.ToString())} / {UiText.T("Room")} {actor.Config.SubLocationID}");
            }
            var source = string.Join("  /  ", sources.Select(UiText.T));
            if (source.Length == 0) source = UiText.T("Location") + " · " + UiText.T("Unavailable");
            var help = selected != 0 && look.Length > 0 && look != title ? source + "    /    " + UiText.T("Wearing") + " " + look : source;
            var id = new CompositeIdentificator(girl.RelationsipId);
            var key = new SimpleCurrency.CurrencyKey(CurrencyType.LovePoints, id);
            SimpleCurrency? love = null;
            if (girl.RelationsipId > 0 && balance != null) balance.CurrenciesDict.TryGetValue(key, out love);
            int level = p.Level.Value, souls = p.Progress.Value;
            int? affection = love?.Count?.Value;
            string summary = $"Girl {girl.ID}  /  Owned  /  Lv {level}  /  Souls {souls}  /  Love {affection?.ToString(CultureInfo.InvariantCulture) ?? "–"}";
            var row = new Row(title, summary, affection?.ToString("N0", CultureInfo.CurrentCulture) ?? "—", help)
                .Fields(girl.ID, girl.Rarity, level, affection?.ToString("N0", CultureInfo.CurrentCulture), souls.ToString("N0", CultureInfo.CurrentCulture), owned, total, "Yes");
            row.Icon = () => girl.ProgressBarIcon;
            if (positions.TryGetValue(girl.ID, out int number)) row.CollectionNumber = number.ToString(CultureInfo.InvariantCulture);
            row.CurrentSkin = look;
            row.SearchText += " " + look + " " + source;
            MapButton(row, (map, nav, move) => {
                if (!map.ObjectsHandler.TryGetCharacterObject(girl.ID, out var actor) || actor == null) return false;
                // SnapToObject asks for bounds, loading offscreen artwork only on click.
                if (move) nav.SnapToObject(actor);
                return true;
            });
            rows.Add(row);
        }
        return rows;
    }

    private static Dictionary<int, int> CollectionOrder(CardsCollection cards, RelationshipProvider? relationships)
    {
        // Match CardsDisplayGrid's input order, List.Sort tie behaviour and owned sibling placement.
        var list = cards.Collection.Where(card => card.GroupID == 1 && CardsCollection.IsNonEventMainCharacter(card)).ToList();
        int Progress(ICard card)
        {
            if (card is not ICharacter girl || girl.RelationsipId == 0 || relationships == null ||
                !relationships.TryGet(girl.RelationsipId, out var rel)) return 0;
            for (int i = 0; i < rel.Rewards.Count; i++)
                if (rel.Rewards[i].All(r => r.State.Value is RewardState.Blocked or RewardState.InProgress))
                    return Math.Max(0, i - 1);
            return rel.Rewards.Count - 1;
        }
        var keys = list.ToDictionary(card => card, card => (level: cards.GetPromoteOrDefault(card)?.Level.Value, status: Progress(card)));
        list.Sort((a, b) => {
            int order = b.Rarity.CompareTo(a.Rarity);
            if (order == 0) order = (keys[b].level ?? 0).CompareTo(keys[a].level ?? 0);
            return order != 0 ? order : keys[b].status.CompareTo(keys[a].status);
        });
        var result = new Dictionary<int, int>();
        foreach (var card in list.OrderByDescending(c => keys[c].level.HasValue))
            result[card.ID] = result.Count + 1;
        return result;
    }
}
