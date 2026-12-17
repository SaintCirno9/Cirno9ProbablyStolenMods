# 势力声望面板重制接入指南

## 编译独立示例

[Example](Example/) 中的三个文件演示注册页面、提供模拟声望行、设置来源和悬停说明，以及停用时注销。默认显示一页，把 `Count` 改为 20 即可测试「更多」菜单。示例不读写存档。

将三个文件放在同一目录，在该目录运行以下命令。把两个占位路径替换为游戏安装目录和已安装的面板 DLL 完整路径。请在工坊目录外编译。

```powershell
dotnet build ReputationPageExample.csproj -c Release "-p:GameRootDir=<GameRoot>" "-p:BoardDll=<BoardModDir>/ReputationInterfaceRemake.dll"
```

将 `bin/Release/netstandard2.1/` 中的 DLL 和生成的 `manifest.xml` 一起复制到 `<GameRoot>/Mods/ReputationPageExample/`，启用面板和示例后重启游戏。改作自己的模组时，请同步修改工程名、清单中的程序集名、模组 ID 及代码中的 `Id`。

## 接口速查

适用于 1.2.0。命名空间为 `ReputationInterfaceRemake`，以下示例使用 `using Api = ReputationInterfaceRemake.ReputationBoardApi;` 和 `using ReputationInterfaceRemake;`。示例中的行与业务方法由你的模组提供。

| 目的 | 入口 | 停用时 |
|---|---|---|
| 原版列表里的普通势力 | 自动读取，无需引用 DLL | 无 |
| 补充行或标注已存在的行 | `RegisterRow` | `UnregisterRow` |
| 打开自己的窗口或执行操作 | `RegisterTab` | `UnregisterTab` |
| 由面板显示你的一组行 | `RegisterPage(key, options, rows, ...)` | `UnregisterPage` |
| 保留已有的独占页和切换按钮 | `RegisterPage(key, active, includes, ...)` | `UnregisterPage` |

## 编译和加载

直接调用需要在你的 manifest.xml 中声明依赖。加载器会据此检查引用和加载顺序。需要可选支持时，可以把调用放进同时依赖两个模组的独立桥接模组。

```xml
<Prerequisites>
  <Mod>cirno9.reputation_interface_remake</Mod>
</Prerequisites>
```

在项目中把 `ReputationBoardDir` 指向面板 DLL 所在目录。不要把面板 DLL 打包到自己的模组里。

```xml
<ItemGroup>
  <Reference Include="ReputationInterfaceRemake"
             HintPath="$(ReputationBoardDir)/ReputationInterfaceRemake.dll"
             Private="false" />
</ItemGroup>
```

使用新入口需安装 1.2.0 或更高版本。依赖声明只包含 ID。1.1.0 已有的双参数 `RegisterRow(key, provider)` 和 `UnregisterRow(key)` 仍可使用。

## 普通行

在主线程的 OnEnable 中注册，OnDisable 中只注销自己成功注册的键。以模组 ID 加功能名作为键。重复注册返回 false，不覆盖已有项。页签和两种页面共用键空间，行使用独立键空间。

```csharp
private const string RowKey = "example.guild.standing";
private bool ownsRow;
private ReputationElement guildRow;

public void OnEnable()
{
    ownsRow = Api.RegisterRow(RowKey, ui => guildRow, "example.guild",
        tooltip: () => ModHelper.GetLocalized("example.guild", "standing_tip"));
}

public void OnDisable()
{
    if (ownsRow) Api.UnregisterRow(RowKey);
    ownsRow = false;
}
```

行未就绪时可返回 null。返回列表中同一控件只补充说明，不增加副本。来源默认取模组清单名称，找不到时显示 ID。可传 `modName: () => ...` 提供本地化名称。只需普通行时仍可用 `Api.RegisterRow(RowKey, ui => guildRow)`。

## 自定义按钮

```csharp
var tab = new ReputationTabOptions("example.guild",
    () => ModHelper.GetLocalized("example.guild", "journal"))
{
    Tooltip = () => ModHelper.GetLocalized("example.guild", "journal_tip"),
    Order = 20,
    Visible = ui => HasJournal(),
    Selected = ui => JournalIsOpen(),
    OnLeave = ui => CloseJournal()
};
ownsTab = Api.RegisterTab("example.guild.journal", tab, ui => OpenJournal());
```

`RegisterTab` 只转发点击。调用方负责自己的窗口。未提供 Selected 时，高亮最近点击的入口。OnLeave 用于离开该入口、关闭面板或入口失效时清理状态，应允许重复关闭。注销使用 `Api.UnregisterTab("example.guild.journal")`。不要依赖 OnLeave 同步释放业务资源，注销后的界面清理在刷新时完成。

## 托管页面

```csharp
var page = new ReputationTabOptions("example.guild",
    () => ModHelper.GetLocalized("example.guild", "guilds"))
{
    Order = 10,
    Visible = ui => guildRows.Count > 0,
    Tooltip = () => ModHelper.GetLocalized("example.guild", "guilds_tip")
};
ownsPage = Api.RegisterPage("example.guild.page", page, ui => guildRows,
    limit: 100, rowTooltip: row => DescribeGuild(row));
```

`guildRows` 可用 `List<ReputationElement>`。面板创建按钮，负责选中状态、切换、滚动、刻度和返回。托管页只读取提供的行，按枚举顺序显示，忽略空引用和重复对象。不要把专页行插入原版 layout，否则它们也会出现在普通列表。请自行维护原始控件和奖励事件，停用时注销并清理自有对象。页面为空、枚举失败或当前入口隐藏时返回普通列表。用 `Api.UnregisterPage("example.guild.page")` 注销。

## 已有独占页面

```csharp
ownsPage = Api.RegisterPage("example.guild.existing",
    active: ui => GuildPanelIsOpen(),
    includes: row => guildRows.Contains(row),
    limit: 200);
```

这个重载只筛选原版 layout 的直接子行，原按钮与切页时机由作者控制。不要给同一页面同时注册两种模式。没有匹配行时显示原列表。多个外部独占页同时激活时，本次打开回退到原界面。

## 显示与刷新约定

- 注册时复制页签配置。文字、可见性和选中状态通过委托动态读取。加载阶段不要提前调用本地化方法。
- 扩展入口排在内置页签之后，先按 Order 升序，再按键的序号顺序排列。空间不足时使用「更多」。托管页由面板决定选中状态，忽略 Selected。
- limit 默认为 200，必须是 10 的正整数倍，范围为 ±limit。横条和奖励门槛按原版 ±200 输入。例如显示 ±100 时，实际 25 对应输入 50。由 Init 绑定的数值随刻度换算。手写行使用可解析的原版数值或预先格式化的显示文本（如 25/100），后者从原始条长读取位置。自定义奖励提示和档位文本由提供方按显示刻度生成。
- 常规刷新间隔约 0.25 秒。数据变化后调用 `Api.RequestRefresh()` 请求下一帧刷新。注册、注销自动请求刷新。回调保持轻量，复用已有控件，不在其中重复注册、生成对象或持续请求刷新。
- 未启用重制面板时，保留你自己的原始入口和业务逻辑。面板仅管理显示，不解锁势力，不写入声望或存档。
