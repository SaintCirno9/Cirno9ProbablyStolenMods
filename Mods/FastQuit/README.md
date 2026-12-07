# 退出游戏加速 / Faster Exit

- ID：`cirno9.fast_quit`
- 作者：SaintCirno9

## 功能

跳过退出游戏时原版加载器逐模组撤销 Harmony 补丁的步骤；默认同时跳过调用其他模组的 `OnDisable()`（极速模式），避免部分模组在 `OnDisable()` 中自行撤销补丁导致退出仍卡顿数秒。可在模组设置中关闭「跳过模组 OnDisable（极速退出）」以改回安全模式。

## 原因

原版 `ModLoader.OnApplicationQuit` 对每个 `HarmonyInstance != null` 的模组依次执行 `OnDisable()` 和 `HarmonyInstance.UnpatchAll(id)`。游戏自带 Harmony 2.4.2 的 `UnpatchAll` 会对该 owner 的每个补丁逐个重建目标方法，剩余的 Transpiler 也会全部重跑。约 100 个模组时，原版卸载耗时可达二十余秒；部分模组还会额外在各自 `OnDisable()` 中手动调用 `Unpatch`，累计仍需 3–4 秒。进程随后就会结束，撤销补丁没有实际作用。

## 实现

游戏的模组扫描器（v5 及以上）将 `ModLoader` 列为保护目标（`loader-target`），并将针对 `HarmonyLib` / `MonoMod` 的补丁与反射列为硬拒绝（`reflection-external`）。因此本模组完全不使用 Harmony 补丁，也不触碰 `ModLoader`：

- `Init` 通过 `ModConfig.For(ModId)` 注册布尔设置项 `skip_mod_on_disable`（默认 `true`，中英双语标签与说明通过 `Func<string>` 延迟读取）。
- `OnEnable` 订阅 `ModHook.OnModAssetsLoaded`，收集全部已启用模组的 `LoadedMod` 实例（原版加载器会在所有模组完成 `OnEnable` 后统一触发该事件）。
- `OnEnable` 同时订阅 `Application.wantsToQuit`（在 `MonoBehaviour.OnApplicationQuit` 之前触发），始终返回 `true`，不干预退出。
- 触发 `Application.wantsToQuit` 时：
  - **极速模式（默认开启）**：直接将已收集模组的 `LoadedMod.HarmonyInstance` 置为 `null`，同时跳过它们的 `OnDisable()` 与原版加载器的 `UnpatchAll`。
  - **安全模式（关闭设置项）**：逐个调用已收集模组的 `OnDisable()`（捕获单模组异常，记录超过 100 ms 的慢模组），随后将 `LoadedMod.HarmonyInstance` 置为 `null`，仅跳过原版加载器的 `UnpatchAll`。
- 随后原版 `ModLoader.OnApplicationQuit()` 执行时，`ModSteamAuth.CancelAll()` 与 `ModWindowControl.ReleaseAll()` 照常运行，模组循环因 `mod.HarmonyInstance == null` 自动跳过所有 `UnpatchAll`。

## 设置与取舍

- **跳过模组 OnDisable（极速退出）**（默认开启）：
  - **优点**：一并消除第三方模组在 `OnDisable()` 中自行撤销补丁的 3–4 秒耗时，退出近乎瞬间完成。
  - **取舍**：若个别模组依赖退出时的 `OnDisable()` 写入配置或刷盘，开启此项会跳过该次保存；如发现某个模组退出后设置未保存或出现异常，请在模组设置中关闭此选项。

## 注意与风险

- 模组停用后其补丁会保留到进程结束。剩余退出过程中若游戏调用到已停用模组的补丁，补丁会在模组已清理的状态下运行，可能在 `Player.log` 留下报错。
- 依赖 `ModHook.OnModAssetsLoaded` 与 `LoadedMod.HarmonyInstance` 公开字段；若未来游戏将 `LoadedMod` 加入保护列表或改为只读属性，本模组将需要重新适配。
- 不加速：开启数据统计授权时原版退出前等待 1 秒；Unity 自身关闭约 1 秒；关闭极速模式时各模组 `OnDisable` 内部自身耗时。
