using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace VendingMachineEnhancement;

/// <summary>
/// 售货机创建补丁：挂载模组仓，并在读档与夜间结算时同步容量尺寸、模组加成与耗电。
/// Author: SaintCirno9
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.VendingMachine))]
internal static class VendingMachineCreatePatch
{
    [HarmonyPostfix]
    public static void Postfix(GameItem __result)
    {
        if (!VendingEnhancementMod.Active || __result == null)
        {
            return;
        }

        VendingEnhancementCore.AttachModuleBay(__result, isFountain: false);
        VendingEnhancementCore.AttachAutoCollectControl(__result);
        VendingEnhancementCore.RecomputeModulesAndPower(__result, recomputeTempStats: false);

        if (__result.contentWindow != null)
        {
            Action prevOpen = __result.contentWindow.openCallback;
            __result.contentWindow.openCallback = delegate
            {
                prevOpen?.Invoke();
                if (VendingEnhancementMod.Active)
                {
                    VendingEnhancementCore.SyncAutoCollectControl(__result);
                }
            };
        }

        Action<GameItem> prevOnLoaded = __result.onLoaded;
        __result.onLoaded = delegate(GameItem gameItem)
        {
            if (!VendingEnhancementMod.Active)
            {
                prevOnLoaded?.Invoke(gameItem);
                return;
            }
            if (!VendingEnhancementMod.EnableCapacityExpansion)
            {
                prevOnLoaded?.Invoke(gameItem);
                VendingEnhancementCore.EnsureMachineTags(gameItem);
                MachineHelper.LoadUpgrade(gameItem);
                VendingEnhancementCore.SyncAutoCollectControl(gameItem);
                gameItem.contentWindow?.Validate();
                gameItem.Validate();
                VendingEnhancementCore.RecomputeModulesAndPower(gameItem, recomputeTempStats: true);
                return;
            }
            VendingEnhancementCore.EnsureMachineTags(gameItem);
            MachineHelper.LoadUpgrade(gameItem);
            VendingEnhancementCore.ApplyVendingCapacityShape(gameItem);
            VendingEnhancementCore.SyncAutoCollectControl(gameItem);
            gameItem.contentWindow?.Validate();
            gameItem.Validate();
            VendingEnhancementCore.TrySafeUpdateVendingSprite(gameItem);
            VendingEnhancementCore.RecomputeModulesAndPower(gameItem, recomputeTempStats: true);
        };

        Action<GameItem, GameInventory, SlotMarker> prevCycle = __result.onCycleEndSlotItemFunc;
        __result.onCycleEndSlotItemFunc = delegate(GameItem gameItem, GameInventory parentInv, SlotMarker slot)
        {
            if (!VendingEnhancementMod.Active)
            {
                prevCycle?.Invoke(gameItem, parentInv, slot);
                return;
            }
            VendingEnhancementCore.VendingNightRan = false;
            try
            {
                prevCycle?.Invoke(gameItem, parentInv, slot);
            }
            finally
            {
                if (VendingEnhancementCore.VendingNightRan)
                {
                    VendingEnhancementCore.VendingNightRan = false;
                    VendingEnhancementCore.OnVendingNightActioned(__result);
                }
                VendingEnhancementCore.TryAutoCollectCash(__result);
            }
        };
    }
}

