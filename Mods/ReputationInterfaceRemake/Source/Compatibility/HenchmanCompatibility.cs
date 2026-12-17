using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UI;
using UnityEngine;

namespace ReputationInterfaceRemake;

internal sealed class HenchmanCompatibility
{
    private const string HenchmanPeoplePageName = "HENCH_PARTNER_UI";
    private GameObject appraisalStage;
    private GameObject appraisalPager;
    private ReputationElement appraisal;
    private bool restoreAppraisalStage;
    private const string HenchmanStarPrefix = "HENCH_STAR_";
    private const string HenchmanSwitchPrefix = "HENCH_SWITCH_";
    private const string HenchmanRiskPrefix = "HENCH_RISK_";
    private static readonly (int Threshold, string Key)[] PreviewRewards =
    {
        (20, "fee"), (40, "backlog"), (60, "grade"), (80, "wordofmouth"), (100, "collection")
    };

    internal static Transform FindTabs(Transform panel) =>
        BoardCompatibility.FindNewestChild(panel, "HENCH_PARTNER_TABS", true);

    internal static RectTransform FindPeople(Transform panel) =>
        BoardCompatibility.FindNewestChild(panel, HenchmanPeoplePageName) as RectTransform;

    internal void Reset()
    {
        appraisalStage = null;
        appraisalPager = null;
        appraisal = null;
        restoreAppraisalStage = false;
    }

    internal void Restore(ReputationUIManager manager)
    {
        if (appraisalPager != null && !PeopleOpen(manager))
        {
            appraisalPager.SetActive(true);
            if (restoreAppraisalStage && appraisalStage != null)
            {
                appraisalStage.SetActive(true);
            }
        }
        restoreAppraisalStage = false;
    }

    internal static bool PeopleOpen(ReputationUIManager manager)
    {
        if (manager.layout.activeSelf)
        {
            return false;
        }
        Transform people = FindPeople(manager.uiPanel.transform);
        return people != null && people.gameObject.activeSelf;
    }

    internal void MergeAppraisalPage(ReputationUIManager manager, bool dirty)
    {
        if (appraisal == null)
        {
            if (!dirty)
            {
                return;
            }
            Transform panel = manager.uiPanel.transform;
            Transform pager = BoardCompatibility.FindNewestChild(panel, "HENCH_FACTION_PAGES");
            if (pager == null)
            {
                return;
            }
            Transform stage = manager.layout.transform.parent.Find("HENCH_APPRAISAL_STAGE");
            if (stage == null)
            {
                stage = panel.Find("HENCH_APPRAISAL_STAGE");
            }
            Transform column = stage != null ? stage.Find("HENCH_APPRAISAL_REPUTATION") : null;
            if (column == null || !column.TryGetComponent(out appraisal))
            {
                BoardCompatibility.Warn("关系网拓展存在翻页按钮，但未找到鉴定委员会声望行，保留原分页。");
                return;
            }
            appraisalStage = stage.gameObject;
            appraisalPager = pager.gameObject;
        }
        if (appraisalStage.activeSelf)
        {
            restoreAppraisalStage = true;
            appraisalStage.SetActive(false);
        }
        if (appraisalPager != null && appraisalPager.activeSelf)
        {
            appraisalPager.SetActive(false);
        }
    }

    internal void AppendRow(List<BoardEntry> result, ReputationUIManager manager)
    {
        if (appraisal != null)
        {
            var entry = new BoardEntry { Element = appraisal, SourceKey = "henchman" };
            BoardData.Fill(entry, manager, false, AddAppraisalMarkers);
            result.Add(entry);
        }
        else if (ReputationInterfaceRemakeMod.DebugShowAllReputations && ModHelper.IsModRunning("henchman"))
        {
            AppendAppraisalPreview(result, manager);
        }
    }

