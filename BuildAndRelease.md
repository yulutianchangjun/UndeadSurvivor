# 构建与发布说明（Build & Release）

> 适用版本：Unity `2022.3.22f1`，目标平台 **Windows x86_64（StandaloneWindows64）**。
> 本文说明如何把工程构建为可直接运行的 `.exe` 发布包、Development / Release 两套配置、自动化命令、产物目录、无编辑器环境下的发布测试，以及常见问题。
> 相关脚本：`Assets/Editor/BuildScript.cs`、`Assets/Editor/Stage9Setup.cs`、`Assets/Scripts/Utilities/ReleaseSmokeRunner.cs`、`scripts/build-win64.ps1`、`scripts/build-win64.sh`、`scripts/generate_sfx.py`。

## 1. 交付产物一览（2026-12-28 阶段十 v1.1 实测）

| 配置 | 命令 | 输出目录 | 是否 zip | 实测体积 | 实测耗时* |
| --- | --- | --- | --- | --- | --- |
| **Release（正式版）** | `BuildScript.BuildWindowsRelease` | `Build/Release/Windows/` | 是 → `Build/Release/UndeadSurvivor_Win64_v1.1.zip` | 可执行目录 77 MB；zip 28.0 MB（163 个文件） | 41s（含新脚本导入与两阶段编译；热缓存增量约 7s） |
| **Development（开发版）** | `BuildScript.BuildWindowsDevelopment` | `Build/Development/Windows/` | 否 | 101.6 MB（含调试符号，体积更大） | 23.1s |

\* 耗时为当前机器此次实测，随机器与缓存变化。两套配置均已在**无 Unity 编辑器**环境下运行并通过内置冒烟自检（各 **58/58 PASS，退出码 0**，见第 8 节）。

> `Build/` 已在 `.gitignore` 中忽略（`[Bb]uild/`、`*.exe` 等），构建产物不进入版本库；需要分发时只发 Release 的 zip。

## 2. 和 Web 项目 build 的类比

| Web 前后端 | 本项目（Unity） |
| --- | --- |
| `npm install` / 还原依赖 | Unity 打开工程时解析 `Packages/manifest.json`、生成 `Library/`（不提交） |
| `npm run build` | `scripts/build-win64.ps1` 或 `Tools/Build/...` 菜单，内部调用 `BuildPipeline.BuildPlayer` |
| `dist/`、`dist.zip` | `Build/Release/Windows/`、`Build/Release/UndeadSurvivor_Win64_v1.1.zip` |
| dev / prod 两套 build 脚本 | `BuildWindowsDevelopment` / `BuildWindowsRelease` 两套构建配置（BuildOptions.Development 开关） |
| 静态资源 + 运行时一起部署 | `.exe` + `UnityPlayer.dll` + `_Data/` + `MonoBleedingEdge/` 等必须**整体**分发 |
| CI 里 `npm ci && npm run build` | CI 里用 `Unity.exe -batchmode -nographics -quit -executeMethod BuildScript.BuildWindowsRelease`（需要已激活的 Unity 许可） |
| `node_modules/`、`.env` 不提交 | `Library/`、`Temp/`、`Logs/`、`Build/` 不提交（`.gitignore` 已配置） |

> 这里的「打包」是**构建整个游戏客户端**。它和两类同名概念不同：① `AssetBundle` / `Addressables` 是游戏内可热更的资源包；② `.unitypackage` 是把资源导出给别的工程用。本项目两者都未使用，发布的就是独立可执行目录 + zip。

## 3. 前置条件与工程配置

### 3.1 环境

- Unity `2022.3.22f1`，安装 **Windows Build Support (Mono)** 模块（当前本机 `PlaybackEngines/` 只有 `windowsstandalonesupport`，其变体仅 `win64_player_*_mono`，**没有 IL2CPP 变体**，所以脚本固定使用 Mono 后端）。
- 无需安装额外工具：zip 由 `System.IO.Compression.ZipArchive` 纯托管生成。

### 3.2 当前生效的构建设置

