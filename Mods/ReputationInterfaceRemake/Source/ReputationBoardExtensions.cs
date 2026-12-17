using System;
using System.Collections.Generic;
using System.Linq;

namespace ReputationInterfaceRemake;

/// <summary>页签的显示选项。注册时复制配置，文字及状态委托在打开面板后求值。</summary>
public sealed class ReputationTabOptions
{
    public string ModId { get; }
    public Func<string> Label { get; }
    public Func<string> Tooltip { get; set; }
    public Func<string> ModName { get; set; }
    public Func<ReputationUIManager, bool> Visible { get; set; }
    public Func<ReputationUIManager, bool> Selected { get; set; }
    public Action<ReputationUIManager> OnLeave { get; set; }
    public int Order { get; set; }

    public ReputationTabOptions(string modId, Func<string> label)
    {
        if (string.IsNullOrWhiteSpace(modId)) throw new ArgumentException("模组 ID 不能为空。", nameof(modId));
        ModId = modId;
        Label = label ?? throw new ArgumentNullException(nameof(label));
    }

    internal ReputationTabOptions Copy() => (ReputationTabOptions)MemberwiseClone();
}

internal sealed class BoardExtension
{
    internal string Key;
    internal ReputationTabOptions Options;
    internal Action<ReputationUIManager> Click;
    internal BoardPage Page;
    internal Func<ReputationUIManager, IEnumerable<ReputationElement>> Rows;
    internal Func<ReputationElement, string> RowTooltip;

    internal List<BoardEntry> Collect(ReputationUIManager manager)
    {
        var result = new List<BoardEntry>();
        var seen = new HashSet<ReputationElement>();
        var factions = new HashSet<string>();
        foreach (var element in Rows(manager) ?? Array.Empty<ReputationElement>())
        {
            if (element == null || !seen.Add(element)) continue;
            try
            {
                BoardData.AppendElement(result, factions, manager, element);
                var entry = result[result.Count - 1];
                Page.Normalize(entry);
                entry.Tooltip = ReputationBoardApi.Describe(Options.ModId, Options.ModName, RowTooltip?.Invoke(element));
            }
            catch (Exception ex)
            {
                BoardCompatibility.Error("读取托管页声望行 " + Key, ex);
            }
        }
        return result;
    }
}

public static partial class ReputationBoardApi
{
    private static readonly Dictionary<string, BoardExtension> Extensions = new Dictionary<string, BoardExtension>();
    private static BoardExtension[] ordered = Array.Empty<BoardExtension>();
    private static readonly Dictionary<string, string> SourceNames = new Dictionary<string, string>();
    internal static BoardExtension[] Ordered => ordered;

    /// <summary>注册由作者处理点击的入口，选中状态由 Selected 返回。</summary>
    public static bool RegisterTab(string key, ReputationTabOptions options, Action<ReputationUIManager> onClick)
    {
        if (onClick == null) throw new ArgumentNullException(nameof(onClick));
        return Add(new BoardExtension { Key = key, Options = options, Click = onClick });
    }

    /// <summary>注册自动生成入口、切换和排版的页面。行由调用方持有，按原版 ±200 提供数据。</summary>
    public static bool RegisterPage(string key, ReputationTabOptions options,
        Func<ReputationUIManager, IEnumerable<ReputationElement>> rows, int limit = 200,
        Func<ReputationElement, string> rowTooltip = null)
    {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        ValidateLimit(limit);
        return Add(new BoardExtension { Key = key, Options = options, Page = new BoardPage(key, limit),
            Rows = rows, RowTooltip = rowTooltip });
    }

    private static bool Add(BoardExtension entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Key)) throw new ArgumentException("页签标识不能为空。", "key");
        if (entry.Options == null) throw new ArgumentNullException("options");
        if (Extensions.ContainsKey(entry.Key) || Pages.ContainsKey(entry.Key)) return false;
        entry.Options = entry.Options.Copy();
        Extensions.Add(entry.Key, entry);
        UpdateExtensions();
        return true;
    }

    private static void ValidateLimit(int limit)
    {
        if (limit <= 0 || limit > int.MaxValue / 2 || limit % 10 != 0)
            throw new ArgumentOutOfRangeException(nameof(limit));
    }

    private static void UpdateExtensions()
    {
        ordered = Extensions.Values.OrderBy(e => e.Options.Order).ThenBy(e => e.Key, StringComparer.Ordinal).ToArray();
        RequestRefresh();
    }

    /// <summary>注销 RegisterTab 创建的入口。</summary>
    public static bool UnregisterTab(string key) => RemoveExtension(key, false);

    private static bool RemoveExtension(string key, bool managed)
    {
        if (!Extensions.TryGetValue(key, out var entry) || (entry.Page != null) != managed) return false;
        Extensions.Remove(key);
        UpdateExtensions();
        return true;
    }

    internal static bool Registered(BoardExtension entry) =>
        Extensions.TryGetValue(entry.Key, out var current) && current == entry;

    internal static string Describe(string id, Func<string> name, string text)
    {
        string source = name?.Invoke();
        if (string.IsNullOrWhiteSpace(source) && !SourceNames.TryGetValue(id, out source))
        {
            source = ModLoader.Mods.Find(mod => mod.Manifest.ID == id)?.Manifest.Name;
            SourceNames[id] = string.IsNullOrWhiteSpace(source) ? id : source;
        }
        string line = ModHelper.GetLocalized(ReputationInterfaceRemakeMod.ModId, "tip_source",
            string.IsNullOrWhiteSpace(source) ? id : source);
        return string.IsNullOrWhiteSpace(text) ? line : text + "\n" + line;
    }
}
