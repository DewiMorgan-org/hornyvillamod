using System.Collections.Generic;
using System.Reflection;
using GreenT.HornyScapes.Meta.Navigation;
using GreenT.HornyScapes.Stories;
using HarmonyLib;
using Merge;
using StripClub.UI.Rewards;
using UnityEngine;

namespace HornyVillaPatches;

// These game systems poll Input directly even when another canvas wins the raycast.
[HarmonyPatch]
internal static class PanelInput
{
    private static bool open;
    private static int closedFrame = -1;

    internal static void SetOpen(bool value)
    {
        open = value;
        if (!value) closedFrame = Time.frameCount;
    }

    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return typeof(PCNavigation).GetMethod("Update")!;
        yield return typeof(PCUserInputDetector).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!;
        // Optional raw mouse predicates used by dialogue and reward animations.
        foreach (var (type, name) in new[] {
            (typeof(StoryViewController), "<OpenAndStartDialogue>b__25_0"),
            (typeof(NewGirlClip), "<Play>b__36_1")
        })
        {
            var predicate = type.GetNestedType("<>c", BindingFlags.NonPublic)?.GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (predicate?.ReturnType == typeof(bool)) yield return predicate;
        }
    }

    [HarmonyPrefix]
    private static bool Prefix() => !open && Time.frameCount != closedFrame;
}
