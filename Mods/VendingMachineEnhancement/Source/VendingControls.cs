using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
using static VendingMachineEnhancement.VendingEnhancementMod;
using static VendingMachineEnhancement.SalesHistory;

namespace VendingMachineEnhancement;

internal sealed class VendingControls
{
    private static readonly List<WeakReference<VendingControls>> Installed = new();
    private readonly GameItem device;
    private readonly MachineryPanel panel;
    private readonly GridPixelElement original;
    private readonly GridPixelElement grid;
    private readonly MachineryText status;
    private readonly MachineryButton restock;
    private readonly MachineryButton button;
    private bool running;

    internal static void Attach(GameItem device, MachineryPanelRow row)
    {
        var panel = row.GetPanel("control");
        if (panel?.content is not GridPixelElement old || old.gridWidth != 1 || old.gridHeight < 4) return;
        if (old.gridHeight >= 4 && old.GetElement(0, old.gridHeight - 3) is SimulationButton existing)
        {
            existing.Controls.Refresh();
            return;
        }
        for (int i = 1; i < old.gridHeight; i++)
            if (old.GetElement(0, i) is not MachineryButton) return;
        var controls = new VendingControls(device, panel, old);
        Installed.RemoveAll(reference => !reference.TryGetTarget(out _));
        Installed.Add(new WeakReference<VendingControls>(controls));
    }

    private sealed class SimulationButton : MachineryButton
    {
        internal readonly VendingControls Controls;
        internal SimulationButton(VendingControls controls) : base(Text("simulate"), () => controls.Execute(controls.Settle))
        {
            Controls = controls;
        }
    }

    private VendingControls(GameItem device, MachineryPanel panel, GridPixelElement old)
    {
        this.device = device;
        this.panel = panel;
        original = old;
        grid = new GridPixelElement(1, old.gridHeight + 3, true).SetSpacing(0, 5);
        button = new SimulationButton(this);
        restock = new MachineryButton(Text("restock"), () => Execute(Restock));
        status = MachineryText.Status("", "").SetUppercase(false).SetText(Text("ready"));
        MoveRows(old, grid);
        grid.Attach(button, 0, old.gridHeight, 68, 16);
        grid.Attach(restock, 0, old.gridHeight + 1, 68, 16);
        grid.Attach(status, 0, old.gridHeight + 2, 68, 10);
        panel.SetContent(grid);
        old.handler.SetParent(grid.handler);
        old.handler.gameObject.SetActive(false);
        Refresh();
    }

    private void MoveRows(GridPixelElement from, GridPixelElement to)
    {
        for (int i = 0; i < original.gridHeight; i++)
        {
            var item = from.GetElement(0, i);
            from.Detach(item);
            to.Attach(item, 0, i, 68, i == 0 ? 10 : 16);
        }
    }

    private void Refresh()
    {
        button.SetText(Text("simulate")).SetDescription(Text("tip"));
        restock.SetText(Text("restock")).SetDescription(Text(device.identifier == "vending_fountain" ? "refill_tip" : "restock_tip"));
        int width = 68;
        for (int i = 1; i < grid.gridHeight - 1; i++)
        {
            var control = (MachineryButton)grid.GetElement(0, i);
            control.SetSize(-1, 16);
            width = Math.Max(width, control.widthPixels);
        }
        for (int i = 1; i < grid.gridHeight - 1; i++)
            ((MachineryButton)grid.GetElement(0, i)).SetSize(width, 16);
        ValidateLayout();
        device.contentWindow.FixBounds();
    }

    private void ValidateLayout()
    {
        grid.Validate();
        panel.Validate();
        device.contentWindow.Validate();
    }

    internal static void RemoveAll()
    {
        foreach (var reference in Installed)
        {
            if (!reference.TryGetTarget(out var controls) || controls.grid.handler == null || controls.panel.content != controls.grid) continue;
            controls.MoveRows(controls.grid, controls.original);
            controls.panel.SetContent(controls.original);
            controls.original.handler.gameObject.SetActive(true);
            UnityEngine.Object.Destroy(controls.grid.handler.gameObject);
            controls.original.Validate();
            controls.panel.Validate();
            controls.device.contentWindow?.Validate();
        }
        Installed.Clear();
    }

    private long Balance() => (long)PlayerStore.Instance.playerCash + device.GetTagReadonly(VendingMachineHelper.VENDING_CASH).GetInt();

    private void Execute(Func<string> action)
    {
        if (!DeveloperMode || running) return;
        running = true;
        try
        {
            status.SetText(action()).SetColor(MachineryStyle.VALUE_TEXT);
        }
        catch (Exception ex)
        {
            Log.Error($"执行 {device.identifier} 测试操作失败：{ex}");
            status.SetText(Text("error")).SetColor(MachineryStyle.TITLE_TEXT);
        }
        finally
        {
            running = false;
            if (device.contentWindow?.handler != null) ValidateLayout();
        }
    }

    private string Restock()
    {
        bool fountain = device.identifier == "vending_fountain";
        int added = fountain ? TestStock.Refill(device) : TestStock.Restock(device);
        if (added == 0) return Text(fountain ? "no_refill" : "no_space");
        return Text(fountain ? "refilled" : "restocked", added);
    }

    private string Settle()
    {
        bool water = device.identifier == "vending_fountain";
        var cycle = water ? device.onCycleEndLateSlotItemFunc : device.onCycleEndSlotItemFunc;
        if (cycle == null || device.parentInventory == null || device.contentWindow?.childElement is not MachineryPanelRow)
            return Text("unavailable");
        if (!MachineHelper.CanPower(device))
            return Text("power");
        if (water)
        {
            bool Empty(int slot) => VendingFountainHelper.IsSourceEmpty(MachineHelper.GetSlot(device, slot) as GameSlotInventory);
            if (Empty(1) && Empty(2) && Empty(3)) return Text("water");
        }
        else if (VendingMachineHelper.GetVendingInventory(device).childItems.Count == 0)
            return Text("stock");

        long before = Balance();
        try
        {
            SimulatedDevice = device;
            cycle(device, device.parentInventory, device.GetIncompleteSlotInInventory());
        }
        finally
        {
            SimulatedDevice = null;
        }
        return Text("result", LatestSimulation(device), Balance() - before);
    }
}

[HarmonyPatch(typeof(PixelWindow))]
internal static class DeviceWindowPatch
{
    [HarmonyPostfix]
    [HarmonyPatch(nameof(PixelWindow.Show), new Type[] { })]
    public static void OnShow(PixelWindow __instance) => Attach(__instance);

    [HarmonyPostfix]
    [HarmonyPatch(nameof(PixelWindow.Show), new[] { typeof(Vector2), typeof(Vector2), typeof(bool) })]
    public static void OnShowAt(PixelWindow __instance) => Attach(__instance);

    private static void Attach(PixelWindow __instance)
    {
        if (!VendingEnhancementMod.DeveloperMode || __instance.childElement is not MachineryPanelRow row) return;
        foreach (var device in __instance.parentItems)
        {
            if (device.contentWindow != __instance || device.identifier is not ("vending_machine" or "vending_fountain")) continue;
            try
            {
                VendingControls.Attach(device, row);
            }
            catch (Exception ex)
            {
                VendingEnhancementMod.Log.Error($"添加 {device.identifier} 开发者按钮失败：{ex}");
            }
            break;
        }
    }
}
