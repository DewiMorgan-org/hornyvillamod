using System;
using HarmonyLib;
using StripClub.Model;
using StripClub.UI;
using StripClub.UI.Rewards;
using UniRx;
using GreenT.HornyScapes.Meta.Decorations;
using GreenT.HornyScapes.Booster;
using GreenT.HornyScapes.Content;
using GreenT.HornyScapes.Presents.Models;
using GreenT.HornyScapes.Characters.Skins.Content;
using GreenT.HornyScapes.UI;
using GreenT.HornyScapes.Lootboxes.UI;

namespace HornyVillaPatches;

[HarmonyPatch(typeof(RewardsWindow))]
public static class RewardsWindowPatch
{

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddBattlePassLevel")]
    private static bool PlayAddBattlePassLevelPrefix(RewardsWindow __instance, BattlePassLevelLinkedContent content, ref IObservable<Clip> __result, AddBattlePassLevelClip ___addBattlePassLevelClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddBattlePassLevelClip>(___addBattlePassLevelClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddBooster")]
    private static bool PlayAddBoosterPrefix(RewardsWindow __instance, BoosterLinkedContent content, ref IObservable<Clip> __result, AddBoosterClip ___addBoosterClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddBoosterClip>(___addBoosterClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddCard")]
    private static bool PlayAddCardPrefix(RewardsWindow __instance, CardLinkedContent cardReward, ref IObservable<Clip> __result, AddSoulsClip ___addSoulsClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddSoulsClip>(___addSoulsClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddDecoration")]
    private static bool PlayAddDecorationPrefix(RewardsWindow __instance, DecorationLinkedContent __0, ref IObservable<Clip> __result, AddDecorationClip ___addDecorationClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddDecorationClip>(___addDecorationClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddDuplicate")]
    private static bool PlayAddDuplicatePrefix(RewardsWindow __instance, LinkedContent reward, LinkedContent alternativeReward, ref IObservable<Clip> __result, AddDuplicateClip ___addDuplicateClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddDuplicateClip>(___addDuplicateClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddMerge")]
    private static bool PlayAddMergePrefix(RewardsWindow __instance, MergeItemLinkedContent mergeItem, ref IObservable<Clip> __result, AddMergeItemClip ___addMergeItemClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddMergeItemClip>(___addMergeItemClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddPresents")]
    private static bool PlayAddPresentsPrefix(RewardsWindow __instance, PresentLinkedContent present, ref IObservable<Clip> __result, AddPresentsClip ___addPresentsClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddPresentsClip>(___addPresentsClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddResources")]
    private static bool PlayAddResourcesPrefix(RewardsWindow __instance, CurrencyLinkedContent resourceReward, ref IObservable<Clip> __result, AddResourcesClip ___addResourcesClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddResourcesClip>(___addResourcesClip);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("PlayAddSkin")]
    private static bool PlayAddSkinPrefix(RewardsWindow __instance, SkinLinkedContent __0, ref IObservable<Clip> __result, AddSkinClip ___addSkintemClip)
    {
        if (!LocalOptions.FastReveals) return true;
        __result = Observable.Return<AddSkinClip>(___addSkintemClip);
        return false;
    }

    [HarmonyPrefix]
	[HarmonyPatch("NeedShake")]
	private static bool NeedShakePrefix(LinkedContent reward, ref bool __result)
	{
	    if (!LocalOptions.FastReveals) return true;
	    __result = false;
	    return false;
	}
}
