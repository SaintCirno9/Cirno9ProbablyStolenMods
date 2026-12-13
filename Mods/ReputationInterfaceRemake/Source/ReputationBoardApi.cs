using System;
using System.Collections.Generic;
using System.Linq;

namespace ReputationInterfaceRemake;

/// <summary>为原版列表外的声望行提供注册入口。所有调用均在游戏主线程执行。</summary>
public static class ReputationBoardApi
{
    private static readonly Dictionary<string, Func<ReputationUIManager, ReputationElement>> Providers =
        new Dictionary<string, Func<ReputationUIManager, ReputationElement>>();

    /// <summary>
    /// 在启用时注册，以模组 ID 和行名组成唯一键。重复注册同一键返回 false。
    /// 刷新时返回现有控件或 null，避免每次创建新对象。原版列表的行无需注册。
    /// 控件由调用方管理，奖励沿用原版 PerkElement 或行内带悬停事件的图标。
    /// </summary>
    public static bool RegisterRow(string key, Func<ReputationUIManager, ReputationElement> provider)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("声望行标识不能为空。", nameof(key));
        }
        if (provider == null)
        {
            throw new ArgumentNullException(nameof(provider));
        }
        if (Providers.ContainsKey(key))
        {
            return false;
        }
        Providers.Add(key, provider);
        BoardController.RequestRefreshAll();
        return true;
    }

    /// <summary>在调用方停用时注销已注册的行。返回是否成功移除。</summary>
    public static bool UnregisterRow(string key)
    {
        if (!Providers.Remove(key))
        {
            return false;
        }
        BoardController.RequestRefreshAll();
        return true;
    }

    internal static void AppendRows(List<BoardEntry> rows, HashSet<string> factions, ReputationUIManager manager)
    {
        if (Providers.Count == 0)
        {
            return;
        }
        foreach (var pair in Providers.ToArray())
        {
            try
            {
                ReputationElement element = pair.Value(manager);
                if (element != null && !rows.Any(row => row.Element == element))
                {
                    BoardData.AppendElement(rows, factions, manager, element);
                }
            }
            catch (Exception ex)
            {
                BoardCompatibility.Error("注册声望行 " + pair.Key, ex);
            }
        }
    }

    internal static void Clear() => Providers.Clear();
}
