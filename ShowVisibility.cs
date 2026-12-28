using System;
using System.Collections;
using System.Reflection;
using GreenT.HornyScapes.Meta;
using GreenT.HornyScapes.Meta.Navigation;
using GreenT.HornyScapes.Meta.RoomObjects;
using UnityEngine;

namespace HornyVillaPatches;

// The game's visibility queue listens for drag gestures. SnapToObject moves
// the camera independently, sometimes after an asynchronous bounds lookup.
internal static class ShowVisibility
{
    private static int request;

    internal static void Follow(CameraSnapController navigation, LocationProvider locations)
    {
        int id = ++request;
        try
        {
            var controller = UnityEngine.Object.FindFirstObjectByType<CharacterObjectVisibleController>();
            if (!controller || !controller.isActiveAndEnabled) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var camera = typeof(NavigationController).GetProperty("Camera", flags)?.GetValue(navigation) as Camera;
            if (!camera) throw new InvalidOperationException("Map camera unavailable.");
            var method = typeof(CharacterObjectVisibleController).GetMethod("OnCameraMove", flags, null,
                new[] { typeof(Vector2) }, null) ?? throw new MissingMethodException("OnCameraMove");
            var refresh = (Action<Vector2>)method.CreateDelegate(typeof(Action<Vector2>), controller);
            navigation.StartCoroutine(Track(id, locations, camera, controller, refresh));
        }
        catch (Exception ex) { Warn(ex); }
    }

    private static IEnumerator Track(int id, LocationProvider locations, Camera camera,
        CharacterObjectVisibleController controller, Action<Vector2> refresh)
    {
        var map = locations.CurrentLocation;
        var interval = new WaitForSecondsRealtime(.12f);
        var position = camera.transform.position;
        float size = camera.orthographicSize;
        float timeout = Time.realtimeSinceStartup + 30f;
        float settleAt = timeout;
        bool first = true;
        while (true)
        {
            yield return interval;
            if (id != request || !controller || !controller.isActiveAndEnabled || !camera ||
                map == null || locations.CurrentLocation != map) yield break;

            float now = Time.realtimeSinceStartup;
            var next = camera.transform.position;
            float zoom = camera.orthographicSize;
            bool moved = next != position || !Mathf.Approximately(zoom, size);
            // Allow the pause between panning and the final zoom. Also check
            // once for instant snaps that finished before this coroutine ran.
            if (moved) settleAt = now + 2f;
            if (first || moved)
            {
                try { refresh(Vector2.zero); }
                catch (Exception ex) { Warn(ex); yield break; }
                first = false;
                position = next;
                size = zoom;
            }
            if (now >= settleAt || now >= timeout) yield break;
        }
    }

    private static void Warn(Exception ex) =>
        Plugin.Instance?.LoggerWarning("Map visibility refresh unavailable. " + ex.GetBaseException().Message);
}
