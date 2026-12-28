using System;
using System.Collections.Generic;
using GreenT.HornyScapes.Dates.Views;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

namespace HornyVillaPatches;

internal sealed partial class VillaPanel
{
    private RectTransform preview = null!, picture = null!;
    private Text previewTitle = null!;
    private Button full = null!, leavePreview = null!;
    private Button previousMedia = null!, nextMedia = null!;
    private PanelData.Preview? currentMedia;
    private int mediaAction;
    private readonly CompositeDisposable requests = new();
    private readonly List<GameObject> panes = new();
    private readonly List<Button> desktopButtons = new();
    private readonly List<VillaPreview> models = new();
    private EyeView? playing;
    private float playbackTimeout;
    private bool dateVisible, fullscreen;
    private int previewVersion, fullFrame;

    private void BuildPreview(RectTransform shade)
    {
        preview = Box(shade, 0, 0, 990, 760, Dark);
        preview.anchorMin = preview.anchorMax = preview.pivot = new Vector2(.5f, .5f);
        preview.anchoredPosition = Vector2.zero;
        picture = Box(preview, 0, 0, 0, 0, Color.black);
        picture.anchorMin = Vector2.zero;
        picture.anchorMax = Vector2.one;
        picture.pivot = new Vector2(.5f, .5f);
        previewTitle = Label(preview, "", 22, 9, 552, 49, 20, Ink, true);
        full = MakeButton(preview, "Fullscreen", 585, 14, 151, 40, () => SetFullscreen(true));
        leavePreview = MakeButton(preview, "Back to gallery", 746, 14, 219, 40, EndPreview);
        previousMedia = MakeButton(preview, "‹ " + UiText.T("Previous"), 0, 0, 83, 42, () => Browse(-1));
        nextMedia = MakeButton(preview, UiText.T("Next") + " ›", 0, 0, 83, 42, () => Browse(1));
        SetFullscreen(false);
        preview.gameObject.SetActive(false);
    }

    private void SetFullscreen(bool value)
    {
        fullscreen = value;
        fullFrame = Time.frameCount;
        preview.anchorMin = value ? Vector2.zero : new Vector2(.5f, .5f);
        preview.anchorMax = value ? Vector2.one : new Vector2(.5f, .5f);
        preview.sizeDelta = value ? Vector2.zero : new Vector2(990, 760);
        preview.anchoredPosition = Vector2.zero;
        picture.offsetMin = value ? Vector2.zero : new Vector2(16, 16);
        picture.offsetMax = value ? Vector2.zero : new Vector2(-16, -68);
        full.gameObject.SetActive(!value);
        leavePreview.gameObject.SetActive(!value);
        previewTitle.gameObject.SetActive(!value);
        foreach (var button in desktopButtons) button.gameObject.SetActive(!value);
        previewTitle.rectTransform.sizeDelta = new Vector2(358, 49);
        void Position(Button button, bool right)
        {
            var rect = (RectTransform)button.transform;
            var anchor = new Vector2(right ? 1 : 0, .5f);
            rect.anchorMin = rect.anchorMax = rect.pivot = value ? anchor : new Vector2(0, 1);
            var atEdge = new Vector2(right ? -8 : 8, 0);
            var inHeader = new Vector2(right ? 491 : 400, -13);
            rect.anchoredPosition = value ? atEdge : inHeader;
        }
        Position(previousMedia, false);
        Position(nextMedia, true);
    }

