# Unity 游戏架构学习指南

> 这份指南按**实际源码**组织，目标不是重复 API 手册，而是回答「为什么这样分层、这样拆类、这样通信」，以及「我想加东西时改哪里」。
> 读每一节时请同时打开文中所指的 `.cs` 文件。所有类名、方法名、字段名、数值都与当前工程一致。

## 0. 推荐阅读顺序

| 顺序 | 文件（`Assets/Scripts/` 下） | 重点看什么 | 读完思考 |
| --- | --- | --- | --- |
| ① 核心规则 | `Core/GameState.cs`、`Core/GameStateRules.cs`、`Core/GameManager.cs`、`Core/GameEvents.cs`、`Core/DamageInfo.cs`、`Core/IDamageable.cs` | 状态枚举 vs 规则表；`RequestState`；事件清单 | 为什么 `GameState` 的规则不写在 `GameManager` 里？ |
| ② 角色通用件 | `Characters/Base/CharacterHealth.cs`、`CharacterState.cs`、`CharacterStateController.cs`、`CharacterAnimation.cs` | 一个角色由哪些可复用「零件」构成 | 玩家和敌人哪些代码是共用的？为什么不写一个 `Character` 基类？ |
| ③ 玩家 | `Characters/Player/PlayerInputReader.cs`、`PlayerController.cs` | 输入如何被封装成「意图」；`FixedUpdate` 与 `Update` 分工 | 暂停时玩家为什么立刻停住？ |
| ④ 属性与修饰器 | `Characters/Base/PlayerConfig.cs`、`StatType.cs`、`StatModifier.cs`、`StatCalculator.cs`、`CharacterStats.cs` | 基础值 / 修饰器 / 最终值；公式；`sourceId` | 为什么增幅不直接改 `baseMoveSpeed`？ |
| ⑤ 武器 | `Combat/Weapons/WeaponDefinition.cs`、`WeaponInstance.cs`、`IFireStrategy.cs`、`FireStrategies.cs`、`WeaponInventory.cs`、`WeaponController.cs`、`Combat/Projectiles/Projectile.cs` | 配置 / 运行时 / 策略 / 背包 / 控制器各管什么 | 如果加一种「环形弹幕」枪，要改哪几个文件？ |
| ⑥ 敌人与对象池 | `Enemies/*.cs`、`Pooling/PooledObject.cs`、`Pooling/PoolManager.cs` | 敌人出生快照、死亡回收、复用复位 | 池化对象复用时最容易漏掉什么？ |
| ⑦ 波次、生成、掉落 | `Waves/WaveConfig.cs`、`WaveScalingConfig.cs`、`WaveManager.cs`、`Spawning/*.cs`、`Drops/*.cs` | 三计数器；谁决定时间、谁决定位置；掉落表 | 为什么不能 `FindObjectsOfType<Enemy>()` 判断清场？ |
| ⑧ 经济与成长 | `Economy/*.cs`、`Experience/*.cs`、`Upgrades/*.cs`、`Shop/*.cs`、`Treasure/TreasureManager.cs` | 同一件商品的两条领取路径；升级队列 | 为什么宝箱不另建一套商品数据？ |
| ⑨ UI | `UI/UIManager.cs`、`HudView.cs`、`LevelUpPanel.cs`、`ShopPanel.cs`、`TreasurePanel.cs`、`PausePanel.cs`、`GameOverPanel.cs`、`MainMenuController.cs` | UI 如何只读 + 发意图；动态列表模板 | 为什么 UI 不直接调用 `Wallet.Add`？ |
| ⑩ 测试 | `Assets/Tests/EditMode/*.cs`、`Assets/Tests/PlayMode/*.cs` | 测试如何当「可执行规格」 | 哪些逻辑适合 EditMode，哪些必须 PlayMode？ |

---

## 1. 从 Java 到 Unity：先建立的直觉

| Java 经验 | Unity / C# 对应 | 必须注意的差异 |
| --- | --- | --- |
| 接口 | `interface`，如 `IDamageable`、`IFireStrategy` | 一致；C# 接口不能带字段 |
| 抽象类 / 继承 | `abstract class`，如 `PooledObject`、`ShopItemDefinition`（SO 抽象） | **不要照搬「实体继承树」**：Unity 的主体是 `GameObject + 组件` 组合；继承只用于真正共享实现或契约 |
| 依赖注入容器（Spring） | **Inspector 序列化引用** + 场景上下文 + 少量场景级 `Instance` | 没有容器自动装配；`[SerializeField] private` 字段由场景/Prefab 保存引用；缺失时在 `Awake` 用 `GetComponent` 或延迟解析兜底 |
| POJO / DTO | 普通 C# 类 / `struct`（`WeaponInstance`、`DamageInfo`、`PurchaseResult`、`StatModifier`） | 纯 C# 类可直接 EditMode 单测；`struct` 传值避免频繁 GC，但要明白它是拷贝 |
| 配置中心 | **`ScriptableObject` 资产**（`WeaponDefinition`、`EnemyDefinition`、`WaveConfig`…） | 是「磁盘上的共享对象」：运行时只读，写进去会污染资产；运行时状态必须另建类（`WeaponInstance`） |
| 事件监听器 | C# `event Action<...>`，如 `CharacterHealth.OnDied`；静态事件 `GameEvents.EnemyDied` | 是**同步多播委托**，不是消息队列、不是异步；订阅必须配对退订，否则持有者无法回收/被已销毁对象回调 |
| 线程 / Future | **协程** `StartCoroutine` + `yield return new WaitForSeconds(...)` | 协程仍在主线程；`WaitForSeconds` 受 `Time.timeScale` 影响；无 `await` 的并行语义 |
| JUnit | NUnit（EditMode）+ Unity Test Framework `[UnityTest]`（PlayMode） | EditMode 是纯 C#；PlayMode 是真运行时，`yield return null` 等待一帧 |
| GC 调优 | 缓存数组/复用集合/避免每帧字符串 | `Update` 中拼接字符串（如刷新 HUD）会产生每帧 GC，本项目用「缓存比较，变化才重写」 |
| 组件生命周期 | `Awake → OnEnable → Start → Update/FixedUpdate → OnDisable → OnDestroy` | **Awake 顺序不保证**；Prefab 不能序列化场景对象引用；`OnDisable` 先于 `OnDestroy` |

**最重要的心态转变**：在 Unity 里，「类」往往是一个挂在对象上的零件（`CharacterHealth`、`CharacterAnimation`…），而「对象」是 `GameObject` 上挂的一组零件的组合。架构设计的核心不是「继承关系画得漂不漂亮」，而是**每个零件职责单一、零件之间通过清晰接口/事件/序列化引用协作**。

---

## 2. 组件化架构：为什么这样拆

### 2.1 一个玩家 / 一个敌人由什么组成

`Prefabs/Characters/Player.prefab`：`SpriteRenderer` + `Animator` + `Rigidbody2D` + `CapsuleCollider2D` + 12 个脚本组件：
`PlayerInputReader`、`PlayerController`、`CharacterHealth`、`CharacterStateController`、`CharacterAnimation`、`CharacterStats`、`WeaponInventory`、`WeaponController`、`Wallet`、`ExperienceManager`、`PlayerPickupCollector`、`UpgradeManager`。

`Prefabs/Enemies/Enemy_Basic.prefab`：`SpriteRenderer` + `Animator` + `Rigidbody2D` + `CircleCollider2D(isTrigger)` + 8 个脚本组件：
`EnemyController`、`EnemyStats`、`EnemyMovement`、`EnemyAttack`、`EnemyHealth`、`CharacterHealth`、`CharacterStateController`、`CharacterAnimation`。

注意粗体部分：**生命、状态机、动画这三个零件完全复用**。项目里没有 `PlayerStateController` 和 `EnemyStateController` 两份重复代码，也没有一个 `CharacterEntity` 的深继承树。

### 2.2 为什么用组合而不是继承

假设用继承：`Character ← Player`、`Character ← Enemy`，很快会遇到问题：

- 玩家不需要「自动追击」，敌人不需要「鼠标瞄准」，但 `Character` 会越来越胖，或者出现菱形继承；
- 想测试「血量归零触发死亡事件」必须构造一个玩家或敌人；
- 换一种敌人（精英/Boss）只能再写子类，代码复制；
- 想给某个角色临时加一个「护盾」，继承体系放不进去。

组件化后：

- `CharacterHealth` 不知道自己是玩家还是敌人，只管血量与事件（`IDamageable`）；
- `CharacterStateController` 只管「当前是什么状态、能转到哪」；
- `CharacterAnimation` 只管 Animator 参数、朝向、闪红；
- 「它是玩家」由 `PlayerController` 表达，「它是敌人」由 `EnemyController` 表达；
- 新敌人 = 新 `EnemyDefinition` 资产（数值、预制体、掉落表），通常**一行代码都不用写**。

### 2.3 拆类的判断标准

读 `PlayerController` 时注意它**没有**做的事：血量在 `CharacterHealth`、状态机在 `CharacterStateController`、动画在 `CharacterAnimation`、输入在 `PlayerInputReader`、属性在 `CharacterStats`、暂停在 `GameManager`。`EnemyController` 同理：移动在 `EnemyMovement`、攻击在 `EnemyAttack`、属性在 `EnemyStats`、死亡广播在 `EnemyHealth`。

