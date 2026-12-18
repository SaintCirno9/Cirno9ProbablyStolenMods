using System;
using System.Collections.Generic;

namespace VendingMachineEnhancement;

internal static class TestStock
{
    private static readonly string[] Goods =
    {
        "water_ration_small", "skincare_cream", "bottle_hot_sauce", "processed_meat",
        "bottled_water_premium", "kotton_fabric", "water_ration_small"
    };

    internal static int Restock(GameItem machine)
    {
        var inventory = VendingMachineHelper.GetVendingInventory(machine)
            ?? throw new InvalidOperationException("未找到售货机货仓");
        var counts = new Dictionary<string, int>();
        foreach (var item in inventory.childItems)
        {
            counts.TryGetValue(item.identifier, out int count);
            counts[item.identifier] = count + item.unitCount;
        }

        int added = 0;
        foreach (string id in Goods)
        {
            if (counts.TryGetValue(id, out int remaining) && remaining > 0)
            {
                counts[id] = remaining - 1;
                continue;
            }

            var sample = DirectoryMaster.Item(id)
                ?? throw new InvalidOperationException($"无法创建测试商品 {id}");
            if (TryPlace(inventory, sample)) added++;
        }
        return added;
    }

    internal static int Refill(GameItem fountain)
    {
        var slots = new GameSlotInventory[3];
        int added = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = MachineHelper.GetSlot(fountain, i + 1) as GameSlotInventory
                ?? throw new InvalidOperationException($"未找到售水机水源槽 {i + 1}");
            slots[i] = slot;
            var jug = slot.childItem;
            if (jug == null)
            {
                jug = DirectoryMaster.Item("water_jug");
                WaterHelper.AddWater(jug, 2 - i);
                if (TryPlace(slot, jug)) added += WaterHelper.GetTotalVolume(jug);
                continue;
            }
            if (jug.identifier != "water_jug" || WaterHelper.GetFreeCapacity(jug) <= 0) continue;
            int before = WaterHelper.GetTotalVolume(jug);
            WaterHelper.AddWater(jug, 2 - i);
            jug.Validate();
            added += WaterHelper.GetTotalVolume(jug) - before;
        }
        if (added > 0)
            VendingFountainHelper.UpdateSprite(fountain, "fountain", slots[0], slots[1], slots[2]);
        return added;
    }

    private static bool TryPlace(GameInventory inventory, GameItem sample)
    {
        if (GraphUtils.TryAcceptAll(inventory, sample) == 0) return true;
        if (sample.parentInventory == null) sample.Destroy();
        return false;
    }
}
