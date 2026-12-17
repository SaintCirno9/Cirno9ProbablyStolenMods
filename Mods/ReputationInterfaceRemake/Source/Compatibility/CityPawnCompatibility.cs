using System;
using UnityEngine;
using UnityEngine.UI;

namespace ReputationInterfaceRemake;

internal sealed class CityPawnCompatibility
{
    private const string Prefix = "cbp_rp_";
    private readonly ReputationUIManager manager;
    private readonly BoardRowParking parking;
    private Transform footer;

    internal CityPawnCompatibility(ReputationUIManager manager)
    {
        this.manager = manager;
        parking = new BoardRowParking(manager);
    }

    internal static Transform FindTabs(Transform panel) => panel.Find("LimbusRep.TabBar");
    internal static Transform FindFooter(Transform panel) => panel.Find("LimbusRep.ActionBar");
    internal static bool IsOpen(Transform panel) => FindFooter(panel) != null;

    internal static string RewardName(StoreReputationPerk perk)
    {
        string id = perk.perkId;
        int end = id.IndexOf(':');
        return end > Prefix.Length && id.StartsWith(Prefix, StringComparison.Ordinal)
            ? ModHelper.GetLocalized("city_backstreet_pawn", "rp." + id.Substring(Prefix.Length, end - Prefix.Length))
            : perk.GetLocalizedPerkName();
    }

    private static bool Owns(ReputationElement row) => BoardData.HasPerk(row, Prefix);

    internal static BoardPage Page(Transform panel)
    {
        Transform current = FindFooter(panel);
        return current == null ? BoardPage.Factions : new BoardPage("city_backstreet_pawn", 100, Owns, current);
    }

    internal void Enter(Button target)
    {
        try
        {
            if (parking.HasRows || !IsOpen(manager.uiPanel.transform)) parking.Park(Owns);
            target.onClick.Invoke();
        }
        finally
        {
            Refresh();
        }
    }

    internal void Leave(Button vanilla)
    {
        try
        {
            if (vanilla != null && manager != null && manager.uiPanel != null
                && manager.uiPanel.activeInHierarchy && IsOpen(manager.uiPanel.transform))
            {
                if (parking.HasRows) parking.Park(Owns);
                vanilla.onClick.Invoke();
            }
        }
        finally
        {
            RestoreRows();
        }
    }

    internal bool Refresh()
    {
        Transform panel = manager.uiPanel.transform;
        Transform next = FindFooter(panel);
        if (next == null && parking.HasRows)
        {
            RestoreRows();
        }
        if (!ReferenceEquals(footer, next))
        {
            footer = next;
            if (footer != null)
            {
                footer.SetAsLastSibling();
                panel.Find("LimbusRep.ExtraLayer")?.SetAsLastSibling();
            }
            BoardController.RequestRefreshAll();
        }
        return next != null;
    }

    internal void RestoreRows()
    {
        footer = null;
        parking.Restore();
    }
}