| 设置 | 值 | 写入位置 / 方式 |
| --- | --- | --- |
| 目标平台 / 架构 | StandaloneWindows64（x86_64） | `BuildPlayerOptions.target` |
| Company Name / Product Name | `UndeadSurvivor` / `UndeadSurvivor` | Player Settings；`BuildScript.ApplyRecommendedSettings()` 自动对齐 |
| 版本号 | `1.1`（`bundleVersion`，自动进入 zip 文件名；阶段十起由 1.0 升级） | 同上 |
| 应用图标 | `Assets/Art/UI/AppIcon.png`（256×256，由农夫 `Farmer 1_0` 生成的像素图标，Point/无压缩/无 Mipmap），写入 Standalone → Application 的 8 个图标槽位 | 同上；ProjectSettings 的 `m_BuildTargetIcons` 引用该资产 |
| 默认窗口分辨率 | 1600 × 900（窗口模式的默认/还原尺寸，16:9 与 UI 设计分辨率同比例） | Player Settings；`BuildScript.ApplyRecommendedSettings()` 对齐 |
| 默认窗口模式 | `Windowed`（默认 1600×900 普通窗口，带标题栏：可拖动边框缩放、点最大化/还原；`F11`/`Alt+Enter` 切全屏）。注：实测 Unity 2022.3 Windows 下 `MaximizedWindow` 会表现为 `FullScreenWindow`（无边框全屏，无标题栏/最大化按钮），故不用它作默认 | Player Settings；`BuildScript` 对齐并校验 |
| Resizable Window | 开启（允许拖动边框自由缩放、标题栏最大化/还原） | Player Settings；`BuildScript` 对齐并校验 |
| Allow Fullscreen Switch | 开启（`Alt+Enter` 原生切换全屏；`F11` 由 `WindowModeController` 切换无边框全屏） | Player Settings；`BuildScript` 对齐并校验 |
| UI 自适应 | 两场景 `CanvasScaler`：`ScaleWithScreenSize` 参考 1920×1080 + `ScreenMatchMode.Expand`（任意窗口比例下虚拟画布不小于 1920×1080，面板不被裁切） | `Stage7Setup` / `Stage9Setup` 写入场景 |
| Run In Background | 开启 | Player Settings |
| Scripting Backend | **Mono2x**（`GetScriptingBackend(Standalone)` 日志确认） | `BuildScript` 显式固定；若后续装上 IL2CPP 模块可改 |
| Managed Stripping Level | **Disabled**（不做托管裁剪，避免误删序列化/枚举反射路径） | `BuildScript` 显式固定 |
| 启动场景顺序 | `Assets/Scenes/MainMenu.unity` → `Assets/Scenes/Game.unity`（MainMenu 必须是第一个启用的场景） | `ProjectSettings/EditorBuildSettings.asset` |
| 构建选项 | Release：`BuildOptions.None`；Development：`BuildOptions.Development` | `BuildPlayerOptions.options` |

- 上述推荐设置由 `BuildScript.ApplyRecommendedSettings()` **幂等**执行：进入任意构建前自动调用；也可单独通过菜单 `Tools/Build/应用推荐构建设置（名称/图标/窗口/分辨率/后端）` 或 CLI：

```bash
"$UNITY" -batchmode -nographics -quit -projectPath "<项目目录>" \
  -executeMethod BuildScript.ApplyRecommendedSettings -logFile "<项目目录>/Logs/apply_settings.log"
```

- 修改版本号：改 ProjectSettings → Player → Version（或 `PlayerSettings.bundleVersion`）后重新构建；zip 名称会随之变化。

## 4. 两套构建配置：Development 与 Release

> Unity 2022.3 的构建窗口叫 **File → Build Settings**（Unity 6 起才改为 Build Profiles）。本项目用 `BuildScript` 提供等价的两套「构建配置」，效果与 Build Profiles 的 Development / Release 一致；以后升级 Unity 6 可照此表在 Build Profiles 中建立两条。

| 对比项 | Development | Release |
| --- | --- | --- |
| `BuildPlayerOptions.options` | `BuildOptions.Development` | `BuildOptions.None` |
| 输出目录 | `Build/Development/Windows/` | `Build/Release/Windows/` |
| zip | 不压缩 | 自动压缩：`Build/Release/UndeadSurvivor_Win64_v<版本>.zip` |
| 调试信息 | 含调试符号与开发功能（体积约大 25 MB） | 精简，不含开发调试功能 |
| 日志/排错 | 适合开发、排错（可用 Player.log 与堆栈） | 用于分发；日志仍可写 `-logFile` 便于验收 |
| 适用场景 | 测试、排错、迭代验证 | 交付、分享、发布验收 |

两者共用同一套场景、资源、Player 设置、后端与场景顺序（由同一个构建核心 `BuildWindowsInternal` 执行，仅 `BuildOptions` 与输出目录不同）。

## 5. 一键构建方式

### 5.1 Unity 编辑器菜单（手工）

`Tools/Build/`：

