using System;
using System.Collections.Generic;
using System.Linq;
using GreenT.HornyScapes;
using GreenT.HornyScapes.Events;
using GreenT.HornyScapes.MiniEvents;
using GreenT.Localizations;
using HarmonyLib;
using UnityEngine;
using Zenject;

namespace HornyVillaPatches;

internal sealed partial class PanelData
{
    internal static string EventTitle(string title) =>
        System.Text.RegularExpressions.Regex.Replace(System.Net.WebUtility.HtmlDecode(title), @"</?[a-zA-Z][^>]*>", "",
            System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(100)).Trim();

    private static void AppendNotices(List<Row> rows, CalendarQueue queue,
        DiContainer container, MiniEventSettingsProvider? minis)
    {
        try
        {
            var tabs = container.TryResolve<MiniEventTabsManager>();
            var localization = container.TryResolve<LocalizationService>();
            if (minis != null && tabs != null)
            {
                var groups = EventNotices.Read(queue, minis, tabs).Where(n => n.visible && n.mini.IsSpawned.Value &&
                    queue.ActiveCalendars.Any(c => c.UniqID == n.mini.CalendarId && Live(c))).GroupBy(n => (
                    title: EventTitle(Local(localization, "ui.minievent.event_minititle" + n.mini.EventId + ".name",
                        "Mini event " + n.mini.EventId)), n.reason));
                foreach (var group in groups)
                {
                    var notice = group.First();
                    string status = "Pending";
                    string help = "An unseen event, unviewed offer or available action.";
                    string sources = string.Join(", ", group.Select(n => $"{n.mini.EventId} / {n.mini.CalendarId}").Distinct());
                    var row = new Row(group.Key.title + " / " + UiText.T(group.Key.reason), group.Key.title, status,
                        UiText.Hint(help) + "  " + UiText.T("Event") + " / " + UiText.T("Calendar") + "    " + sources)
                        .Fields("Notice", notice.mini.EventId, notice.mini.CalendarId, null, null, status);
                    row.SearchText += " " + sources;
                    rows.Add(row);
                }
            }
        }
        catch (Exception ex) { Plugin.Trace(ex.Message); }
    }
}

[HarmonyPatch(typeof(MiniEventIconIndicator), "Awake")]
internal static class EventNotices
{
    internal static IEnumerable<(MiniEvent mini, string reason, bool visible)> Read(CalendarQueue queue,
        MiniEventSettingsProvider minis, MiniEventTabsManager tabs)
    {
        foreach (var mini in minis.Collection)
        {
            bool live = mini.IsAnyContentAvailable.Value &&
                queue.ActiveCalendars.Any(c => c.UniqID == mini.CalendarId && c.EventType == EventStructureType.Mini
                    && (c.State.Value & EntityStatus.InProgress) != 0);
            if (mini.IsSpawned.Value && !mini.WasFirstTimeSeen.Value)
                yield return (mini, "New mini-event", live);
            foreach (var tab in tabs.Collection)
                if (tab.CalendarId == mini.CalendarId && tab.EventIdentificator == mini.Identificator && tab.IsAnyActionAvailable.Value)
                    yield return (mini, tab.TabType + " action", live && tab.IsAnyContentAvailable.Value);
        }
    }

    [HarmonyPostfix]
    private static void Postfix(MiniEventIconIndicator __instance, GameObject ____pimp,
        CalendarQueue ____calendarQueue, MiniEventSettingsProvider ____minieventSettingsProvider,
        MiniEventTabsManager ____miniEventTabsManager)
    {
        if (!____pimp || ____calendarQueue == null || ____minieventSettingsProvider == null || ____miniEventTabsManager == null) return;
        var check = __instance.gameObject.AddComponent<BadgeCheck>();
        check.Initialize(____pimp, () => Read(____calendarQueue, ____minieventSettingsProvider, ____miniEventTabsManager)
            .Any(n => n.visible));
    }
}

internal sealed class BadgeCheck : MonoBehaviour
{
    private GameObject badge = null!;
    private Func<bool> hasNotice = null!;

    internal void Initialize(GameObject target, Func<bool> predicate)
    {
        badge = target;
        hasNotice = predicate;
    }

    private float next;
    private bool suppressed;
    private void LateUpdate()
    {
        if (!badge || Time.unscaledTime < next || (!badge.activeSelf && !suppressed)) return;
        next = Time.unscaledTime + .4f;
        try
        {
            bool visible = hasNotice();
            if (badge.activeSelf != visible) badge.SetActive(visible);
            suppressed = !visible;
        }
        catch (Exception ex)
        {
            if (suppressed) badge.SetActive(true);
            Plugin.Trace(ex.Message);
            enabled = false;
        }
    }
}