一个实用的判断：**如果这段逻辑离开这个类也能用一个名词命名，它就应该独立出去**。
`EnemyController.Update` 只做「距离判断 + 选择状态 + 调用移动/攻击」，约 250 行；`GameManager` 约 150 行；`PlayerController` 约 220 行。

---

## 3. 事件驱动与观察者模式

### 3.1 两种事件

**局部事件**（组件自身暴露，持有者订阅）：`CharacterHealth.OnHealthChanged / OnDamaged / OnDied`、`CharacterStateController.OnStateChanged`、`GameManager.OnGameStateChanged`、`WaveManager.OnWaveStarted`、`ShopManager.OnPurchaseCompleted`、`UpgradeManager.OnOffersReady`、`TreasureManager.OnRewardOffered` 等。

**全局静态事件**（`Core/GameEvents.cs`，跨模块广播）：

| 事件 | 谁发 | 谁收 | 为什么用全局 |
| --- | --- | --- | --- |
| `PlayerDied` | `PlayerController.HandleDied` | `GameManager` | `GameManager` 不应直接引用 `Player` |
| `EnemyDied(GameObject)` | `EnemyHealth.HandleDied` | `WaveManager`、`DropManager` | 敌人死亡要通知互不认识的多个系统；Core 不引用 `Enemies` 命名空间，所以载荷是 `GameObject` |
| `WaveStarted(int)` / `WaveCompleted(int)` | `WaveManager` | `UIManager`（Toast）、`GameSfxListener`（音效） | 方便外部扩展而不改 `WaveManager` |
| `TreasureRequested(Vector3)` | `WaveManager` | `TreasureManager` | 波次只管「满足条件了，位置在这」，宝箱怎么生成是 `TreasureManager` 的事 |

局部事件是 Observer 模式的标准落点：Subject（发布者）持有 `event`，Observer（订阅者）在 `OnEnable` 挂上、`OnDisable` 摘掉，双方只需要知道事件类型。

### 3.2 什么时候**不**用事件

需要**返回值、失败原因或顺序流程**的同步业务不走事件，而是方法 + 结果对象：

- `ShopManager.TryPurchase(item)` 返回 `PurchaseResult`（`Success`、`FailureReason`、`Message`）；成功或失败**之后**才广播 `OnPurchaseCompleted` 给 UI 刷新提示。
- `UpgradeManager.SelectUpgrade(index)`、`TreasureManager.ClaimPendingReward()`、`GameManager.RequestState(state)` 都是同步返回 `bool` / `PurchaseResult`。
- `Wallet.TrySpend(amount)` 返回 `bool`，余额不足不扣钱也不广播。

如果购买只用事件「通知成功」，调用方就无法知道失败原因，UI 也无从分支；事件只用于「已经发生的事实」，不用于「请求并等待结果」。

### 3.3 订阅生命周期（最容易出错的地方）

规则：**成对出现在 `OnEnable` / `OnDisable`**（按钮监听则 `Awake` / `OnDestroy`）。例如：

```csharp
private void OnEnable()
{
    health.OnDamaged += HandleDamaged;
    health.OnDied += HandleDied;
    stateController.OnStateChanged += HandleStateChanged;
}

private void OnDisable()
{
    health.OnDamaged -= HandleDamaged;
    health.OnDied -= HandleDied;
    stateController.OnStateChanged -= HandleStateChanged;
}
```

为什么静态事件要更小心：`GameEvents` 的生命周期是整个进程；订阅者若场景销毁但没退订，下次场景里的对象触发事件会调到已销毁的对象上，甚至跨场景重复计数。`StageEightFinalTests.UnloadingGameScene_ReleasesStaticEventsAndInstances_AndRestoresTimeScale` 用反射直接断言卸载后 `PlayerDied`、`EnemyDied`、`TreasureRequested` 的委托均为 `null`。

一个真实教训：`GameManager` 起初在 `OnDestroy` 里判断 `if (Instance == this) Time.timeScale = 1f;`，但 `OnDisable` 先执行且已经把 `Instance` 清空，导致「离开场景恢复时间流速」永远不会发生。正确做法是放在 `OnDisable` 的 `Instance == this` 块内（源码 `GameManager.OnDisable`）。

另一个细节：**面板订阅自身事件的机会窗口**。`LevelUpPanel` 只有在激活时（`OnEnable`）才订阅 `UpgradeManager.OnOffersReady`。`UpgradeManager.PresentNextOffers` 因此先 `manager.RequestState(GameState.LevelUp)`（`UIManager` 收到状态变化把面板 `SetActive(true)`，触发 `OnEnable` 订阅），再 `OnOffersReady?.Invoke(...)`；如果反过来，面板还没激活就收不到事件。同理，`LevelUpPanel.OnEnable` 只订阅、不在 `OnEnable` 里同时构建卡片，否则会构建两次。

### 3.4 观察者模式清单

| 主题（Subject） | 观察者（Observer） | 反应 |
| --- | --- | --- |
| `CharacterHealth` | `CharacterStateController`、`PlayerController`/`EnemyController`、`EnemyHealth`、`HudView` | 进入 `Dead`、停步并发布 `PlayerDied`/`EnemyDied`、闪红、更新生命条 |
| `GameManager` | `UIManager`、`PlayerController` | 切面板；失去输入许可时停步 |
| `ExperienceManager` | `UpgradeManager`、`HudView` | 弹升级选择；刷新经验条 |
| `WaveManager` | `UIManager` | 显示「第 N 波来袭！」Toast |
| `UpgradeManager` | `LevelUpPanel` | 重建增幅卡片 |
| `ShopManager` | `UIManager`、`ShopPanel` | Toast；刷新金币/商品行 |
| `TreasureManager` | `TreasurePanel` | 刷新奖励内容 |

---

## 4. 状态机：三个状态机，不要混在一起

### 4.1 `GameState`（全局流程）

`Core/GameState.cs`：`MainMenu`、`Playing`、`Paused`、`Resting`、`LevelUp`、`Shopping`、`GameOver`、`Treasure`。
规则在 `Core/GameStateRules.cs`（纯静态，可 EditMode 直接测）：

- 时间流动：`MainMenu`、`Playing`、`Resting` → `timeScale = 1`；其余 → `0`。
- 输入许可：仅 `Playing`、`Resting`。
- 合法转移：`MainMenu→Playing`；`Playing→Paused/LevelUp/Resting/GameOver/Treasure`；`Paused→Playing/MainMenu`；`Resting→Playing/Shopping/LevelUp/GameOver/Treasure`；`LevelUp→Playing/Resting`；`Treasure→Playing/Resting`；`Shopping→Resting`；`GameOver→Playing/MainMenu`。

只有 `GameManager.RequestState` 能改 `CurrentState`：非法转移 `Debug.LogWarning` 并返回 `false`；合法则统一设置 `Time.timeScale = GameStateRules.TimeScaleFor(newState)` 并广播 `OnGameStateChanged(previous, current)`。**加新全局状态时，只需要改枚举 + `GameStateRules` + `UIManager` 的面板映射**，不需要到各个系统里加 `if`。

```mermaid
stateDiagram-v2
    [*] --> Playing: 加载 Game 场景
    Playing --> Paused: Esc
    Paused --> Playing: Esc / 继续游戏
    Playing --> Resting: WaveManager 清场
    Resting --> Shopping: B / 商店按钮
    Shopping --> Resting: B / 关闭
    Resting --> Playing: 休整倒计时结束
    Playing --> LevelUp: 经验升级
    Resting --> LevelUp: 休整期升级
    LevelUp --> Playing: 选完（原 Playing）
    LevelUp --> Resting: 选完（原 Resting）
    Playing --> Treasure: 开宝箱
    Resting --> Treasure: 休整期开宝箱
    Treasure --> Playing: 领取（原 Playing）
    Treasure --> Resting: 领取（原 Resting）
    Playing --> GameOver: 玩家死亡
    Resting --> GameOver: 玩家死亡
    GameOver --> Playing: 重新开始（重载场景）
    Paused --> MainMenu: 返回主菜单
    GameOver --> MainMenu: 返回主菜单
```

### 4.2 `CharacterState`（单个角色）

`Idle / Move / Attack / Reload / Hurt / Dead`。`CharacterStateController` 管当前状态和合法转移：

- 相同状态直接返回 `true`，不重复广播（避免每帧刷事件）；
- `Dead` 是终态；进入 `Dead` 必须以 `CharacterHealth.IsDead == true` 为前提（防止「血量还满却进 Dead」）；
- `Idle/Move` 可到 `Attack/Reload/Hurt/Dead`；`Attack` 可回 `Idle/Move` 或到 `Reload/Hurt/Dead`；`Reload`、`Hurt` 可回 `Idle/Move` 或到 `Dead`；
- 订阅 `health.OnDied` 自动进入 `Dead`；`ResetToIdle()` 供对象池复用（静默、不广播）。

**状态机不管表现**：`PlayerController`/`EnemyController` 订阅 `OnStateChanged` 再调用 `CharacterAnimation.SetMoving/PlayDeath`。这样动画换掉不影响状态机，状态机也能脱离 Animator 测试（`CoreFlowTests.CharacterStateController_TransitionsAndDeath_WorkCorrectly`）。

### 4.3 `WavePhase`（波次内部）

`WavePhase.Waiting → Spawning → Fighting → Resting`，由 `WaveManager` 私有推进（`SetPhase`）。它和 `GameState` 是两个维度：波次处于 `Resting` 阶段时，`GameState` 可能是 `Resting`（正在休整）、`Shopping`（打开商店）、`LevelUp`（休整期升级）、`Treasure`（开箱）或 `Paused`/`GameOver`。