| 菜单项 | 作用 |
| --- | --- |
| `Windows x64 - Release（正式版：构建 + 压缩 zip）` | 构建 Release 并生成 zip，完成后自动定位压缩包 |
| `Windows x64 - Development（开发版：可调试，不压缩）` | 构建 Development 并定位 exe |
| `应用推荐构建设置（名称/图标/分辨率/后端）` | 只应用/校验推荐设置，不构建 |
| `打开产物目录` | 打开 `Build/` 文件夹 |

也可以直接在 `File → Build Settings`（Platform 选 Windows，Target Platform = Windows，Architecture = Intel 64-bit）点 Build 手工构建；但手工方式**不会自动应用推荐设置、不做前置校验、不生成 zip**，正式交付建议用脚本。

### 5.2 Windows PowerShell 自动化（推荐）

脚本：`scripts/build-win64.ps1`（已保存为 UTF-8 with BOM，兼容 Windows PowerShell 5.1 与 PowerShell 7）。

```powershell
# 默认：构建 Release（Build/Release/Windows + zip）
powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1

# 只构建 Development
powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1 -Configuration Development

# 依次构建 Release 与 Development（任一失败立即以非 0 退出）
powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1 -Configuration All

# 指定 Unity 位置 / 项目位置
powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1 -Configuration Release `
  -UnityPath "C:\Program Files\Unity\Hub\Editor\2022.3.22f1\Editor\Unity.exe" `
  -ProjectPath "E:\Demo\untiy_demo\Reference Project"
```

- Unity 路径优先级：`-UnityPath` 参数 > `UNITY_PATH` 环境变量 > 脚本内置常见安装位置。
- 日志：`Logs/build_release.log` / `Logs/build_development.log`（同时输出到控制台关键行）。
- 退出码：0 成功；非 0 失败（并打印日志中的 `[BuildScript]`、`error CS\d+`、`Build Finished` 等关键行）。
- 实现注意：`Unity.exe` 是 GUI 子系统程序，PowerShell 里用 `& Unity.exe ...` **不会等待**进程结束且 `$LASTEXITCODE` 为空（本项目实际踩过：会导致包管理器服务随父进程提前退出、构建失败）。脚本使用 `Start-Process -Wait -PassThru -NoNewWindow` 等待并读取 `$process.ExitCode`。

### 5.3 Git Bash

```bash
bash scripts/build-win64.sh                      # Release
BUILD_CONFIG=Development bash scripts/build-win64.sh
BUILD_CONFIG=All bash scripts/build-win64.sh
UNITY_PATH="/c/Program Files/Unity/Hub/Editor/2022.3.22f1/Editor/Unity.exe" bash scripts/build-win64.sh
```

### 5.4 直接调用 Unity CLI（CI / 流水线）

```bash
"$UNITY" -batchmode -nographics -quit \
  -projectPath "<项目根目录>" \
  -executeMethod BuildScript.BuildWindowsRelease \
  -logFile "<项目根目录>/Logs/build_release.log"
# 或 BuildScript.BuildWindowsDevelopment ；BuildScript.BuildWindows 等同 Release（兼容旧命令）
```

- `-executeMethod` 的方法必须是 `public static`；失败时 `BuildScript` 抛出 `BuildFailedException`，Unity 以非 0 退出码结束。
- CI 中需要可用的 Unity 许可（License），且机器需预装 Windows Build Support 模块；Unity 包解析与首次导入较慢，建议缓存 `Library/`。
- 该命令的等价流程即：应用推荐设置 → 校验配置 → 清空输出目录 → `BuildPipeline.BuildPlayer` → 检查 `BuildReport.summary.result` → Release 打 zip。

## 6. 构建脚本的行为（`Assets/Editor/BuildScript.cs`）

**构建前自动检查（失败则列出全部问题并非 0 退出）**

1. 场景：Build Settings 中 `MainMenu.unity`、`Game.unity` 都已启用且文件存在；**第一个启用的场景必须是 MainMenu**（保证启动进主菜单）。
2. 应用身份：`productName`、`companyName`、`bundleVersion` 均非空。
3. 窗口模式与分辨率：宽 ≥ 640、高 ≥ 480；`fullScreenMode == Windowed`；`resizableWindow == true`；`allowFullscreenSwitch == true`（窗口可自由缩放/最大化，`Alt+Enter` 可切全屏）。
4. 图标：`Assets/Art/UI/AppIcon.png` 存在且 Standalone Application 的图标槽位全部已赋值。
5. 平台支持：`BuildPipeline.IsBuildTargetSupported(Standalone, StandaloneWindows64)` 为真（已安装 Windows Build Support）。
6. 每次构建开始前都会记录一行完整配置日志，形如：
   `[BuildScript] 构建配置：配置=Release, 目标=StandaloneWindows64, 后端=Mono2x, 剥离=Disabled, 应用=UndeadSurvivor/UndeadSurvivor v1.0, 默认窗口=1600×900 (Windowed, resizable=True), Development=False`
   以及场景顺序与输出路径。

