using System;
using System.Collections.Generic;
using GreenT.Utilities;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HornyVillaPatches;

// Render the character's Spine mesh into its own pane. No map prefab, interactions or scene geometry.
internal sealed class VillaPreview : IDisposable
{
    private readonly Spine.Skeleton skeleton;
    private readonly MeshGenerator generator = new();
    private readonly SkeletonRendererInstruction instructions = new();
    private readonly Dictionary<Material, Material> materials = new();
    private readonly Camera camera;
    private readonly CommandBuffer draws;
    private readonly Mesh mesh;
    private readonly RawImage image;
    private RenderTexture? target;
    private Bounds frame;
    private Spine.Animation? clip;
    private float elapsed;

    internal readonly RectTransform Pane;

    internal VillaPreview(RectTransform pane, SkeletonAnimation source)
    {
        Pane = pane;
        var data = source.skeletonDataAsset.GetSkeletonData(false);
        skeleton = new Spine.Skeleton(data);
        // CharacterObject.SetView selects the first skin on the loaded outfit asset.
        if (data.Skins.Count != 0) skeleton.SetSkin(data.Skins.Items[0]);
        if (source.initialFlipX) skeleton.ScaleX = -1;
        if (source.initialFlipY) skeleton.ScaleY = -1;
        generator.settings = new MeshGenerator.Settings {
            useClipping = source.useClipping, zSpacing = source.zSpacing,
            pmaVertexColors = source.pmaVertexColors, tintBlack = source.tintBlack,
            calculateTangents = source.calculateTangents, addNormals = source.addNormals
        };

        try
        {
            mesh = new Mesh { name = "Villa preview" };
            mesh.MarkDynamic();
            draws = new CommandBuffer { name = "Villa preview" };
            camera = new GameObject("Villa preview camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = camera.allowMSAA = false;
            camera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, draws);
            image = pane.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            var selected = string.IsNullOrEmpty(source.AnimationName) ? null : data.FindAnimation(source.AnimationName);
            Select(selected ?? (data.Animations.Count == 0 ? null : data.Animations.Items[0]));
        }
        catch { Dispose(); throw; }
    }

    private void Select(Spine.Animation? animation)
    {
        clip = animation;
        elapsed = 0;
        frame = default;
        skeleton.SetToSetupPose();
        // Reserve space for movement before playback. Expand for any missed extrema during playback.
        if (clip != null && clip.Duration > 0)
            for (int i = 0; i < 16; i++) Pose(clip.Duration * i / 16f);
        Render(0);
    }

    private void Pose(float time)
    {
        clip?.Apply(skeleton, -1, time, true, null, 1, Spine.MixBlend.Setup, Spine.MixDirection.In);
        skeleton.UpdateWorldTransform();
        MeshGenerator.GenerateSkeletonRendererInstruction(instructions, skeleton, null, null, false, false);
        generator.Begin();
        generator.BuildMesh(instructions, true);
        frame = IncludePose(frame, generator.GetMeshBounds());
    }

    internal static Bounds IncludePose(Bounds previous, Bounds current)
    {
        var size = current.size;
        if (!(size.x > 0 && size.y > 0) || !float.IsFinite(size.sqrMagnitude) ||
            !float.IsFinite(current.center.sqrMagnitude)) return previous;
        if (previous.size.x == 0) return current;
        previous.Encapsulate(current);
        return previous;
    }

    // Camera.orthographicSize is half the visible height. Never clamp small Spine units to one.
    internal static float HalfHeight(float width, float height, float aspect) =>
        Math.Max(height, width / aspect) / (2f * .90f);

    internal void Render(float seconds)
    {
        var size = Pane.rect.size;
        if (size.x < 1 || size.y < 1) return;
        elapsed += seconds;
        if (clip != null && clip.Duration > 0) elapsed %= clip.Duration;
        Pose(elapsed);
        if (frame.size.x <= 0) return;
        Resize(size);
        var center = frame.center;
        float depth = Math.Max(10f, frame.size.z + 1f);
        camera.transform.position = new Vector3(center.x, center.y, center.z - depth);
        camera.farClipPlane = depth * 2f;
        camera.aspect = size.x / size.y;
        camera.orthographicSize = HalfHeight(frame.size.x, frame.size.y, camera.aspect);

        draws.Clear();
        mesh.Clear();
        if (instructions.rawVertexCount > 0 && instructions.submeshInstructions.Count > 0)
        {
            generator.FillVertexData(mesh);
            generator.FillTriangles(mesh);
            generator.FillLateVertexData(mesh);
            var parts = instructions.submeshInstructions;
            for (int i = 0; i < parts.Count && i < mesh.subMeshCount; i++)
            {
                var original = parts.Items[i].material;
                if (!original) continue;
                if (!materials.TryGetValue(original, out var copy))
                {
                    // Mirror CharacterObject.DisplaySkin without editing the game's shared materials.
                    copy = new Material(original);
                    materials.Add(original, copy);
                    ShaderFinder.UpdateMaterial(copy);
                    if (copy.HasProperty("_Color")) copy.color = Color.white;
                }
                draws.DrawMesh(mesh, Matrix4x4.identity, copy, i, 0);
            }
        }
        camera.Render();
    }

    private void Resize(Vector2 size)
    {
        float scale = Mathf.Min(image.canvas.scaleFactor, 2048f / Mathf.Max(size.x, size.y));
        int w = Mathf.Max(1, Mathf.RoundToInt(size.x * scale));
        int h = Mathf.Max(1, Mathf.RoundToInt(size.y * scale));
        if (target && target.width == w && target.height == h) return;
        var previous = target;
        target = new RenderTexture(w, h, 24) { name = "Villa preview", wrapMode = TextureWrapMode.Clamp };
        camera.targetTexture = target;
        image.texture = target;
        if (previous) Object.Destroy(previous);
    }

    public void Dispose()
    {
        if (camera)
        {
            camera.targetTexture = null;
            camera.RemoveAllCommandBuffers();
            Object.Destroy(camera.gameObject);
        }
        draws?.Release();
        instructions.Dispose();
        if (image) Object.Destroy(image);
        if (mesh) Object.Destroy(mesh);
        if (target) Object.Destroy(target);
        foreach (var copy in materials.Values) Object.Destroy(copy);
        materials.Clear();
    }
}
