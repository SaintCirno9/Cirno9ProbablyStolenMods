using System.Collections.Generic;
using UnityEngine;

namespace ReputationInterfaceRemake;

internal static class DisasterDayCompatibility
{
    private const string LighthouseFactionId = "DISASTERDAY_LIGHTHOUSE";
    private const string DisasterDayModId = "disaster_day";
    private const string LighthouseRepKey = "lighthouse_rep";
    private static readonly (int Threshold, string Key)[] LighthousePerks =
    {
        (-40, "NO_REPORTS"),
        (-20, "NO_THANKS"),
        (20, "BUYERS"),
        (40, "RICH_BUYERS"),
        (60, "SELLERS"),
        (80, "EXTRA_THANKS"),
        (100, "CONTROLLED_GOODS")
    };

    internal static void OnOpened(Transform layout) => BoardData.MarkSiblingsStale(layout, "Reputation_Lighthouse");

    internal static bool IsExclusive(HashSet<string> factions) => factions.Contains(LighthouseFactionId);

    internal static void AppendPreview(List<BoardEntry> result, HashSet<string> presentFactions, ReputationUIManager manager)
    {
        if (ModHelper.IsModRunning(DisasterDayModId) && !presentFactions.Contains(LighthouseFactionId))
        {
            int? value = LighthouseBoxAvailable()
                ? ModHelper.GetModDataInt(DisasterDayModId, LighthouseRepKey, 0)
                : null;
            BoardData.AddDebugEntry(result, presentFactions, manager, BoardData.GetDebugRep(
                LighthouseFactionId,
                ResolveModLocalized(DisasterDayModId, "guide_seal", "LIGHTHOUSE"),
                "1E3A5F",
                CreateLighthousePerks), value);
        }
    }

    // 灾变日 2.0.5 的 HadRageGuideSinceYesterday 会顺带安排剧情，预览只读入口条件。
    private static bool LighthouseBoxAvailable()
    {
        PlayerStore store = PlayerStore.Instance;
        StoreStation station = StoreStation.Instance;
        if (store == null || station == null || store.storeClientData?.eleanorDriveChoice != 2
            || ModHelper.GetModDataInt(DisasterDayModId, "rage_guide_given", 0) != 1)
        {
            return false;
        }
        RunStats run = RunStats.Current;
        if (run == null || run.storeBoughtDay < 0)
        {
            return false;
        }
        int delay = ModHelper.GetModDataInt(DisasterDayModId, "test_mode", 0) == 1 ? 1 : 7;
        if (station.dayCounter < run.storeBoughtDay + delay
            && ModHelper.GetModDataInt(DisasterDayModId, "eleanor_warn", 0) != 1)
        {
            return false;
        }
        int guideDay = ModHelper.GetModDataInt(DisasterDayModId, "rage_guide_day", -1);
        if (guideDay < 0)
        {
            guideDay = ModHelper.GetModDataInt(DisasterDayModId, "rage_lockdown_day", -1);
        }
        return station.dayCounter > guideDay;
    }

    private static List<StoreReputationPerk> CreateLighthousePerks()
    {
        var perks = new List<StoreReputationPerk>(LighthousePerks.Length);
        foreach (var item in LighthousePerks)
        {
            perks.Add(new StoreReputationPerk
            {
                perkId = "DISASTERDAY_LH_" + item.Key,
                perkThreshold = item.Threshold,
                perkType = item.Threshold >= 0 ? 1 : -1,
                iconName = "Referal"
            });
        }
        return perks;
    }

    private static string ResolveModLocalized(string modId, string key, string fallback)
    {
        string text = ModHelper.GetLocalized(modId, key);
        return string.IsNullOrEmpty(text) || text == key ? fallback : text;
    }
}