/// <summary>
/// 自动售水机创建补丁：挂载模组仓，并在读档与夜间结算时同步模组加成与耗电。
/// </summary>
[HarmonyPatch(typeof(VendingFountainHelper), nameof(VendingFountainHelper.VendingFountain))]
internal static class VendingFountainCreatePatch
{
    [HarmonyPostfix]
    public static void Postfix(GameItem __result)
    {
        if (!VendingEnhancementMod.Active || __result == null)
        {
            return;
        }

        VendingEnhancementCore.AttachModuleBay(__result, isFountain: true);
        VendingEnhancementCore.AttachAutoCollectControl(__result);
        VendingEnhancementCore.RecomputeModulesAndPower(__result, recomputeTempStats: false);

        if (__result.contentWindow != null)
        {
            Action prevOpen = __result.contentWindow.openCallback;
            __result.contentWindow.openCallback = delegate
            {
                prevOpen?.Invoke();
                if (VendingEnhancementMod.Active)
                {
                    VendingEnhancementCore.SyncAutoCollectControl(__result);
                }
            };
        }

        Action<GameItem> prevOnLoaded = __result.onLoaded;
        __result.onLoaded = delegate(GameItem gameItem)
        {
            prevOnLoaded?.Invoke(gameItem);
            if (!VendingEnhancementMod.Active)
            {
                return;
            }
            VendingEnhancementCore.EnsureMachineTags(gameItem);
            MachineHelper.LoadUpgrade(gameItem);
            VendingEnhancementCore.SyncAutoCollectControl(gameItem);
            VendingEnhancementCore.RecomputeModulesAndPower(gameItem, recomputeTempStats: true);
            gameItem.contentWindow?.Validate();
            gameItem.Validate();
        };

        Action<GameItem, GameInventory, SlotMarker> prevCycle = __result.onCycleEndLateSlotItemFunc;
        __result.onCycleEndLateSlotItemFunc = delegate(GameItem gameItem, GameInventory parentInv, SlotMarker slot)
        {
            if (!VendingEnhancementMod.Active)
            {
                prevCycle?.Invoke(gameItem, parentInv, slot);
                return;
            }
            VendingEnhancementCore.FountainNightRan = false;
            try
            {
                prevCycle?.Invoke(gameItem, parentInv, slot);
            }
            finally
            {
                if (VendingEnhancementCore.FountainNightRan)
                {
                    VendingEnhancementCore.FountainNightRan = false;
                    VendingEnhancementCore.OnVendingNightActioned(__result);
                }
                VendingEnhancementCore.TryAutoCollectCash(__result);
            }
        };
    }
}

/// <summary>
/// 使两种售货机在 MachineHelper.GetModuleInv 中指向末尾挂载的模组仓，保持旧存档槽位序号不变。
/// </summary>
[HarmonyPatch(typeof(MachineHelper), nameof(MachineHelper.GetModuleInv))]
internal static class MachineHelperGetModuleInvPatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem machine, ref GameGridInventory __result)
    {
        if (!VendingEnhancementMod.Active || !VendingEnhancementCore.IsTargetVending(machine))
        {
            return true;
        }
        __result = VendingEnhancementCore.TryGetModuleBay(machine);
        return false;
    }
}

/// <summary>
/// 使两种售货机在 MachineHelper.GetModules 中从末尾模组仓读取已安装模组。
/// </summary>
[HarmonyPatch(typeof(MachineHelper), nameof(MachineHelper.GetModules))]
internal static class MachineHelperGetModulesPatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem machine, ref List<GameItem> __result)
    {
        if (!VendingEnhancementMod.Active || !VendingEnhancementCore.IsTargetVending(machine))
        {
            return true;
        }
        GameGridInventory grid = VendingEnhancementCore.TryGetModuleBay(machine);
        __result = grid != null ? new List<GameItem>(grid.childItems) : new List<GameItem>();
        return false;
    }
}

/// <summary>
/// 正确识别售货机与饮水机的末尾模组仓，避免把第 1 号货架或普通水槽误判为模组仓。
/// </summary>
[HarmonyPatch(typeof(MachineHelper), nameof(MachineHelper.IsModuleBay))]
internal static class MachineHelperIsModuleBayPatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameInventory inventory, ref bool __result)
    {
        if (!VendingEnhancementMod.Active)
        {
            return true;
        }
        GameItem parent = inventory?.GetParentItem();
        if (!VendingEnhancementCore.IsTargetVending(parent))
        {
            return true;
        }
        __result = inventory == VendingEnhancementCore.TryGetModuleBay(parent);
        return false;
    }
}

/// <summary>
/// 读档恢复模组仓升级状态前，补齐旧存档售货机缺少的 STANDARD_MACHINE_TAG。
/// </summary>
[HarmonyPatch(typeof(MachineHelper), nameof(MachineHelper.LoadUpgrade))]
internal static class MachineHelperLoadUpgradePatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem item)
    {
        if (VendingEnhancementMod.Active && VendingEnhancementCore.IsTargetVending(item))
        {
            VendingEnhancementCore.EnsureMachineTags(item);
        }
        return true;
    }
}