**为什么 `GameState` 和 `CharacterState` 必须分开**：游戏 `Paused` 时角色状态仍然是 `Move` / `Attack`，只是时间冻结不再推进；如果把角色也改成 `Paused`，恢复时还得记住原状态，纯属自找麻烦。

---

## 5. GameManager / PlayerController / EnemyController 不是上帝对象

**反例（常见写法）**：`GameManager` 里 `Update` 判断输入并移动玩家、`Instantiate` 敌人、维护子弹列表、处理商店点击、刷新 UI…… 结果任何改动都可能影响全部功能，无法单测，`GameManager` 变成 2000 行的上帝对象。

**本项目边界**：

| 类 | 只做什么 | 明确不做什么 |
| --- | --- | --- |
| `GameManager` | 持有/校验 `GameState`、设置 `timeScale`、广播状态、重开/返回主菜单/退出、响应 `PlayerDied` | 不生成敌人、不移动玩家、不处理输入、不画 UI |
| `PlayerController` | 输入→移动意图→速度、状态切换、朝向、受击闪红、死亡时发布事件 | 不管理血量数值、不实现动画、不处理武器弹药、不判断升级/商店 |
| `EnemyController` | 根据距离决定追击还是攻击，驱动状态机与动画；死亡延迟回池 | 不实现属性成长公式、不写掉落规则、不算波次、不负责子弹 |
| `WaveManager` | 何时开始波次、何时生成、生成多少、何时休整、何时宝箱 | 不决定刷怪具体位置（`SpawnManager`/`SpawnPointProvider`）、不处理掉落、不改敌人配置资产 |

判断有没有滑向上帝对象，可以看三个信号：① 类里出现大量 `if (state == ...)` 分别处理无关功能；② 依赖的 Manager 超过 3~4 个；③ 为了测一个规则必须把整个游戏场景跑起来。

---

## 6. 数据与逻辑分离：`ScriptableObject` 的正确定位

### 6.1 三种数据

| 类型 | 例子 | 存在哪 | 是否可变 |
| --- | --- | --- | --- |
| 配置（Definition/Config） | `WeaponDefinition`、`EnemyDefinition`、`PlayerConfig`、`WaveConfig`、`WaveScalingConfig`、`LevelCurveConfig`、`UpgradeDefinition`、`UpgradePoolConfig`、`DropTable`、`ShopCatalog`、`ShopItemDefinition`（及其子类） | `.asset` 文件（`Assets/ScriptableObjects/`） | 运行时**只读**，只在编辑器修改 |
| 运行时状态 | `WeaponInstance`（弹匣/备弹/冷却）、`EnemyStats`（本只怪的属性快照）、`CharacterStats`（基础值+修饰器→最终值）、`WeaponInventory`、`WaveManager` 的三计数器、`Wallet.Coins`、`ExperienceManager.Level/CurrentExperience` | 内存中的类/组件 | 运行时可变，随场景重建清零 |
| 结果/描述对象 | `DamageInfo`、`FireContext`、`StatModifier`、`PurchaseResult` | 栈上 `struct` 或短命对象 | 不可变 |

### 6.2 为什么不能把运行时状态写进 SO

`WeaponDefinition` 是所有 Pistol 共享的一份资产。如果 `AmmoInMagazine` 放进去，玩家开一枪、商店预览、测试实例都会互相影响，而且退出播放模式后资产还可能被改脏。所以：

- `WeaponInstance` 持有 `_magazineBonus`、`AmmoInMagazine`、`ReserveAmmo`、`CooldownRemaining`、`IsReloading`，构造时读取 `Definition`；
- `EnemyStats` 在出生时把「配置 × 波次成长」算成这一只怪自己的快照（`Apply(def, wave, scaling)`），不回写 `EnemyDefinition`；
- `CharacterStats` 只读 `PlayerConfig` 的基础值，增幅一律进入 `ModifierContainer`；`GetBase(StatType)` 永远返回未叠加的值。

### 6.3 踩坑：每个 `ScriptableObject` 类必须单独一个同名文件

阶段七发现 `UpgradePoolConfig`、`WaveScalingConfig`、`AmmoShopItem`、`UpgradeShopItem` 的资产 `m_Script` 实际为 `{fileID: 0}`：把多个 SO 类写在同一个 `.cs` 文件里时，Unity 只会为「与文件同名的那个类」建立脚本关联，`AssetDatabase.CreateAsset` 出来的资产打开后脚本丢失，运行时增幅池为空。拆分后正常。

> 规则：`public class XxxDefinition : ScriptableObject` 必须放在 `XxxDefinition.cs`。普通 `[Serializable]` 类（`DropEntry`、`UpgradePoolEntry`、`SpawnPointProvider`）可以和 SO 同文件。

其它 SO 要点：`[CreateAssetMenu]` 决定右键创建路径；改字段后要保存资产；删除脚本或 `.meta` 会让引用变 Missing；`.meta` 必须提交 Git；运行时用 `ScriptableObject.CreateInstance<T>()` 只在资产缺失时兜底（`CharacterStats.Awake`、`ExperienceManager.Awake`），正常路径不要新建。

---

## 7. 属性与修饰器系统：基础值永远不被改

### 7.1 需求与结构

需要区分：基础属性（`PlayerConfig`）、增幅（升级/商店/宝箱）、未来装备/Buff/临时效果、最终值。答案是把「改属性」变成「登记修饰器」：

```text
StatModifier { StatType stat, ModifierOperation op, float value }
    │  op: Flat | PercentAdd | PercentMultiply
    ▼
ModifierContainer（List<Entry{Modifier, SourceId}>；Add / RemoveBySource / CountBySource）
    │  + 基础值（PlayerConfig.GetBaseValue）
    ▼
StatCalculator.Calculate(base, entries, stat)
    final = (base + ΣFlat) × (1 + ΣPercentAdd) × Π(1 + PercentMultiply)
    然后 Clamp(stat, final)
    ▼
CharacterStats.Get(stat)  →  PlayerController / WeaponController / PlayerPickupCollector
```

### 7.2 为什么这样设计

- **可还原**：`CharacterStats.AddModifier(modifier, sourceId)` 记录来源；`RemoveModifiersBySource("upgrade_damage")` 一次移除该来源全部条目并重算。基础值从未被改，不需要「反向减回去」。
- **可叠加、规则明确**：同种增幅每层追加一条同 `sourceId` 的修饰器。例：凶悍火力（`PercentAdd 0.15`，上限 8 层）叠 3 层 → `Damage = 1 × (1 + 0.45) = 1.45`；8 层 → `2.2`。强健体魄 5 层 → `MaxHealth = 100 + 5×20 = 200`。暴击率 `Flat 0.05` 被 `Clamp` 限制在 `[0,1]`。
- **范围约束集中**：`StatCalculator.Clamp` 统一保证 MaxHealth/弹匣取整下限、暴击率不超过 100%、暴伤不低于 1、倍率类不低于 0.05（避免 `FireRate` 除零）。
- **谁消费谁读取**：`PlayerController` 每次移动前刷新 `stats.Get(MoveSpeed)`；`WeaponController` 每帧同步 `stats.Get(MagazineSize)` 到 `WeaponInstance.SetMagazineBonus`，开火时读 `Damage/CritChance/CritDamage/FireRate`，换弹读 `ReloadSpeed`；`PlayerPickupCollector` 读 `ExperienceGain`。消费方完全不知道属性来自哪个增幅。

### 7.3 生命上限联动

`CharacterStats` 重算后调用 `SyncLinkedHealth()`：`linkedHealth.SetMaxHealth(round(MaxHealth))`。`CharacterHealth.SetMaxHealth` 的规则是「上限提高多少，当前生命补多少；上限降低则当前生命压到新上限」。所以满血 100 选强健体魄后是 120/120，受伤到 70/100 后选变 90/120。

### 7.4 扩展

- **新属性**：`StatType` 加枚举值 → `PlayerConfig.GetBaseValue` 给基础值 → `StatCalculator.Clamp` 约束 → 消费方 `stats.Get(新属性)`。注意 `CharacterStats.Awake` 用 `Enum.GetValues` 自动初始化全部属性。
- **新增幅**：在 `Assets/ScriptableObjects/Upgrades/` 新建 `UpgradeDefinition` 资产（id 唯一、名称、描述、图标、modifiers 列表、maxStacks），加入 `UpgradePoolConfig.entries` 并给权重；若要上架商店，再建一个 `UpgradeShopItem` 资产并加入 `ShopCatalog`。**不需要改 `UpgradeManager`**。
- **临时 Buff/装备**：`characterStats.AddModifier(mod, "equip_ring_01")` 加，`RemoveModifiersBySource("equip_ring_01")` 移除。

---

## 8. 策略模式与武器系统

### 8.1 职责切分

| 类 | 角色 | 关键点 |
| --- | --- | --- |
| `WeaponDefinition`（SO） | 配置 | 基础伤害/间隔/弹匣/换弹/射程/弹速/穿透/开火方式参数/备弹/弹丸预制体 |
| `WeaponInstance` | 运行时状态（纯 C#） | 弹匣/备弹/冷却/换弹；`Tick(dt)` 显式驱动，可 EditMode 测试 |
| `WeaponInventory` | 拥有与切换 | `startingWeapons`、`Equip`、`NextWeapon`、`AddWeapon`、补备弹、`OnWeaponChanged/OnAmmoChanged` |
| `WeaponController` | 驱动与输入翻译 | 每帧同步属性 → `Tick` → 切枪/换弹/开火；伤害/暴击/射速/换弹计算 |
| `IFireStrategy` + `FireContext` | 开火方式 | `SingleShot` / `SpreadShot` / `BurstShot`；工厂按 `FirePattern` 取单例 |
| `Projectile` | 弹丸 | 池化；`CircleCastNonAlloc` 主动命中；穿透；回池 |

