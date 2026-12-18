using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static VendingMachineEnhancement.SalesHistory;
using Color = RenderHandler.ColorPalette;

namespace VendingMachineEnhancement;

internal static class SalesWindow
{
    private const int HorizontalPadding = 8;
    private static int Width => owner.widthPixels - 2 * HorizontalPadding;
    private const int PageSize = 7;
    private static PixelWindow window;
    private static PixelWindow owner;
    private static Vector2 placedAt;
    private static GridPixelElement body;
    private static List<SalesNight> nights;

    internal static void Close()
    {
        var old = window;
        window = null;
        owner = null;
        nights = null;
        body = null;
        if (old?.handler != null) old.Destroy();
    }

    internal static void Open(GameItem machine)
    {
        if (!VendingEnhancementMod.Active) return;
        Close();
        try
        {
            owner = machine.contentWindow;
            nights = Read(machine.GetUniqueID());
            window = new PixelWindow(true, Text("sales_title") + "  ·  " + machine.GetDisplayName(true), WindowStyle.Machinery);
            window.handler.SetParent(RenderHandler.current.overlayRoot);
            window.closeCallback = Close;
            Draw(0, 0);
            window.Show();
            PlaceAtOwner();
            window.ToFront();
        }
        catch (Exception ex)
        {
            Close();
            VendingEnhancementMod.LogWarning($"打开销售记录失败：{ex}");
        }
    }

    internal static void RefreshSimulation(GameItem machine)
    {
        if (owner != machine.contentWindow || window?.handler == null || !window.IsVisible()) return;
        nights = Read(machine.GetUniqueID());
        Draw(0, 0);
    }

