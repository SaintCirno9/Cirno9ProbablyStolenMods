using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReputationInterfaceRemake;

/// <summary>整合各模组的顶部入口，转发原按钮点击。</summary>
internal sealed partial class BoardToolbar
{
    private static readonly Color ButtonColor = new Color(0.71f, 0.74f, 0.67f);
    private static readonly Color SelectedColor = new Color(0.79f, 0.85f, 0.68f);
    private const float Gap = 4f;
    private const float Height = 26f;
    // 窗口顶边保留原生操作区，不在关闭等原生按钮的同一排绘制。
    private const float WindowControlsInset = 36f;

    private readonly RectTransform root;
    private readonly Control factions;
    private readonly Control people;
    private readonly Control journal;
    private GameObject originalTabs;
    private GameObject originalJournal;
    private RectTransform peoplePage;
    private float originalPeopleTop;
    private float lastWidth;

    private readonly CityPawnCompatibility city;
    private readonly List<Control> pageTabs = new List<Control>();
    private readonly BoardStyle style;
    private int pageCount;
    private readonly List<CustomUITooltipTrigger> attachedTips = new List<CustomUITooltipTrigger>();

    private void AttachTip(Button button, string text)
    {
        if (button == null || button.GetComponent<CustomUITooltipTrigger>() != null) return;
        var tip = button.gameObject.AddComponent<CustomUITooltipTrigger>();
        tip.tooltipText = text;
        attachedTips.Add(tip);
    }
    private GameObject originalCity;
    private Button cityHome;

    public BoardToolbar(ReputationUIManager manager, BoardStyle style)
    {
        Transform panel = manager.uiPanel.transform;
        this.manager = manager;
        city = new CityPawnCompatibility(manager);
        root = Ui.Rect("ReputationInterfaceRemake_Toolbar", panel);
        root.anchorMin = new Vector2(0.04f, 1f);
        root.anchorMax = new Vector2(0.96f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -WindowControlsInset);
        root.sizeDelta = new Vector2(0f, Height);
        root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        root.gameObject.SetActive(false);
        factions = new Control(root, "Factions", style, right: false);
        people = new Control(root, "People", style, right: false);
        journal = new Control(root, "Journal", style, right: true);
        this.style = style;
        more = new Control(root, "More", style, false) { Select = ToggleMenu };
        factions.Select = people.Select = journal.Select = Select;
    }

    public bool SourcesLost
    {
        get
        {
            if ((!ReferenceEquals(originalTabs, null) && originalTabs == null)
                || (!ReferenceEquals(originalJournal, null) && originalJournal == null)) return true;
            if (ReferenceEquals(originalCity, null)) return false;
            if (originalCity == null || cityHome == null || originalCity.transform.childCount != pageCount + 1) return true;
            for (int i = 0; i < pageCount; i++)
            {
                if (pageTabs[i].Source == null) return true;
            }
            return false;
        }
    }

    private bool BindPages(Transform bar, Button home)
    {
        if (home == null || home.image == null || !bar.gameObject.activeSelf || bar.childCount < 2) return false;
        int count = 0;
        foreach (Transform child in bar)
        {
            if (child == home.transform) continue;
            if (!child.gameObject.activeSelf || !child.TryGetComponent(out Button source)) return false;
            if (count == pageTabs.Count)
            {
                pageTabs.Add(new Control(root, "Page" + count, style, false) { Select = Select });
            }
            if (!pageTabs[count++].Bind(source)) return false;
            pageTabs[count - 1].SetTip(BoardTooltip.Page(child.name));
        }
        pageCount = count;
        return true;
    }

