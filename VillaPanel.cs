using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HornyVillaPatches;

internal sealed partial class VillaPanel : MonoBehaviour
{
    private const int Visible = 7, Pitch = 62, ViewHeight = Visible * Pitch, ViewWidth = 914;
    private const int ActionRight = ViewWidth - 8;
    private static readonly string[] Tabs = PanelTable.All.Select(t => t.Name).ToArray();
    private static readonly string[] Notes = {
        "These preferences are saved on this computer.",
        "Balances, gifts and claimable Battle Pass rewards. Reset comparison restarts tracking.",
        "Current events and available actions.",
        "Totals cover loaded collections. Event characters are counted separately.",
        "# follows Collections. Show locates a character on the current map.",
        "Search owned skins by character name or ID.",
        "Placement of collected decorations depends on room progress.",
        "Progress in rooms you have started.",
        "Read completed dialogue without changing progress.",
        "Discovered items. The Copies column counts available pieces on the current board.",
        "Browse with the arrow keys. Press F for fullscreen or click outside the arrows to exit."
    };
    private static readonly Color Ink = new(.94f, .96f, .99f);
    private static readonly Color Muted = new(.68f, .74f, .82f);
    private static readonly Color Surface = new(.13f, .17f, .23f);
    private static readonly Color Mint = new(.46f, .91f, .78f);
    private static readonly Color Dark = new(.065f, .09f, .135f);
    private readonly PanelData data = new();
    private readonly List<Button> tabs = new();
    private readonly List<Slot> slots = new();
    private string panelLanguage = "";
    private Canvas canvas = null!;
    private Font font = null!;
    private Text hint = null!, position = null!, note = null!;
    private Button reset = null!;
    private readonly Button[] headings = new Button[PanelTable.All.Max(t => t.Columns.Length)];
    private static int tab => LocalOptions.SelectedTab;
    private static PanelTable Table => PanelTable.All[tab];
    private float saveAt;
    private bool toggleQueued, startupHandled;
    private Button export = null!;
    private float nextStartupCheck;
    private GameObject reader = null!;
    private Text readerTitle = null!, readerText = null!, readerPosition = null!;
    private Button back = null!, forward = null!;
    private string[] lines = Array.Empty<string>();
    private int line;
    private RectTransform content = null!;
    private List<PanelData.Row> filtered = new();
    private int resultCount, firstVisible = -1, lastVisible = -1;
    private InputField search = null!;
    private Text countLabel = null!;
    private Button confirm = null!, cancel = null!;
    private List<PanelData.Row> rows = new();
    private Action? pending;
    private string message = "";
    private float messageUntil;
    private static readonly int[] Order = { 3, 0, 1, 4, 5, 10, 6, 7, 8, 9, 2 };
    private float updateAt;
    private int hover = -1;
    private bool reported;

    internal static void Install()
    {
        var host = new GameObject("Villa tools");
        DontDestroyOnLoad(host);
        host.AddComponent<VillaPanel>();
    }

