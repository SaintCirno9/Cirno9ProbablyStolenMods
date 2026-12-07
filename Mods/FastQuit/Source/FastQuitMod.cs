using UnityEngine;

namespace FastQuit;

/// <summary>
/// 模组入口：注册退出设置项并订阅模组资源加载完成与退出请求事件，退出加速由 <see cref="QuitUnpatchGuard"/> 完成。
/// Author: SaintCirno9
/// </summary>
public sealed class FastQuitMod : IMod
{
    private const string SectionGeneral = "General";

    private const string SkipOnDisableKey = "skip_mod_on_disable";

    internal static string ModId { get; private set; } = "cirno9.fast_quit";

    internal static ModLog Log { get; private set; }

    internal static ConfigEntry<bool> SkipModOnDisable { get; private set; }

    public void Init(ModManifest manifest)
    {
        ModId = manifest.ID;
        Log = new ModLog(manifest);

        ModConfig config = ModConfig.For(ModId);
        SkipModOnDisable = config.Define(
            SkipOnDisableKey,
            true,
            SectionGeneral,
            () => Localize("fast_quit_skip_on_disable_label", "Skip mod OnDisable (instant exit)"),
            () => Localize(
                "fast_quit_skip_on_disable_tooltip",
                "Skips calling other mods' OnDisable when quitting so mods that unpatch themselves also do not stall exit. Trade-off: if a mod saves settings or flushes data inside OnDisable, that save will be skipped. Turn this off if you notice a mod losing settings or misbehaving on exit."));
    }

    public void OnEnable()
    {
        ModHook.OnModAssetsLoaded += QuitUnpatchGuard.OnModAssetsLoaded;
        Application.wantsToQuit += QuitUnpatchGuard.OnWantsToQuit;
    }

    public void OnDisable()
    {
        ModHook.OnModAssetsLoaded -= QuitUnpatchGuard.OnModAssetsLoaded;
        Application.wantsToQuit -= QuitUnpatchGuard.OnWantsToQuit;
        QuitUnpatchGuard.Clear();
    }

    private static string Localize(string key, string fallback)
    {
        string value = ModHelper.GetLocalized(ModId, key);
        return string.IsNullOrEmpty(value) || value == key ? fallback : value;
    }
}