### 8.2 为什么用策略模式而不是 if/else

没有策略模式时 `TryFire` 会长成：`if (pattern == Single) ... else if (Spread) for ... else if (Burst) StartCoroutine(...)`，每次加枪型都改同一个方法并增加回归风险。现在 `TryFire` 只做「扣弹 → 算伤害 → 构造 `FireContext` → `FireStrategyFactory.Get(pattern).Fire(context)` → 冷却」，新增「环形弹幕」「蓄力射线」只需新增 `IFireStrategy` 实现与工厂分支。

`FireContext` 是 `readonly struct`：把开火瞬间需要的快照（配置、枪口、方向、伤害、开火者、协程宿主、是否暴击）传给策略，策略**不反向访问 `WeaponController`**；值类型避免每次开火分配。

### 8.3 数据流

```text
WeaponController.TryFire(direction)
  ├─ weapon.TryConsumeRound()（必须 CanFire：非换弹、冷却结束、弹匣有弹）
  ├─ damage = definition.BaseDamage × stats.Get(Damage)
  ├─ if (Random.value < stats.Get(CritChance)) { isCritical = true; damage *= stats.Get(CritDamage); }
  ├─ context = new FireContext(definition, origin, aimDir, damage, gameObject, this, isCritical)
  ├─ FireStrategyFactory.Get(definition.FirePattern).Fire(context)
  │     ├─ SingleShotStrategy → Projectile.Spawn(...)
  │     ├─ SpreadShotStrategy → 按 SpreadAngle 均匀分布 N 发 → Projectile.Spawn
  │     └─ BurstShotStrategy → StartCoroutine：发 1 发，WaitForSeconds(BurstInterval)，再发…
  ├─ weapon.NotifyFired(definition.FireInterval / max(0.05, FireRate))
  └─ inventory.NotifyAmmoChanged()
Projectile.Update（Time.deltaTime）
  ├─ CircleCastNonAlloc(position, hitRadius, direction, hits, step)
  ├─ 按 fraction 近到远：跳过 owner / 已命中 / 已死 → 标记 → damageable.TakeDamage(new DamageInfo(damage, owner, hit.point, isCritical))
  ├─ pierceRemaining <= 0 → Despawn()；否则 pierceRemaining--
  └─ 射程耗尽 → Despawn()
```

注意伤害在**开火时**由 `WeaponController` 算好并写进 `FireContext`，子弹命中时不再读玩家属性；这样子弹飞行途中玩家属性变化不会改变已出膛子弹的伤害，且 `Projectile` 不需要知道玩家存在。

### 8.4 暂停如何影响武器

- `WeaponController` 在 `GameStateRules.AllowsPlayerInput` 为假时不处理输入；`WeaponInstance.Tick(Time.deltaTime)` 在 `timeScale = 0` 时 `deltaTime = 0`，冷却与换弹冻结；
- `BurstShotStrategy` 用 `WaitForSeconds`（缩放时间），暂停时协程停住，恢复后继续；切换武器时 `WeaponInventory.Equip` 会 `CancelReload()` 取消旧武器的换弹（不返还已消耗备弹）；已经启动的 Burst 协程挂在 `WeaponController` 上，会按原 `FireContext` 打完剩余发数，不随切枪中断；
- `Projectile.Update` 使用 `Time.deltaTime`，暂停时步长为 0 直接返回。

### 8.5 扩展

**新增一把枪（现有开火方式）**

1. `Assets/ScriptableObjects/Weapons/` 新建 `WeaponDefinition`（填 id、名称、图标、伤害/间隔/弹匣/换弹/射程/弹速/穿透、起始/上限备弹、弹丸预制体，选 `FirePattern` 及对应参数）。
2. （可选）想让它进商店：新建 `WeaponShopItem` 资产引用这把枪，加入 `ShopCatalog.items`；并通过 `WeaponInventory.startingWeapons` 或商店购买获得。
3. 若需要新弹丸外观：复制 `Bullet.prefab` 换 `SpriteRenderer.sprite`；否则直接复用现有 `Bullet`。
4. 不改任何脚本。

**新增开火方式**

1. `WeaponDefinition.cs` 的 `FirePattern` 加枚举值，按需在 `WeaponDefinition` 加序列化参数；
2. `IFireStrategy.cs` 同文件/新文件写一个 `IFireStrategy` 实现；
3. `FireStrategies.cs` 的 `FireStrategyFactory` 增加分支与单例；
4. 在 `WeaponController` 的 `FireContext` 里如需额外输入就加只读字段（策略只依赖 `FireContext`）。

---

## 9. 对象池：`PooledObject` 与 `PoolManager`

### 9.1 为什么用池

波次模式会高频生成敌人、子弹、掉落物。频繁 `Instantiate/Destroy` 会产生 GC 峰值和 Instantiate 开销。对象池把「创建/销毁」换成「启用/禁用 + 复位」。

### 9.2 设计

- `PoolManager.entries`：`PoolEntry{prefab, prewarmCount, maxSize}`；`Awake` 为每个预制体建池并预热 `prewarmCount` 个（`Instantiate(component, transform)` 后 `SetActive(false)` 入队）。
- `Spawn<T>(prefab, pos, rot)`：有空闲出队，否则新建（超过 `maxSize` 仍会新建并 `Debug.LogWarning`，保证玩法不被配置失误中断）；设置位置、激活、回调 `OnSpawn()`。
- `Despawn(instance)`：从预制体反查所属池（`_poolByInstance`）→ `OnDespawn()` → `SetActive(false)` → 入队；同一对象重复归还会被忽略。
- **池对象始终挂在 `PoolManager` 下**（借出时也不 `SetParent(null)`）：管理器销毁或场景卸载时所有实例随场景清理，不会留下「不属于任何池」的悬挂对象。
- `PooledObject.Despawn()` 是统一归还入口，`PoolManager.Instance == null` 时仅禁用兜底。

### 9.3 复用必须复位什么（检查清单）

对象重新出场时状态是「上一次死亡/被回收时」的残留，必须逐项复位。以敌人为例，`EnemyController.Initialize` 依次做：

1. `EnemyHealth.ResetForReuse()` → 重新启用受击碰撞体（**阶段八修复的关键 bug**）；
2. `EnemyStats.Apply(def, wave, scaling)` → 按当前波次重算属性；
3. `CharacterHealth.SetMaxHealth(stats.MaxHealth)` + `ResetHealth()` → `IsDead = false`、回满；
4. `CharacterStateController.ResetToIdle()` → 状态回 `Idle`（静默）；
5. `CharacterAnimation.ResetVisual()` → 恢复颜色/朝向、`Rebind` Animator；
6. `EnemyMovement.Initialize(speed)` → 重设速度并停住；
7. `EnemyAttack.Initialize(...)` → 重设目标、伤害、间隔与冷却（`_nextAttackTime = 0`）。

其它池对象：`Projectile.OnSpawn/OnDespawn` 清空 `_alreadyHit`；`Projectile.Launch` 重设方向/速度/伤害/射程/穿透；`Pickup.Launch` 重设数量、目标、收集器、寿命，`OnDespawn` 清空引用。

> 真实教训：`EnemyHealth.HandleDied` 会把 `bodyCollider.enabled = false`（避免尸体挡子弹），但对象池复用流程最初没有重新打开碰撞体。单测只杀过一次敌人，直到阶段八审查才补上：第 2 波复用前面死掉的 8 只怪时，子弹的 `CircleCast` 打不中它们，表现为「敌人打不死」。修复后 `StageEightFinalTests.ReusedEnemy_RestoresCollider_AndCanBeHitByProjectilesAgain` 专门覆盖「复用后再次被子弹命中」。

另一个池相关机制：**GameObject 的启用/禁用会触发 `OnEnable` / `OnDisable`**。`EnemyController`、`EnemyHealth`、`CharacterStateController` 在 `OnEnable` 订阅 `health` 事件、`OnDisable` 退订；对象池 `SetActive(false)` 时自动退订、`SetActive(true)` 时自动重新订阅——不需要池管理器手工管理事件。

### 9.4 配置与验证

`Game.unity` 的 6 个池：`Enemy_Basic` 8/32、`Bullet` 32/128、`Pickup_Coin` 16/64、`Pickup_Experience` 16/64、`Pickup_Ammo` 8/32、`Pickup_TreasureChest` 2/4。测试 `Pool_RepeatedSpawnDespawn_KeepsInstanceCountStable` 用 300 次借还确认实例数保持 4 不增长；`GetInactiveCount(prefab)` 可用于调试容量。

**如何给新预制体加池**：预制体根上挂一个 `PooledObject` 派生组件 → 在 `PoolManager` 的 `entries` 增加一项（拖入预制体、预热数、上限）→ 生成处用 `PoolManager.Instance.Spawn<T>(prefab, pos, rot)`，回收走 `Despawn()`。

---

## 10. 波次系统与协作

### 10.1 为什么用三个计数器

`WaveManager` 同时维护：

