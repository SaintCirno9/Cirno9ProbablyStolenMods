using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ReputationInterfaceRemake;

internal sealed partial class BoardToolbar
{
    private readonly ReputationUIManager manager;
    private BoardExtension[] registrations;
    private BoardExtension activeExtension;
    private readonly List<Control> extra = new List<Control>();
    private int visibleCount;
    private readonly List<Control> tabs = new List<Control>();
    private readonly Control more;
    private Control lastSelection;
    private RectTransform backdrop;
    private RectTransform menu;
    private RectTransform menuContent;

    internal BoardExtension Managed => activeExtension?.Page != null ? activeExtension : null;
    private static string Local(string key) => ModHelper.GetLocalized(ReputationInterfaceRemakeMod.ModId, key);

    internal void LeaveExtension()
    {
        var previous = activeExtension;
        if (previous == null) return;
        activeExtension = null;
        BoardCompatibility.Try("退出声望页 " + previous.Key, () => previous.Options.OnLeave?.Invoke(manager));
        ReputationBoardApi.RequestRefresh();
    }

    private void OpenExtension(BoardExtension entry)
    {
        if (!ReputationBoardApi.Registered(entry)) return;
        if (activeExtension != entry) LeaveExtension();
        if (originalCity != null && CityPawnCompatibility.IsOpen(root.parent)) city.Leave(cityHome);
        if (originalTabs != null && peoplePage != null && peoplePage.gameObject.activeSelf)
        {
            factions.Source.onClick.Invoke();
        }
        activeExtension = entry;
        try
        {
            entry.Click?.Invoke(manager);
        }
        catch (Exception ex)
        {
            BoardCompatibility.Error("打开声望页 " + entry.Key, ex);
            LeaveExtension();
        }
        ReputationBoardApi.RequestRefresh();
    }

    private void RefreshExtensions()
    {
        int count = 0;
        bool retained = false;
        foreach (var entry in registrations)
        {
            try
            {
                var options = entry.Options;
                if (options.Visible != null && !options.Visible(manager)) continue;
                string caption = options.Label();
                if (string.IsNullOrWhiteSpace(caption))
                {
                    BoardCompatibility.Warn("忽略无标题页签 " + entry.Key);
                    continue;
                }
                string detail = options.Tooltip?.Invoke();
                string tip = ReputationBoardApi.Describe(options.ModId, options.ModName,
                    string.IsNullOrWhiteSpace(detail) ? caption : caption + "\n" + detail);
                bool selected = entry.Page == null && options.Selected != null
                    ? options.Selected(manager) : entry == activeExtension;
                if (!ReputationBoardApi.Registered(entry)) continue;
                if (count == extra.Count)
                {
                    extra.Add(new Control(root, "Extension" + count, style, false) { Select = Select });
                }
                Control tab = extra[count++];
                if (tab.BindText(caption, tip, entry)) lastWidth = -1f;
                tab.UpdateState(selected);
                if (entry == activeExtension) retained = true;
            }
            catch (Exception ex)
            {
                BoardCompatibility.Error("读取页签 " + entry.Key, ex);
            }
        }
        if (!retained) LeaveExtension();
        for (int i = count; i < visibleCount; i++)
        {
            extra[i].Bind(null);
            extra[i].SetVisible(false);
        }
        if (visibleCount != count) lastWidth = -1f;
        visibleCount = count;
    }

    private bool HasSelectedExtension()
    {
        for (int i = 0; i < visibleCount; i++)
        {
            if (extra[i].Selected) return true;
        }
        return false;
    }

