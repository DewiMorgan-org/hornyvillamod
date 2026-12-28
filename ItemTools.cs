using System.Globalization;
using System;
using System.Collections.Generic;
using System.Linq;
using GreenT.HornyScapes.BattlePassSpace;
using GreenT.HornyScapes.GameItems;
using GreenT.HornyScapes.MergeCore;
using Merge;
using GreenT.Types;
using GreenT.HornyScapes.Meta.LocationSpace;
using GreenT.Localizations;
using Zenject;

namespace HornyVillaPatches;

internal sealed partial class PanelData
{
    private static List<Row> Items(DiContainer c)
    {
        var list = new List<Row>();
        var board = Controller<GameItemController>.Instance;
        var icons = c.TryResolve<IMergeIconProvider>();
        var names = c.TryResolve<LocalizationService>();
        var configs = c.TryResolve<GameItemConfigManager>();
        var available = new Dictionary<GIKey, GIConfig>();
        var counts = new Dictionary<int, int>();
        if (board != null && board.Inited && board.CurrentField?.Field != null)
        {
            foreach (var item in board.CurrentField.Field.Objects)
            {
                if (item == null || item.IsLocked || item.HasBox(GIModuleType.Locked) ||
                    item.HasBox(GIModuleType.Bubble)) continue;
                var config = item.Config;
                available[config.Key] = config;
                counts.TryGetValue(config.UniqId, out int count);
                counts[config.UniqId] = count + 1;
            }
        }

        // GetAllOpened reads the same individual flags as the merge-chain info window.
        // A high-level discovery doesn't imply all lower levels were seen.
        var collection = Controller<CollectionController>.Instance;
        if (collection != null && configs != null)
        {
            foreach (var key in collection.GetAllOpened())
            {
                if (string.IsNullOrEmpty(key.Collection) || available.ContainsKey(key)) continue;
                var seen = configs.GetConfigOrNull(key);
                if (seen != null && seen.Key == key) available.Add(key, seen);
            }
        }
        foreach (var config in available.Values.OrderBy(x => x.Key.Collection).ThenBy(x => x.Key.ID))
        {
            var key = config.Key;
            counts.TryGetValue(config.UniqId, out int count);
            var title = Local(names, config.GameItemName, key.Collection + " " + key.ID);
            int? price = config.TryGetModule<ModuleConfigs.Sell>(out var sell) ? sell.Price : null;
            bool fallback = !price.HasValue && InfoPanelPatch.CanOfferSale(config);
            if (fallback) price = InfoPanelPatch.FallbackPrice;
            var info = config.ContentInfo;
            string? map = info?.LocationSpaceType == LocationSpaceType.None ? "Main" : info?.LocationSpaceType.ToString();
            if (info?.Type == ContentType.Event) map = info.Key;
            string help = price.HasValue ? "Base sale value in the board currency. Availability depends on the selected piece."
                : "No sale value. The Copies column counts available pieces on the current board.";
            if (fallback) help = "One-unit sale if eligible. The game checks for a spare when selected.";
            var row = new Row(title, key.Collection, count.ToString(CultureInfo.InvariantCulture), help)
                .Fields(key.Collection, key.ID, count, price, map, config.UniqId);
            row.Icon = () => icons?.GetSprite(key, null);
            list.Add(row);
        }
        return list;
    }

    private static void AddBattlePass(DiContainer c, List<Row> rows)
    {
        var provider = c.TryResolve<BattlePassProvider>();
        BattlePass? Current()
        {
            var entry = provider?.CalendarChangeProperty.Value;
            return Live(entry?.Item1) ? entry?.Item2 : null;
        }
        var pass = Current();
        if (pass != null)
        {
            var ready = pass.AllRewardContainer.Rewards.Where(r =>
                r.State.Value == GreenT.HornyScapes.Events.EntityStatus.Complete && !r.IsRewarded && !r.IsBlocked &&
                (pass.FreeRewardContainer.Rewards.Contains(r) || pass.PremiumPurchasedLocker?.IsOpen.Value == true)).ToArray();
            var row = new Row("Battle Pass " + pass.ID, "Completed and unclaimed rewards", ready.Length + " ready",
                "Uses normal collection for eligible rewards only. Cannot undo. Reward animations may open behind the panel.")
                .Fields("Ready to claim", null, ready.Length, null);
            if (ready.Length > 0)
                row.With(new Command("Claim all", () => {
                    if (Current() != pass) return "The active pass changed.";
                    int claimed = 0;
                    foreach (var reward in ready)
                    {
                        if (Current() != pass) break;
                        if (reward.State.Value != GreenT.HornyScapes.Events.EntityStatus.Complete ||
                            reward.IsBlocked || reward.IsRewarded) continue;
                        if (!pass.FreeRewardContainer.Rewards.Contains(reward) &&
                            pass.PremiumPurchasedLocker?.IsOpen.Value != true) continue;
                        if (reward.TryCollectReward(false)) claimed++;
                    }
                    return $"Claimed {claimed} of {ready.Length} rewards. Close the panel to view.";
                }));
            rows.Add(row);
        }
    }
}
