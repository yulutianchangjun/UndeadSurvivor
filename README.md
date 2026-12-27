# Undead Survivor（Unity 2D 波次生存射击 · 工程架构学习项目）

一个完整可运行的 Unity 2D 俯视角波次生存射击游戏：扮演农夫，在怪物从地图四周不断涌来的地图上生存，击杀敌人获得金币与经验，在休整期进商店购买枪械、弹药与增幅，每 5 波触发一次特殊宝箱奖励。

它同时是一套**为学习游戏工程架构而设计**的参考项目：分层清晰、组件化、事件驱动、状态机、ScriptableObject 数据驱动、策略模式、对象池，并配有 127 项自动化测试、58 项发布包独立自检与完整中文文档。

## 快速开始

| 项目 | 说明 |
| --- | --- |
| Unity 版本 | `2022.3.22f1`（URP `14.0.10` + 2D Renderer，旧 Input Manager） |
| 运行 | 用 Unity 打开本目录 → 打开 `Assets/Scenes/MainMenu.unity` → Play → 点「开始游戏」 |
| 也可直接运行 | 打开 `Assets/Scenes/Game.unity` → Play（首波 1 秒后开始） |
| 测试 | `Window → General → Test Runner`：EditMode 85 / 85、PlayMode 42 / 42 通过（命令行见 `Docs/06_测试报告.md`） |
| 构建发布 | `scripts/build-win64.ps1`（或编辑器菜单 `Tools/Build/...`）→ `Build/Release/Windows/` + `Build/Release/UndeadSurvivor_Win64_v1.1.zip`（Release 独立自检 58/58 通过；详见 `BuildAndRelease.md`） |

**操作**：`WASD` 移动 · 鼠标瞄准 · 左键射击 · 右键 / `F` 近战 · 双击方向键无敌闪避冲刺 · `R` 换弹 · `Q` / `1 2 3` 切枪 · `B` 商店（仅休整期）· `F11` 全屏 · `Esc` 暂停。

**窗口**：默认以 1600×900 普通窗口启动（带标题栏，可自由拖动边框缩放、点最大化/还原）；`F11` 在无边框全屏与窗口间切换（`Alt+Enter` 原生支持）。UI 使用 `CanvasScaler(ScaleWithScreenSize + Expand)` 自动适配任意窗口比例，面板不会被裁切。

**音效**：28 种程序合成的占位 8-bit 音效（`Assets/Audio/sfx_*.wav`，可由 `scripts/generate_sfx.py` 重新生成或同名替换），由 `GameSfxListener` 订阅玩法事件触发 `AudioManager` 播放。

更详细的运行、操作、界面、调参、打包与常见问题见 **`Docs/04_游戏运行说明.md`**；构建、打包、发布验收与常见问题见 **`BuildAndRelease.md`**（根目录）。

## 游戏内容一览

- **模式**：主菜单选「开始游戏」（普通模式，10 波通关胜利）或「无尽模式 · 无限成长」（怪物与主角都不封顶成长，直到死亡）；模式经 `GameSession` 跨场景传递，局内固定。
- **波次**：每波数量 10 / 15 / 20 / 25 / 30，第 6 波起每波 +5；首波延迟 1s、间隔 0.6s、休整 8s；敌人属性按波次成长（生命 +12%/波、伤害 +8%/波、移速 +3%/波，普通模式移速封顶 +50%，无尽模式不封顶）；每波结束自动吸附场上掉落物、回复 8% 最大生命（最低 3）。
- **敌人**：从地图矩形四周边缘最远点采样生成（不再贴脸刷怪），追击并攻击玩家；4 种 `EnemyDefinition`：Basic（HP 30）、迅捷猎犬（HP 22 / 移速 3.1 / 冲刺突进）、毒囊喷吐者（HP 28 / 远程敌弹）、重甲巨怪（HP 90 / 震地重击）。3 个技能是 `EnemySkillDefinition` 子类资产（Charge / Ranged / Slam），由 `EnemySkillRunner` 统一管冷却与前摇，新增技能无需改 `EnemyController`。
- **武器**：`Pistol`（单发）、`Rifle`（三连发、穿透 1）、`Shotgun`（5 发 / 32° 扇形）；初始仅手枪，其余在商店购买；`WeaponVisual` 把手持枪械贴图挂在玩家手上并随瞄准翻转。弹匣/备弹/换弹/冷却独立运行时状态；另有不耗弹的近战「干草叉」（右键 / `F`，18 伤害 / 1.9 距离 / 0.55s 冷却 + 击退），弹尽也有反制手段。
- **成长**：击杀掉落金币 / 经验 / 弹药；升级（经验曲线 20 + 15×(等级-1)）暂停并三选一增幅；9 种可叠层增幅（生命、伤害、射速、移速、装填、弹匣、暴击率、暴伤、经验）。无尽模式每清空一波由 `ModeProgressionManager` 叠加永久成长（生命 +12、伤害 +6%、射速 +3%、移速 +2%，增幅叠层亦不封顶）。
- **操作趣味**：`DoubleTapDetector` 检测双击方向键（0.28s 窗口）触发 `PlayerDash` 无敌闪避冲刺；每波结束 `DropManager.AutoCollectAllPickups()` 自动吸附掉落物；刷怪改为「离玩家最远的采样点」，不再突然出现在身边。
- **商店**：仅休整期可打开（`B`）；6 件商品：连发步枪 45、霰弹枪 60、备用弹药 ×15（8）、火力强化 40、体质强化 30、急救药箱 25（回复 40 生命，`HealShopItem`）。
- **特殊宝箱**：每 5 波由最后一只死亡敌人掉落；拾取后暂停并随机抽 1 件可领取的商店商品（过滤已拥有/已满层/备满弹药），免费领取，不可重复。
- **流程**：主菜单与游戏双场景；暂停、升级、商店、宝箱、游戏结束（普通模式通关显示「胜利」）面板齐全；重开重置全部数值。