**其它保证**

- **清理旧产物**：构建前删除当前配置的 `Windows/` 目录再重建，避免上一次的残留文件混进新包（Release 与 Development 互不影响）。
- **结果判定**：`BuildPipeline.BuildPlayer` 返回的 `BuildReport.summary.result == BuildResult.Succeeded` 才算成功；失败时输出 result/errors/warnings 并抛异常（菜单弹窗提示）。
- **压缩（仅 Release）**：成功后遍历 `Build/Release/Windows/`，用 `ZipArchive` 生成 `Build/Release/UndeadSurvivor_Win64_v<版本>.zip`；zip 内顶层目录固定为 `UndeadSurvivor/`；自动跳过路径含 `_DoNotShip` 的调试信息文件（实测打包 163 个文件，跳过 0 个；存在 `UndeadSurvivor_BurstDebugInformation_DoNotShip/` 等名称含 `_DoNotShip` 的调试信息时会自动排除；20 个音效 WAV 作为 AudioClip 资源打包进 `UndeadSurvivor_Data`，不单独出现在 zip 文件列表中）。构建目录本身保留该 Unity 自动生成的调试目录，正式分发前可手动删除（zip 已排除）。
- 幂等推荐设置：`ApplyRecommendedSettings()` 只在值不同时修改并保存资产，不会每次构建弄脏工程；当前工程设置已经对齐。

## 7. 发布目录结构

```text
Build/
├── Development/
│   └── Windows/                          ← 开发调试版（可直接运行）
│       ├── UndeadSurvivor.exe
│       ├── UndeadSurvivor_Data/          ← 打包进构建的场景/资源/SO/脚本（level0, level1, sharedassets*, Managed/…）
│       ├── MonoBleedingEdge/             ← Mono 运行时
│       ├── UnityPlayer.dll               ← Unity 运行时（约 30 MB）
│       ├── UnityCrashHandler64.exe
│       └── UndeadSurvivor_BurstDebugInformation_DoNotShip/  ← Unity 生成的调试信息，不随 zip 发布
└── Release/
    ├── Windows/                          ← 正式版可执行目录（完整保留）
    │   ├── UndeadSurvivor.exe
    │   ├── UndeadSurvivor_Data/
    │   ├── MonoBleedingEdge/
    │   ├── UnityPlayer.dll
    │   ├── UnityCrashHandler64.exe
    │   └── UndeadSurvivor_BurstDebugInformation_DoNotShip/
    └── UndeadSurvivor_Win64_v1.1.zip     ← 发布用压缩包（27.9 MB，解压后顶层为 UndeadSurvivor/）
```

**重要：不能只把 `.exe` 发给别人。** 必须整体保留/分发整个 `Windows/` 目录或 zip —— `UndeadSurvivor_Data/` 里是场景、资源与配置，`UnityPlayer.dll` 是运行时；单独 exe 无法启动。

zip 内结构（解压即得可直接运行的目录）：

```text
UndeadSurvivor/
├── UndeadSurvivor.exe
├── UnityCrashHandler64.exe
├── UnityPlayer.dll
├── UndeadSurvivor_Data/...
└── MonoBleedingEdge/...
```

验证 zip：162 个条目、顶层仅 `UndeadSurvivor/`、包含 `UndeadSurvivor.exe` 与 `UndeadSurvivor_Data/`、不含 `_DoNotShip`，Python `zipfile.testzip()` 返回 `None`（CRC 全部通过）。

## 8. 发布测试（无 Unity 编辑器环境）

### 8.1 内置独立自检（`ReleaseSmokeRunner`）

`Assets/Scripts/Utilities/ReleaseSmokeRunner.cs` 通过 `[RuntimeInitializeOnLoadMethod]` 监听命令行参数 `-smokeTest`，只有带该参数时才启动，**正常游玩零影响**。它直接在独立 `.exe` 中运行（`Application.isEditor == false`），逐项检查并把 `[PASS]/[FAIL]` 写入报告，全部通过退出码 0，否则 1（带 45 秒看门狗，异常/超时也会写报告退出）。

