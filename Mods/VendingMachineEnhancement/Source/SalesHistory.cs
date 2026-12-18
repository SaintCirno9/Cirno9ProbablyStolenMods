using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using static VendingMachineEnhancement.VendingEnhancementMod;

namespace VendingMachineEnhancement;

internal enum SaleSource { Random, Regular, Luxury, Water, Unknown }

[Serializable]
internal sealed class Sale
{
    public string Name;
    public SaleSource Source;
    public int Listed, Standard, Expected, Actual;
    public bool Priced, IsLuxury;
    public long Quality => Priced ? (long)Expected - Standard : 0;
}

[Serializable]
internal sealed class SaleDecision
{
    public string Name, Pool, Result;
    public int Price;
    public float Chance;
}

[Serializable]
internal sealed class SalesNight
{
    [NonSerialized] public int Simulation;
    public int Day, Rounds, Attraction, Target, Limit, Bonus, Duplicates, Expensive, Luxury;
    public bool LuxuryEnabled;
    public int Performance, Threshold;
    public List<SaleDecision> Decisions;
    public long Revenue;
    public List<Sale> Items = new();
    internal bool Mismatch => Items.Any(x => !x.Priced || x.Actual != x.Expected) || Revenue != Items.Sum(x => (long)x.Actual);
    internal long Quality => Items.Sum(x => x.Quality);
}

internal static class SalesHistory
{
    private static readonly Dictionary<int, List<SalesNight>> Simulations = new();
    internal static GameItem SimulatedDevice { get; set; }
    internal static bool IsSimulation(GameItem item) => SimulatedDevice != null && SimulatedDevice == item;
    internal static int LatestSimulation(GameItem item) =>
        Simulations.TryGetValue(item.GetUniqueID(), out var recent) ? recent[0].Simulation : 0;

    private const string Prefix = "sales.";
    private static readonly Dictionary<GameItem, SaleSource> Sources = new();
    private static readonly Dictionary<GameItem, float> Chances = new();
    private static SalesNight night;
    private static GameItem machine;
    private static Sale pending;
    private static int initialCash;
    private static bool sourceKnown;

    internal static string Text(string key, params object[] args) => ModHelper.GetLocalized(ModId, key, args);
    internal static string LimitText(int limit) => limit == 0 ? Text("sales_unlimited") : Text("sales_limit", limit);
    private static string Key(int day, int id) => $"{Prefix}{day}.{id}";

    internal static void PatchSelection(List<CodeInstruction> codes)
    {
        int price = codes.FindIndex(c => c.operand is MethodInfo m && m.DeclaringType == typeof(Dictionary<GameItem, int>) && m.Name == "set_Item");
        if (price >= 0)
        {
            // 原版只在常规补卖的 <= 50 判断中读取这张表，随机成交使用独立的真实标价。
            codes.Insert(price, new CodeInstruction(OpCodes.Call, ((Func<int, int>)FilterPrice).Method));
        }
        else
        {
            LogWarning("CheckSoldItem 未找到补卖价格表，保留原版上限。");
        }

        var adds = codes.Where(c => c.operand is MethodInfo m && m.DeclaringType == typeof(List<GameItem>) && m.Name == "Add").ToList();
        sourceKnown = adds.Count == 2;
        if (!sourceKnown)
        {
            LogWarning("CheckSoldItem 无法识别常规补卖位置，成交来源不可用。");
            return;
        }
        int index = codes.IndexOf(adds[1]);
        codes.Insert(index, new CodeInstruction(OpCodes.Dup));
        codes.Insert(index + 1, new CodeInstruction(OpCodes.Call, ((Action<GameItem>)MarkRegular).Method));
    }

    private static int FilterPrice(int price)
    {
        if (!Active || PriceLimit == 50) return price;
        return PriceLimit == 0 || price <= PriceLimit ? 50 : 51;
    }

    private static void MarkRegular(GameItem item) => Mark(item, SaleSource.Regular);

    internal static void Mark(GameItem item, SaleSource source)
    {
        if (night != null) Sources[item] = source;
    }

