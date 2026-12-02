using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReputationInterfaceRemake;

/// <summary>当帮派与投资页签和势力声望扩展入口同时存在时，统一重排顶部控件，只转发点击，不修改原按钮的层级或样式。</summary>
internal sealed class BoardToolbar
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

    public BoardToolbar(Transform panel, BoardStyle style)
    {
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
    }

    public bool SourcesLost => (!ReferenceEquals(originalTabs, null) && originalTabs == null)
        || (!ReferenceEquals(originalJournal, null) && originalJournal == null);

    public void Bind()
    {
        Restore();
        Transform panel = root.parent;
        GameObject candidateTabs = null;
        Button[] tabButtons = null;
        // 重新打开时旧页签可能还在等待销毁，取本次 OpenUI 最后创建的直接子对象。
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            Transform child = panel.GetChild(i);
            if (child.name == "HENCH_PARTNER_TABS" && child.gameObject.activeSelf)
            {
                Button[] buttons = child.GetComponentsInChildren<Button>();
                if (buttons.Length == 2)
                {
                    candidateTabs = child.gameObject;
                    tabButtons = buttons;
                }
                break;
            }
        }
        GameObject candidateJournal = null;
        Button journalButton = null;
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            Transform child = panel.GetChild(i);
            if (child.name == "FRE_ReputationJournalShortcut" && child.gameObject.activeSelf)
            {
                candidateJournal = child.gameObject;
                journalButton = child.GetComponent<Button>();
                break;
            }
        }
        // 仅当两个模组的顶部控件同时启用时才重排位置，避免单开时改变原按钮位置。
        if (candidateTabs == null || candidateJournal == null
            || !factions.Bind(tabButtons[0]) || !people.Bind(tabButtons[1]) || !journal.Bind(journalButton))
        {
            factions.Bind(null);
            people.Bind(null);
            journal.Bind(null);
            return;
        }
        originalTabs = candidateTabs;
        originalTabs.SetActive(false);
        originalJournal = candidateJournal;
        originalJournal.SetActive(false);
        // 人物页同样会在重开窗口时替换，避免对待销毁的旧对象预留空间。
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            if (panel.GetChild(i) is RectTransform child && child.name == "HENCH_PARTNER_UI")
            {
                peoplePage = child;
                originalPeopleTop = child.offsetMax.y;
                break;
            }
        }
        factions.SetVisible(true);
        people.SetVisible(true);
        journal.SetVisible(true);
        root.SetAsLastSibling();
        root.gameObject.SetActive(true);
        lastWidth = -1f;
    }

    public float Update(bool peopleOpen, RectTransform view)
    {
        if (!root.gameObject.activeSelf)
        {
            return 0f;
        }
        factions.UpdateState(!peopleOpen);
        people.UpdateState(peopleOpen);
        journal.UpdateState(selected: false);
        float width = root.rect.width;
        if (width > 0f && !Mathf.Approximately(width, lastWidth))
        {
            lastWidth = width;
            float tabWidth = Mathf.Min(96f, Mathf.Max(0f, (width * 0.58f - Gap) * 0.5f));
            factions.Place(0f, tabWidth);
            people.Place(tabWidth + Gap, tabWidth);
            journal.Place(0f, Mathf.Min(156f, width * 0.39f));
        }
        PlacePeoplePage();
        // 工具栏独立于势力列表；只有覆盖到刻度区域时才让列表下移。
        float bottom = view.InverseTransformPoint(root.TransformPoint(new Vector3(0f, root.rect.yMin))).y;
        return Mathf.Max(0f, view.rect.yMax - bottom + Gap);
    }

    public void Restore()
    {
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
        if (peoplePage != null)
        {
            SetPeopleTop(originalPeopleTop);
        }
        peoplePage = null;
        originalTabs = originalJournal = null;
        factions.Bind(null);
        people.Bind(null);
        journal.Bind(null);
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
        private Button source;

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

        public void SetVisible(bool visible) => background.gameObject.SetActive(visible);

        public void Place(float x, float width)
        {
            background.rectTransform.anchoredPosition = new Vector2(x, 0f);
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
        private bool CanInvoke => source != null && source.enabled && source.interactable;

        private void InvokeSource()
        {
            if (!CanInvoke)
            {
                return;
            }
            try
            {
                source.onClick.Invoke();
            }
            catch (Exception ex)
            {
                ReputationInterfaceRemakeMod.Log.Error("执行顶部按钮失败：" + ex);
            }
        }
    }
}
