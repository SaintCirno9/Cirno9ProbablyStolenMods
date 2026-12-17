using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReputationInterfaceRemake;

internal sealed class BoardRowParking
{
    private readonly ReputationUIManager manager;
    private RectTransform saved;

    internal BoardRowParking(ReputationUIManager manager) => this.manager = manager;

    internal bool HasRows => saved != null;

    internal void Park(Func<ReputationElement, bool> belongsToPage)
    {
        if (saved == null)
        {
            saved = Ui.Rect("ReputationInterfaceRemake_SavedRows", manager.uiPanel.transform);
            saved.gameObject.SetActive(false);
        }
        Transform layout = manager.layout.transform;
        int insertion = saved.childCount;
        for (int i = layout.childCount - 1; i >= 0; i--)
        {
            Transform child = layout.GetChild(i);
            if (child.TryGetComponent(out ReputationElement row) && belongsToPage(row)) continue;
            child.SetParent(saved, false);
            if (child.parent == saved) child.SetSiblingIndex(insertion);
        }
    }

    internal void Restore()
    {
        if (saved == null) return;
        if (manager != null && manager.layout != null && manager.uiPanel != null && manager.uiPanel.activeInHierarchy)
        {
            Transform layout = manager.layout.transform;
            var originals = new HashSet<StoreReputation>();
            foreach (Transform child in saved)
            {
                StoreReputation rep = BoardData.Binding(child.GetComponent<ReputationElement>());
                if (rep != null) originals.Add(rep);
            }
            for (int i = layout.childCount - 1; i >= 0; i--)
            {
                Transform child = layout.GetChild(i);
                if (!originals.Remove(BoardData.Binding(child.GetComponent<ReputationElement>()))) continue;
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            for (int i = saved.childCount - 1; i >= 0; i--)
            {
                Transform child = saved.GetChild(i);
                child.SetParent(layout, false);
                child.SetAsFirstSibling();
            }
        }
        UnityEngine.Object.Destroy(saved.gameObject);
        saved = null;
        BoardController.RequestRefreshAll();
    }
}