    private void Update()
    {
        if (saveAt > 0 && Time.unscaledTime >= saveAt) SaveView();
        if (HandlePreviewInput()) return;
        if (Input.GetKeyDown(KeyCode.BackQuote) || Input.GetKeyDown(KeyCode.F8))
        {
            startupHandled = true;
            toggleQueued = true;
        }
        if (!startupHandled && LocalOptions.AutoOpen && Time.unscaledTime >= nextStartupCheck)
        {
            nextStartupCheck = Time.unscaledTime + 1f;
            try { if (data.ReadyForPanel()) startupHandled = toggleQueued = true; }
            catch (Exception ex) { startupHandled = true; Log(ex.Message); }
        }
        // Let an in-progress drag finish before switching input owners.
        if (toggleQueued && !Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0))
        {
            toggleQueued = false;
            if (canvas && canvas.gameObject.activeSelf) { Close(); return; }
            try
            {
                data.SyncLanguage();
                if (canvas && panelLanguage != UiText.Language)
                {
                    Destroy(canvas.gameObject);
                    canvas = null!;
                    tabs.Clear();
                    slots.Clear();
                    message = "";
                }
                if (!canvas) Build();
                canvas!.gameObject.SetActive(true);
                Scale();
                Refresh();
                PanelInput.SetOpen(true);
            }
            catch (Exception ex)
            {
                if (canvas) Destroy(canvas.gameObject);
                tabs.Clear();
                slots.Clear();
                Log("Could not open panel: " + ex);
            }
        }
        if (!canvas || !canvas.gameObject.activeSelf) return;
        Scale();
        if (reader.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseReader();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) ReadLine(line - 1);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) ReadLine(line + 1);
            return;
        }
        if (pending != null) return;
        if (message.Length != 0 && Time.unscaledTime >= messageUntil) { message = ""; ShowHelp(); }
        if (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0)) return;
        if (Time.unscaledTime >= updateAt && (tab is 1 or 2) && Input.mouseScrollDelta.y == 0) Refresh();
        if (search.isFocused) return;
        if (Input.GetKeyDown(KeyCode.PageDown)) ScrollTo(Table.Offset + ViewHeight);
        if (Input.GetKeyDown(KeyCode.PageUp)) ScrollTo(Table.Offset - ViewHeight);
        if (Input.GetKeyDown(KeyCode.Home)) ScrollTo(0);
        if (Input.GetKeyDown(KeyCode.End)) ScrollTo(content.rect.height);
    }

    private void Scale() => canvas.scaleFactor =
        Mathf.Clamp(Mathf.Min(Screen.width / 1030f, Screen.height / 800f), .2f, 1.45f);

    private void ViewChanged() => saveAt = Time.unscaledTime + .6f;

    private void SaveView()
    {
        if (saveAt == 0) return;
        saveAt = 0;
        try { LocalOptions.Save(); }
        catch (Exception ex) { Log("Could not save panel settings: " + ex.Message); }
    }

    private void OnApplicationQuit() => SaveView();
    private void OnDisable() => PanelInput.SetOpen(false);

    private void Close()
    {
        EndPreview();
        PanelInput.SetOpen(false);
        SaveView();
        CloseReader();
        ClearPending();
        canvas.gameObject.SetActive(false);
        hover = -1;
    }

    private void Build()
    {
        panelLanguage = UiText.Language;
        font = UiText.PanelFont();
        var shade = Rect("Villa panel", transform, 0, 0, 0, 0);
        canvas = shade.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue - 1;
        shade.gameObject.AddComponent<GraphicRaycaster>();
        shade.gameObject.AddComponent<Image>().color = new Color(.02f, .03f, .06f, .68f);

        var card = Box(shade, 0, 0, 990, 760, Dark);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
        card.anchoredPosition = Vector2.zero;
        Box(card, 0, 0, 990, 4, Mint);
        Label(card, "Villa tools", 24, 10, 230, 44, 29, Ink, true);
        countLabel = Label(card, "", 300, 16, 555, 32, 15, Muted, true, TextAnchor.MiddleRight);
        MakeButton(card, "Close", 878, 15, 88, 34, Close);
        for (int i = 0; i < Order.Length; i++)
        {
            int index = Order[i];
            tabs.Add(MakeButton(card, Tabs[index], 24 + 85.5f * i, 61, 82, 37, () => {
                ClearPending();
                LocalOptions.SelectTab(index);
                ViewChanged();
                search.SetTextWithoutNotify(Table.Query);
                Refresh();
            }));
        }
        note = Label(card, "", 26, 99, 938, 34, 16, Muted);
        search = Field(card, 24, 355, "Search name, status or ID");
        search.SetTextWithoutNotify(Table.Query);
        search.onValueChanged.AddListener(text => {
            ClearPending();
            Table.Query = text;
            Table.Offset = 0;
            ViewChanged();
            Display();
        });
        MakeButton(card, "Clear", 386, 136, 72, 37, () => search.text = "");

        BuildTable(card);
        hint = Label(card, "", 27, 647, 708, 49, 16, Mint);
        hint.horizontalOverflow = HorizontalWrapMode.Wrap;
        confirm = MakeButton(card, "Confirm", 747, 652, 109, 39, Execute);
        Paint(confirm, true, "Confirm");
        cancel = MakeButton(card, "Cancel", 865, 652, 101, 39, ClearPending);
        MakeButton(card, "Refresh", 24, 700, 104, 39, () => { ClearPending(); Refresh(); });
        position = Label(card, "", 145, 700, 218, 39, 16, Ink);
        updates = MakeButton(card, "Check for updates", 374, 700, 257, 39, () => _ = CheckUpdates());
        updates.interactable = !checking;
        reset = MakeButton(card, "Reset comparison", 774, 700, 192, 39, () => { ClearPending(); data.Reset(); Refresh(); });
        export = MakeButton(card, "Export CSV", 643, 700, 119, 39, ExportCsv);
        BuildReader(card);
        BuildPreview(shade);
        ClearPending();
    }

    private void BuildReader(RectTransform card)
    {
        reader = Box(card, 0, 0, 990, 760, Dark).gameObject;
        var panel = reader.transform;
        Box(panel, 0, 0, 990, 4, Mint);
        readerTitle = Label(panel, "", 32, 19, 746, 46, 26, Ink, true);
        MakeButton(panel, "Back to stories", 786, 23, 174, 39, CloseReader);
        Label(panel, "Dialogue preview    /    Progress stays unchanged", 32, 70, 880, 38, 17, Muted);
        var body = Box(panel, 32, 119, 926, 508, Surface);
        readerText = Label(body, "", 32, 24, 862, 460, 23, Ink, false, TextAnchor.MiddleCenter);
        readerText.horizontalOverflow = HorizontalWrapMode.Wrap;
        back = MakeButton(panel, "Previous", 32, 665, 128, 46, () => ReadLine(line - 1));
        forward = MakeButton(panel, "Next", 830, 665, 128, 46, () => ReadLine(line + 1));
        readerPosition = Label(panel, "", 170, 665, 650, 46, 17, Mint, true, TextAnchor.MiddleCenter);
        CloseReader();
    }

    private void ReadLine(int index)
    {
        if (index < 0 || index >= lines.Length) return;
        line = index;
        readerText.text = lines[line];
        readerPosition.text = $"{UiText.T("Phrases")}   {line + 1} / {lines.Length}    ← →";
        back.interactable = line > 0;
        forward.interactable = line + 1 < lines.Length;
    }

    private void CloseReader()
    {
        lines = Array.Empty<string>();
        reader.SetActive(false);
    }

    private void BuildTable(RectTransform card)
    {
        for (int i = 0; i < headings.Length; i++)
        {
            int column = i;
            headings[i] = MakeButton(card, "", 24, 180, 130, 29, () => {
                ClearPending();
                Table.SortBy(column);
                ViewChanged();
                Display();
            });
            var label = headings[i].GetComponentInChildren<Text>();
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 16;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = new Vector2(-6, 0);
        }

        var table = Box(card, 24, 214, 942, ViewHeight, Color.clear);
        var view = Rect("Viewport", table, 0, 0, ViewWidth, ViewHeight);
        view.gameObject.AddComponent<RectMask2D>();
        content = Rect("Rows", view, 0, 0, ViewWidth, ViewHeight);
        var scroll = table.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = view;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.inertia = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = Pitch;
        scroll.onValueChanged.AddListener(_ => RenderVisible());

        var track = Box(table, 922, 0, 20, ViewHeight, Surface);
        // Inset the travel area and extend the thumb equally at both ends.
        // Even the largest catalogs retain a 24-pixel drag target.
        var travel = Rect("Travel", track, 2, 12, 16, ViewHeight - 24);
        var thumb = Box(travel, 0, 0, 0, 24, Mint);
        thumb.pivot = new Vector2(.5f, .5f);
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.targetGraphic = thumb.GetComponent<Image>();
        bar.handleRect = thumb;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        // An extra slot covers the partial row at the bottom during a drag.
        for (int i = 0; i <= Visible; i++)
        {
            int index = i;
            var row = Box(content, 0, i * Pitch, ViewWidth, Pitch - 4, Surface);
            var slot = new Slot {
                Root = row,
                Cells = new Text[headings.Length],
                Icon = Rect("Icon", row, 8, 7, 44, 44).gameObject.AddComponent<Image>()
            };
            for (int j = 0; j < slot.Cells.Length; j++)
            {
                var cell = slot.Cells[j] = Label(row, "", 0, 2, 120, 54, j == 0 ? 17 : 15, Ink, j == 0,
                    j == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                cell.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            slot.Icon.raycastTarget = false;
            slot.Icon.preserveAspect = true;
            slot.Toggle = RowButton(slot, 117, () => Toggle(index));
            for (int j = 0; j < 3; j++)
            {
                int actionIndex = j;
                slot.Actions.Add(RowButton(slot, 77, () => Ask(index, actionIndex)));
            }
            row.gameObject.AddComponent<PanelHover>().Changed = over => {
                if (over) hover = index;
                else if (hover == index) hover = -1;
                ShowHelp();
            };
            slots.Add(slot);
        }
    }

    private Button RowButton(Slot slot, int width, Action click)
    {
        // A live refresh or wheel movement can recycle this button between press and release.
        PanelData.Row? pressed = null;
        var button = MakeButton(slot.Root, "", ActionRight - width, 10, width, 37, () => {
            if (pressed != null && pressed == slot.Item) click();
            pressed = null;
        });
        button.gameObject.AddComponent<PanelPress>().Capture = () => pressed = slot.Item;
        return button;
    }

    private InputField Field(Transform parent, int x, int width, string placeholder)
    {
        var box = Box(parent, x, 136, width, 37, Surface);
        var field = box.gameObject.AddComponent<InputField>();
        field.targetGraphic = box.GetComponent<Image>();
        field.textComponent = Label(box, "", 10, 0, width - 20, 37, 17, Ink);
        field.textComponent.resizeTextForBestFit = false;
        field.placeholder = Label(box, placeholder, 10, 0, width - 20, 37, 16, Muted);
        field.characterLimit = 60;
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        return field;
    }

    private void Toggle(int index)
    {
        ClearPending();
        slots[index].Item?.Change?.Invoke();
        try { LocalOptions.Save(); Feedback("Saved locally in VillaToolsPublic.ini."); }
        catch (Exception ex) { Log(ex.Message); Feedback("Changed for this session. Could not save preferences."); }
        Refresh();
    }

    private void Ask(int index, int actionIndex)
    {
        ClearPending();
        var item = slots[index].Item!;
        if ((tab is 4 or 6 or 7) && actionIndex == 0)
        {
            try
            {
                if (item.ShowOnMap?.Invoke() == true) Close();
                else Feedback("Open the corresponding map and refresh.");
            }
            catch (Exception ex) { Feedback("Map focus unavailable. " + ex.GetBaseException().Message); }
            return;
        }
        if (item.Media != null)
        {
            try { OpenPreview(item.Media, actionIndex); }
            catch (Exception ex) { EndPreview(); Feedback("Preview unavailable. " + ex.GetBaseException().Message); }
            return;
        }
        if (item.ReadStory != null)
        {
            lines = item.ReadStory();
            readerTitle.text = item.Name + "    /    " + item.Cell(1);
            reader.SetActive(true);
            ReadLine(0);
            return;
        }
        var command = item.Actions[actionIndex];
        hint.text = UiText.Language != "en" ? $"{UiText.T("Claim all")} · {item.Name}? {UiText.T("Cannot be undone")}"
            : $"Collect eligible rewards for {item.Name}? This cannot be undone.";
        pending = () => Feedback(command.Run());
        confirm.gameObject.SetActive(true);
        cancel.gameObject.SetActive(true);
    }

    private void Execute()
    {
        var run = pending;
        ClearPending();
        try { if (data.GameReady()) run?.Invoke(); else Feedback("Game state changed. Please retry."); }
        catch (Exception ex) { Log("Claim failed: " + ex); Feedback("Action interrupted. Check the result before repeating."); }
        Refresh();
    }

    private void ClearPending()
    {
        pending = null;
        message = "";
        confirm.gameObject.SetActive(false);
        cancel.gameObject.SetActive(false);
        ShowHelp();
    }

    private void Feedback(string text)
    {
        message = UiText.Hint(text);
        messageUntil = Time.unscaledTime + 5f;
        ShowHelp();
    }

    private void ScrollTo(float offset)
    {
        float y = Mathf.Clamp(offset, 0, content.rect.height - ViewHeight);
        content.anchoredPosition = new Vector2(0, y);
        RenderVisible();
    }

    private void Refresh()
    {
        updateAt = Time.unscaledTime + 1f;
        try { rows = data.Read(tab); reported = false; }
        catch (Exception ex)
        {
            if (!reported) Log("Read failed on " + Tabs[tab] + ": " + ex);
            reported = true;
            rows.Clear();
            updateAt += 3f;
        }
        Display();
    }

    private void Display()
    {
        filtered = Table.SelectRows(rows);
        countLabel.text = $"{UiText.T(Tabs[tab])}     /     {filtered.Count:N0} / {rows.Count:N0}     /     F8";
        resultCount = filtered.Count;
        if (resultCount == 0)
        {
            string title = rows.Count == 0 ? "No entries" : "No matches";
            string detail = rows.Count == 0 ? "Nothing to show here yet." : "Try a different search or press Clear.";
            if (reported)
            {
                title = "Could not read " + Table.Name;
                detail = "See the BepInEx log and press Refresh.";
            }
            filtered = new List<PanelData.Row> { new(title, detail, "", "Check the BepInEx log for compatibility warnings.") };
        }
        note.text = tab == 0 && Plugin.Skipped.Count > 0 ? UiText.T("Unavailable") + "    /    " + string.Join(", ", Plugin.Skipped)
            : UiText.Hint(Notes[tab]);
        export.gameObject.SetActive(resultCount > 0 && tab != 0);
        for (int i = 0; i < tabs.Count; i++) Paint(tabs[i], Order[i] == tab, Tabs[Order[i]]);
        reset.gameObject.SetActive(tab == 1 || tab == 2);
        LayoutColumns();
        content.sizeDelta = new Vector2(ViewWidth, Mathf.Max(ViewHeight, filtered.Count * Pitch));
        firstVisible = lastVisible = -1;
        ScrollTo(Table.Offset);
    }

    private void LayoutColumns()
    {
        var columns = Table.Columns;
        int nameColumn = tab == 4 && resultCount > 0 ? 1 : 0;
        int nameWidth = ViewWidth;
        foreach (var slot in slots)
            slot.Icon.rectTransform.anchoredPosition = new Vector2(8 + (tab == 4 ? columns[0].Width : 0), -7);
        for (int i = 0; i < headings.Length; i++)
        {
            bool visible = i < columns.Length && !Table.Hidden(i, rows);
            headings[i].gameObject.SetActive(visible);
            if (visible) nameWidth -= columns[i].Width;
        }
        int x = 0;
        for (int i = 0; i < headings.Length; i++)
        {
            var button = headings[i];
            bool visible = button.gameObject.activeSelf;
            int width = visible ? columns[i].Width : 0;
            if (visible && width == 0) width = nameWidth;
            if (visible)
            {
                var rect = button.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(24 + x, -178);
                rect.sizeDelta = new Vector2(width - 3, 32);
                bool active = i == Table.Column;
                string arrow = Table.Descending ? " ▼" : " ▲";
                Paint(button, active, UiText.T(columns[i].Title) + (active ? arrow : ""));
            }
            foreach (var slot in slots)
            {
                var label = slot.Cells[i];
                bool show = visible && columns[i].Title != "Actions" && columns[i].Title != "Enabled";
                label.gameObject.SetActive(show && (resultCount != 0 || i == 0));
                if (!show) continue;
                bool isName = i == nameColumn;
                label.alignment = isName ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                label.fontSize = isName ? 17 : 15;
                label.fontStyle = isName ? FontStyle.Bold : FontStyle.Normal;
                int inset = isName && (tab is 1 or 4 or 5 or 6 or 9 or 10) ? 56 : 5;
                label.rectTransform.anchoredPosition = new Vector2(x + inset, -2);
                label.rectTransform.sizeDelta = new Vector2((resultCount == 0 ? ViewWidth : width) - inset - 5, 54);
                var color = columns[i].Numeric || columns[i].Title == "Status" ? Mint : Muted;
                label.color = isName ? Ink : color;
            }
            x += width;
        }
    }

    private void RenderVisible()
    {
        if (filtered.Count == 0 || slots.Count == 0) return;
        float offset = content.anchoredPosition.y;
        if (pending != null && Mathf.Abs(offset - Table.Offset) > .5f) ClearPending();
        if (rows.Count > 0 && !Mathf.Approximately(Table.Offset, offset))
        {
            Table.Offset = offset;
            ViewChanged();
        }
        int first = Mathf.Clamp(Mathf.FloorToInt(offset / Pitch), 0, Mathf.Max(0, filtered.Count - Visible));
        int last = Mathf.Min(filtered.Count, Mathf.CeilToInt((offset + ViewHeight) / Pitch));
        if (first == firstVisible && last == lastVisible) return;
        firstVisible = first;
        lastVisible = last;
        position.text = resultCount == 0
            ? "" : $"{first + 1:N0} – {last:N0}   /   {filtered.Count:N0}";

        for (int i = 0; i < slots.Count; i++)
        {
            int index = first + i;
            var slot = slots[index % slots.Count];
            var item = index < filtered.Count ? filtered[index] : null;
            if (slot.Item == item && item != null && Mathf.Approximately(slot.Root.anchoredPosition.y, -index * Pitch)) continue;
            slot.Item = item;
            slot.Root.gameObject.SetActive(item != null);
            if (item == null) continue;
            slot.Root.anchoredPosition = new Vector2(0, -index * Pitch);
            for (int j = 0; j < Table.Columns.Length; j++)
                slot.Cells[j].text = resultCount == 0 ? UiText.Hint(item.Name) + "    /    " + UiText.Hint(item.Description) : Table.Display(item, j);
            Sprite? sprite = null;
            try { sprite = item.Icon?.Invoke(); }
            catch (Exception) { /* Some item bundles are not loaded on this map. */ }
            slot.Icon.sprite = sprite;
            slot.Icon.enabled = sprite != null;
            slot.Toggle.gameObject.SetActive(item.Change != null);
            if (item.Change != null) Paint(slot.Toggle, item.Value == "ON", item.Value);
            int actionCount = item.Media?.Buttons.Length ?? (item.ReadStory != null ? 1 : item.Actions.Length);
            for (int j = 0; j < slot.Actions.Count; j++)
            {
                var button = slot.Actions[j];
                bool show = (tab is 4 or 6 or 7) && j == 0 && resultCount > 0;
                bool visible = show || j < actionCount;
                button.gameObject.SetActive(visible);
                if (!visible) continue;
                int step = tab == 1 ? 128 : 82;
                int remaining = show ? 1 - j : actionCount - j;
                var rect = button.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(ActionRight - step * remaining, -10);
                rect.sizeDelta = new Vector2(step - 4, 37);
                button.interactable = !show || item.ShowOnMap != null;
                string caption;
                if (show) caption = "Show";
                else if (item.Media != null) caption = item.Media.Buttons[j];
                else caption = item.ReadStory == null ? item.Actions[j].Text : "Read";
                Paint(button, false, caption);
                var label = button.GetComponentInChildren<Text>();
                label.rectTransform.sizeDelta = new Vector2(step - 8, 37);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = 16;
                if (!button.interactable) label.color = Muted;
            }
        }
        ShowHelp();
    }

    private void ShowHelp()
    {
        if (pending != null) return;
        if (message.Length != 0) hint.text = message;
        else if (hover >= 0 && slots[hover].Item != null) hint.text = UiText.Hint(slots[hover].Item!.Help);
        else hint.text = UiText.Hint("Click a heading to sort, click again to reverse.   /   Scroll or drag to browse.");
    }

    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(x, -y);
        return r;
    }

    private static RectTransform Box(Transform parent, float x, float y, float w, float h, Color color)
    {
        var r = Rect("Surface", parent, x, y, w, h);
        r.gameObject.AddComponent<Image>().color = color;
        return r;
    }

    private Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color color,
        bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = Rect("Label", parent, x, y, w, h).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = label.fontSize = size;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = label.supportRichText = false;
        label.text = UiText.Hint(text);
        return label;
    }

    private Button MakeButton(Transform parent, string text, float x, float y, float w, float h, Action click)
    {
        var r = Box(parent, x, y, w, h, Surface);
        var button = r.gameObject.AddComponent<Button>();
        button.targetGraphic = r.GetComponent<Image>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => click());
        Label(r, text, 3, 0, w - 6, h, 16, Ink, true, TextAnchor.MiddleCenter);
        return button;
    }

    private static void Paint(Button button, bool active, string text)
    {
        button.targetGraphic.color = active ? Mint : new Color(.21f, .27f, .35f);
        var label = button.GetComponentInChildren<Text>();
        label.text = UiText.Hint(text);
        label.color = active ? Dark : Ink;
    }

    private static void Log(string line) => Plugin.Instance?.LoggerWarning(line);

    private sealed class Slot
    {
        internal RectTransform Root = null!;
        internal Image Icon = null!;
        internal readonly List<Button> Actions = new();
        internal Button Toggle = null!;
        internal Text[] Cells = null!;
        internal PanelData.Row? Item;
    }
}

internal sealed class PanelHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    internal Action<bool>? Changed;
    public void OnPointerEnter(PointerEventData eventData) => Changed?.Invoke(true);
    public void OnPointerExit(PointerEventData eventData) => Changed?.Invoke(false);
}

internal sealed class PanelPress : MonoBehaviour, IPointerDownHandler
{
    internal Action? Capture;
    public void OnPointerDown(PointerEventData eventData) => Capture?.Invoke();
}