/// <summary>
/// 支持将模组仓扩展工具包直接拖到售货机/售水机核心上扩展模组仓。
/// </summary>
[HarmonyPatch(typeof(DirectoryMaster), nameof(DirectoryMaster.Item), typeof(string), typeof(bool))]
internal static class ModuleBayExpansionKitPatch
{
    [HarmonyPostfix]
    public static void Postfix(string identifier, GameItem __result)
    {
        if (!VendingEnhancementMod.Active
            || __result == null
            || !string.Equals(identifier, VendingEnhancementCore.ModuleBayExpansionKitId, StringComparison.Ordinal))
        {
            return;
        }

        Func<GameItem, GameItem, bool> coreCheck = (GameItem source, GameItem target) =>
            VendingEnhancementMod.Active && VendingEnhancementCore.CanExpandFromCore(source, target);

        __result.mayItemTargetItemFunc = (Func<GameItem, GameItem, bool>)Delegate.Combine(__result.mayItemTargetItemFunc, coreCheck);
        __result.canItemTargetItemFunc = (Func<GameItem, GameItem, bool>)Delegate.Combine(__result.canItemTargetItemFunc, coreCheck);

        // 必须包装替换原委托：命中核心时提前返回，防止原委托对核心调用 ExpandModule(null, core) 触发空引用。
        Action<GameItem, GameItem> prevOnTarget = __result.onItemTargetItemFunc;
        __result.onItemTargetItemFunc = delegate(GameItem source, GameItem target)
        {
            if (VendingEnhancementMod.Active && VendingEnhancementCore.TryExpandFromCore(source, target))
            {
                return;
            }
            prevOnTarget?.Invoke(source, target);
        };
    }
}

/// <summary>
/// 提高售货机容量升级可判定上限至 20 次（VENDING_CAPACITY = 22）；关闭容量扩建开关时让位给原版或其他模组。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.CanUpgradedCapacity))]
internal static class VendingCanUpgradeCapacityPatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem vendingMachine, ref bool __result)
    {
        if (!VendingEnhancementMod.Active || !VendingEnhancementMod.EnableCapacityExpansion)
        {
            return true;
        }
        __result = vendingMachine != null
            && vendingMachine.GetTagReadonly(VendingMachineHelper.VENDING_CAPACITY).GetInt() < VendingEnhancementCore.MaxCapacityValue;
        return false;
    }
}

/// <summary>
/// 放宽售货机已升级次数的统计上限至 20 次；关闭容量扩建开关时让位给原版或其他模组。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.GetCapacityUpgradeCount))]
internal static class VendingGetCapacityUpgradeCountPatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem vendingMachine, ref int __result)
    {
        if (!VendingEnhancementMod.Active || !VendingEnhancementMod.EnableCapacityExpansion)
        {
            return true;
        }
        __result = VendingEnhancementCore.GetCapacityUpgradeCount(vendingMachine);
        return false;
    }
}

/// <summary>
/// 接管售货机容量升级：第 1~10 次保持 8×2..8×12，第 11~20 次交替横向扩宽并扩高至 14×16；关闭开关时让位给原版或其他模组。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.UpgradeCapacity))]
internal static class VendingUpgradeCapacityPatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem core, GameItem item)
    {
        if (!VendingEnhancementMod.Active || !VendingEnhancementMod.EnableCapacityExpansion)
        {
            return true;
        }

        GameItem parentItem = GeneralHelper.GetParentItem(core);
        if (VendingMachineHelper.CanUpgradedCapacity(parentItem) && VendingEnhancementCore.IsVendingMachine(parentItem))
        {
            int current = parentItem.GetTagReadonly(VendingMachineHelper.VENDING_CAPACITY).GetInt();
            int newCapacity = Mathf.Min(current + 1, VendingEnhancementCore.MaxCapacityValue);
            parentItem.ModifyTag(VendingMachineHelper.VENDING_CAPACITY, delegate(TagState state)
            {
                state.SetInt(newCapacity);
            });
            StartingPerkContent.ConsumeUpgradeMaterial(item);
            VendingMachineHelper.UpdatePowerUsage(parentItem);

            GameGridInventory inventory = VendingMachineHelper.GetVendingInventory(parentItem);
            if (inventory != null)
            {
                (int width, int height) = VendingEnhancementCore.GetVendingGridSize(newCapacity);
                inventory.SetShape(width, height);
            }

            EmporiumAudioPlayer.Instance?.ratchet?.Play();
            parentItem.contentWindow?.Validate();
            parentItem.contentWindow?.FixBounds();
            VendingEnhancementCore.TrySafeUpdateVendingSprite(parentItem);
            if (parentItem.contentWindow != null && parentItem.contentWindow.IsVisible())
            {
                parentItem.RememberContentWindowPositionIfMine(parentItem.contentWindow);
            }
        }
        return false;
    }
}

/// <summary>
/// 接管售货机耗电刷新，确保升级增量记入基础耗电后再应用效率模组减免。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.UpdatePowerUsage))]
internal static class VendingUpdatePowerUsagePatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem vendingMachine)
    {
        if (!VendingEnhancementMod.Active)
        {
            return true;
        }
        VendingEnhancementCore.RecomputeModulesAndPower(vendingMachine, recomputeTempStats: false);
        return false;
    }
}