- `TotalToSpawn`：本波计划总数（`config.GetWaveEnemyCount(wave)`）；
- `RemainingToSpawn`：尚未生成的数量（生成成功才减 1）；
- `AliveCount`：场上存活数量（订阅 `GameEvents.EnemyDied` 递减）；
- `RemainingEnemies = RemainingToSpawn + AliveCount`（HUD 显示「剩余敌人」）。

清场判定是 `RemainingToSpawn == 0 && AliveCount == 0`。**不能**用 `FindObjectsOfType<EnemyController>()`：敌人可能在死亡动画延迟期间仍存在于场景（已死但未回池），也可能有其它来源的敌人；而且每帧查找对象既慢又依赖场景结构。

### 10.2 协作边界

```text
WaveManager（何时/多少） ──Spawn(def, wave)──▶ SpawnManager（在哪/如何）
                                                 ├─ SpawnPointProvider.GetSpawnPosition(targetPos, random)  // 矩形周界取点
                                                 ├─ PoolManager.Spawn<EnemyController>(prefab, pos, rot)
                                                 └─ EnemyController.Initialize(def, target, wave, scaling)
EnemySection: EnemyStats.Apply(def, wave, scaling) 计算快照；EnemyDefinition 不变
```

- `WaveConfig.PickEnemy(wave, roll01)`、`GetWaveEnemyCount(wave)`、`IsSpecialWave(wave)` 都是纯函数/纯配置读取，随机数由外部传入，所以 `WaveRulesTests` 可以在 EditMode 直接验证边界与权重。
- `WaveScalingConfig` 把成长曲线外置为资产：`ScaleHealth/ScaleDamage/ScaleMoveSpeed`。`EnemyStats` 在敌人生成时一次性算好快照，而不是每帧按波次实时算，也不修改 `EnemyDefinition`。
- 休整计时 `UpdateResting` 只在 `GameState.Resting` 下推进：打开商店进入 `Shopping` 时自动停表，关闭回 `Resting` 继续；暂停（`Paused`）时 `deltaTime = 0` 也不推进。
- 特殊波次：`HandleEnemyDied` 在 `AliveCount--` 之后、`TryCompleteWave` 之前调用 `TryDropTreasureIfLastEnemy`，条件为 `IsSpecialWave(CurrentWave) && RemainingToSpawn == 0 && AliveCount == 0`，并受每波标志 `_treasureDroppedThisWave` 保护；满足后只发布一次 `GameEvents.RaiseTreasureRequested(敌人位置)`。**这段逻辑放在 `WaveManager` 是因为三计数器只由它独占维护**，`TreasureManager` 无须反向查询波次状态。

### 10.3 扩展

**如何增加一种新怪物**（不需要新脚本，只要资产/预制体）：

1. 复制 `Assets/Prefabs/Enemies/Enemy_Basic.prefab` 为新预制体（例如 `Enemy_Fast.prefab`）。保持根节点上的组件集合不变（`EnemyController : PooledObject`、`EnemyStats`、`EnemyMovement`、`EnemyAttack`、`EnemyHealth`、`CharacterHealth`、`CharacterStateController`、`CharacterAnimation`、`Rigidbody2D`、`CircleCollider2D(isTrigger)`、`Animator`、`SpriteRenderer`）。
2. **视觉差异化（占位方案）**：在预制体里调整 `Animator` 的 `runtimeAnimatorController`（可复制 `Enemy.controller`），或改 `SpriteRenderer.color` / 缩放（`EnemyStats` 的尺寸无关；碰撞体 `radius/offset` 可按体型调整）。技能/血量/速度/伤害/攻击间隔/攻击距离全部由 `EnemyDefinition` 提供：
   - 快速怪：`moveSpeed` 高、`maxHealth` 低；
   - 高血量怪：`maxHealth` 高、`moveSpeed` 低；
   - 精英/Boss：更大缩放/色偏 + 高属性（当前是占位约定，未预置资产）。
3. 在 `Assets/ScriptableObjects/Enemies/` 新建 `EnemyDefinition` 资产：填 `id`、`displayName`、`prefab`、基础属性、`dropTable`（可复用 `DropTable_Basic` 或新建更丰富的表）。
4. 加入波次池：打开 `Assets/ScriptableObjects/Waves/WaveConfig.asset`，在 `enemyPool` 增加 `{enemy: 新定义, minWave: 解锁波次, weight: 权重}`。`WaveManager.SpawnOne` 会在每次生成时按 `PickEnemy(CurrentWave, random)` 抽取；生成位置由 `SpawnManager` 统一处理；成长自动叠加；死亡掉落按该敌人的 `DropTable` 触发。
5. （可选）若新怪需要新行为（如远程射击/分裂），新增一个组件（如 `EnemyRangedAttack`）挂在预制体上，由 `EnemyController` 选择调用，或新建一个继承 `PooledObject` 的协调器替换 `EnemyController`——**不要**复制整个 `EnemyController`。

**如何改波次节奏**：`WaveConfig.explicitWaveCounts`、`enemiesAddedPerWave`、`initialDelay`、`spawnInterval`、`restDuration`、`specialWaveInterval`、`enableSpecialWaves`；难度曲线改 `WaveScalingConfig` 的三个成长率与移速上限。

---

## 11. 升级、商店、宝箱：一份商品数据，两条领取路径

### 11.1 升级（经验 → 三选一 → 暂停 → 恢复）

- `ExperienceManager` 只做数值：`AddExperience(amount)` 累加，`while (CurrentExperience >= ExperienceToNextLevel)` 升级并触发 `OnLevelUp(Level)`，溢出保留，最后 `OnProgressChanged`。它不知道 UI 与暂停。
- `UpgradeManager` 订阅 `OnLevelUp`：
  1. `HandleLevelUp` 记录 `_returnState`（升级发生在 `Resting` 还是 `Playing`），`_pendingSelections++`；如果已有候选在展示（连续升级）先排队。
  2. `PresentNextOffers`：`RollOffers(3)` 按权重无放回抽未满层增幅；若一个都没有，直接清空排队恢复游戏（**避免「无选项却暂停」死锁**）。
  3. 写入 `_currentOffers` → 若当前 `Playing/Resting` 则 `RequestState(LevelUp)`（`timeScale = 0`）→ 广播 `OnOffersReady`（`LevelUpPanel` 已在状态切换时激活并订阅）。
  4. `SelectUpgrade(index)`：校验 → `ApplyUpgradeInternal`（`CharacterStats.AddModifier(mod, upgrade.Id)`、`OnUpgradeApplied`）→ 清空候选 → 若还有排队继续展示下一组，否则 `ResumeGame()` 回到 `_returnState`。
- 商店购买增幅与宝箱使用同一个 `ApplyUpgradeInternal` 的叠层统计，所以「升级选到的增幅」与「商店买到的增幅」共享 `maxStacks` 上限（`CanApplyUpgrade` 统一判断）。

### 11.2 商店：事务与预检

```text
ShopItemDefinition（SO 抽象）
  ├─ CanPurchase(ShopContext, out PurchaseFailureReason)   仅校验商品条件
  └─ ApplyPurchase(ShopContext)                            仅应用效果、不碰金币
        ├─ WeaponShopItem : 检查未拥有 → WeaponInventory.AddWeapon（加入并自动装备）
        ├─ AmmoShopItem   : 检查备弹未满 → WeaponInventory.AddReserveAmmoToActive
        └─ UpgradeShopItem: 检查未满层 → UpgradeManager.ApplyUpgrade

ShopManager.TryPurchase(item)
  条件检查(CanPurchase) ─失败→ 广播失败结果
  Wallet.TrySpend(price) ─失败→ InsufficientFunds（不扣款）
  item.ApplyPurchase(context) ─失败→ Wallet.Add(price) 回滚
  广播 OnPurchaseCompleted(item, result)

ShopManager.ClaimFree(item)   // 宝箱用：同一条件检查 + ApplyPurchase，跳过钱包
```

- `Wallet` 是唯一金币入口；`TrySpend` 检查 `amount < 0 || Coins < amount`，失败不改余额不广播。
- `ShopContext` 打包 `WeaponInventory`、`UpgradeManager`、`CharacterStats`，商品子类只依赖这个上下文，不 `FindObjectOfType`、不引用场景 `ShopManager`。
- `ShopManager.CanPurchase` 是只读预检（条件 + 金币），供 UI 在按钮行显示「不可购买原因」（`PurchaseResult.GetDefaultMessage`）；`CanReceiveFree` 只查条件，供宝箱抽取过滤。
- 新增商品类型（例如「永久扩容备弹上限」）：新建 `XxxShopItem : ShopItemDefinition`（**独立文件**），实现 `Category`、`CanPurchase`、`ApplyPurchase`；如果需要的系统不在 `ShopContext` 中，就给 `ShopContext` 加一个只读属性并在 `ShopManager` / 测试构造处传入。新增商品无需改 `ShopManager`。

### 11.3 宝箱：复用商店，不另起炉灶

`TreasureManager` 的全部职责：

- `OnEnable` 订阅 `GameEvents.TreasureRequested` 与 `pickupCollector.OnTreasureChestCollected`；
- `SpawnChest(pos)`：已有宝箱（`HasChestOnGround`）或奖励待领取（`_rewardPending`）时拒绝生成；否则从池生成宝箱（`Pickup`，`PickupType.TreasureChest`，不吸附，`collectRadius 0.9`）；
- `HandleChestCollected`：玩家拾取宝箱 → `OpenChest`：`_rewardPending` 时忽略重复开箱；`RollReward()` 从 `ShopManager.Items` 过滤 `CanReceiveFree` 的商品并均匀随机抽 1 件；记录 `_returnState`；`RequestState(Treasure)`（暂停）；广播 `OnRewardOffered`；
- `ClaimPendingReward`：`ShopManager.ClaimFree(reward)` → 清 `_pendingReward/_rewardPending` → `OnRewardClaimed` → 回到 `_returnState`；重复调用返回失败。