    private static void PlaceAtOwner()
    {
        var rect = window.rectTransform;
        var anchor = owner.rectTransform;
        Vector2 bottom = rect.parent.InverseTransformPoint(anchor.TransformPoint(
            new Vector3(owner.widthPixels * 0.5f, -owner.heightPixels)));
        float x = Mathf.Round(bottom.x - window.widthPixels * 0.5f);
        float y = Mathf.Round(bottom.y);
        rect.anchoredPosition = new Vector2(x, y);
        window.FixBounds();
        if (rect.anchoredPosition.y > y)
        {
            float above = Mathf.Round(rect.parent.InverseTransformPoint(anchor.position).y) + window.heightPixels;
            if (above <= 0)
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, above);
        }
        placedAt = rect.anchoredPosition;
    }

    private static RichTextElement Label(string text, int width = 0, Color color = Color.LightGray)
    {
        if (width == 0) width = Width;
        var label = new RichTextElement(fixedWidth: width, hasRaycast: false).SetText(text, width, color);
        label.HideBackground();
        return label;
    }

    private static MachineryButton Button(string text, Action action, bool enabled)
    {
        var button = new MachineryButton(text, action, 60, 16);
        button.SetDisabled(!enabled);
        return button;
    }

    private static GridPixelElement Navigation(string title, int index, int count, Action<int> turn)
    {
        var row = new GridPixelElement(3, 1, true).SetSpacing(6, 0);
        row.Attach(Button("<", () => turn(index - 1), index > 0));
        row.Attach(Label(title, Width - 132, Color.LightCyan));
        row.Attach(Button(">", () => turn(index + 1), index + 1 < count));
        return row;
    }

    private static void Draw(int index, int page, bool decisions = false)
    {
        bool refresh = body != null;
        bool attached = refresh && owner?.handler != null && owner.IsVisible() && window.rectTransform.anchoredPosition == placedAt;
        if (refresh)
        {
            window.Detach(body);
            UnityEngine.Object.Destroy(body.handler.gameObject);
        }
        body = new GridPixelElement(1, PageSize + 12).SetSpacing(0, 3);
        if (nights.Count == 0)
            body.Attach(Label(Text("sales_empty")));
        else
            Populate(index, page, decisions);
        window.Attach(body);
        window.Validate();
        if (attached) PlaceAtOwner();
        else if (refresh) window.FixBounds();
    }

    private static void Populate(int index, int page, bool decisions)
    {
        var n = nights[index];
        string recordTitle = n.Simulation > 0
            ? Text("sales_simulation", n.Day, n.Simulation, index + 1, nights.Count)
            : Text("sales_day", n.Day, index + 1, nights.Count);
        body.Attach(Navigation(recordTitle, index, nights.Count, i => Draw(i, 0)));
        body.Attach(Label(Text("sales_totals", n.Items.Count, n.Revenue, n.Quality, n.Bonus), Width, Color.LightGreen));
        if (n.Mismatch) body.Attach(Label(Text("sales_warning"), Width, Color.LightOrange));
        if (n.Rounds >= 0)
            body.Attach(Label(Text("sales_rounds", n.Rounds)));
        else
        {
            int random = n.Items.Count(x => x.Source == SaleSource.Random);
            int regular = n.Items.Count(x => x.Source == SaleSource.Regular);
            int luxury = n.Items.Count(x => x.Source == SaleSource.Luxury);
            body.Attach(Label(Text("sales_sources", n.Attraction, random, regular, luxury)));
            body.Attach(Label(Text("sales_target", random + regular, n.Target) + "   " + LimitText(n.Limit)));
            if (random + regular < n.Target)
                body.Attach(Label(Text("sales_short", n.Target - random - regular, n.Expensive, n.Duplicates, n.Luxury), Width, Color.LightOrange));
            if (n.LuxuryEnabled)
                body.Attach(Label(Text(luxury > 0 ? "sales_luxury_added" : n.Items.Any(x => x.IsLuxury) ? "sales_luxury_met" : "sales_luxury_none")));
        }

        if (VendingEnhancementMod.DeveloperMode && n.Decisions?.Count > 0)
        {
            body.Attach(new MachineryButton(Text(decisions ? "dev_transactions" : "dev_decisions", n.Decisions.Count),
                () => Draw(index, 0, !decisions), Width, 16));
            if (decisions)
            {
                body.Attach(Label(n.Threshold == 0 ? Text("dev_disabled") :
                    Text(n.LuxuryEnabled ? "dev_met" : "dev_below", n.Performance, n.Threshold), Width, Color.LightTurquoise));
                foreach (var d in n.Decisions.Skip(page * PageSize).Take(PageSize))
                {
                    string chance = d.Chance < 0 ? "—" : d.Chance.ToString("0.##") + "%";
                    string pool = Text("dev_" + d.Pool);
                    string result = Text("sales_" + d.Result);
                    string name = d.Name ?? "?";
                    var row = new MachineryButton(Text("dev_row", name.Length > 16 ? name.Substring(0, 15) + "…" : name,
                        pool, chance, result), null, Width, 16);
                    row.SetDescription(name + "\n" + Text("dev_detail", d.Price, pool, chance, result));
                    body.Attach(row);
                }
                int count = (n.Decisions.Count + PageSize - 1) / PageSize;
                if (count > 1)
                    body.Attach(Navigation(Text("sales_page", page + 1, count), page, count, p => Draw(index, p, true)));
                return;
            }
        }
        body.Attach(Label(Text("sales_hint"), Width, Color.LightTurquoise));
        foreach (var item in n.Items.Skip(page * PageSize).Take(PageSize))
        {
            string source = Text("sales_" + item.Source);
            string name = item.Name ?? "?";
            string quality = item.Priced ? item.Quality.ToString() : "?";
            string title = Text("sales_row", name.Length > 22 ? name.Substring(0, 21) + "…" : name, item.Actual, quality, source);
            string details = item.Priced ? Text("sales_details", item.Listed, item.Standard - item.Listed, quality, item.Expected, item.Actual)
                : Text("sales_warning");
            if (item.Priced && VendingEnhancementMod.DeveloperMode)
                details += "\n" + Text("dev_quality", item.Standard, item.Expected);
            var row = new MachineryButton(title, null, Width, 16);
            row.SetDescription(name + "\n" + source + "\n" + details);
            body.Attach(row);
        }
        int pages = (n.Items.Count + PageSize - 1) / PageSize;
        if (pages > 1)
            body.Attach(Navigation(Text("sales_page", page + 1, pages), page, pages, p => Draw(index, p)));
    }
}