## 架构一览

```text
Assets/Scripts/  (命名空间 UndeadSurvivor.* ，程序集 UndeadSurvivor.Runtime)
├── Core/          GameManager、GameState、GameStateRules、GameEvents、DamageInfo、IDamageable、GameMode、GameSession
├── Characters/
│   ├── Base/      CharacterHealth、CharacterStateController、CharacterAnimation、
│   │              CharacterStats + StatModifier/StatCalculator/PlayerConfig
│   └── Player/    PlayerInputReader、PlayerController、DoubleTapDetector、PlayerDash
├── Enemies/       EnemyDefinition、EnemyStats、EnemyMovement、EnemyAttack、EnemyHealth、EnemyController、
│                  EnemySkillDefinition/Context/Runner + Charge/Ranged/Slam 三个策略子类
├── Combat/        WeaponDefinition、WeaponInstance、WeaponInventory、WeaponController、WeaponVisual、
│                  IFireStrategy/FireContext、FireStrategies（Single/Spread/Burst + Factory）、Projectile、
│                  MeleeDefinition/MeleeController
├── Waves/         WaveConfig、WaveScalingConfig、WaveManager、GameModeConfig、ModeProgressionManager
├── Spawning/      SpawnManager、SpawnPointProvider
├── Drops/         DropTable、DropManager、Pickup、PlayerPickupCollector
├── Economy/       Wallet、PurchaseResult        Shop/   ShopCatalog、ShopItemDefinition、ShopManager、4 个商品子类
├── Upgrades/      UpgradeDefinition、UpgradePoolConfig、UpgradeManager    Experience/  ExperienceManager、LevelCurveConfig
├── Pooling/       PooledObject、PoolManager     Treasure/  TreasureManager
├── Audio/         SfxId、AudioLibrary、AudioManager、GameSfxListener
├── UI/            UIManager、HudView、LevelUpPanel、ShopPanel、TreasurePanel、PausePanel、GameOverPanel…
└── Utilities/     CameraFollow、WindowModeController、ReleaseSmokeRunner（发布自检）
```

依赖方向：`Presentation(UI) → Gameplay → Core`，Core 不引用任何玩法命名空间；跨模块通过「局部事件 / `GameEvents` 静态事件 / 场景序列化引用 / `ShopContext`」协作。详见 `Docs/01_架构设计.md` 与 `Docs/02_系统模块说明.md`。