模块解耦：`Drops`（`PlayerPickupCollector`）只处理 `PickupType.TreasureChest` 并触发自己的 `OnTreasureChestCollected`，**不认识 `TreasureManager`**；`TreasureManager` 依赖 `Drops` 的收集器与 `Shop`，依赖方向无环。

UI 侧：`TreasurePanel` 只显示 `PendingReward`，点按钮调 `ClaimPendingReward`；提示统一由 `UIManager` 订阅 `ShopManager.OnPurchaseCompleted` 显示（`ClaimFree` 会广播它；当前在 `Treasure` 状态时自动加「宝箱奖励：」前缀）。阶段八之前 `UIManager` 还额外订阅了 `OnRewardClaimed` 导致同一次领取弹两次 Toast，已移除——**一个业务结果只有一处提示来源**。

### 11.4 扩展清单

- **新升级效果**：新建 `UpgradeDefinition` 资产 + `UpgradePoolConfig.entries`（+ 可选商店 `UpgradeShopItem`）。
- **新掉落物类型**：`PickupType` 加枚举 → `Pickup` 预制体设置 `type` → `DropTable` 条目可用 → `DropManager.GetPickupPrefab` 需要为新类型提供预制体引用（字段或字典）→ `PlayerPickupCollector.Collect` 增加结算分支 → `PoolManager.entries` 加池。若只是给现有类型加变体（大/小金币），不需要改类型，只改掉落表数量和 `Pickup` 的 `amount`。

---

## 12. 时间、暂停与协程

- **唯一暂停开关**：`GameManager.RequestState` 中 `Time.timeScale = GameStateRules.TimeScaleFor(newState)`。业务代码几乎不写 `if (paused) return;`。
- **被 `timeScale = 0` 自动冻住的东西**：`FixedUpdate`（物理步不执行，`Rigidbody2D.velocity` 移动停止）；`Update` 中所有用 `Time.deltaTime` 的逻辑（敌人/子弹/拾取物/武器 `Tick`/波次计时）；`Time.time`（`EnemyAttack` 冷却）；`WaitForSeconds`（受击闪红、Burst 连续射击、`WaitForSeconds` 驱动的协程）。`WaveManager.UpdateResting` 还额外检查 `gameManager.CurrentState == Resting`，因为打开商店（`Shopping`）时 `timeScale` 已是 0 但休整应该停表、关闭后继续。
- **不被 `timeScale` 阻止的东西**：UI 面板交互与 `Update`（仍每帧调用，但 `deltaTime = 0`）；Toast 使用 `Time.unscaledTime` 计时，所以暂停/升级/宝箱界面里仍会正常显示并在 2.5 秒后消失；`StartCoroutine` 本身仍运行，但 `yield return null` 不推进逻辑，`WaitForSecondsRealtime` 会继续。
- **输入门控**：`PlayerController.CanControl()` 与 `WeaponController` 都检查 `GameStateRules.AllowsPlayerInput(state)`（仅 `Playing/Resting`）；`PlayerController.HandleGameStateChanged` 在进入非输入状态时立刻 `StopMoving()` 清速度；`PlayerInputReader` 每帧照常采样但不会被消费。`Esc` 在 `Shopping/LevelUp/Treasure` 下 `TogglePause` 不生效（只切 `Playing↔Paused`）。
- **场景切换的 `timeScale`**：`RestartGame()`、`ReturnToMainMenu()` 先 `Time.timeScale = 1` 再 `LoadScene`；`GameManager.OnDisable` 在离开场景时也恢复 `1`（阶段八修复）；`MainMenuController.Awake` 再兜底一次，保证从暂停/结束/宝箱界面回主菜单后时间正常。

---

## 13. Unity 启动顺序、引用与场景

### 13.1 Prefab 不能引用场景对象

Prefab 是磁盘资产，无法保存对某个场景实例的引用（Inspector 里拖了也不会持久化）。本项目里 `PlayerController`、`WeaponController`、`UpgradeManager`、`TreasureManager` 都需要 `GameManager`（挂在场景对象上），因此采用：

```csharp
// Awake 先试一次（场景中显式赋值时生效）
if (gameManager == null) gameManager = GameManager.Instance;

// 使用时再解析（Awake 顺序不保证，避免拿到 null 后永久失效）
private GameManager ResolveGameManager()
{
    if (gameManager == null) gameManager = GameManager.Instance;
    return gameManager;
}
```

`UpgradeManager.ResolveGameManager`、`TreasureManager.ResolveGameManager` 即此模式；`PlayerController.Update` 与 `WeaponController.Update` 也各有一处延迟解析。`Player prefab` 上其他组件（`WeaponInventory`、`CharacterStats`、`CharacterHealth` 等）之间是 Prefab 内部引用，可以正常序列化，由 `Stage3~5Setup` 在保存预制体时接好。

### 13.2 Awake 顺序

Unity 不保证不同对象 `Awake` 的先后。真实 bug：`UpgradeManager.Awake` 一次性取 `GameManager.Instance`，如果它比 `GameManager.Awake` 先执行，得到 `null`；升级时 `if (gameManager != null) RequestState(LevelUp)` 被跳过，于是「经验满了却不暂停、不出三选一」。阶段七 PlayMode 集成测试加载真实场景后抓到并改为延迟解析。`TreasureManager` 曾同样在 `Awake` 取一次，阶段八统一改为 `ResolveGameManager()`。

反过来说，**能在场景搭建时显式连接的引用尽量在 Inspector 赋值**（如 `UIManager` 引用各面板、`WaveManager` 引用 `SpawnManager`、`TreasureManager` 引用 `ShopManager`），这些对象都在同一场景里，场景文件会保存这些引用；Prefab 才受限制。

### 13.3 两个场景与场景对象

- `MainMenu.unity`：`Main Camera`、`Global Light 2D`、`Canvas`（`TitleUndead`/`TitleSurvivor` 图片标题、`StartButton`、`QuitButton`、`Footer`）、`EventSystem`、`MainMenuController`。没有 `GameManager`；`MainMenuController.Awake` 设 `timeScale = 1`，点开始 `LoadScene(Game)`。
- `Game.unity`：`GameManager`、`Main Camera`（`CameraFollow`）、`Global Light 2D`、`Grid`+`Ground`（32×18 Tilemap）、`MapBounds`（四周碰撞体）、`Player`（Prefab 实例）、`PoolManager`、`SpawnManager`、`WaveManager`、`DropManager`、`ShopManager`、`TreasureManager`、`UIManager`、`GameCanvas`（HUD + 5 个面板 + Toast）、`EventSystem`。

`Stage2Setup ~ Stage7Setup` 是「用代码生成场景/资产」的批处理脚本：能批量重建、也能作为资产接线方式的文档。它们按阶段依赖前一步产物，不要在已有最终场景上随意重跑（会重建场景对象）；日常修改直接在 Inspector 操作即可。

---

## 14. 测试策略：把规则写成可执行规格

- **EditMode**（`Assets/Tests/EditMode`）：测纯 C# 与配置类——`GameStateRulesTests`（状态规则全表）、`StatSystemTests`（公式与 Clamp）、`WaveRulesTests`（数量、特殊波、权重、成长）、`WeaponInstanceTests`（弹匣/冷却/换弹）。不需要场景、毫秒级。
- **PlayMode 运行时对象测试**（`CoreFlowTests`、`CombatFlowTests`、`StageFour/Five/SixFlowTests`、`StageEightFinalTests` 前 4 项）：用 `new GameObject()` + `AddComponent` 搭最小对象，用反射写入 `[SerializeField]` 私有字段（如 `entries`、`startingWeapons`、`randomSeed`），不依赖磁盘资产，可控且快。
- **PlayMode 真实场景测试**（`GameSceneSmokeTests`、`StageSevenUiTests`、`StageEightFinalTests` 第 3/5 项）：`SceneManager.LoadSceneAsync(SceneNames.Game, LoadSceneMode.Additive)` → `SetActiveScene` → 断言接线/面板/HUD → `[UnityTearDown]` 卸载，避免场景残留的 `GameManager`/`PoolManager` 单例与事件订阅污染后续用例（阶段四实际踩过）。
- **随机可复现**：`WaveConfig.PickEnemy(wave, roll01)` 把随机数当参数；`UpgradeManager`/`SpawnManager`/`DropManager`/`TreasureManager` 都有 `randomSeed`；测试需要确定性时构造恰好满足条件的场景（如只放一种可领取商品）。
- **测试驱动修复**：池化敌人碰撞体（`StageEightFinalTests`）、`GameManager` 卸载恢复时间、静态事件清空——都由测试先失败、修复后通过。

---

## 15. 扩展速查表

