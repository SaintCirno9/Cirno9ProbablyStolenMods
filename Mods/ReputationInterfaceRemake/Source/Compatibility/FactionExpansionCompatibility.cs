using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ReputationInterfaceRemake;

internal sealed class FactionExpansionCompatibility
{
    private const string AugmentedFactionId = "FACTION_AUGMENTED";
    private const string AugmentedModId = "faction_reputation_expansion";
    private static readonly int[] AugmentedThresholds =
    {
        -100, -80, -60, -40, -20, 20, 40, 60, 80, 100, 120, 140, 160, 180, 200
    };
    private static readonly string[] ForeignPagerNames = { "FRE_AUG_PAGE_NEXT", "FRE_AUG_PAGE_PREV" };
    private readonly List<GameObject> hiddenPager = new List<GameObject>();

    internal static Transform FindJournal(Transform panel) =>
        BoardCompatibility.FindNewestChild(panel, "FRE_ReputationJournalShortcut", true);

    internal void Restore()
    {
        foreach (GameObject pager in hiddenPager)
        {
            if (pager != null)
            {
                pager.SetActive(true);
            }
        }
        hiddenPager.Clear();
    }

    internal void HidePager(ReputationUIManager manager)
    {
        hiddenPager.RemoveAll(pager => pager == null);
        Transform panel = manager.uiPanel.transform;
        Transform parent = manager.layout.transform.parent;
        HideButtons(panel);
        if (parent != null && parent != panel)
        {
            HideButtons(parent);
        }
    }

    private void HideButtons(Transform parent)
    {
        foreach (string name in ForeignPagerNames)
        {
            Transform pager = parent.Find(name);
            if (pager != null && pager.gameObject.activeSelf)
            {
                pager.gameObject.SetActive(false);
                if (!hiddenPager.Contains(pager.gameObject))
                {
                    hiddenPager.Add(pager.gameObject);
                }
            }
        }
    }

    internal static void AppendPreview(List<BoardEntry> result, HashSet<string> presentFactions, ReputationUIManager manager)
    {
        if (ModHelper.IsModRunning(AugmentedModId) && !presentFactions.Contains(AugmentedFactionId))
        {
            BoardData.AddDebugEntry(result, presentFactions, manager, BoardData.GetDebugRep(
                AugmentedFactionId,
                ResolveAugmentedDisplayName(),
                "3E8E86",
                CreateAugmentedPerks));
        }
    }

    private static List<StoreReputationPerk> CreateAugmentedPerks()
    {
        var perks = new List<StoreReputationPerk>(AugmentedThresholds.Length);
        foreach (int threshold in AugmentedThresholds)
        {
            perks.Add(new StoreReputationPerk
            {
                perkId = "FRE_AUG_" + (threshold < 0 ? "N" : "P") + Math.Abs(threshold).ToString("D3", CultureInfo.InvariantCulture),
                perkThreshold = threshold,
                perkType = threshold >= 0 ? 1 : -1,
                iconName = "Referal"
            });
        }
        return perks;
    }

    private static string ResolveAugmentedDisplayName()
    {
        if (PlayerStore.Instance != null && PlayerStore.Instance.storeReputations != null)
        {
            string name = StoreReputation.GetFactionNameByID(AugmentedFactionId);
            if (!string.IsNullOrEmpty(name) && name != "NONE")
            {
                return name;
            }
        }
        return "Newborn Alliance";
    }
}