    private void LayoutTabs()
    {
        float width = root.rect.width;
        if (width <= 0f) return;
        tabs.Clear();
        if (originalTabs != null) tabs.Add(people);
        for (int i = 0; i < pageCount; i++) tabs.Add(pageTabs[i]);
        for (int i = 0; i < visibleCount; i++) tabs.Add(extra[i]);
        Control selected = null;
        foreach (var tab in tabs)
        {
            if (tab.Selected) selected = tab;
        }
        if (lastSelection == selected && Mathf.Approximately(lastWidth, width)) return;
        lastWidth = width;
        lastSelection = selected;
        CloseMenu();
        float journalWidth = originalJournal != null ? Mathf.Min(156f, width * 0.2f) : 0f;
        journal.Place(0f, journalWidth);
        float available = width - journalWidth;
        float needed = factions.Preferred + Gap;
        foreach (var tab in tabs) needed += tab.Preferred + Gap;
        bool overflow = needed > available && tabs.Count > 0;
        float moreWidth = overflow ? Mathf.Min(84f, available * 0.32f) : 0f;
        float room = available - (overflow ? moreWidth + Gap : 0f);
        float homeWidth = Mathf.Min(factions.Preferred, Mathf.Max(0f, room - Gap));
        int visible = 0;
        float used = homeWidth + Gap;
        while (visible < tabs.Count && used + tabs[visible].Preferred + Gap <= room)
        {
            used += tabs[visible++].Preferred + Gap;
        }
        if (selected != null && tabs.IndexOf(selected) >= visible && selected.Preferred + homeWidth + 2 * Gap <= room)
        {
            while (visible > 0 && used + selected.Preferred + Gap > room)
                used -= tabs[--visible].Preferred + Gap;
            tabs.Remove(selected);
            tabs.Insert(visible++, selected);
            used += selected.Preferred + Gap;
        }
        float spare = Mathf.Max(0f, room - used) / (visible + 1);
        float maxWidth = originalCity == null && visibleCount == 0 ? 96f : 148f;
        float x = Mathf.Min(maxWidth, homeWidth + spare);
        factions.Place(0f, x);
        x += Gap;
        for (int i = 0; i < visible; i++)
        {
            var tab = tabs[i];
            float size = Mathf.Min(maxWidth, tab.Preferred + spare);
            tab.Rect.SetParent(root, false);
            tab.Place(x, size);
            tab.SetVisible(true);
            x += size + Gap;
        }
        more.SetVisible(overflow);
        if (!overflow) return;
        more.Place(room, moreWidth);
        more.UpdateState(selected != null && tabs.IndexOf(selected) >= visible);
        EnsureMenu();
        float menuWidth = Mathf.Min(width, 228f);
        float total = (tabs.Count - visible) * (Height + Gap) + Gap;
        menu.sizeDelta = new Vector2(menuWidth, Mathf.Min(total, 6 * (Height + Gap) + Gap,
            Mathf.Max(Height, ((RectTransform)root.parent).rect.height - WindowControlsInset - Height - Gap)));
        menu.anchoredPosition = new Vector2(Mathf.Max(0f, room + moreWidth - menuWidth), -Height - Gap);
        menuContent.sizeDelta = new Vector2(0f, total);
        menuContent.anchoredPosition = Vector2.zero;
        for (int i = visible; i < tabs.Count; i++)
        {
            var tab = tabs[i];
            tab.Rect.SetParent(menuContent, false);
            tab.Place(Gap, menuWidth - 2 * Gap, Gap + (i - visible) * (Height + Gap));
            tab.SetVisible(true);
        }
    }

    private void EnsureMenu()
    {
        if (menu != null) return;
        var shield = Ui.Box(root, "CloseMenu", 0, 0, 0, 0, Color.clear);
        shield.raycastTarget = true;
        backdrop = shield.rectTransform;
        shield.gameObject.AddComponent<Button>().onClick.AddListener(CloseMenu);
        var box = Ui.Box(root, "Overflow", 0, 0, 0, 0, BoardStyle.Ink);
        box.raycastTarget = true;
        menu = box.rectTransform;
        menu.gameObject.AddComponent<RectMask2D>();
        menuContent = Ui.Rect("Items", menu);
        menuContent.anchorMin = new Vector2(0, 1);
        menuContent.anchorMax = Vector2.one;
        menuContent.pivot = new Vector2(0.5f, 1);
        var scroll = menu.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = menu;
        scroll.content = menuContent;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = Height + Gap;
        CloseMenu();
    }

    private void ToggleMenu(Control sender)
    {
        if (menu == null) return;
        if (menu.gameObject.activeSelf)
        {
            CloseMenu();
            return;
        }
        root.SetAsLastSibling();
        Rect panel = ((RectTransform)root.parent).rect;
        Ui.Stretch(backdrop, -panel.width, -panel.height, panel.width, panel.height);
        backdrop.SetAsLastSibling();
        menu.SetAsLastSibling();
        backdrop.gameObject.SetActive(true);
        menu.gameObject.SetActive(true);
    }

    private void CloseMenu()
    {
        if (menu == null) return;
        menu.gameObject.SetActive(false);
        backdrop.gameObject.SetActive(false);
    }
}