| 我想… | 新增/修改 | 说明 |
| --- | --- | --- |
| 加一种新怪物 | 新预制体（复制 Enemy_Basic）+ 新 `EnemyDefinition` 资产 + 加入 `WaveConfig.enemyPool` | 通常零代码；行为不同时再加组件 |
| 加一把新枪 | 新 `WeaponDefinition` 资产（+ 可选新弹丸预制体 / `WeaponShopItem` + `ShopCatalog`） | 零代码 |
| 加一种开火方式 | `FirePattern` 枚举 + 新 `IFireStrategy` 实现 + `FireStrategyFactory` 分支（+ `FireContext`/`WeaponDefinition` 字段） | 策略模式扩展点 |
| 加一种新属性 | `StatType` + `PlayerConfig.GetBaseValue` + `StatCalculator.Clamp` + 消费方 `stats.Get` | 改 4 处 |
| 加一种新增幅 | 新 `UpgradeDefinition` 资产 + 加入 `UpgradePoolConfig`（+ 可选商店商品） | 零代码 |
| 加一种新掉落物 | `PickupType` + `Pickup` 预制体 + `DropManager.GetPickupPrefab` 引用 + `PlayerPickupCollector.Collect` 分支 + 池配置 | 枚举/工厂/收集器 3 处代码 |
| 加一种新商品类型 | 新 `ShopItemDefinition` 子类（独立文件）+ `ShopCatalog` 添加；上下文不够时扩 `ShopContext` | 不改 `ShopManager` |
| 加一种新全局状态 | `GameState` + `GameStateRules`（时间/输入/转移）+ `UIManager.ApplyState` 面板映射 | 状态规则集中管理 |
| 加一种新敌人掉落表 | 新 `DropTable` 资产 → 挂到 `EnemyDefinition.dropTable` | 零代码 |
| 改波次节奏/难度 | `WaveConfig` / `WaveScalingConfig` 数值 | 零代码 |
| 替换美术/动画 | 按 `05_美术资源切片与动画配置说明.md` 切片/建 Clip/改 Controller | 参数名保持 `IsMove`、`Die` |

---

## 16. 常见陷阱清单（来自本项目的真实经历）

1. **一个 `ScriptableObject` 类一个同名文件**，否则资产 `m_Script` 为 0、运行时为空。
2. **不要假设 `Awake` 顺序**；跨对象引用在 `Awake` 只试一次可能拿到 `null`，用延迟解析或场景显式引用。
3. **Prefab 不能引用场景对象**：`GameManager` 一类场景服务通过 `GameManager.Instance` 兜底；别把场景对象拖进 Prefab 并认为会保存。
4. **池化对象必须完整复位**：血量、死亡标记、状态、动画、碰撞体、冷却、移动、监听集合（本项目曾漏掉碰撞体）。
5. **`OnDisable` 先于 `OnDestroy`**：依赖 `Instance == this` 的清理放 `OnDisable`。
6. **测试间隔离**：PlayMode 加载的场景、单例、静态事件必须在 `[UnityTearDown]` 里清掉，否则后面的用例会被污染。
7. **协程与暂停**：用 `WaitForSeconds`/`Time.deltaTime` 才会被 `timeScale` 暂停；需要真实时间用 `unscaledDeltaTime`/`WaitForSecondsRealtime`（仅 UI 如 Toast）。
8. **事件订阅成对**：`OnEnable`/`OnDisable`；面板激活时才订阅的事件，要保证广播发生在激活之后（`UpgradeManager` 先切状态再广播）。
9. **一次业务只提示一次**：宝箱领取曾因同时订阅 `OnRewardClaimed` 与 `OnPurchaseCompleted` 弹两次 Toast。
10. **避免每帧字符串 GC**：HUD 的波次/武器文本用缓存比较，只有变化才拼接；事件驱动的数值无需轮询。
11. **`Physics2D` 触发器检测**：`ProjectSettings/Physics2DSettings.asset` 的 `m_QueriesHitTriggers: 1` 才让 `CircleCastNonAlloc` 能命中 `isTrigger` 的敌人碰撞体；改物理设置时要意识到这一点。
12. **UI 不写数据**：面板只调用 Manager 的意图方法；否则暂停/回滚/测试都会失控。

---

## 17. Java 工程师视角的对照代码

**事件（观察者）**

```csharp
// 发布者 CharacterHealth
public event Action<int, int> OnHealthChanged;   // 约等于 Java 的 List<Consumer<HealthEvent>>
public event Action OnDied;

// 订阅者 PlayerController（生命周期配对）
private void OnEnable()  { health.OnDied += HandleDied; }
private void OnDisable() { health.OnDied -= HandleDied; }
```

C# 事件是不可外部调用的多播委托（`event` 限制外部只能 `+= / -=`），不是异步消息总线；`Invoke` 同步按订阅顺序执行。

**接口与值对象**

```csharp
// 子弹只依赖契约
public interface IDamageable { bool IsDead { get; } void TakeDamage(DamageInfo damage); }
public readonly struct DamageInfo { public float Amount { get; } public GameObject Source { get; } ... }
```

**配置 vs 运行时**

```csharp
// 只读配置（资产）
[SerializeField] private float reloadTime = 1.5f;
public float ReloadTime => reloadTime;

// 运行时状态（纯类，不进 Inspector）
public bool TryStartReload(float reloadTimeOverride = -1f)
{
    if (IsReloading || ReserveAmmo <= 0 || IsMagazineFull) return false;
    ReloadDuration = reloadTimeOverride >= 0f ? reloadTimeOverride : Definition.ReloadTime;
    ...
}
```

**协程（不是线程）**

```csharp
context.CoroutineHost.StartCoroutine(BurstRoutine(context));
yield return new WaitForSeconds(context.Definition.BurstInterval);  // 受 timeScale 影响
```

---

## 18. 自检问题

1. 为什么 `GameState.Paused` 出现时不需要把 `CharacterState` 改成 `Paused`？（提示：`Time.timeScale` 与 `GameStateRules`）
2. `EnemyDefinition` 里为什么没有 `currentHealth`？`EnemyStats` 什么时候计算、为什么不在每帧算？
3. `WeaponController.TryFire` 里伤害为什么在开火时算，而不是在 `Projectile` 命中时算？
4. `PlayerPickupCollector.Collect` 处理 `TreasureChest` 时为什么只发事件、不直接调用 `TreasureManager`？
5. `WaveManager.AliveCount` 为什么不能靠 `FindObjectsOfType<EnemyController>()` 得到？
6. `UpgradeManager` 中 `Resting → LevelUp` 和 `LevelUp → Resting` 是为什么场景准备的？
7. 如果某个增幅已经叠满 8 层，`RollOffers` 会怎样处理？如果池里所有增幅都满层会怎样？
8. 对象池复用一个敌人时，哪几处状态必须重置？漏掉碰撞体会发生什么？
9. 为什么 `ShopManager.TryPurchase` 失败时要回滚 `wallet.Add(price)`？什么情况下会触发？
10. 为什么 `UIManager` 的 Toast 用 `Time.unscaledTime`？如果改成 `Time.time` 会怎样？
11. `CharacterStats.RemoveModifiersBySource("upgrade_damage")` 之后，`GetBase(StatType.Damage)` 会变吗？为什么这是好设计？
12. `MainMenuController.Awake` 为什么要 `Time.timeScale = 1f`？

> 参考答案可在对应源码的 XML 注释中找到；读代码时把每个「为什么」与实现对照一遍，比记住 API 更有价值。

---

## 19. 从架构到构建与发布（延伸）

代码架构合理，最后一步是把它变成一个**别人不装 Unity 也能运行的程序**。本项目的构建与发布方案见根目录 `BuildAndRelease.md`，与架构学习的关系：

- **构建管线（Build Pipeline）**：`Assets/Editor/BuildScript.cs` 把「研发态工程」变成「发布态客户端」：应用推荐设置 → 校验场景顺序（`MainMenu` → `Game`）与配置（身份/图标/窗口模式/分辨率/后端）→ 清空输出目录 → `BuildPipeline.BuildPlayer` → 读取 `BuildReport` 判定成败 → Release 自动打 zip。入口分为 `BuildWindowsDevelopment`（含调试符号）与 `BuildWindowsRelease`（正式分发），`scripts/build-win64.ps1` 让 CI/命令行一条命令完成（等价于 Web 的 `npm run build`）。
- **资源序列化（Asset Serialization）**：`Game.unity`、`Prefab`、`ScriptableObject` 都是 Unity 序列化资产，构建时被转换成 Player 可加载的数据；`.meta` 里的 GUID 决定引用关系（这就是为什么阶段七的「SO 必须一类一文件」会让资产在构建后为空）。`Assets/Editor/BuildScript.cs` 配置图标同样通过资产引用写入 `m_BuildTargetIcons`。
- **平台兼容性（Platform Compatibility）**：同一份代码在 Windows 独立版用 Mono 后端、默认 1600×900 可缩放窗口（带标题栏、可最大化 + `F11` 全屏 + `CanvasScaler` Expand 自适应）；如果切 Android/WebGL，需要对应 Build Support 模块、输入方式（触屏/鼠标）与 UI 适配。当前只交付 Windows x86_64，其他平台仅作说明。
- **发布验收**：构建不等于完成。`Assets/Scripts/Utilities/ReleaseSmokeRunner.cs` 让 Release `.exe` 在**没有 Unity 编辑器**的独立进程里自检 58 项（主菜单→场景→资源/SO→音效库/播放→窗口与 Canvas 配置→刷怪→暂停→升级→商店→宝箱→死亡），全部通过才退出码 0；这相当于在真实产物上跑一遍「可执行的交付规格」。它只由 `-smokeTest` 参数激活，不侵入正常玩法，是测试代码与发布流程结合的好例子。

