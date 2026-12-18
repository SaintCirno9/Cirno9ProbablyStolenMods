namespace VendingMachineEnhancement;

/// <summary>
/// 模组入口：为自动售货机与自动售水机接入改装模组支持、翻倍容量上限并修复窗口位置保存。
/// Author: SaintCirno9
/// </summary>
public sealed class VendingEnhancementMod : IMod
{
    internal const string ModId = "cirno9.vending_machine_enhancement";
    private const string EffectSection = "模组效果 / Module Effects";
    private const string CapacitySection = "容量扩建 / Capacity Expansion";
    private const int DefaultQualityCoefficient = 10;
    private const int DefaultPerformanceCoefficient = 100;
    private const int DefaultGuaranteedStep = 50;
    private const int DefaultLuxuryGuaranteedThreshold = 1000;

    private static ConfigEntry<int> s_qualityCoefficient;
    private static ConfigEntry<int> s_performanceCoefficient;
    private static ConfigEntry<int> s_priceLimit;
    internal static int PriceLimit => s_priceLimit?.Value ?? 50;
    private static ConfigEntry<int> s_guaranteedStep;
    private static ConfigEntry<int> s_luxuryGuaranteedThreshold;
    private static ConfigEntry<bool> s_enableCapacityExpansion;
    private static ConfigEntry<bool> s_developerMode;
    internal static bool DeveloperMode => Active && s_developerMode?.Value == true;

    internal static int QualityCoefficient => s_qualityCoefficient?.Value ?? DefaultQualityCoefficient;
    internal static int PerformanceCoefficient => s_performanceCoefficient?.Value ?? DefaultPerformanceCoefficient;
    internal static int GuaranteedStep => s_guaranteedStep?.Value ?? DefaultGuaranteedStep;
    internal static int LuxuryGuaranteedPerformanceThreshold => s_luxuryGuaranteedThreshold?.Value ?? DefaultLuxuryGuaranteedThreshold;
    internal static bool EnableCapacityExpansion => s_enableCapacityExpansion?.Value ?? true;

    internal static ModLog Log { get; private set; }

    /// <summary>加载器调用过 OnEnable 且尚未 OnDisable。</summary>
    internal static bool Active { get; private set; }

    /// <summary>
    /// 输出告警日志；在 PatchAll 早于 Init 执行导致 ModLog 尚未初始化时回退到 UnityEngine.Debug.LogWarning，避免静默丢失。
    /// </summary>
    internal static void LogWarning(string message)
    {
        if (Log != null)
        {
            Log.Warning(message);
            return;
        }
        UnityEngine.Debug.LogWarning($"[{ModId}] {message}");
    }

    public void Init(ModManifest manifest)
    {
        Log = new ModLog(manifest);

        ModConfig config = ModConfig.For(ModId);
        s_qualityCoefficient ??= config.Define("quality_coefficient", DefaultQualityCoefficient, EffectSection,
            () => ModHelper.GetLocalized(ModId, "config_quality_coefficient"), min: 0, max: 100,
            tooltip: () => ModHelper.GetLocalized(ModId, "config_quality_coefficient_help", DefaultQualityCoefficient));
        s_performanceCoefficient ??= config.Define("performance_coefficient", DefaultPerformanceCoefficient, EffectSection,
            () => ModHelper.GetLocalized(ModId, "config_performance_coefficient"), min: 0, max: 300,
            tooltip: () => ModHelper.GetLocalized(ModId, "config_performance_coefficient_help", DefaultPerformanceCoefficient));
        s_guaranteedStep ??= config.Define("guaranteed_attractiveness_step", DefaultGuaranteedStep, EffectSection,
            () => ModHelper.GetLocalized(ModId, "config_guaranteed_step"), min: 0, max: 500,
            tooltip: () => ModHelper.GetLocalized(ModId, "config_guaranteed_step_help", DefaultGuaranteedStep));
        s_priceLimit ??= config.Define("guaranteed_price_limit", 50, EffectSection,
            () => ModHelper.GetLocalized(ModId, "config_price_limit"), min: 0, max: 10000,
            tooltip: () => ModHelper.GetLocalized(ModId, "config_price_limit_help"));
        s_luxuryGuaranteedThreshold ??= config.Define("luxury_guaranteed_performance_threshold", DefaultLuxuryGuaranteedThreshold, EffectSection,
            () => ModHelper.GetLocalized(ModId, "config_luxury_guaranteed_threshold"), min: 0, max: 5000,
            tooltip: () => ModHelper.GetLocalized(ModId, "config_luxury_guaranteed_threshold_help", DefaultLuxuryGuaranteedThreshold));
        s_developerMode ??= config.Define("developer_mode", false, "开发者 / Developer",
            () => SalesHistory.Text("dev_mode"), tooltip: () => SalesHistory.Text("dev_help"));
        s_enableCapacityExpansion ??= config.Define("enable_capacity_expansion", true, CapacitySection,
            () => ModHelper.GetLocalized(ModId, "config_enable_capacity_expansion"),
            tooltip: () => ModHelper.GetLocalized(ModId, "config_enable_capacity_expansion_help"));
    }

    public void OnEnable()
    {
        VendingEnhancementCore.ResetTransientState();
        Active = true;
        s_developerMode.OnChanged += DeveloperModeChanged;
        ModHook.OnNewGameStarted += OnNewGameStarted;
        ModHook.OnGameLoadedInit += SalesHistory.Reset;
        ModHook.OnHandlingNightlyServicesLate += SalesHistory.Prune;
        ModHook.OnCreateTooltipEarly += VendingEnhancementCore.AddVendingItemTooltip;
        ModHook.OnGameLoadedLate += DeferredNightPatches.EnsureInstalled;
        Log?.Log("已启用：两种自动售货机现已支持改装模组、容量升级上限翻倍至 20 次（最大 14×16）以及窗口位置保存。");
    }

    private static void DeveloperModeChanged(bool enabled)
    {
        SalesWindow.Close();
        if (!enabled) VendingControls.RemoveAll();
    }

    private static void OnNewGameStarted(string scenarioId)
    {
        SalesHistory.Reset();
        DeferredNightPatches.EnsureInstalled();
    }

    public void OnDisable()
    {
        ModHook.OnGameLoadedLate -= DeferredNightPatches.EnsureInstalled;
        ModHook.OnCreateTooltipEarly -= VendingEnhancementCore.AddVendingItemTooltip;
        Active = false;
        s_developerMode.OnChanged -= DeveloperModeChanged;
        VendingControls.RemoveAll();
        ModHook.OnNewGameStarted -= OnNewGameStarted;
        ModHook.OnGameLoadedInit -= SalesHistory.Reset;
        ModHook.OnHandlingNightlyServicesLate -= SalesHistory.Prune;
        SalesHistory.Reset();
        VendingEnhancementCore.ResetTransientState();
    }
}