```bash
# Release 构建独立冒烟（不经过 Unity 编辑器）
"Build/Release/Windows/UndeadSurvivor.exe" \
  -smokeTest \
  -smokeReport "<项目目录>/Build/Release/smoke_report.txt" \
  -logFile "<项目目录>/Build/Release/player_release.log" \
  -screen-fullscreen 0 -screen-width 960 -screen-height 540
echo $?   # 0 = 全部通过
```

自检覆盖（共 58 项）：运行环境为独立构建（非编辑器）→ 启动场景为 MainMenu → 主菜单控制器/标题 Sprite/开始与退出/无尽模式按钮、主菜单 `AudioManager`/`AudioLibrary`、`WindowModeController`、Canvas `Expand` 自适应 → 加载 Game 场景 → GameManager 状态 Playing、本局模式=普通（GameSession 传递）、ModeProgressionManager 就绪、PoolManager/TreasureManager 实例 → `AudioManager` 与 28 条音效映射、`GameSfxListener`、`WindowModeController`、Game Canvas `Expand` 自适应、28 种音效片段全部可解析并成功播放（`UiClick` 计数 +1）→ 玩家对象、100/100 生命、精灵与 URP 材质、Animator 与动画片段、武器背包（`WeaponDefinition` SO：Pistol 10 发 / 备弹 80）、玩家冲刺/近战/手持武器贴图组件、经济/经验/增幅组件 → UIManager 与面板引用、商店目录（`ShopCatalog` SO）6 件商品、含治疗商品 → 等待首波敌人生成（波次 + 对象池 + 刷怪）、波次为第 1 波、普通模式终局波次=10、玩法事件驱动音效（首波 `WaveStart`）、敌人精灵/Animator/`EnemyDefinition` 属性（HP 30）、场景所有激活 `SpriteRenderer` 无丢失 Sprite → 暂停（`timeScale=0`）与恢复 → 升级（加经验→LevelUp 暂停→3 个候选→面板显示且 3 张卡→选择后恢复 Playing）→ 商店（Resting→Shopping、面板 6 行、购买弹药扣款 40→32、关闭回 Resting）→ 宝箱（`ClaimFree` 免费且金币不变、Treasure 状态与 `TreasurePanel` 显隐、回 Resting/Playing）→ 玩家受伤致死进入 GameOver（`timeScale=0`、`GameOverPanel` 显示）。

**本次实测（2026-12-28，v1.1）**

| 构建 | 命令 | 退出码 | 报告 |
| --- | --- | --- | --- |
| Release | 上述命令，直接运行 `Build/Release/Windows/UndeadSurvivor.exe` | **0** | `ReleaseSmoke: PASSED  passed=58 failed=0`（`Build/Release/smoke_report.txt`，含 6 项阶段十新增断言） |
| Development | 同参数运行 `Build/Development/Windows/UndeadSurvivor.exe` | **0** | `ReleaseSmoke: PASSED  passed=58 failed=0` |

两次运行的 `Player.log` 中均无 `Exception` / `NullReference` / 资源缺失错误。阶段十新增的 6 项断言：主菜单无尽模式按钮、本局模式=普通、`ModeProgressionManager` 就绪、玩家冲刺/近战/手持武器贴图、商店含治疗商品、普通模式终局波次=10。

> 音频与存档：音频系统已实现并在自检中自动验证（`AudioLibrary` 28 条映射、28 个 `AudioClip` 在发布包内可解析、`AudioManager.Play` 成功且计数递增、首波 `WaveStart` 由事件驱动播放）；实际听感由 8.2 人工验收覆盖。本项目**未实现**存档/最高分，因此「存档正常」在自检中标记为 N/A，不属于失败项；若后续接入存档，可在 `ReleaseSmokeRunner.RunChecks` 中追加对应断言。

### 8.2 人工发布验收清单（在非工程目录验证 zip）

