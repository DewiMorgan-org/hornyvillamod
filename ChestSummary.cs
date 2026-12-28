using System.Globalization;
using System;
using System.Collections.Generic;
using GreenT.HornyScapes.Content;
using GreenT.HornyScapes.Presents.Models;
using StripClub.Model;
using StripClub.UI.Rewards;
using UnityEngine;
using UnityEngine.UI;

namespace HornyVillaPatches;

internal sealed partial class VillaPanel
{
    // A separate canvas keeps the summary independent of the game's two five-card rows.
    internal sealed class ChestSummary : IDisposable
    {
        private const int Columns = 4, Width = 240, Height = 82, View = 6 * Height;
        internal readonly RewardsWindow Window;
        private readonly VillaPanel ui;
        private readonly RectTransform shade, grid;
        private readonly Text status;
        private readonly Button close;
        private int count, pages;

        internal ChestSummary(VillaPanel ui, RewardsWindow window)
        {
            this.ui = ui;
            Window = window;
            shade = Rect("Chest summary", ui.transform, 0, 0, 0, 0);
            try
            {
                ui.data.SyncLanguage();
                ui.font = UiText.PanelFont();
                var overlay = shade.gameObject.AddComponent<Canvas>();
                overlay.renderMode = RenderMode.ScreenSpaceOverlay;
                overlay.sortingOrder = short.MaxValue - 2;
                shade.gameObject.AddComponent<GraphicRaycaster>();
                shade.gameObject.AddComponent<Image>().color = new Color(.02f, .03f, .06f, .89f);
                var card = Box(shade, 0, 0, 1024, 646, Dark);
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
                card.anchoredPosition = Vector2.zero;
                card.localScale = Vector3.one * Mathf.Min(Screen.width / 1070f, Screen.height / 690f);
                Box(card, 0, 0, 1024, 4, Mint);
                ui.Label(card, "Rewards", 24, 12, 216, 50, 31, Ink, true);
                status = ui.Label(card, "Opening…", 240, 12, 756, 50, 19, Mint, true, TextAnchor.MiddleRight);

                var area = Box(card, 24, 70, 976, View, Color.clear);
                var view = Rect("Viewport", area, 0, 0, Columns * Width, View);
                view.gameObject.AddComponent<RectMask2D>();
                grid = Rect("Drops", view, 0, 0, Columns * Width, View);
                var scroll = area.gameObject.AddComponent<ScrollRect>();
                scroll.content = grid;
                scroll.viewport = view;
                scroll.horizontal = scroll.inertia = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity = Height;
                var track = Box(area, 962, 0, 14, View - 6, Surface);
                var grip = Box(track, 0, 0, 0, 0, Mint);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.direction = Scrollbar.Direction.BottomToTop;
                bar.targetGraphic = grip.GetComponent<Image>();
                bar.handleRect = grip;
                scroll.verticalScrollbar = bar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

                ui.Label(card, "Drops are listed in opening order.", 24, 578, 530, 46, 17, Muted);
                close = ui.MakeButton(card, "Continue", 805, 577, 195, 48,
                    () => SkipTenPatch.Dismiss(this));
                Paint(close, true, "Continue");
                close.interactable = false;
            }
            catch { Dispose(); throw; }
        }

        internal void Append(int page, List<LinkedContent> drops)
        {
            pages = page;
            foreach (var drop in drops)
            {
                int index = count++;
                var tile = Box(grid, index % Columns * Width, index / Columns * Height, Width - 7, Height - 7, Surface);
                var image = Rect("Icon", tile, 8, 9, 56, 56).gameObject.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                try { image.sprite = drop.GetIcon() ?? drop.GetProgressBarIcon(); }
                catch (Exception) { /* Optional artwork may not have loaded. */ }
                image.enabled = image.sprite != null;
                string name = ui.data.DropName(drop);
                int amount = drop switch {
                    CardLinkedContent c => c.Quantity,
                    CurrencyLinkedContent c => c.Quantity,
                    MergeItemLinkedContent m => m.Quantity,
                    PresentLinkedContent p => p.Quantity,
                    BattlePassLevelLinkedContent b => b.Quantity,
                    _ => 1
                };
                ui.Label(tile, name, 72, 4, 152, 42, 17, Ink, true);
                ui.Label(tile, "× " + amount.ToString("N0", CultureInfo.CurrentCulture), 72, 44, 102, 25, 17, Mint, true);
                ui.Label(tile, "#" + page, 174, 44, 48, 25, 14, Muted, false, TextAnchor.MiddleRight);
            }
        }

        internal void Finish(bool complete, bool rendered)
        {
            close.interactable = true;
            grid.sizeDelta = new Vector2(Columns * Width, Mathf.Max(View, ((count + Columns - 1) / Columns) * Height));
            if (!complete) status.text = UiText.Hint("Stopped early. Check your rewards before buying again.");
            else if (!rendered) status.text = UiText.T("Rewards applied. Summary incomplete.");
            else if (UiText.Language == "en") status.text = $"{count} drops    /    {pages} reward groups";
            else status.text = $"{UiText.T("Drops")} · {count}    /    {UiText.T("Groups")} · {pages}";
        }

        public void Dispose()
        {
            if (!shade) return;
            shade.gameObject.SetActive(false);
            Destroy(shade.gameObject);
        }
    }
}

internal sealed partial class PanelData
{
    internal string DropName(LinkedContent reward)
    {
        string fallback = reward switch {
            CurrencyLinkedContent money => UiText.T(Label(money.Currency)),
            CardLinkedContent card => UiText.T("Card") + " #" + card.Card.ID,
            _ => reward.GetType().Name.Replace("LinkedContent", "")
        };
        try
        {
            if (!game) ReadContext();
            var language = game ? game.Container.TryResolve<GreenT.Localizations.LocalizationService>() : null;
            return Local(language, reward.GetName(), fallback);
        }
        catch (Exception ex)
        {
            // A missing reward label must not interrupt a batch that was already granted.
            Plugin.Trace("Reward name unavailable. " + ex.Message);
            return fallback;
        }
    }
}
