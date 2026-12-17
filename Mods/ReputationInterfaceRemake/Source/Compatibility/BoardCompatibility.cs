using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReputationInterfaceRemake;

internal sealed class BoardCompatibility
{
    private static readonly HashSet<string> Reported = new HashSet<string>();
    private readonly HenchmanCompatibility henchman = new HenchmanCompatibility();
    private readonly FactionExpansionCompatibility expansion = new FactionExpansionCompatibility();

    internal BoardPage Page { get; private set; } = BoardPage.Factions;
    internal bool PeopleOpen => Page == BoardPage.People;

    internal List<BoardEntry> Collect(ReputationUIManager manager, BoardToolbar toolbar)
    {
        BoardExtension managed = toolbar?.Managed;
        if (managed != null)
        {
            try
            {
                var provided = managed.Collect(manager);
                if (provided.Count > 0 && ReputationBoardApi.Registered(managed))
                {
                    Page = managed.Page;
                    return provided;
                }
                Warn("托管页没有可显示的声望行，返回势力页：" + managed.Key);
            }
            catch (Exception ex)
            {
                Error("读取托管页 " + managed.Key, ex);
            }
            toolbar.LeaveExtension();
        }
        Page = ReputationBoardApi.ResolvePage(manager, CityPawnCompatibility.Page(manager.uiPanel.transform));
        var rows = BoardData.Collect(manager, Page, out var factions);
        if (Page == BoardPage.Factions)
        {
            if (DisasterDayCompatibility.IsExclusive(factions)) Page = BoardPage.Lighthouse;
            else AppendRows(rows, factions, manager);
        }
        return rows;
    }

    internal void Reset()
    {
        Page = BoardPage.Factions;
        henchman.Reset();
    }

    internal void Update(ReputationUIManager manager, bool scan)
    {
        try
        {
            if (scan) expansion.HidePager(manager);
        }
        catch (Exception ex)
        {
            Error("势力声望扩展分页", ex);
        }
        try
        {
            if (HenchmanCompatibility.PeopleOpen(manager)) Page = BoardPage.People;
            else if (PeopleOpen) Page = BoardPage.Factions;
            henchman.MergeAppraisalPage(manager, scan);
        }
        catch (Exception ex)
        {
            Page = BoardPage.Factions;
            Error("关系网拓展页面", ex);
        }
    }

    internal void Restore(ReputationUIManager manager)
    {
        Try("关系网拓展页面恢复", () => henchman.Restore(manager));
        Try("势力声望扩展分页恢复", expansion.Restore);
    }

    private void AppendRows(List<BoardEntry> rows, HashSet<string> factions, ReputationUIManager manager)
    {
        Try("关系网拓展鉴定委员会", () => henchman.AppendRow(rows, manager));
        ReputationBoardApi.AppendRows(rows, factions, manager);
        if (ReputationInterfaceRemakeMod.DebugShowAllReputations)
        {
            Try("卡特尔预览", () => BoardData.AppendCartelPreview(rows, factions, manager));
            Try("势力声望扩展预览", () => FactionExpansionCompatibility.AppendPreview(rows, factions, manager));
            Try("灾变日预览", () => DisasterDayCompatibility.AppendPreview(rows, factions, manager));
        }
    }

    internal static Transform FindNewestChild(Transform parent, string name, bool activeOnly = false)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name == name && (!activeOnly || child.gameObject.activeSelf))
            {
                return child;
            }
        }
        return null;
    }

    internal static void Try(string operation, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Error(operation, ex);
        }
    }

    internal static void Error(string operation, Exception ex)
    {
        if (Reported.Add(operation + ex.GetType().Name + ex.Message))
        {
            ReputationInterfaceRemakeMod.Log.Error($"{operation}失败，已跳过该项。{ex}");
        }
    }

    internal static void Warn(string message)
    {
        if (Reported.Add(message))
        {
            ReputationInterfaceRemakeMod.Log.Warning(message);
        }
    }

    internal static void ClearDiagnostics() => Reported.Clear();
}