    public void Bind()
    {
        Restore();
        Transform panel = root.parent;
        Transform tabs = HenchmanCompatibility.FindTabs(panel);
        Transform shortcut = FactionExpansionCompatibility.FindJournal(panel);
        Transform bar = CityPawnCompatibility.FindTabs(panel);
        Button[] pair = tabs != null ? tabs.GetComponentsInChildren<Button>() : null;
        Button home = bar?.Find("Tab.00.Vanilla")?.GetComponent<Button>();
        bool hasCity = BindPages(bar, home);
        if (bar != null && !hasCity)
        {
            BoardCompatibility.Warn("都市当铺页签结构改变，保留原入口。");
        }
        registrations = ReputationBoardApi.Ordered;
        if (!hasCity && registrations.Length == 0 && (tabs == null || shortcut == null))
        {
            if (pair?.Length == 2)
            {
                AttachTip(pair[0], BoardTooltip.Describe("factions", "henchman"));
                AttachTip(pair[1], BoardTooltip.Describe("people", "henchman"));
            }
            if (shortcut != null) AttachTip(shortcut.GetComponent<Button>(), BoardTooltip.Describe("journal", "expansion"));
            return;
        }
        if ((tabs != null && (pair.Length != 2 || !people.Bind(pair[1])))
            || ((tabs != null || hasCity) && !factions.Bind(tabs != null ? pair[0] : home))
            || (shortcut != null && !journal.Bind(shortcut.GetComponent<Button>())))
        {
            BoardCompatibility.Warn("势力页签或档案入口结构改变，保留原工具栏。");
            return;
        }
        if (tabs == null && !hasCity) factions.BindText(Local("tab_home"), BoardTooltip.Describe("factions", null));
        else factions.SetTip(BoardTooltip.Describe("factions", tabs != null ? "henchman" : "city"));
        more.BindText(Local("tab_more"), Local("tip_more"));
        more.SetVisible(false);
        if (tabs != null) people.SetTip(BoardTooltip.Describe("people", "henchman"));
        if (shortcut != null) journal.SetTip(BoardTooltip.Describe("journal", "expansion"));
        if (hasCity)
        {
            originalCity = bar.gameObject;
            cityHome = home;
            originalCity.SetActive(false);
        }
        if (tabs != null)
        {
            originalTabs = tabs.gameObject;
            originalTabs.SetActive(false);
            peoplePage = HenchmanCompatibility.FindPeople(panel);
            if (peoplePage != null)
            {
                originalPeopleTop = peoplePage.offsetMax.y;
            }
        }
        if (shortcut != null)
        {
            originalJournal = shortcut.gameObject;
            originalJournal.SetActive(false);
        }
        people.SetVisible(tabs != null);
        journal.SetVisible(shortcut != null);
        for (int i = 0; i < pageTabs.Count; i++)
        {
            pageTabs[i].SetVisible(i < pageCount);
        }
        root.SetAsLastSibling();
        root.gameObject.SetActive(true);
        lastWidth = -1f;
    }

    private void Select(Control tab)
    {
        CloseMenu();
        if (tab.Extension != null)
        {
            OpenExtension(tab.Extension);
            return;
        }
        if (tab != journal) LeaveExtension();
        if (tab == journal || originalCity == null)
        {
            if (tab.Source != null) tab.Source.onClick.Invoke();
            return;
        }
        if (tab == factions || tab == people)
        {
            city.Leave(cityHome);
            if (originalTabs != null)
            {
                tab.Source.onClick.Invoke();
            }
            return;
        }
        if (originalTabs != null && peoplePage != null && peoplePage.gameObject.activeSelf)
        {
            factions.Source.onClick.Invoke();
        }
        city.Enter(tab.Source);
    }

    public float Update(bool peopleOpen, RectTransform view, bool scan)
    {
        if (registrations != ReputationBoardApi.Ordered)
        {
            if (!root.gameObject.activeSelf || ReputationBoardApi.Ordered.Length == 0) Bind();
            registrations = ReputationBoardApi.Ordered;
            scan = true;
        }
        if (!root.gameObject.activeSelf)
        {
            return 0f;
        }
        bool hasCity = originalCity != null;
        bool cityOpen = hasCity && city.Refresh();
        if ((peopleOpen || cityOpen) && activeExtension != null) LeaveExtension();
        if (scan || lastWidth < 0) RefreshExtensions();
        bool empty = visibleCount == 0 && !hasCity && originalTabs == null && originalJournal == null;
        factions.SetVisible(!empty);
        if (empty)
        {
            CloseMenu();
            more.SetVisible(false);
            return 0f;
        }
        factions.UpdateState(!peopleOpen && !cityOpen && !HasSelectedExtension());
        people.UpdateState(peopleOpen);
        journal.UpdateState(selected: false);
        if (hasCity)
        {
            for (int i = 0; i < pageCount; i++)
            {
                Control tab = pageTabs[i];
                tab.UpdateState(cityOpen && tab.Source.image != null && tab.Source.image.color != cityHome.image.color);
            }
        }
        LayoutTabs();
        PlacePeoplePage();
        float bottom = view.InverseTransformPoint(root.TransformPoint(new Vector3(0f, root.rect.yMin))).y;
        return Mathf.Max(0f, view.rect.yMax - bottom + Gap);
    }

    internal void BeforeOpen() => city.RestoreRows();

    public void Restore()
    {
        LeaveExtension();
        CloseMenu();
        foreach (Control tab in extra)
        {
            tab.Bind(null);
            tab.SetVisible(false);
        }
        registrations = ReputationBoardApi.Ordered;
        foreach (var tip in attachedTips)
        {
            if (tip != null) UnityEngine.Object.Destroy(tip);
        }
        attachedTips.Clear();
        BoardCompatibility.Try("都市当铺恢复", () => city.Leave(cityHome));
        if (root != null)
        {
            root.gameObject.SetActive(false);
        }
        if (originalTabs != null)
        {
            originalTabs.SetActive(true);
        }
        if (originalJournal != null)
        {
            originalJournal.SetActive(true);
        }
        if (originalCity != null)
        {
            originalCity.SetActive(true);
        }
        if (peoplePage != null)
        {
            SetPeopleTop(originalPeopleTop);
        }
        peoplePage = null;
        cityHome = null;
        originalTabs = originalJournal = originalCity = null;
        factions.Bind(null);
        people.Bind(null);
        journal.Bind(null);
        pageCount = 0;
        foreach (Control tab in pageTabs)
        {
            tab.Bind(null);
        }
    }