/// <summary>
/// 接管自动售水机耗电刷新，确保吸引力升级增量记入基础耗电后再应用效率模组减免。
/// </summary>
[HarmonyPatch(typeof(VendingFountainHelper), nameof(VendingFountainHelper.UpdatePowerUsage))]
internal static class FountainUpdatePowerUsagePatch
{
    [HarmonyPrefix]
    public static bool Prefix(GameItem fountain)
    {
        if (!VendingEnhancementMod.Active)
        {
            return true;
        }
        VendingEnhancementCore.RecomputeModulesAndPower(fountain, recomputeTempStats: false);
        return false;
    }
}

/// <summary>
/// 支持吸引力超过 100 时的保底售出件数递增。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.GetGuaranteedSaleCount))]
internal static class VendingGuaranteedSaleCountPatch
{
    [HarmonyPrefix]
    public static bool Prefix(int attractiveness, ref int __result)
    {
        if (!VendingEnhancementMod.Active)
        {
            return true;
        }
        __result = VendingEnhancementCore.GetGuaranteedSaleCount(attractiveness);
        return false;
    }
}

/// <summary>
/// 售货机夜间售卖判定时仅替换吸引力读取为经性能模组加成后的有效吸引力，不短路其他模组的 Prefix/Postfix。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.GetSaleChance))]
internal static class SaleChancePatch
{
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    public static void Postfix(GameItem item, float __result) => SalesHistory.RecordChance(item, __result);
}

[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.CheckSoldItem))]
internal static class VendingCheckSoldItemPatch
{
    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo getTagReadonly = AccessTools.Method(typeof(GameItem), nameof(GameItem.GetTagReadonly), new[] { typeof(string) });
        MethodInfo getInt = AccessTools.Method(typeof(TagState), nameof(TagState.GetInt), Type.EmptyTypes);
        MethodInfo getEffective = AccessTools.Method(typeof(VendingEnhancementCore), nameof(VendingEnhancementCore.GetAttractivenessForSale), new[] { typeof(GameItem) });

        List<CodeInstruction> codes = instructions.ToList();
        SalesHistory.PatchSelection(codes);
        if (getTagReadonly == null || getInt == null || getEffective == null)
        {
            VendingEnhancementMod.LogWarning("CheckSoldItem Transpiler 未能解析目标方法，已回退为原版吸引力读取。");
            return codes;
        }

        int replaced = 0;
        for (int i = 0; i + 2 < codes.Count; i++)
        {
            if (codes[i].opcode == OpCodes.Ldstr
                && codes[i].operand is string tagName
                && string.Equals(tagName, VendingMachineHelper.VENDING_ATTRACTIVENESS, StringComparison.Ordinal)
                && codes[i + 1].Calls(getTagReadonly)
                && codes[i + 2].Calls(getInt))
            {
                CodeInstruction callEffective = new CodeInstruction(OpCodes.Call, getEffective);
                callEffective.MoveLabelsFrom(codes[i]);
                callEffective.MoveBlocksFrom(codes[i]);
                codes[i] = callEffective;
                codes.RemoveRange(i + 1, 2);
                replaced++;
                break;
            }
        }

        if (replaced == 0)
        {
            VendingEnhancementMod.LogWarning("CheckSoldItem Transpiler 未匹配到 VENDING_ATTRACTIVENESS 读取序列，已回退为原版逻辑。");
        }
        return codes;
    }

    [HarmonyPostfix]
    public static void Postfix(GameItem vendingMachine, List<GameItem> eligibleItems, List<GameItem> __result, bool __runOriginal)
    {
        if (!__runOriginal)
        {
            return;
        }
        SalesHistory.CountSkipped(eligibleItems, __result);
        VendingEnhancementCore.ApplyLuxuryGuaranteedSale(vendingMachine, eligibleItems, __result);
        SalesHistory.RecordDecisions(eligibleItems, __result);
    }
}

/// <summary>
/// 记录售货机当晚结算上下文，并在调用点注入质量售价加成，供模组使用后效果与结算价值使用。
/// 由 DeferredNightPatches 在进入游戏后延后安装，避免加载期编译 DMD 提前触发 ItemFeatureList 静态本地化缓存。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.HandleNight))]
internal static class VendingHandleNightPatch
{
    [HarmonyPrepare]
    public static bool Prepare() => DeferredNightPatches.AllowPatching;

    internal struct SellingContextState
    {
        public GameItem Machine;
        public GameInventory Inventory;
    }

