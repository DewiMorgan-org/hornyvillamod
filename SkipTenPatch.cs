using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using StripClub.Model;
using StripClub.UI.Rewards;
using UnityEngine;

namespace HornyVillaPatches;

// RewardsWindow splits the purchase before each nested chest and after ten drops.
// Keep those boundaries for duplicate conversion, queued content and open notifications.
[HarmonyPatch(typeof(RewardsWindow))]
internal static class SkipTenPatch
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly FieldInfo ShowField = Field("_showContent"), StoredField = Field("_storedContent");
    private static FieldInfo Field(string name) => typeof(RewardsWindow).GetField(name, Private)
        ?? throw new MissingFieldException(typeof(RewardsWindow).Name, name);
    private static LinkedContent? Current(RewardsWindow window) => (LinkedContent?)ShowField.GetValue(window);
    private static LinkedContent? Stored(RewardsWindow window) => (LinkedContent?)StoredField.GetValue(window);
    private static readonly Action<RewardsWindow> Prepare = Bind("PreInit");
    private static readonly Action<RewardsWindow> ApplyPage = Bind("TryApplyAllReward");
    private static Action<RewardsWindow> Bind(string method) => (Action<RewardsWindow>)
        (typeof(RewardsWindow).GetMethod(method, Private) ?? throw new MissingMethodException(method))
            .CreateDelegate(typeof(Action<RewardsWindow>));

    private static VillaPanel.ChestSummary? active;

    internal static bool IsBatch(int count, bool chest, LinkedContent? rest)
    {
        if (!LocalOptions.SkipTen || count < 1) return false;
        if (count == 10) return true;
        int boxes = chest ? 1 : 0;
        for (int i = 0; rest != null && i < 256; i++, rest = rest.Next())
            if (rest is LootboxLinkedContent && ++boxes >= 2) return true;
        return false;
    }

    [HarmonyPrefix, HarmonyPatch("OpenLootbox")]
    private static bool Chest(RewardsWindow __instance, int ____cardCountAll, bool ____isFast,
        GreenT.HornyScapes.Subscription.SubscriptionModel? ____subscriptionModel) =>
        ____isFast || ____subscriptionModel != null || Begin(__instance, ____cardCountAll, true);

    [HarmonyPrefix, HarmonyPatch("ShowAllCycles")]
    private static bool Other(RewardsWindow __instance, int ____cardCountAll, bool ____withLootbox) =>
        ____withLootbox || Begin(__instance, ____cardCountAll, false);

    private static bool Begin(RewardsWindow __instance, int count, bool chest)
    {
        if (active != null || !IsBatch(count, chest, Stored(__instance))) return true;
        var panel = UnityEngine.Object.FindFirstObjectByType<VillaPanel>();
        var first = Current(__instance);
        if (!panel || !__instance.isActiveAndEnabled || first == null) return true;
        try
        {
            active = new VillaPanel.ChestSummary(panel, __instance);
            if (__instance.StartCoroutine(Reveal(__instance, active, first)) != null) return false;
            Clear(__instance);
            return true;
        }
        catch (Exception ex)
        {
            Clear(__instance);
            Plugin.Instance.LoggerWarning("Using normal chest reveal. " + ex.GetBaseException().Message);
            return true;
        }
    }

    private static IEnumerator Reveal(RewardsWindow window, VillaPanel.ChestSummary summary, LinkedContent first)
    {
        // Let ContentStorageProvider.AddToPlayer finish its handoff before the first award.
        yield return null;
        if (active != summary || !window || !window.IsOpened || Current(window) != first)
        {
            if (active == summary) Clear(summary.Window);
            yield break;
        }

        var applied = new List<List<LinkedContent>>();
        bool complete = false;
        try
        {
            complete = ProcessPages(window, ApplyPage, next => {
                // As in Close -> Init -> Open, without closing or replaying the window itself.
                window.Init(next);
                Prepare(window);
            }, () => active == summary && window && window.IsOpened, applied);
        }
        catch (Exception ex) { Plugin.Instance.LoggerWarning("Chest processing interrupted. " + ex); }
        if (active != summary) yield break;

        // Only touch the summary UI after the last game operation. A bad tile
        // cannot strand the next page or cause an applied page to be retried.
        bool rendered = RenderPages(applied, summary.Append);
        if (active == summary) summary.Finish(complete, rendered);
    }

    internal static bool RenderPages(List<List<LinkedContent>> applied, Action<int, List<LinkedContent>> append)
    {
        bool rendered = true;
        for (int i = 0; i < applied.Count; i++)
        {
            try { append(i + 1, applied[i]); }
            catch (Exception ex)
            {
                rendered = false;
                Plugin.Instance?.LoggerWarning($"Could not display reward page {i + 1}. {ex.Message}");
            }
        }
        return rendered;
    }

    // The offline test supplies a recording action and the game's real page splitter.
    internal static bool ProcessPages(RewardsWindow window, Action<RewardsWindow> apply,
        Action<LinkedContent> advance, Func<bool> isActive, List<List<LinkedContent>> applied)
    {
        var visited = new HashSet<LinkedContent>();
        const int maxPages = 128;
        for (int page = 1; page <= maxPages; page++)
        {
            if (!isActive()) return false;
            var drops = new List<LinkedContent>();
            for (var item = Current(window); item != null; item = item.Next())
            {
                if (!visited.Add(item)) throw new InvalidOperationException("Repeated reward node.");
                drops.Add(item);
            }
            if (drops.Count == 0) throw new InvalidOperationException("Missing reward page.");

            // The same operation used by ShowTotal. Never retry a partial page.
            apply(window);
            if (Current(window) != null) throw new InvalidOperationException("The game did not finish the page.");
            applied.Add(drops);
            if (!isActive()) return false;
            var next = Stored(window);
            if (next == null) return true;
            if (page == maxPages || visited.Contains(next)) break;
            advance(next);
        }
        return false;
    }

    internal static void Dismiss(VillaPanel.ChestSummary summary)
    {
        if (active != summary) return;
        var window = summary.Window;
        // Close synchronously opens any stored remainder. Keep Begin guarded
        // until that handoff finishes so the game handles the next reveal.
        // The current page might already be partly applied. Never replay it.
        try
        {
            if (window && window.IsOpened) window.Close();
        }
        finally
        {
            if (active == summary) Clear(window);
        }
    }

    [HarmonyPrefix, HarmonyPatch("OnDisable")]
    private static void Clear(RewardsWindow __instance)
    {
        if (active == null || active.Window != __instance) return;
        active.Dispose();
        active = null;
    }
}