1. 把 `Build/Release/UndeadSurvivor_Win64_v1.1.zip` 复制到**工程外**的任意目录（例如桌面临时文件夹）并解压，得到 `UndeadSurvivor/` 文件夹（确认不依赖工程里的 `Assets/`、`Library/`）。主菜单应出现「开始游戏」与「无尽模式 · 无限成长」两个按钮。
2. 双击 `UndeadSurvivor/UndeadSurvivor.exe`：默认以 **1600×900 普通窗口**（带标题栏，可拖动边框缩放/点最大化/还原）启动，出现主菜单（像素标题、开始游戏/退出游戏按钮、底部含 `F11 全屏` 的最终操作提示），无黑屏/报错弹窗；首次启动若被 Windows SmartScreen 拦截，点「更多信息 → 仍要运行」。
3. **窗口自适应**：点标题栏「还原」，把窗口任意拉窄/压低，确认主菜单标题/按钮/底部提示不被裁切；进入游戏后再重复一次，确认中央面板（升级/商店/暂停/结束）与 HUD 都随窗口缩放且完整可见；按 `F11` 切无边框全屏、再按一次恢复窗口并回到之前的窗口尺寸；点标题栏最大化正常。
4. 点「开始游戏」（或「无尽模式」）：进入地图，1 秒后敌人从四周边缘出现；WASD 移动、鼠标瞄准、左键射击、右键/F 近战、双击方向键无敌冲刺、R 换弹、Q / 1-3 切枪；手持枪械贴图随瞄准翻转；受伤闪红、击杀掉落金币/经验/弹药并可自动拾取。
5. **音效**：主菜单开始/无尽/退出按钮有点击音；进入游戏后开火（Pistol/Rifle/Shotgun 音色不同）、换弹、空仓扣扳机、子弹命中与击杀、玩家受伤/死亡、拾取金币/经验/弹药、升级三选一、购买成功/失败/已拥有、波次开始/结束、宝箱掉落/打开、暂停/继续/重开/商店开关与购买/领取奖励均能听到对应提示音；暂停界面点按钮仍有音效。
6. 清空第 1 波进入休整：场上剩余掉落物自动吸附到角色、生命回复（8% 最大生命）；按 `B` 或点按钮开商店（6 行，含急救药箱），购买步枪/弹药/增幅/回血生效，金币不足时提示失败；关闭商店回到休整。
7. 升到 2 级：游戏暂停并出现 3 张不重复增幅卡，点击后生效并恢复；打到第 2 波确认复用过的敌人可正常被击杀。
8. 第 5 波特殊宝箱（可选长测）：最后一只敌人掉宝箱，走近拾取 → 奖励面板 →「领取奖励」只出现一条提示、金币不变、效果生效。
9. `Esc` 暂停/继续；普通模式打到第 10 波清完应显示「胜利」结算；被敌人击杀后显示「游戏结束」与坚持波次；「重新开始」回到初始状态（金币 40、Lv1、仅手枪）、「返回主菜单」回到主菜单；退出按钮可正常关闭进程。
10. 已知未实现项（非缺陷）：存档/最高分、设置菜单（音量/键位）、背景音乐（仅有 28 个占位提示音效）、额外怪物种类（当前 4 种，精英/Boss 仍为占位）。

### 8.3 自动化的覆盖边界

- 8.1 的独立自检不模拟真实鼠标/键盘点击（`PlayerInputReader` 读取真实输入），因此键鼠手感、窗口拖拽/最大化的实际观感、音效听感、完整一局到第 5 波宝箱实际掉落等由 **PlayMode 测试（42 项）+ 上述人工清单** 共同覆盖。
- 完整的系统级测试（状态机、波次循环、掉落、商店边界、宝箱防重、UI 面板等）见 `Docs/06_测试报告.md`；阶段十新玩法（双模式、回血、近战、冲刺、敌人技能、自动吸附、刷怪优化）主要靠人工清单与发布自检覆盖，键鼠手感与平衡性不做自动化断言；本节的独立自检专门回答「打成 exe 之后在无编辑器环境还能不能跑」。

## 9. 体积与优化建议

- **Release vs Development**：Development 包含调试符号与开发功能，实测 101.5 MB vs 75.6 MB；发布请用 Release。
- **IL2CPP**：需要 Unity Hub 安装 IL2CPP 模块 + 本机 C++ 工具链，构建更慢、配置更复杂；当前用 Mono 足够学习/小型发布。如改用 IL2CPP：安装模块后把 `BuildScript.ApplyRecommendedSettings` 中的 `ScriptingImplementation.Mono2x` 改为 `IL2CPP`，并在 `ValidateConfiguration` 中相应检查即可。
- **Managed Stripping**：`Disabled` 最稳妥；改为 `Low/Medium` 可略微减小托管程序集并降低启动开销，但需回归验证（本项目用到 `Enum.GetValues` 等反射，裁剪需谨慎）。
- **压缩方式说明**：Unity 对 Player 构建本身没有 `LZ4/LZ4HC` 选项（那是 `AssetBundle` / Addressables / Unity 6 内容管线的压缩算法）；本项目未用 AssetBundle，分发包用通用 zip（Deflate）压缩即可。
- **依赖包**：`Packages/manifest.json` 中 `cinemachine`、`timeline`、`visualscripting`、`collab-proxy` 等当前未使用，可在确认不影响工程后移除来缩短导入与构建时间（非必需，属可选优化）。