    [HarmonyPrefix]
    public static bool Prefix(GameItem vendingMachine, GameInventory vendingInventory, out SellingContextState __state)
    {
        __state = new SellingContextState
        {
            Machine = VendingEnhancementCore.ActiveSellingMachine,
            Inventory = VendingEnhancementCore.ActiveSellingInventory,
        };
        if (!VendingEnhancementMod.Active)
        {
            return true;
        }
        VendingEnhancementCore.VendingNightRan = true;
        VendingEnhancementCore.ActiveSellingMachine = vendingMachine;
        VendingEnhancementCore.ActiveSellingInventory = vendingInventory;
        SalesHistory.Begin(vendingMachine, -1);
        return true;
    }

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return VendingBonusTranspilerHelper.InjectPriceBonus(instructions, "VendingMachineHelper.HandleNight");
    }

    [HarmonyFinalizer]
    public static void Finalizer(SellingContextState __state, Exception __exception)
    {
        SalesHistory.Finish(__exception);
        VendingEnhancementCore.ActiveSellingMachine = __state.Machine;
        VendingEnhancementCore.ActiveSellingInventory = __state.Inventory;
    }
}

/// <summary>
/// 饮水机夜间售水按性能模组百分比增加或减少售水轮次。
/// 由 DeferredNightPatches 在进入游戏后延后安装。
/// </summary>
[HarmonyPatch(typeof(VendingFountainHelper), nameof(VendingFountainHelper.HandleNight))]
internal static class FountainHandleNightPatch
{
    [HarmonyPrepare]
    public static bool Prepare() => DeferredNightPatches.AllowPatching;

    internal struct FountainNightState
    {
        public bool IsOuter;
        public int ExtraRounds;
    }

    [HarmonyPrefix]
    public static bool Prefix(GameItem vendingMachine, out FountainNightState __state)
    {
        __state = default;
        if (!VendingEnhancementMod.Active || VendingEnhancementCore.InFountainExtraRound)
        {
            return true;
        }

        VendingEnhancementCore.FountainNightRan = true;
        int rounds = VendingEnhancementCore.RollFountainSaleRounds(vendingMachine);
        SalesHistory.Begin(vendingMachine, rounds);
        if (rounds <= 0)
        {
            SalesHistory.Finish(null);
            return false;
        }

        __state = new FountainNightState
        {
            IsOuter = true,
            ExtraRounds = rounds - 1,
        };
        return true;
    }

    [HarmonyPostfix]
    public static void Postfix(
        GameItem vendingMachine,
        GameSlotInventory baseWaterInv,
        GameSlotInventory highQualityWaterInv,
        GameSlotInventory pureWaterInv,
        FountainNightState __state)
    {
        if (!VendingEnhancementMod.Active || !__state.IsOuter || __state.ExtraRounds <= 0)
        {
            return;
        }

        VendingEnhancementCore.InFountainExtraRound = true;
        try
        {
            for (int i = 0; i < __state.ExtraRounds; i++)
            {
                VendingFountainHelper.HandleNight(vendingMachine, baseWaterInv, highQualityWaterInv, pureWaterInv);
            }
        }
        finally
        {
            VendingEnhancementCore.InFountainExtraRound = false;
        }
    }

    [HarmonyFinalizer]
    public static void Finalizer(FountainNightState __state, Exception __exception)
    {
        if (__state.IsOuter)
        {
            SalesHistory.Finish(__exception);
            VendingEnhancementCore.InFountainExtraRound = false;
        }
    }
}

/// <summary>
/// 在饮水机单次售水计算价值时注入当前饮水机上下文并调整售价加成特征，使质量加成实时生效。
/// 由 DeferredNightPatches 在进入游戏后延后安装，避免加载期编译 DMD 提前触发 WaterFeatureHelper / ItemConditionList / ItemFeatureList 静态本地化缓存。
/// </summary>
[HarmonyPatch(typeof(VendingFountainHelper), nameof(VendingFountainHelper.SimulateWaterSale))]
internal static class FountainSimulateWaterSalePatch
{
    [HarmonyPrepare]
    public static bool Prepare() => DeferredNightPatches.AllowPatching;

    [HarmonyPrefix]
    public static bool Prefix(GameItem vendingMachine, out GameItem __state)
    {
        __state = VendingEnhancementCore.ActiveSellingMachine;
        if (VendingEnhancementMod.Active)
        {
            VendingEnhancementCore.ActiveSellingMachine = vendingMachine;
        }
        return true;
    }

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return VendingBonusTranspilerHelper.InjectPriceBonus(instructions, "VendingFountainHelper.SimulateWaterSale");
    }

    [HarmonyFinalizer]
    public static void Finalizer(GameItem __state)
    {
        VendingEnhancementCore.ActiveSellingMachine = __state;
    }
}