> 建议动手顺序：先按 `BuildAndRelease.md` 跑一次 `scripts/build-win64.ps1 -Configuration Release`，再解压 `Build/Release/UndeadSurvivor_Win64_v1.1.zip` 到工程外双击运行，最后对照 8.2 的人工验收清单点一遍——你会直观看到「架构里的每个系统」在发布包里依然协作正常。


---

## 20. 表现层扩展（阶段九）：窗口自适应与事件驱动音效

这两项都不修改玩法核心，只用到了前面反复强调的几个原则：**关注点分离、事件驱动、数据驱动、表现层只读**。

### 20.1 窗口从「固定大小」到「自由缩放 + 自动适配」

- **问题**：旧的 Player Settings 是 `FullScreenWindow` + `Resizable Window = false`，窗口模式无法拖动/最大化；同时 UI 用 `matchWidthOrHeight = 0.5`，在非 16:9 比例下某个方向虚拟画布会小于设计尺寸（超宽屏下贴底元素会被裁切）。
- **做法**：
  1. `BuildScript.ApplyRecommendedSettings()`：`fullScreenMode = Windowed`（默认 1600×900 普通窗口：带标题栏，可拖动边框缩放、点最大化/还原）、`resizableWindow = true`、`allowFullscreenSwitch = true`；实测 Unity 2022.3 Windows 下 `fullScreenMode = MaximizedWindow` 会被当作 `FullScreenWindow`（无边框全屏、无标题栏/最大化按钮），所以默认不用它；构建前校验写入 `ValidateConfiguration`。系统原生最大化/拖拽不需要写任何 Win32 代码。
  2. `CanvasScaler`：`ScaleWithScreenSize`（参考 1920×1080）+ `ScreenMatchMode.Expand`。Expand 的公式是 `min(w/1920, h/1080)`，保证虚拟画布在宽高两方向都 ≥ 设计尺寸（16:9 时与 `match 0.5` 完全一致）；UI 元素只要用锚点贴边/居中，就能在任意窗口比例下不裁切。字号小的问题通过 `Stage7Setup` 直接调大设计字号解决。
  3. `WindowModeController`：场景组件（挂 `GameManager` / `MainMenuController`），`Update` 读 `F11`；全屏↔窗口切换由 `Screen.SetResolution(..., FullScreenMode.Windowed / FullScreenWindow)` 完成，并记住上次窗口尺寸；启动兜底：若 Unity 记住的上次窗口是过小（<1280×720）或超出显示器的窗口模式窗口（例如命令行冒烟用 960×540 启动后写入注册表残留），`Start` 调 `RestoreComfortableWindow()` 恢复为 1600×900 窗口（按显示器 90% 收敛；实测 `Screen.SetResolution(..., MaximizedWindow)` 在窗口模式下不会真正最大化，所以不依赖它）；`F11` 切回窗口时尺寸同样限制在显示器 90% 内。编辑器内直接返回，避免干扰 Game 视图。
- **为什么不用 `DontDestroyOnLoad` 的单例**：两个场景各自挂一个场景组件更简单、可测试、切场景自动清理，不需要跨场景生命周期管理；`AudioManager` 同理。

### 20.2 音效为什么拆成四块

```text
玩法系统（只广播事件，不引用 Audio）
   │  CharacterHealth.OnDamaged/OnDied、WeaponController.OnFired/OnReloadStarted/OnDryFire
   │  PlayerPickupCollector.OnPickupCollected、ExperienceManager.OnLevelUp、ShopManager.OnPurchaseCompleted
   │  WaveManager.OnWaveStarted/Completed、TreasureManager.OnRewardOffered、GameEvents.EnemyDied/TreasureRequested
   ▼
GameSfxListener（事件 → SfxId 映射，唯一知道「什么事件对应什么声音」的地方）
   │  AudioManager.PlaySfx(id)
   ▼
AudioManager（场景播放服务：12 个轮换 AudioSource、音量、±4% 音高抖动、IsMuted）
   │  library.TryGet(id, out clip, out volume)
   ▼
AudioLibrary（SO：SfxId → AudioClip + 条目音量，数据与代码分离）
```

- **为什么不让 `EnemyHealth` / `ShopManager` 直接 `AudioManager.PlaySfx`**：那样每个玩法类都要引用音频命名空间、改触发点要翻遍代码，也无法在没有音频的测试里静音。现在玩法只广播既有语义事件（其中 `OnFired` / `OnPickupCollected` / `OnEnemyDamaged` 是阶段九补的纯通知事件），音效映射集中在 `GameSfxListener` 一个类里。
- **对象池 + 敌人受击音效**：`EnemyHealth` 属于敌人实例，逐实例事件没有场景级发布者。`GameSfxListener` 监听 `SpawnManager.OnEnemySpawned` 订阅受击（先 `-=` 再 `+=`，防止池化复用重复订阅），在 `GameEvents.EnemyDied` 与 `OnDisable` 时解除；受击音效加 0.035 秒节流，避免霰弹一枪多弹丸叠加刺耳。
- **暂停时还能听到 UI 点击音**：`AudioSource` 播放不受 `Time.timeScale` 影响，因此 `Paused` / `LevelUp` / `Shopping` / `Treasure`（`timeScale = 0`）下 `UiClick` 与 `LevelUp` 提示音仍正常播放；这是合理利用了引擎机制，而不是绕过暂停设计。
- **数据驱动**：新增一把枪只需在 `WeaponDefinition` 选 `fireSfx`（枚举）；新增一种音效只需 ① 放入一个 WAV 或任意 `AudioClip` ② 加一个 `SfxId` ③ 在 `AudioLibrary` 加一条 ④ 在 `GameSfxListener` 的事件处理器里 `PlaySfx(newId)`；`AudioManager` 与玩法代码都不用改。
- **素材是可替换占位**：`scripts/generate_sfx.py` 只使用 Python 标准库，按「振荡器 + 噪声 + 包络」合成 20 个复古音效；`AudioLibrary` 用 GUID 引用 WAV，因此用同名 WAV 覆盖（保留 `.meta`）即可升级音色而无需改任何接线。
- **可测试性**：`AudioManager` 暴露 `PlayedCount / LastPlayedSfx`，`Play(SfxId)` 返回 bool；测试在真实场景中走真实玩法路径（受伤、`TryFire`、`TryReload`、`TryPurchase`、升级、真实生成的敌人受击/死亡），断言最后播放的 `SfxId`，而不是去检查扬声器输出。无声卡/无头环境也不报错。

**自检题**：为什么 `PurchaseResult` 这类需要返回值的操作用方法而不是事件，而音效适合用事件？如果给 `AudioManager` 增加「音量设置」并持久化，应该把它放在哪一层、由谁保存？


## 20. 阶段十：把「新玩法」放进既有架构，而不是改架构（2026-12-28）

阶段十一次加入了双模式、回血、近战、冲刺、3 种新怪与技能、自动吸附与刷怪优化，但**没有推翻任何既有分层**，正好可以复盘架构设计的价值：

- **数据与逻辑分离再次生效**：`GameModeConfig`、`MeleeDefinition`、4 个 `EnemyDefinition`、3 个 `EnemySkillDefinition` 都是 SO 配置；`ModeProgressionManager`、`MeleeController`、`EnemySkillRunner` 只写逻辑与运行时状态。调数值/换技能不用改代码，`Stage10Setup` 幂等重建资产接线。
- **策略模式的第二次复用**：第 12 节讲过 `IFireStrategy`（枪械）；阶段十的 `EnemySkillDefinition` 子类是同一套路——抽象基类定流程（冷却/触发距离/前摇/施放音效），子类只写 `Execute`，Runner 管计时。区别是技能用 SO 资产而非纯 C# 类，因此能在 Inspector 里挂到敌人定义上，这正是 Unity 里「数据驱动的策略模式」。
- **跨场景状态的最小解**：`GameSession` 是静态类而非 `DontDestroyOnLoad` 单例——只有一个值、没有事件和资源，就不需要 MonoBehaviour 生命周期；`GameManager.CurrentMode` 在 `Awake` 读一次缓存，避免测试中改静态值影响正在进行的对局。这是「单例/静态/DI 该怎么选」的具体案例。
- **开闭原则的边界**：新增敌方弹丸需要 `Projectile` 增加阵营过滤（`_damageEnemies`），这是**修改**了已有类；代价是 3 个 PlayMode 测试的 dummy 目标必须补挂 `EnemyHealth` 才能命中。这说明「完全不改动旧代码」不现实，关键是改动集中在一个类、且测试能立刻暴露契约变化——本次修复选择让测试模拟真实敌人，而不是在生产代码里为测试开后门。
- **事件驱动继续加而不改**：`OnSkillCast`、`OnWaveRecovered`、8 个新 `SfxId` 都只是「玩法广播 → 表现层订阅」，`GameSfxListener` 单向依赖玩法，玩法代码不引用 `AudioManager`。
- **封顶与否是可配置策略**：`WaveScalingConfig.Scale*（..., bool uncapped = false）` 用默认参数保持旧调用不变，无尽模式显式传 true；`UpgradeManager.IsEndlessMode()` 同理。扩展时优先用「可选参数/新分支」而不是复制一套成长系统。

> 动手练习：给「毒囊喷吐者」换一个技能（新建 `EnemySkillDefinition` 子类 + 资产 → 在 `Enemy_Spitter.asset` 里改 `skill` 引用），不改任何 C# 逻辑；再试着把 `GameModeConfig.endlessHealthPerWave` 调大，观察无尽模式数值曲线变化。