## 10. 其它平台（未作为当前交付目标）

| 平台 | 产物形态 | 前置条件 | 说明 |
| --- | --- | --- | --- |
| Windows x86_64 | `.exe` 目录 | 已有（Windows Build Support Mono） | **当前交付目标**，已构建并验收 |
| WebGL | `index.html` + `Build/` + `TemplateData/` | 需安装 WebGL Build Support 模块 | 产物像前端静态站点一样放 Nginx/GitHub Pages；当前本机未安装该模块，未验证；旧 Input 与 URP 在该平台可用但体积/内存需注意 |
| Android | `.apk` / `.aab` | 需 Android Build Support（SDK/NDK/JDK） | 需要触屏虚拟摇杆/按钮（当前仅键鼠输入），未适配 |
| macOS / Linux | `.app` / 可执行目录 | 对应 Build Support；macOS 签名最好在 macOS 上构建 | 未验证 |

## 11. 延伸学习：三个概念对照本项目

- **Build Pipeline（构建管线）**：Unity 把「编辑器中的工程」转换成「平台可执行程序」的流水线——编译 C# 用户程序集与引擎代码、序列化并打包场景/资源/SO/着色器、合并生成 `_Data` 目录、复制对应平台的 Player 运行时。在本项目中体现为 `BuildScript.BuildWindowsInternal` 的全过程：配置检查 → `BuildPipeline.BuildPlayer` → 读取 `BuildReport`（result/size/time）→ 后处理 zip。调试时看 `Logs/build_release.log`（Editor 端）与 `Build/Release/player_release.log`（Player 端）。
- **Asset Serialization（资源序列化）**：场景（`Game.unity`）、Prefab、ScriptableObject（`WeaponDefinition`、`EnemyDefinition`、`WaveConfig`…）在编辑器中都是序列化数据；`.meta` 保存 GUID，场景/Prefab/资产之间通过 GUID + fileID 引用。构建时 Unity 把这些资产转换成 Player 能加载的二进制（`_Data/level0`、`sharedassets*.assets` 等）；因此「资产引用丢失（Missing Script / 图标变白 / SO 为空）」既可能是代码问题，也可能是序列化/GUID 问题——本项目阶段七踩过的「SO 必须一类一文件」正是序列化绑定规则的直接后果。GUID 与 `.meta` 必须随资源一起提交 Git。
- **Platform Compatibility（平台兼容性）**：同一工程面向不同平台时，脚本后端（Mono / IL2CPP）、输入方式、分辨率与全屏、图形 API（Windows 用 Direct3D11，WebGL 用 WebGL2）、资源压缩格式、权限与商店要求都不同。本项目目前只面向 Windows 桌面，用旧 Input Manager、Mono 后端、默认 1600×900 可缩放窗口（带标题栏、可最大化 + `F11` 全屏，`CanvasScaler` Expand 自适应）；若要扩展到 Android/WebGL，需分别处理输入（虚拟摇杆）、构建模块与 UI 适配。

官方文档：
- Unity Build Settings：https://docs.unity3d.com/Manual/BuildSettings.html
- Unity Build Profiles：https://docs.unity3d.com/Manual/build-profiles.html
- Unity BuildPipeline API：https://docs.unity3d.com/ScriptReference/BuildPipeline.html

## 12. 常见问题