/// <summary>
/// 在原版调用 ItemFeatureList.VendingMachineBonus() 的位置紧跟注入售价加成调整，
/// 避免直接补丁 ItemFeatureList 导致加载期提前触发其静态本地化字典 CategoryNames 初始化。
/// </summary>
internal static class VendingBonusTranspilerHelper
{
    internal static IEnumerable<CodeInstruction> InjectPriceBonus(IEnumerable<CodeInstruction> instructions, string targetName)
    {
        MethodInfo applyBonus = AccessTools.Method(typeof(VendingEnhancementCore), nameof(VendingEnhancementCore.ApplyActivePriceBonus), new[] { typeof(ItemFeature) });
        List<CodeInstruction> codes = instructions.ToList();
        if (applyBonus == null)
        {
            VendingEnhancementMod.LogWarning($"{targetName} Transpiler 未能解析 ApplyActivePriceBonus，已回退为原版售价加成。");
            return codes;
        }

        int injected = 0;
        for (int i = 0; i < codes.Count; i++)
        {
            if (codes[i].opcode == OpCodes.Call
                && codes[i].operand is MethodInfo mi
                && string.Equals(mi.Name, "VendingMachineBonus", StringComparison.Ordinal)
                && string.Equals(mi.DeclaringType?.Name, "ItemFeatureList", StringComparison.Ordinal))
            {
                codes.Insert(i + 1, new CodeInstruction(OpCodes.Call, applyBonus));
                codes.Insert(i, new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(codes[i]));
                codes.Insert(i + 1, new CodeInstruction(OpCodes.Call, ((Action<GameItem>)SalesHistory.Quote).Method));
                i += 3;
                injected++;
            }
        }

        int paid = codes.FindIndex(c => c.operand is MethodInfo method && method.DeclaringType == typeof(RunStats)
            && (method.Name == nameof(RunStats.OnVendingSale) || method.Name == nameof(RunStats.OnFountainSale)));
        if (paid >= 0)
        {
            codes.Insert(paid, new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(codes[paid]));
            codes.Insert(paid + 1, new CodeInstruction(OpCodes.Call, ((Action<int>)SalesHistory.Paid).Method));
        }
        else
        {
            VendingEnhancementMod.LogWarning($"{targetName} 未找到销售统计，无法记录逐笔收入。");
        }
        if (injected == 0)
        {
            VendingEnhancementMod.LogWarning($"{targetName} Transpiler 未匹配到 ItemFeatureList.VendingMachineBonus 调用，质量售价加成可能无法生效。");
        }
        return codes;
    }
}

/// <summary>
/// 延迟安装会间接引用 WaterFeatureHelper / ItemConditionList / ItemFeatureList 的夜间结算补丁：
/// ModLoader.Awake() 执行 PatchAll() 时由 [HarmonyPrepare] 跳过；
/// 在新游戏开始或读档完成后沿用同一 owner 补装。
/// </summary>
internal static class DeferredNightPatches
{
    private const string HarmonyOwner = "mod." + VendingEnhancementMod.ModId;

    internal static bool AllowPatching { get; private set; }

    internal static void EnsureInstalled()
    {
        if (!VendingEnhancementMod.Active)
        {
            return;
        }

        Harmony harmony = new Harmony(HarmonyOwner);
        int installedCount = 0;

        AllowPatching = true;
        try
        {
            installedCount += TryInstallPatch(
                harmony,
                typeof(VendingHandleNightPatch),
                AccessTools.Method(typeof(VendingMachineHelper), nameof(VendingMachineHelper.HandleNight)));
            installedCount += TryInstallPatch(
                harmony,
                typeof(FountainHandleNightPatch),
                AccessTools.Method(typeof(VendingFountainHelper), nameof(VendingFountainHelper.HandleNight)));
            installedCount += TryInstallPatch(
                harmony,
                typeof(FountainSimulateWaterSalePatch),
                AccessTools.Method(typeof(VendingFountainHelper), nameof(VendingFountainHelper.SimulateWaterSale)));
        }
        finally
        {
            AllowPatching = false;
        }

        if (installedCount > 0)
        {
            VendingEnhancementMod.Log?.Log($"已延后安装 {installedCount} 个夜间结算补丁。");
        }
    }