    // 帮派与投资的特性只挂在原版行上，不进入 StoreReputation.perks，也不由 IsPerkUnlocked 判定。
    internal static void AddMarkers(BoardEntry entry, Dictionary<StoreReputationPerk, PerkElement> sources, double exact)
    {
        foreach (var pair in sources)
        {
            StoreReputationPerk perk = pair.Key;
            PerkElement source = pair.Value;
            if (!source.gameObject.activeSelf || source.image == null || string.IsNullOrEmpty(perk.perkId)
                || !source.name.StartsWith(HenchmanStarPrefix, StringComparison.Ordinal)
                || source.name != HenchmanStarPrefix + perk.perkId
                || entry.Markers.Any(marker => marker.Perk?.perkId == perk.perkId))
            {
                continue;
            }
            Transform switchObject = source.transform.parent.Find(HenchmanSwitchPrefix + perk.perkId);
            Button sourceSwitch = switchObject != null && switchObject.gameObject.activeSelf ? switchObject.GetComponent<Button>() : null;
            // 风险协作不是普通声望档位，保留原图标表达的可用、锁定和关闭颜色。
            bool risk = perk.perkId.StartsWith(HenchmanRiskPrefix, StringComparison.Ordinal);
            bool reached = BoardData.Reached(perk, exact);
            entry.Markers.Add(new BoardMarker
            {
                Perk = perk,
                Source = source.gameObject,
                Threshold = perk.perkThreshold,
                Sprite = source.image.sprite,
                State = risk || perk.isUnlocked || perk.isAlwaysActive ? MarkerState.Active : reached ? MarkerState.Gated : MarkerState.Inactive,
                SourceTint = source.image.color,
                SourceSwitch = sourceSwitch
            });
        }
    }

    private static void AddAppraisalMarkers(BoardEntry entry)
    {
        const string prefix = "collection-tier-";
        Transform column = entry.Element.transform;
        foreach (Transform child in column)
        {
            if (child.name == "appraisal-certificate-summary")
            {
                entry.TitleDetail = new BoardMarker { Source = child.gameObject };
            }
            else if (child.name.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(child.name.Substring(prefix.Length), out int threshold)
                && child.TryGetComponent(out Image icon))
            {
                Transform toggle = column.Find(HenchmanSwitchPrefix + "HENCH_APPRAISAL_" + threshold);
                entry.Markers.Add(new BoardMarker
                {
                    Source = child.gameObject,
                    SourceSwitch = toggle != null ? toggle.GetComponent<Button>() : null,
                    Threshold = threshold,
                    Sprite = icon.sprite,
                    State = icon.color.r > 0.9f ? MarkerState.Active
                        : entry.Value >= threshold ? MarkerState.Gated : MarkerState.Inactive
                });
            }
        }
        if (entry.TitleDetail == null || entry.Markers.Any(marker => marker.SourceSwitch == null))
        {
            BoardCompatibility.Warn("关系网拓展的证书或奖励开关未匹配，请核对鉴定委员会控件。");
        }
        if (entry.Markers.Count != PreviewRewards.Length ||
            PreviewRewards.Any(reward => !entry.Markers.Any(marker => marker.Threshold == reward.Threshold)))
        {
            BoardCompatibility.Warn("鉴定委员会实际奖励档位与未解锁预览不一致，已按实际控件显示。");
        }
    }

    private static void AppendAppraisalPreview(List<BoardEntry> result, ReputationUIManager manager)
    {
        const string key = "business.collection.board";
        string title = ModHelper.GetLocalized("henchman", key);
        if (title == key)
        {
            return;
        }
        var entry = new BoardEntry
        {
            Title = title,
            SourceKey = "henchman",
            Preview = true,
            TitleColor = new Color(0.22f, 0.29f, 0.28f),
            Status = BoardData.LockedPreview,
            Number = "—"
        };
        foreach (var reward in PreviewRewards)
        {
            entry.Markers.Add(new BoardMarker
            {
                DetailKey = key + ".perk." + reward.Key,
                ShowDetail = ShowPreview,
                Threshold = reward.Threshold,
                Sprite = manager.spriteStar
            });
        }
        result.Add(entry);
    }

    private static void ShowPreview(ReputationUIManager manager, BoardMarker marker)
    {
        string key = marker.DetailKey;
        manager.perkTitle.text = ModHelper.GetLocalized("henchman", key + ".name") + $" {marker.Threshold}/200";
        manager.perkStatus.text = "";
        manager.perkProgress.text = "";
        manager.perkdescription.text = marker.Threshold == 20
            ? ModHelper.GetLocalized("henchman", key + ".desc", 50)
            : ModHelper.GetLocalized("henchman", key + ".desc");
        manager.perkFlavorText.text = BoardData.LockedPreview;
    }
}
