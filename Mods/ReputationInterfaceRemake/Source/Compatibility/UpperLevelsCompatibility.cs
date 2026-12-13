using UnityEngine;

namespace ReputationInterfaceRemake;

internal static class UpperLevelsCompatibility
{
    // 上层区（3838944803）在 OpenUI 时会用该滚动视口包裹原版 layout 并拉宽其 sizeDelta。
    private const string UpperLevelsViewportName = "UL_RepViewport";

    private struct LayoutSnapshot
    {
        public RectTransform Target;
        public Transform Parent;
        public Vector2 AnchorMin;
        public Vector2 AnchorMax;
        public Vector2 Pivot;
        public Vector2 AnchoredPosition;
        public Vector2 SizeDelta;
        public Vector3 LocalScale;
        public Quaternion LocalRotation;
    }

    private static LayoutSnapshot _snapshot;

    internal static void CaptureOriginalLayout(ReputationUIManager m)
    {
        if (m == null || m.layout == null)
        {
            return;
        }
        var layoutRect = m.layout.transform as RectTransform;
        if (layoutRect == null || IsWrappedViewport(layoutRect.parent))
        {
            return;
        }
        _snapshot = new LayoutSnapshot
        {
            Target = layoutRect,
            Parent = layoutRect.parent,
            AnchorMin = layoutRect.anchorMin,
            AnchorMax = layoutRect.anchorMax,
            Pivot = layoutRect.pivot,
            AnchoredPosition = layoutRect.anchoredPosition,
            SizeDelta = layoutRect.sizeDelta,
            LocalScale = layoutRect.localScale,
            LocalRotation = layoutRect.localRotation
        };
    }

    private static bool IsWrappedViewport(Transform parent)
    {
        return parent != null && parent.name == UpperLevelsViewportName;
    }

    internal static GameObject ResolveHideTarget(ReputationUIManager manager)
    {
        Transform layoutTransform = manager.layout.transform;
        return IsWrappedViewport(layoutTransform.parent) ? layoutTransform.parent.gameObject : manager.layout;
    }

    internal static RectTransform CreateView(ReputationUIManager manager)
    {
        var layoutRect = (RectTransform)manager.layout.transform;
        bool wrapped = IsWrappedViewport(layoutRect.parent);
        Transform targetParent = layoutRect.parent;
        int siblingIndex = layoutRect.GetSiblingIndex() + 1;
        RectTransform sourceRect = layoutRect;
        bool useSnapshot = false;

        if (wrapped)
        {
            Transform outer = layoutRect.parent;
            targetParent = _snapshot.Target == layoutRect && _snapshot.Parent != null ? _snapshot.Parent : outer.parent;
            siblingIndex = outer.GetSiblingIndex() + 1;
            if (_snapshot.Target == layoutRect)
            {
                useSnapshot = true;
            }
            else if (outer is RectTransform outerRect)
            {
                sourceRect = outerRect;
            }
        }

        RectTransform view = Ui.Rect("ReputationInterfaceRemake_View", targetParent);
        if (useSnapshot)
        {
            view.anchorMin = _snapshot.AnchorMin;
            view.anchorMax = _snapshot.AnchorMax;
            view.pivot = _snapshot.Pivot;
            view.anchoredPosition = _snapshot.AnchoredPosition;
            view.sizeDelta = _snapshot.SizeDelta;
            view.localScale = _snapshot.LocalScale;
            view.localRotation = _snapshot.LocalRotation;
        }
        else
        {
            view.anchorMin = sourceRect.anchorMin;
            view.anchorMax = sourceRect.anchorMax;
            view.pivot = sourceRect.pivot;
            view.anchoredPosition = sourceRect.anchoredPosition;
            view.sizeDelta = sourceRect.sizeDelta;
            view.localScale = sourceRect.localScale;
            view.localRotation = sourceRect.localRotation;
        }
        view.SetSiblingIndex(siblingIndex);
        return view;
    }
}