    internal static void Begin(GameItem device, int rounds)
    {
        Clear();
        try
        {
            machine = device;
            initialCash = Cash();
            night = new SalesNight
            {
                Day = StoreStation.Instance.dayCounter,
                Rounds = rounds,
                Bonus = VendingEnhancementCore.GetTotalPriceBonusPercent(device),
                Limit = PriceLimit
            };
            if (rounds < 0)
            {
                if (DeveloperMode)
                {
                    night.Decisions = new List<SaleDecision>();
                    night.Performance = VendingEnhancementCore.GetEffectivePerformanceBonus(device);
                    night.Threshold = LuxuryGuaranteedPerformanceThreshold;
                }
                night.Attraction = VendingEnhancementCore.GetEffectiveVendingAttractiveness(device);
                night.Target = VendingEnhancementCore.GetGuaranteedSaleCount(night.Attraction);
                night.LuxuryEnabled = VendingEnhancementCore.IsLuxuryGuaranteedActive(device);
            }
        }
        catch (Exception ex)
        {
            Clear();
            LogWarning($"初始化销售记录失败：{ex}");
        }
    }

    private static int Cash() => machine.GetTagReadonly("VENDING_CASH").GetInt();

    internal static void RecordChance(GameItem item, float chance)
    {
        if (night?.Decisions != null) Chances[item] = Mathf.Clamp(chance, 0f, 100f);
    }

    internal static void RecordDecisions(List<GameItem> eligible, List<GameItem> sold)
    {
        if (night?.Decisions == null) return;
        try
        {
            var pool = new HashSet<GameItem>(eligible);
            var selected = new HashSet<GameItem>(sold);
            foreach (var item in VendingEnhancementCore.ActiveSellingInventory.childItems)
            {
                int price = VendingMachineHelper.GetVendingPrice(item);
                string entry = pool.Contains(item) ? "in" : price <= 0 ? "price" :
                    HopperHelper.IsHopper(item) ? "hopper" : "duplicate";
                string result = selected.Contains(item)
                    ? Sources.TryGetValue(item, out var source) ? source.ToString() : sourceKnown ? "Random" : "Unknown"
                    : entry != "in" ? "skipped" : item.IsGameItemType("LUXURY_ITEM") ? "luxury" :
                        night.Limit > 0 && price > night.Limit ? "expensive" : "miss";
                night.Decisions.Add(new SaleDecision
                {
                    Name = item.GetDisplayName(true), Price = price, Pool = entry, Result = result,
                    Chance = Chances.TryGetValue(item, out float chance) ? chance : -1f
                });
            }
        }
        catch (Exception ex)
        {
            LogWarning($"记录售货机判定失败：{ex}");
        }
    }

    internal static void CountSkipped(List<GameItem> eligible, List<GameItem> sold)
    {
        if (night == null || sold.Count >= night.Target) return;
        try
        {
            var pool = new HashSet<GameItem>(eligible);
            var selected = new HashSet<GameItem>(sold);
            foreach (var item in VendingEnhancementCore.ActiveSellingInventory.childItems)
            {
                if (selected.Contains(item) || HopperHelper.IsHopper(item)) continue;
                int price = VendingMachineHelper.GetVendingPrice(item);
                if (price <= 0) continue;
                if (!pool.Contains(item)) night.Duplicates++;
                else if (item.IsGameItemType("LUXURY_ITEM")) night.Luxury++;
                else if (night.Limit > 0 && price > night.Limit) night.Expensive++;
            }
        }
        catch (Exception ex)
        {
            LogWarning($"统计补卖候选失败：{ex}");
        }
    }