| 架构手段 | 落地位置（举例） |
| --- | --- |
| 组件化（组合优于继承） | `CharacterHealth`、`CharacterStateController`、`CharacterAnimation` 被玩家与敌人共用 |
| 事件驱动 / 观察者 | `CharacterHealth.OnDied`、`GameManager.OnGameStateChanged`、`GameEvents.EnemyDied` |
| 状态机（相互独立） | `GameState`（全局 8 态）/ `CharacterState`（角色 6 态）/ `WavePhase`（波次 4 阶段） |
| 规则表集中管理 | `GameStateRules`（时间、输入、合法转移） |
| 数据与逻辑分离 | `WeaponDefinition` vs `WeaponInstance`；`EnemyDefinition`/`WaveScalingConfig` vs `EnemyStats`；`PlayerConfig` + 修饰器 vs `CharacterStats` |
| 策略模式 | `IFireStrategy` + `SingleShot / SpreadShot / BurstShot` + `FireStrategyFactory`；敌人技能 `EnemySkillDefinition` 子类（Charge / Ranged / Slam）由 `EnemySkillRunner` 按同一流程执行 |
| 跨场景状态隔离 | `GameSession`（静态，仅存模式选择）→ `GameManager.CurrentMode`（局内缓存），局内修改静态值不影响进行中的对局 |
| 修饰器系统 | `StatModifier`（Flat / PercentAdd / PercentMultiply）+ `ModifierContainer(sourceId)` + `StatCalculator` |
| 对象池 | `PooledObject` + `PoolManager`（6 个池：敌人、子弹、金币、经验、弹药、宝箱） |
| 商店/宝箱复用 | `ShopItemDefinition.ApplyPurchase` 一份效果；`ShopManager.TryPurchase` 扣金币，`ClaimFree` 不扣 |
| 只读 UI + 发意图 | 面板只调用 `RequestState` / `SelectUpgrade` / `TryPurchase` / `ClaimPendingReward` |
| 事件驱动表现层（音效） | 玩法只广播事件 → `GameSfxListener` 映射为 `SfxId` → `AudioManager` 播放 `AudioLibrary` 片段（无 `AudioManager` 时安全空操作） |
| 数据驱动音效 | `SfxId` 枚举 + `AudioLibrary`（SO：片段/条目音量）；`WeaponDefinition.fireSfx` 每把枪自选开火音色 |
| 窗口/UI 自适应 | 可缩放窗口 + `CanvasScaler(ScaleWithScreenSize + Expand)`；`WindowModeController` 管 `F11` 全屏与窗口尺寸记忆 |

## 目录结构

```text
Reference Project/
├── Assets/
│   ├── Art/              角色、敌人、武器道具、UI、地块图集 + 子弹占位图 + 应用图标 + Tile 资产
│   ├── Audio/            28 个程序合成占位音效（sfx_*.wav）
│   ├── Animations/       Player（Stand/Move/Death + Player.controller）、Enemies（Basic + Runner/Spitter/Brute 各 Run/Death/Hit 与独立 controller）
│   ├── Prefabs/          Characters/Player、Enemies/Enemy_Basic、Projectiles/Bullet、Drops/Pickup_*、UI/UpgradeCard & ShopItemRow
│   ├── Scenes/           MainMenu.unity、Game.unity
│   ├── ScriptableObjects/ Characters、Enemies、Weapons、Drops、Waves、Experience、Upgrades、Shop、Audio（AudioLibrary）
│   ├── Scripts/          92 个运行时脚本（分层如上，含阶段十模式/近战/冲刺/技能与 Audio/、WindowModeController、ReleaseSmokeRunner）
│   ├── Settings/         URP_2D_Pipeline / URP_2D_Renderer / Sprite_Lit.mat
│   ├── Editor/           Stage2Setup ~ Stage7Setup、Stage9Setup、Stage10Setup（按阶段重建资产/场景/音效/玩法）+ BuildScript（一键构建/打包/校验）
│   └── Tests/            EditMode（4 类 85 项）、PlayMode（9 类 42 项）
├── Docs/                 设计与使用文档（见下）
├── scripts/              build-win64.ps1（PowerShell 构建脚本）、build-win64.sh（Git Bash 版）、generate_sfx.py（占位音效合成）
├── Build/                构建产物（自动生成，已被 .gitignore 忽略）
├── BuildAndRelease.md    构建与发布说明（开发版/正式版配置、产物、发布测试、验收清单）
├── ProjectSettings/      工程设置（URP、Build Settings 含两场景、旧 Input Both）
├── Packages/             manifest / lock
└── .gitignore / .gitattributes / README.md
```

> 构建产物示例：`Build/Release/Windows/UndeadSurvivor.exe`（完整目录，不能只发 exe）与 `Build/Release/UndeadSurvivor_Win64_v1.1.zip`（约 28.0 MB / 163 个文件，含 28 个音效打包进资源）；`Build/` 不纳入 Git。

## 文档索引（`Docs/`）