    private static int TryInstallPatch(Harmony harmony, Type patchClass, MethodBase targetMethod)
    {
        if (targetMethod == null)
        {
            VendingEnhancementMod.LogWarning($"延后补丁 {patchClass.Name} 未找到目标方法，已跳过。");
            return 0;
        }

        if (IsAlreadyPatchedByOwner(targetMethod))
        {
            return 0;
        }

        try
        {
            harmony.CreateClassProcessor(patchClass).Patch();
            if (!IsAlreadyPatchedByOwner(targetMethod))
            {
                VendingEnhancementMod.LogWarning($"延后补丁 {patchClass.Name} 安装后未在 Harmony 注册表中检测到 owner={HarmonyOwner}。");
                return 0;
            }
            return 1;
        }
        catch (Exception ex)
        {
            VendingEnhancementMod.LogWarning($"延后补丁 {patchClass.Name} 安装失败：{ex}");
            return 0;
        }
    }

    private static bool IsAlreadyPatchedByOwner(MethodBase targetMethod)
    {
        Patches info = Harmony.GetPatchInfo(targetMethod);
        return info != null && info.Owners != null && info.Owners.Contains(HarmonyOwner);
    }
}

/// <summary>
/// 更新自动售货机核心悬停提示：通过 Prefix 刷新模组耗电、Postfix 追加模组与扩建信息，不覆盖原版与其他模组的提示内容。
/// </summary>
[HarmonyPatch(typeof(VendingMachineHelper), nameof(VendingMachineHelper.CreateTooltip))]
internal static class VendingCoreTooltipPatch
{
    [HarmonyPrefix]
    public static void Prefix(GameItem item)
    {
        if (!VendingEnhancementMod.Active
            || item == null
            || !item.identifier.Equals(VendingEnhancementCore.VendingMachineCoreId, StringComparison.Ordinal))
        {
            return;
        }

        GameItem parentItem = GeneralHelper.GetParentItem(item);
        if (parentItem != null)
        {
            VendingEnhancementCore.EnsureMachineTags(parentItem);
            VendingEnhancementCore.RecomputeModulesAndPower(parentItem, recomputeTempStats: false);
        }
    }

