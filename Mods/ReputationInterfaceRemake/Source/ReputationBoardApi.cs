using System;
using System.Collections.Generic;
using System.Linq;

namespace ReputationInterfaceRemake;

/// <summary>注册额外声望行及独占页面。所有调用均在游戏主线程执行。</summary>
public static partial class ReputationBoardApi
{
    private static readonly Dictionary<string, Func<ReputationUIManager, ReputationElement>> Providers =
        new Dictionary<string, Func<ReputationUIManager, ReputationElement>>();

    private static readonly Dictionary<string, Func<string>> RowTips = new Dictionary<string, Func<string>>();

    /// <summary>为额外行或原版列表中已有的同一控件声明来源与动态提示。</summary>
    public static bool RegisterRow(string key, Func<ReputationUIManager, ReputationElement> provider,
        string modId, Func<string> tooltip = null, Func<string> modName = null)
    {
        if (string.IsNullOrWhiteSpace(modId)) throw new ArgumentException("模组 ID 不能为空。", nameof(modId));
        if (!RegisterRow(key, provider)) return false;
        RowTips[key] = () => Describe(modId, modName, tooltip?.Invoke());
        return true;
    }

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
        RowTips.Remove(key);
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
            if (!Providers.TryGetValue(pair.Key, out var provider) || provider != pair.Value) continue;
            try
            {
                ReputationElement element = pair.Value(manager);
                if (element == null) continue;
                BoardEntry existing = rows.Find(row => row.Element == element);
                if (existing == null)
                {
                    BoardData.AppendElement(rows, factions, manager, element);
                    existing = rows[rows.Count - 1];
                }
                if (RowTips.TryGetValue(pair.Key, out var tip))
                {
                    existing.Tooltip = tip();
                }
            }
            catch (Exception ex)
            {
                BoardCompatibility.Error("注册声望行 " + pair.Key, ex);
            }
        }
    }

    private static readonly Dictionary<string, (BoardPage Page, Func<ReputationUIManager, bool> Active)> Pages =
        new Dictionary<string, (BoardPage, Func<ReputationUIManager, bool>)>();

    /// <summary>注册独占页。调用方控制切页，提供原版 layout 内的行，横条及奖励阈值使用原版 ±200。
    /// 显示上限须为 10 的正整数倍，多个独占页同时激活时恢复原界面。</summary>
    public static bool RegisterPage(string key, Func<ReputationUIManager, bool> active,
        Func<ReputationElement, bool> includes, int limit = 200)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("页面标识不能为空。", nameof(key));
        if (active == null) throw new ArgumentNullException(nameof(active));
        if (includes == null) throw new ArgumentNullException(nameof(includes));
        ValidateLimit(limit);
        if (Pages.ContainsKey(key) || Extensions.ContainsKey(key)) return false;
        Pages.Add(key, (new BoardPage(key, limit, includes), active));
        RequestRefresh();
        return true;
    }

    /// <summary>调用方停用时注销独占页。</summary>
    public static bool UnregisterPage(string key)
    {
        if (!Pages.Remove(key)) return RemoveExtension(key, true);
        RequestRefresh();
        return true;
    }

    /// <summary>下一帧重新读取面板数据。</summary>
    public static void RequestRefresh() => BoardController.RequestRefreshAll();

    internal static BoardPage ResolvePage(ReputationUIManager manager, BoardPage selected)
    {
        if (Pages.Count == 0) return selected;
        foreach (var registration in Pages.Values.ToArray())
        {
            try
            {
                if (!registration.Active(manager)) continue;
            }
            catch (Exception ex)
            {
                BoardCompatibility.Error("检查声望页 " + registration.Page.Key, ex);
                continue;
            }
            if (selected != BoardPage.Factions)
            {
                throw new InvalidOperationException($"独占声望页冲突：{selected.Key} / {registration.Page.Key}");
            }
            selected = registration.Page;
        }
        return selected;
    }

    internal static void Clear()
    {
        Extensions.Clear();
        SourceNames.Clear();
        ordered = Array.Empty<BoardExtension>();
        RowTips.Clear();
        Pages.Clear();
        Providers.Clear();
    }
}