| 文档 | 内容 |
| --- | --- |
| `01_架构设计.md` | 最初的架构方案：分层、10 张 Mermaid 图、关键决策、扩展指南、阶段计划与逐阶段实现偏差记录（阶段八补充在文末） |
| `02_系统模块说明.md` | 按模块讲清每个类职责、事件订阅表、关键调用链、配置/场景/预制体清单、已知边界 |
| `03_核心类职责说明.md` | 逐文件/逐类职责速查（92 个运行时脚本 + 9 个编辑器脚本 + 测试 + 枚举索引） |
| `04_游戏运行说明.md` | 环境、运行入口、操作、界面、玩法流程、数值速查、快速验证技巧、测试命令、打包、FAQ、限制 |
| `05_美术资源切片与动画配置说明.md` | 6 张图的导入设置、全部切片坐标/尺寸、用途映射、动画片段与 Animator 配置、新增素材流程 |
| `06_测试报告.md` | 测试汇总（127 项通过）、各类覆盖、原始 25 项需求验证对照、缺陷与修复记录、手动验证清单、覆盖边界 |
| `Unity 游戏架构学习指南.md` | **推荐先读**：按源码阅读顺序讲清「为什么这样设计」、Java→Unity 对照、各组件的取舍、真实踩坑、扩展步骤、自检题 |
| `00_Git使用说明.md` | Unity 工程 Git 忽略规则、常用命令、远程推送、场景冲突、为何不用 LFS |
| `阶段进度.md` | 阶段一至十（含窗口自适应、音效、双模式与新玩法）的交付清单、每阶段测试结果与手动验证步骤 |
| **`BuildAndRelease.md`**（根目录） | 构建与发布规范：Development / Release 两套配置、`BuildScript` 检查与打包流程、PowerShell / Bash / CLI 命令、发布目录与 zip 规范、无编辑器发布自检（58 项）、验收清单、体积优化、平台差异与延伸概念 |

## 测试与验证

- 最近一次批处理运行：**EditMode 85/85、PlayMode 42/42 全部通过**（总计 127）。
- 自动化覆盖：状态规则、属性公式、波次数量/特殊波/权重/成长、武器运行时、对象池复用与压力、武器开火/换弹/切枪/策略、子弹命中穿透、波次完整循环与休整、掉落拾取入账、升级暂停与连续升级、商店全流程与失败原因、特殊波宝箱与防重复/过滤、真实 `Game` 场景面板/HUD、主菜单场景、场景卸载清理静态事件/实例/时间流速、池化敌人复用碰撞体、音效库 20 条映射与播放/静音、事件→音效映射（受伤/开火/换弹/购买/升级/敌人受击死亡）、两场景 Canvas Expand 配置与音频/窗口接线。
- 需要人工确认的部分（真实键鼠输入手感、界面观感、平衡性）见 `06_测试报告.md` 第 6 节手动清单。
- 发布包独立自检（`ReleaseSmokeRunner`，不经过 Unity 编辑器）：v1.1 的 Release 与 Development 独立 exe 各 **58/58 PASS，退出码 0**（含 28 种音效可解析播放、双模式入口/终局波次、近战/冲刺/武器贴图、治疗商品、每波回血与无尽成长组件）；命令与覆盖项见 `BuildAndRelease.md` 第 8 节。

## Git

仓库已初始化（默认分支 `main`），`.gitignore` 忽略 `Library/`、`Temp/`、`Logs/`、`UserSettings/`、IDE 工程文件等；`Assets/**/*.meta`、`Packages/`、`ProjectSettings/`、`Docs/` 随仓库提交。日常操作与远程推送见 `Docs/00_Git使用说明.md`。

## 占位与已知限制

- 已配置 4 种敌人（Basic / Runner / Spitter / Brute）与 3 个技能资产；精英与 Boss 仍用「复用素材 + 缩放/色偏」占位，无独立 Boss 预制体与专属波次。
- 素材包没有子弹帧：`Bullet_Placeholder.png` 为 8×4 脚本生成占位图；增幅/商品图标复用 `Props_*` 小物件。
- UI 为纯色矩形 + 内置字体 Text 的 UGUI（主菜单标题使用 `UI_20/UI_21`），未做图集九宫格与界面动画。
- 音效为 28 个程序合成的占位 8-bit 提示音（无背景音乐；替换 `Assets/Audio/sfx_*.wav` 同名文件或改 `AudioLibrary` 即可换音色）；未实现存档/最高分、设置菜单（音量/键位）。
- `Tools/Stage2`～`Tools/Stage7`、`Tools/Stage9/Setup Audio & Window`、`Tools/Stage10/Setup Project` 用于从零重建资产/场景/音效/阶段十玩法接线（顺序：Stage7 → Stage9 → Stage10）；最终工程已包含生成结果，正常游玩/阅读无需执行。
