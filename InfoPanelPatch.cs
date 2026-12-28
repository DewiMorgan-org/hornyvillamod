using System;
using System.Reflection;
using HarmonyLib;
using GreenT.HornyScapes.MergeCore.UI;
using Merge;

namespace HornyVillaPatches;

[HarmonyPatch(typeof(InfoPanel))]
public static class InfoPanelPatch
{
    private static readonly MethodInfo FindOperatorByType = AccessTools.Method(typeof(InfoPanel), "FindOperatorByType", new[] { typeof(GIModuleType) }) ?? throw new MissingMethodException(typeof(InfoPanel).FullName, "FindOperatorByType");
    private static readonly MethodInfo CheckSellModule = AccessTools.Method(typeof(InfoPanel), "CheckSellModule", new[] { typeof(GameItem) }) ?? throw new MissingMethodException(typeof(InfoPanel).FullName, "CheckSellModule");

    internal const int FallbackPrice = 1;
    internal static bool CanOfferSale(GIConfig config) =>
        (config.HasModule(GIModuleType.ClickSpawn) || config.HasModule(GIModuleType.Mixer)) &&
        !config.HasModule(GIModuleType.Merge);

    [HarmonyPostfix]
    [HarmonyPatch("ShowOperators")]
    private static void ShowOperatorsPostfix(InfoPanel __instance, GameItem gi)
    {
        if (CanOfferSale(gi.Config))
        {
            ModuleActionOperator sellOp = (ModuleActionOperator)FindOperatorByType.Invoke(__instance, new object[] { GIModuleType.Sell });
            if (sellOp != null && (bool)CheckSellModule.Invoke(__instance, new object[] { gi }))
            {
                // Only offer a fallback when the game has no sale action.
                if (sellOp.IsActive ||
                    gi.HasBox(GIModuleType.Locked) || gi.HasBox(GIModuleType.Bubble)) return;
                var sellBox = new GIBox.Sell(null, new ModuleConfigs.Sell(FallbackPrice));
                // The native confirmation dialog checks for a box to clear selection.
                if (gi.HasBox(GIModuleType.Sell)) sellBox.Attach(gi);
                else gi.AddBox(sellBox);
                sellOp.SetBox(sellBox);
                sellOp.SetActive(true);
            }
        }
    }
}
