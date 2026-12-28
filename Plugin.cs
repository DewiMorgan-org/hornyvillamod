using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;

namespace HornyVillaPatches;

[BepInPlugin(Id, "Villa Tools", "1.0.4")]
public class Plugin : BaseUnityPlugin
{
    private const string Id = "com.dewimorgan.villatools";
    internal static Plugin Instance { get; private set; } = null!;
    internal static readonly List<string> Skipped = new();

    private void Awake()
    {
        Instance = this;
        LocalOptions.Load();
        Type[] types;
        try { types = typeof(Plugin).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex)
        {
            types = ex.Types.Where(t => t != null).Cast<Type>().ToArray();
            Warn("Unavailable game types", ex);
        }
        foreach (var type in types)
        {
            if (type.IsNested || type.Namespace != typeof(Plugin).Namespace) continue;
            var harmony = new Harmony(Id + "." + type.Name);
            try
            {
                if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
                // Resolve field references now so a moved field disables just this group.
                RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception ex)
            {
                try { harmony.UnpatchSelf(); }
                catch (Exception cleanup) { Warn(type.Name + " rollback", cleanup); }
                Warn(type.Name, ex);
            }
        }
        try { VillaPanel.Install(); }
        catch (Exception ex) { Warn("Panel", ex); }
    }

    internal void LoggerWarning(string message) => Logger.LogWarning(message);

    private void Warn(string feature, Exception ex)
    {
        Skipped.Add(feature);
        Logger.LogWarning(feature + " unavailable. " + ex.GetBaseException().Message);
    }

    [System.Diagnostics.Conditional("DEBUG")]
    internal static void Trace(string message)
    {
        try { Instance?.Logger.LogDebug(message); }
        catch (System.IO.IOException) { /* Debug output must never interrupt a game callback. */ }
        catch (UnauthorizedAccessException) { /* The log location may be read-only. */ }
    }
}