    internal static void Quote(GameItem item)
    {
        if (night == null) return;
        pending = new Sale { Source = night.Rounds >= 0 ? SaleSource.Water :
            Sources.TryGetValue(item, out var source) ? source : sourceKnown ? SaleSource.Random : SaleSource.Unknown };
        try
        {
            pending.IsLuxury = item.IsGameItemType("LUXURY_ITEM");
            pending.Name = item.GetDisplayName(true);
            pending.Listed = VendingMachineHelper.GetVendingPrice(item);
            pending.Standard = VendingEnhancementCore.GetVendingPayout(item, VendingEnhancementCore.BaseVendingPriceBonus);
            pending.Expected = night.Bonus == VendingEnhancementCore.BaseVendingPriceBonus
                ? pending.Standard : VendingEnhancementCore.GetVendingPayout(item, night.Bonus);
            pending.Priced = true;
        }
        catch (Exception ex)
        {
            LogWarning($"记录商品 {item.identifier} 预计售价失败：{ex}");
        }
    }

    internal static void Paid(int value)
    {
        if (night == null) return;
        var sale = pending ?? new Sale { Source = SaleSource.Unknown };
        pending = null;
        sale.Actual = value;
        night.Items.Add(sale);
        if (!sale.Priced || sale.Expected != value)
            LogWarning($"第 {night.Day} 天 {sale.Name} 成交异常，预计 {sale.Expected}，实际 {value}。");
    }

    internal static void Finish(Exception error)
    {
        if (night == null) return;
        try
        {
            if (error != null)
            {
                LogWarning($"夜间结算中断，跳过未完成的销售记录：{error}");
                return;
            }
            night.Revenue = (long)Cash() - initialCash;
            if (night.Revenue != night.Items.Sum(x => (long)x.Actual))
                LogWarning($"第 {night.Day} 天设备收入 {night.Revenue} 与销售明细不符。");
            int id = machine.GetUniqueID();
            if (IsSimulation(machine))
            {
                if (!Simulations.TryGetValue(id, out var recent))
                    Simulations[id] = recent = new List<SalesNight>();
                night.Simulation = recent.Count == 0 ? 1 : recent[0].Simulation + 1;
                recent.Insert(0, night);
                if (recent.Count > 7) recent.RemoveAt(7);
                SalesWindow.RefreshSimulation(machine);
                return;
            }
            ModHelper.SetModData(ModId, Key(night.Day, id), JsonUtility.ToJson(night));
            PlayerStore.Instance.AddNightLog(Text("sales_summary", machine.GetDisplayName(true), night.Items.Count,
                night.Revenue, night.Quality) + (night.Mismatch ? Text("sales_warning") : ""));
        }
        catch (Exception ex)
        {
            LogWarning($"保存销售记录失败：{ex}");
        }
        finally
        {
            Clear();
        }
    }

    internal static List<SalesNight> Read(int id)
    {
        var list = new List<SalesNight>();
        int today = StoreStation.Instance.dayCounter;
        for (int day = today; day >= today - 7; day--)
        {
            string json = ModHelper.GetModData(ModId, Key(day, id));
            if (string.IsNullOrEmpty(json)) continue;
            try
            {
                var entry = JsonUtility.FromJson<SalesNight>(json);
                if (entry?.Items == null) throw new FormatException("缺少销售明细");
                list.Add(entry);
                if (list.Count == 7) break;
            }
            catch (Exception ex)
            {
                LogWarning($"读取第 {day} 天设备 {id} 销售记录失败：{ex}");
            }
        }
        if (DeveloperMode && Simulations.TryGetValue(id, out var recent)) list.InsertRange(0, recent);
        return list;
    }

    internal static void Prune()
    {
        SalesWindow.Close();
        Simulations.Clear();
        int cutoff = StoreStation.Instance.dayCounter - 7;
        foreach (string key in ModHelper.GetModDataKeys(ModId))
            if (key.StartsWith(Prefix, StringComparison.Ordinal) && int.TryParse(key.Split('.')[1], out int day) && day <= cutoff)
                ModHelper.RemoveModData(ModId, key);
    }

    private static void Clear()
    {
        night = null;
        machine = null;
        pending = null;
        Sources.Clear();
        Chances.Clear();
    }

    internal static void Reset()
    {
        Clear();
        SimulatedDevice = null;
        Simulations.Clear();
        SalesWindow.Close();
    }
}