    [HarmonyPostfix]
    public static void Postfix(RichTextBuilder builder, GameItem item)
    {
        if (!VendingEnhancementMod.Active
            || builder == null
            || item == null
            || !item.identifier.Equals(VendingEnhancementCore.VendingMachineCoreId, StringComparison.Ordinal))
        {
            return;
        }

        GameItem parentItem = GeneralHelper.GetParentItem(item);
        if (parentItem == null)
        {
            return;
        }

        int perfBonus = VendingEnhancementCore.GetEffectivePerformanceBonus(parentItem);
        {
            int effectiveAttr = VendingEnhancementCore.GetEffectiveVendingAttractiveness(parentItem);
            int guaranteed = VendingEnhancementCore.GetGuaranteedSaleCount(effectiveAttr);
            RenderHandler.ColorPalette color = perfBonus >= 0 ? RenderHandler.ColorPalette.LightGreen : RenderHandler.ColorPalette.LightOrange;
            builder.AddLine(ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_effective_attractiveness", effectiveAttr, guaranteed), ignoreEmpty: true, color);
        }

        builder.AddLine(SalesHistory.LimitText(VendingEnhancementMod.PriceLimit), true, RenderHandler.ColorPalette.LightGray);
        int luxuryThreshold = VendingEnhancementMod.LuxuryGuaranteedPerformanceThreshold;
        if (luxuryThreshold > 0)
        {
            if (perfBonus >= luxuryThreshold)
            {
                builder.AddLine(
                    ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_luxury_guaranteed_active", luxuryThreshold),
                    ignoreEmpty: true,
                    RenderHandler.ColorPalette.LightGreen);
            }
            else
            {
                builder.AddLine(
                    ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_luxury_guaranteed_progress", luxuryThreshold, perfBonus),
                    ignoreEmpty: true,
                    RenderHandler.ColorPalette.LightTurquoise);
            }
        }

        int priceBonus = VendingEnhancementCore.GetTotalPriceBonusPercent(parentItem);
        {
            RenderHandler.ColorPalette color = priceBonus >= VendingEnhancementCore.BaseVendingPriceBonus
                ? RenderHandler.ColorPalette.LightGreen
                : RenderHandler.ColorPalette.LightOrange;
            builder.AddLine(ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_price_bonus", priceBonus, priceBonus - VendingEnhancementCore.BaseVendingPriceBonus), ignoreEmpty: true, color);
        }

        if (VendingEnhancementMod.EnableCapacityExpansion)
        {
            int capUpgrades = VendingEnhancementCore.GetCapacityUpgradeCount(parentItem);
            int curCap = parentItem.GetTagReadonly(VendingMachineHelper.VENDING_CAPACITY).GetInt();
            (int width, int height) = VendingEnhancementCore.GetVendingGridSize(curCap);
            builder.AddLine(ModHelper.GetLocalized(
                VendingEnhancementMod.ModId,
                "tooltip_expanded_capacity",
                capUpgrades,
                VendingEnhancementCore.MaxCapacityUpgrades,
                width,
                height), ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
        }

        string kitName = LocHelper.GetLocalizedItem("item_module_bay_expansion_kit_name");
        int bayStage = parentItem.GetTagReadonly(MachineHelper.MODULE_UPGRADE_STAGE_INT).GetInt();
        builder.AddLine(ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_module_bay_upgrade", kitName, bayStage, VendingEnhancementCore.MaxModuleBayUpgrades), ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
        builder.AddLine(ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_module_guide_vending"), ignoreEmpty: true, RenderHandler.ColorPalette.LightGray);
    }
}

/// <summary>
/// 更新自动售水机核心悬停提示：通过 Prefix 刷新模组耗电、Postfix 追加售水轮次、售价加成与模组仓进度。
/// </summary>
[HarmonyPatch(typeof(VendingFountainHelper), nameof(VendingFountainHelper.CreateTooltip))]
internal static class FountainCoreTooltipPatch
{
    [HarmonyPrefix]
    public static void Prefix(GameItem item)
    {
        if (!VendingEnhancementMod.Active
            || item == null
            || !item.identifier.Equals(VendingEnhancementCore.VendingFountainCoreId, StringComparison.Ordinal))
        {
            return;
        }

        GameItem parentItem = GeneralHelper.GetParentItem(item);
        if (parentItem != null)
        {
            VendingEnhancementCore.EnsureMachineTags(parentItem);
            VendingEnhancementCore.RecomputeModulesAndPower(parentItem, recomputeTempStats: false);
        }
    }

    [HarmonyPostfix]
    public static void Postfix(RichTextBuilder builder, GameItem item)
    {
        if (!VendingEnhancementMod.Active
            || builder == null
            || item == null
            || !item.identifier.Equals(VendingEnhancementCore.VendingFountainCoreId, StringComparison.Ordinal))
        {
            return;
        }

        GameItem parentItem = GeneralHelper.GetParentItem(item);
        if (parentItem == null)
        {
            return;
        }

        int perfBonus = VendingEnhancementCore.GetEffectivePerformanceBonus(parentItem);
        if (perfBonus != 0)
        {
            RenderHandler.ColorPalette color = perfBonus >= 0 ? RenderHandler.ColorPalette.LightGreen : RenderHandler.ColorPalette.LightOrange;
            builder.AddLine(VendingEnhancementCore.GetFountainRoundsTooltipText(perfBonus), ignoreEmpty: true, color);
        }

        int priceBonus = VendingEnhancementCore.GetTotalPriceBonusPercent(parentItem);
        {
            RenderHandler.ColorPalette color = priceBonus >= VendingEnhancementCore.BaseVendingPriceBonus
                ? RenderHandler.ColorPalette.LightGreen
                : RenderHandler.ColorPalette.LightOrange;
            builder.AddLine(ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_price_bonus", priceBonus, priceBonus - VendingEnhancementCore.BaseVendingPriceBonus), ignoreEmpty: true, color);
        }

        string kitName = LocHelper.GetLocalizedItem("item_module_bay_expansion_kit_name");
        int bayStage = parentItem.GetTagReadonly(MachineHelper.MODULE_UPGRADE_STAGE_INT).GetInt();
        builder.AddLine(ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_module_bay_upgrade", kitName, bayStage, VendingEnhancementCore.MaxModuleBayUpgrades), ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
        builder.AddLine(ModHelper.GetLocalized(VendingEnhancementMod.ModId, "tooltip_module_guide_fountain"), ignoreEmpty: true, RenderHandler.ColorPalette.LightGray);
    }
}

/// <summary>
/// 在窗口居中后恢复售货机/售水机已保存的位置，不拦截 StoreVendingMachine.OnClick，兼容任意多机或点击交互模组。
/// </summary>
[HarmonyPatch(typeof(PixelWindow), nameof(PixelWindow.Center))]
internal static class PixelWindowCenterPatch
{
    [HarmonyPostfix]
    public static void Postfix(PixelWindow __instance)
    {
        if (!VendingEnhancementMod.Active)
        {
            return;
        }
        VendingEnhancementCore.RestoreVendingWindowPositionIfSaved(__instance);
    }
}