| 问题 | 原因与解决 |
| --- | --- |
| 只拷 `UndeadSurvivor.exe` 到别的电脑打不开 | 缺少 `_Data/`、`UnityPlayer.dll` 等；必须分发整个 `Windows/` 目录或 zip |
| 找不到「Build Profiles」 | 2022.3 里是 `File → Build Settings`；本项目的 Development/Release 由 `Tools/Build/` 菜单或 `BuildScript` 提供（等价于 Build Profiles 的两套配置） |
| 构建失败提示配置检查未通过 | 看日志 `[BuildScript]` 行：常见为 Build Settings 场景顺序不是 MainMenu 开头、`AppIcon.png` 丢失、或未改回推荐设置；执行 `Tools/Build/应用推荐构建设置` 后重试 |
| PowerShell 里 `& Unity.exe ...` 马上返回、构建没开始或报 Package Manager 启动失败 | `Unity.exe` 是 GUI 程序，`&` 不等待；用 `Start-Process -Wait -PassThru` 或直接使用 `scripts/build-win64.ps1` |
| 构建日志里出现 `UndeadSurvivor_BurstDebugInformation_DoNotShip` | Unity / Burst 自动生成的调试信息目录；已从 Release zip 中排除，构建目录里可手动删除 |
| `Build/` 下的内容被 Git 忽略了吗 | 是（`.gitignore` 的 `[Bb]uild/`、`*.exe` 等），不要把构建产物提交仓库；发版用 zip |
| exe 首次运行被 SmartScreen 拦截 | 未签名的独立 exe 正常提示：更多信息 → 仍要运行；正式对外分发可考虑代码签名 |
| 图标没有生效 | 确认 `Assets/Art/UI/AppIcon.png` 存在且执行过 `Tools/Build/应用推荐构建设置`，再重新构建；ProjectSettings 中 `m_BuildTargetIcons` 应有 8 个槽位引用该资产 |
| 窗口不能拖动缩放 / 标题栏没有最大化按钮 / 默认不是大窗口 | 检查 `ProjectSettings/ProjectSettings.asset`：`resizableWindow: 1`、`fullscreenMode: 3`（Windowed）、`defaultScreenWidth/Height: 1600/900`、`allowFullscreenSwitch: 1`；重新执行 `Tools/Build/应用推荐构建设置` 或运行构建脚本会自动对齐并校验（日志 `[BuildScript] ... 默认窗口=1600×900 (Windowed, resizable=True)`） |
| 窗口缩放后界面被裁切/太小 | 两场景 `CanvasScaler` 应为 `ScaleWithScreenSize` + `Expand`、参考分辨率 1920×1080（`Stage7Setup`/`Stage9Setup` 或 `ReleaseSmokeRunner` 自检）；最小字号已在阶段九上调，最大化或 `F11` 全屏即可放大；极端窄窗口可按 `F11` 全屏。若上次以命令行 `-screen-width 960 -screen-height 540` 启动过（Unity 会写入注册表记住窗口模式/尺寸），`WindowModeController.Start` 检测到窗口 < 1280×720 会自动恢复为 1600×900 窗口（按显示器 90% 收敛）；之后点标题栏最大化/F11 即可 |
| 没有声音 | ① 场景需有 `AudioManager` + `AudioLibrary` 引用（主菜单与 Game 各一个，重跑 `Tools/Stage9/Setup Audio & Window`）；② 主相机需有 `AudioListener`；③ 系统/Unity 未静音，`AudioManager.masterVolume > 0`；④ `Assets/Audio/sfx_*.wav` 缺失时先运行 `python scripts/generate_sfx.py`；⑤ 可在编辑器 Console 搜索 `[Audio]`（当前无音频错误日志，若静音设备下 `PlayOneShot` 会被系统忽略） |
| 想替换占位音效 | 直接用同名 WAV 覆盖 `Assets/Audio/sfx_*.wav`（保留 `.meta` 即保留 GUID，`AudioLibrary` 引用不丢）；或修改 `scripts/generate_sfx.py` 参数后重新运行脚本，再执行 `Tools/Stage9/Setup Audio & Window` 重新绑定；单个音效音量在 `AudioLibrary.asset` 对应条目 `volume` 调整 |
| 改了版本号 zip 名字没变 | zip 名取 `PlayerSettings.bundleVersion`；重新执行构建即可（旧 zip 会被同名覆盖，若版本变化会留下旧版本 zip，可手动清理） |

## 13. 发布前检查清单

- [ ] `Tools/Build/应用推荐构建设置` 已执行或构建日志中配置行符合预期（应用名/版本/默认窗口=1600×900 Windowed、resizable=True/后端/图标）。
- [ ] Build Settings 场景顺序为 `MainMenu` → `Game`（均启用）。
- [ ] 版本号已按发布需要更新（`bundleVersion`）。
- [ ] EditMode 85/85、PlayMode 42/42 通过（`Docs/06_测试报告.md`）。
- [ ] `powershell -ExecutionPolicy Bypass -File scripts\build-win64.ps1 -Configuration All` 成功。
- [ ] Release 独立自检通过：`UndeadSurvivor.exe -smokeTest -smokeReport ...` 退出码 0、`failed=0`。
- [ ] 将 `Build/Release/UndeadSurvivor_Win64_v<版本>.zip` 解压到工程外目录，按 8.2 人工清单点一遍主菜单→窗口缩放/最大化/F11→游戏→音效→暂停→升级→商店→死亡→重开。
- [ ] zip 内仅顶层目录 `UndeadSurvivor/`，无 `_DoNotShip`，大小正常（本次 28.0 MB / 163 文件）。
- [ ] 不提交 `Build/` 与任何构建产物到 Git。
