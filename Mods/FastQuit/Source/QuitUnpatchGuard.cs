using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace FastQuit;

/// <summary>
/// 退出时原版加载器会对每个模组先调用 OnDisable 再调用 <c>HarmonyInstance.UnpatchAll</c>，补丁多时累计耗时数十秒。
/// 本类在 <see cref="UnityEngine.Application.wantsToQuit"/> 阶段将已启用模组的 <see cref="LoadedMod.HarmonyInstance"/> 置空，
/// 使随后运行的加载器退出循环跳过所有 <c>UnpatchAll</c>；按设置决定是否同时跳过各模组的 OnDisable。
/// Author: SaintCirno9
/// </summary>
internal static class QuitUnpatchGuard
{
    private const long SlowDisableMs = 100;

    private static readonly List<LoadedMod> s_loadedMods = new List<LoadedMod>();

    private static readonly HashSet<LoadedMod> s_seen = new HashSet<LoadedMod>();

    private static bool s_quitting;

    internal static void OnModAssetsLoaded(LoadedMod mod)
    {
        if (mod != null && s_seen.Add(mod))
        {
            s_loadedMods.Add(mod);
        }
    }

    internal static void Clear()
    {
        s_loadedMods.Clear();
        s_seen.Clear();
    }

    internal static bool OnWantsToQuit()
    {
        if (s_quitting)
        {
            return true;
        }
        s_quitting = true;

        LoadedMod[] snapshot = s_loadedMods.ToArray();
        Clear();

        bool skipOnDisable = FastQuitMod.SkipModOnDisable?.Value ?? true;
        Stopwatch totalWatch = Stopwatch.StartNew();
        int skippedCount = 0;

        for (int i = 0; i < snapshot.Length; i++)
        {
            LoadedMod mod = snapshot[i];
            if (mod == null || mod.HarmonyInstance == null)
            {
                continue;
            }

            if (skipOnDisable)
            {
                mod.HarmonyInstance = null;
                skippedCount++;
                continue;
            }

            long startMs = totalWatch.ElapsedMilliseconds;
            string modId = mod.Manifest?.ID ?? "<unknown>";
            string modName = mod.Manifest?.Name ?? modId;

            try
            {
                mod.Instance?.OnDisable();
            }
            catch (Exception ex)
            {
                FastQuitMod.Log?.Warning($"退出时执行 {modName} ({modId}) 的 OnDisable 出错：{ex.Message}");
            }
            finally
            {
                mod.HarmonyInstance = null;
                skippedCount++;
            }

            long elapsed = totalWatch.ElapsedMilliseconds - startMs;
            if (elapsed >= SlowDisableMs)
            {
                FastQuitMod.Log?.Log($"OnDisable 较慢：{modId} 耗时 {elapsed} ms（累计 {totalWatch.ElapsedMilliseconds} ms）。");
            }
        }

        if (skipOnDisable)
        {
            FastQuitMod.Log?.Log($"正在退出游戏（极速模式）：已跳过 {skippedCount} 个模组的 OnDisable 与原版加载器的 Harmony 补丁撤销，耗时 {totalWatch.ElapsedMilliseconds} ms。");
        }
        else
        {
            FastQuitMod.Log?.Log($"正在退出游戏（安全模式）：已执行 {skippedCount} 个模组的 OnDisable 并跳过原版加载器的 Harmony 补丁撤销，总耗时 {totalWatch.ElapsedMilliseconds} ms。");
        }

        return true;
    }
}