    private void PlacePeoplePage()
    {
        if (peoplePage == null)
        {
            return;
        }
        // 人物页与工具栏同属 uiPanel。仅收缩页顶，保留页底和左右位置。
        Rect panel = ((RectTransform)root.parent).rect;
        float anchorTop = panel.yMin + panel.height * peoplePage.anchorMax.y;
        float toolbarBottom = panel.yMax - WindowControlsInset - Height;
        SetPeopleTop(Mathf.Min(originalPeopleTop, toolbarBottom - Gap - anchorTop));
    }

    private void SetPeopleTop(float top)
    {
        Vector2 offset = peoplePage.offsetMax;
        if (!Mathf.Approximately(offset.y, top))
        {
            peoplePage.offsetMax = new Vector2(offset.x, top);
        }
    }

    public void Destroy()
    {
        Restore();
        if (root != null)
        {
            UnityEngine.Object.Destroy(root.gameObject);
        }
    }

    private sealed class Control
    {
        private readonly Image background;
        private readonly Image accent;
        private readonly TextMeshProUGUI label;
        private readonly Button button;
        private readonly CustomUITooltipTrigger tip;
        private Button source;
        public Button Source => source;
        public BoardExtension Extension;
        public bool Selected => accent.gameObject.activeSelf;
        public float Preferred => Mathf.Clamp(label.GetPreferredValues(label.text).x + 20f, 82f, 148f);
        public RectTransform Rect => background.rectTransform;
        private bool custom;
        public bool BindText(string caption, string tooltip, BoardExtension extension = null)
        {
            bool changed = !custom || Extension != extension || label.text != caption;
            source = null;
            custom = true;
            Extension = extension;
            label.text = caption;
            SetTip(tooltip);
            return changed;
        }
        public Action<Control> Select;

        public Control(RectTransform parent, string name, BoardStyle style, bool right)
        {
            background = Ui.Box(parent, name, 0f, 0f, 0f, Height, ButtonColor);
            RectTransform rect = background.rectTransform;
            float x = right ? 1f : 0f;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(x, 1f);
            background.raycastTarget = true;
            button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(InvokeSource);
            tip = button.gameObject.AddComponent<CustomUITooltipTrigger>();
            label = Ui.Text(rect, "Label", style, Mathf.Clamp(style.Status, 12f, 18f), 0f, 0f, 0f, Height,
                TextAlignmentOptions.Center, BoardStyle.Ink);
            Ui.Stretch(label.rectTransform, 6f, 2f, -6f, -2f);
            accent = Ui.Box(rect, "Selected", 0f, 0f, 0f, 2f, BoardStyle.Positive);
            accent.rectTransform.anchorMin = Vector2.zero;
            accent.rectTransform.anchorMax = Vector2.right;
            accent.rectTransform.pivot = Vector2.zero;
            accent.rectTransform.anchoredPosition = Vector2.zero;
        }

        public bool Bind(Button original)
        {
            custom = false;
            Extension = null;
            source = null;
            var caption = original != null ? original.GetComponentInChildren<TextMeshProUGUI>() : null;
            if (caption == null || string.IsNullOrWhiteSpace(caption.text))
            {
                return false;
            }
            source = original;
            label.text = caption.text;
            return true;
        }

        public void SetTip(string text) => tip.tooltipText = text;

        public void SetVisible(bool visible)
        {
            if (background != null && background.gameObject.activeSelf != visible)
                background.gameObject.SetActive(visible);
        }

        public void Place(float x, float width, float top = 0f)
        {
            background.rectTransform.anchoredPosition = new Vector2(x, -top);
            background.rectTransform.sizeDelta = new Vector2(width, Height);
        }

        public void UpdateState(bool selected)
        {
            background.color = selected ? SelectedColor : ButtonColor;
            if (accent.gameObject.activeSelf != selected)
            {
                accent.gameObject.SetActive(selected);
            }
            button.interactable = CanInvoke;
        }

        // 原按钮或它的父对象由工具栏隐藏，仍保留原来的点击回调。
        private bool CanInvoke => custom || source != null && source.enabled && source.interactable;

        private void InvokeSource()
        {
            if (!CanInvoke)
            {
                return;
            }
            try
            {
                Select(this);
            }
            catch (Exception ex)
            {
                ReputationInterfaceRemakeMod.Log.Error("执行顶部按钮失败：" + ex);
            }
        }
    }
}