    private bool OverNavigation()
    {
        foreach (var button in new[] { previousMedia, nextMedia })
            if (button.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)button.transform, Input.mousePosition)) return true;
        return false;
    }

    // Keep the table's filter and sort order, staying in picture or Villa mode.
    private PanelData.Preview? Adjacent(int direction)
    {
        int start = filtered.FindIndex(row => row.Media == currentMedia);
        if (start < 0) return null;
        for (int i = 1; i < filtered.Count; i++)
        {
            var media = filtered[(start + direction * i + filtered.Count) % filtered.Count].Media;
            if (media == null || media.Date != null) continue;
            if (mediaAction == 0 ? media.Images.Length > 0 : media.Models.Length > 0) return media;
        }
        return null;
    }

    private void Browse(int direction)
    {
        var media = Adjacent(direction);
        if (media == null) return;
        try { OpenPreview(media, mediaAction, fullscreen); }
        catch (Exception ex) { EndPreview(); Feedback("Preview unavailable. " + ex.GetBaseException().Message); }
    }

    private bool HandlePreviewInput()
    {
        if (playing)
        {
            var eye = playing;
            if (eye.isActiveAndEnabled)
            {
                // The game's own date window handles all playback input.
                dateVisible = true;
                return true;
            }
            if (dateVisible || Time.unscaledTime > playbackTimeout) playing = null;
            else return true;
        }
        if (!preview || !preview.gameObject.activeSelf) return false;
        Scale();
        if (models.Count > 0) RenderModels(Time.unscaledDeltaTime);
        if (Input.GetKeyDown(KeyCode.LeftArrow)) { Browse(-1); return true; }
        if (Input.GetKeyDown(KeyCode.RightArrow)) { Browse(1); return true; }
        if (Input.GetMouseButtonDown(0) && OverNavigation()) return true;
        if (fullscreen && Time.frameCount > fullFrame && (Input.anyKeyDown || Input.mouseScrollDelta.y != 0))
            SetFullscreen(false);
        else if (!fullscreen && Input.GetKeyDown(KeyCode.Escape)) EndPreview();
        else if (!fullscreen && Input.GetKeyDown(KeyCode.F)) SetFullscreen(true);
        return true;
    }

    private void OpenPreview(PanelData.Preview media, int action, bool keepFullscreen = false)
    {
        EndPreview();
        if (media.Date != null)
        {
            playing = data.Play(media.Date);
            dateVisible = false;
            playbackTimeout = Time.unscaledTime + 45;
            Close();
            return;
        }
        currentMedia = media;
        if (action != 0 && media.Models.Length > 0) DesktopViewer.ShareNames(rows);
        mediaAction = action;
        bool canBrowse = Adjacent(1) != null;
        previousMedia.gameObject.SetActive(canBrowse);
        nextMedia.gameObject.SetActive(canBrowse);
        SetFullscreen(keepFullscreen);
        preview.gameObject.SetActive(true);
        previewTitle.text = media.Title + (media.Images.Length == 2 ? "    /    " + UiText.T("Original and skin") : "");
        int version = previewVersion;
        int count = media.Images.Length;
        for (int i = 0; i < count; i++)
        {
            var pane = Rect("Preview", picture, 0, 0, 0, 0);
            pane.anchorMin = new Vector2((float)i / count, 0);
            pane.anchorMax = new Vector2((float)(i + 1) / count, 1);
            pane.pivot = new Vector2(.5f, .5f);
            pane.anchoredPosition = Vector2.zero;
            panes.Add(pane.gameObject);
            pane.gameObject.AddComponent<RectMask2D>();
            var status = Label(pane, "Loading…", 0, 0, 0, 0, 17, Muted, false, TextAnchor.MiddleCenter);
            status.rectTransform.anchorMin = Vector2.zero;
            status.rectTransform.anchorMax = Vector2.one;
            void Fail(Exception ex)
            {
                if (version != previewVersion) return;
                status.text = UiText.Hint("Preview unavailable. Try loading the character in the game first.");
                Plugin.Trace(ex.Message);
            }
            if (action == 0)
            {
                requests.Add(media.Images[i]().Take(1).Subscribe(sprite => {
                    if (version != previewVersion) return;
                    if (!sprite) { Fail(new InvalidOperationException("No image")); return; }
                    var image = pane.gameObject.AddComponent<Image>();
                    image.preserveAspect = true;
                    image.sprite = sprite;
                    status.text = "";
                }, Fail));
            }
            else
            {
                int modelId = media.Models[i];
                if (DesktopViewer.Installed)
                {
                    var button = MakeButton(pane, UiText.T("Float on desktop"), 16, 16, 245, 40, () =>
                    {
                        try { DesktopViewer.Open(modelId); }
                        catch (Exception ex) { Feedback("ScreenFamiliars · " + ex.GetBaseException().Message); }
                    });
                    desktopButtons.Add(button);
                    button.gameObject.SetActive(!fullscreen);
                }
                requests.Add(data.LoadModel(media.Models[i]).Take(1).Subscribe(model => {
                    if (version != previewVersion) return;
                    try { models.Add(new VillaPreview(pane, model)); status.text = ""; }
                    catch (Exception ex) { Fail(ex); }
                }, Fail));
            }
        }
    }

    private void RenderModels(float seconds)
    {
        try
        {
            foreach (var model in models) model.Render(seconds);
        }
        catch (Exception ex)
        {
            Log("Villa preview failed. " + ex);
            EndPreview();
            Feedback("Unable to render this animation.");
        }
    }

    private void OnDestroy()
    {
        requests.Dispose();
        foreach (var model in models) model.Dispose();
        models.Clear();
    }

    private void EndPreview()
    {
        currentMedia = null;
        previewVersion++;
        requests.Clear();
        foreach (var model in models) model.Dispose();
        models.Clear();
        foreach (var pane in panes) { pane.SetActive(false); Destroy(pane); }
        panes.Clear();
        desktopButtons.Clear();
        if (!preview) return;
        SetFullscreen(false);
        preview.gameObject.SetActive(false);
    }
}
