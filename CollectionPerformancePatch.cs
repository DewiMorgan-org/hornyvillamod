using System;
using System.Collections.Generic;
using System.Diagnostics;
using GreenT.HornyScapes.Animations;
using GreenT.HornyScapes.UI;
using HarmonyLib;
using StripClub.Model.Cards;
using StripClub.UI;
using StripClub.UI.Collections;

namespace HornyVillaPatches;

[HarmonyPatch]
internal static class CollectionPerformancePatch
{
    // The collection prefab delays the inner fade by 0.15 + 0.05 * index.
    // Keep the game's animation, layout and saved scroll offset intact.
    [HarmonyPrefix, HarmonyPatch(typeof(AnimationGroupDelayManager), nameof(AnimationGroupDelayManager.UpdateGroupChildren))]
    private static void RevealTogether(AnimationGroupID ___affectedGroupID,
        ref float ___delay, ref float ___delayBetweenElements)
    {
        if (!___affectedGroupID || ___affectedGroupID.name != "CardCollectionDelayAnimation")
            return;
        if (___delay == 0f && ___delayBetweenElements == 0f) return;

        float start = ___delay, step = ___delayBetweenElements;
        ___delay = ___delayBetweenElements = 0f;
        Plugin.Trace(
            $"{DateTime.Now:O} CollectionReveal start={start:F3} step={step:F3} newStart=0 newStep=0{Environment.NewLine}");
    }

    // Only this grid uses the fast path. Other screens share the generic pool code.
    private static readonly AccessTools.FieldRef<ViewCollection<CollectionCardView>, List<CollectionCardView>> Pool =
        AccessTools.FieldRefAccess<ViewCollection<CollectionCardView>, List<CollectionCardView>>("views");
    private static readonly Func<ViewManager<CollectionCardView>, CollectionCardView> Create =
        (Func<ViewManager<CollectionCardView>, CollectionCardView>)AccessTools.DeclaredMethod(
            typeof(ViewManager<CollectionCardView>), "Create").CreateDelegate(
                typeof(Func<ViewManager<CollectionCardView>, CollectionCardView>));
    private static readonly Func<CardsDisplayGrid, ICard, int> Status =
        (Func<CardsDisplayGrid, ICard, int>)AccessTools.DeclaredMethod(
            typeof(CardsDisplayGrid), "GetStatusRewardIndex").CreateDelegate(typeof(Func<CardsDisplayGrid, ICard, int>));

    [ThreadStatic] private static CollectionCardView? waking;
    [ThreadStatic] private static Stats? current;
    internal sealed class Stats
    {
        internal readonly Stopwatch Timer = Stopwatch.StartNew();
        internal double SortMs, BindMs;
        internal int Count, StatusReads, Created, Reused, Skipped;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CardsDisplayGrid), "Display", typeof(int))]
    private static void Begin(out Stats? __state)
    {
        __state = current;
        current = new Stats();
    }

    [HarmonyFinalizer, HarmonyPatch(typeof(CardsDisplayGrid), "Display", typeof(int))]
    private static void End(int __0, Stats? __state, Exception? __exception)
    {
        var s = current;
        current = __state;
        if (s == null) return;
        Plugin.Trace(
            $"{DateTime.Now:O} CollectionGrid group={__0} cards={s.Count} totalMs={s.Timer.Elapsed.TotalMilliseconds:F1} " +
            $"sortMs={s.SortMs:F1} bindMs={s.BindMs:F1} statusReads={s.StatusReads} " +
            $"created={s.Created} reused={s.Reused} skippedEnable={s.Skipped} " +
            $"result={__exception?.GetType().Name ?? "ok"}{Environment.NewLine}");
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CardsDisplayGrid), "Sort")]
    private static bool Sort(CardsDisplayGrid __instance, List<ICard> __0,
        CardsCollection ___cards, ref List<ICard> __result)
    {
        var timer = Stopwatch.StartNew();
        // Preserve all three descending keys. Only traverse rewards for actual ties.
        var levels = new Dictionary<ICard, int>(__0.Count);
        var statuses = new Dictionary<ICard, int>(__0.Count);
        foreach (var card in __0)
            levels[card] = ___cards.GetPromoteOrDefault(card)?.Level.Value ?? 0;

        int Index(ICard card)
        {
            if (!statuses.TryGetValue(card, out int value))
                statuses[card] = value = Status(__instance, card);
            return value;
        }

        __0.Sort((left, right) =>
        {
            int order = right.Rarity.CompareTo(left.Rarity);
            if (order != 0) return order;
            order = levels[right].CompareTo(levels[left]);
            return order != 0 ? order : Index(right).CompareTo(Index(left));
        });
        if (current != null)
        {
            current.SortMs = timer.Elapsed.TotalMilliseconds;
            current.StatusReads = statuses.Count;
        }
        __result = __0;
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CardsDisplayGrid), "Display", typeof(IEnumerable<ICard>))]
    private static bool Populate(IEnumerable<ICard> __0, CardsCollection ___cards,
        CollectionCardView.Manager ___cardViewManager, ref int ___lastUnlockedSibling)
    {
        var timer = Stopwatch.StartNew();
        var manager = ___cardViewManager;
        var pool = Pool(manager);
        ___lastUnlockedSibling = 0;
        manager.HideAll(); // Includes the game's destroyed-view cleanup.
        int cursor = 0;
        foreach (var card in __0)
        {
            var promote = ___cards.GetPromoteOrDefault(card);
            while (cursor < pool.Count && (!pool[cursor] || pool[cursor].IsActive())) cursor++;
            CollectionCardView view;
            if (cursor < pool.Count)
            {
                view = pool[cursor++];
                var previous = waking;
                waking = view;
                try { view.Display(true); }
                finally { waking = previous; }
                if (current != null) current.Reused++;
            }
            else
            {
                view = Create(manager);
                pool.Add(view);
                cursor = pool.Count;
                if (current != null) current.Created++;
            }

            view.Set(card);
            if (promote != null)
            {
                view.NoveltyIndicator.Init(promote);
                int index = ___lastUnlockedSibling++;
                if (view.transform.GetSiblingIndex() != index) view.transform.SetSiblingIndex(index);
            }
            if (current != null) current.Count++;
        }
        if (current != null) current.BindMs = timer.Elapsed.TotalMilliseconds;
        return false;
    }

    // Set immediately restores name, level and progress subscriptions for the new
    // card. Do not subscribe or animate the previously bound card first.
    [HarmonyPrefix, HarmonyPatch(typeof(ProgressCardView), "OnEnable")]
    private static bool Enable(ProgressCardView __instance)
    {
        if (!ReferenceEquals(__instance, waking)) return true;
        if (current != null) current.Skipped++;
        return false;
    }
}
