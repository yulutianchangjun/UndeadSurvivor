using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段五 PlayMode 测试：CharacterStats 修饰器与生命同步、武器/装填/弹匣/暴击读取属性、
    /// 升级暂停三选一与连续升级排队、增幅满层跳过、ShopManager 购买流程与失败分支。
    /// </summary>
    public class StageFiveFlowTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------
        // 测试搭建辅助
        // ------------------------------------------------------------------

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _created.Add(obj);
            return obj;
        }

        /// <summary>按继承链查找字段（支持在测试里设置子类实例上的基类私有序列化字段，如 ShopItemDefinition.price）。</summary>
        private static void SetField(object target, string fieldName, object value)
        {
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }

                type = type.BaseType;
            }

            Assert.Fail($"在 {target.GetType().Name} 及其基类上找不到字段 {fieldName}");
        }

        private PoolManager CreatePool(params (GameObject prefab, int prewarm, int maxSize)[] entries)
        {
            var poolGo = Track(new GameObject("TestPoolManager"));
            poolGo.SetActive(false);
            var poolManager = poolGo.AddComponent<PoolManager>();

            var list = new List<PoolManager.PoolEntry>();
            foreach ((GameObject prefab, int prewarm, int maxSize) entry in entries)
            {
                list.Add(new PoolManager.PoolEntry
                {
                    prefab = entry.prefab,
                    prewarmCount = entry.prewarm,
                    maxSize = entry.maxSize
                });
            }

            SetField(poolManager, "entries", list);
            poolGo.SetActive(true);
            return poolManager;
        }

        private GameObject CreateBulletTemplate()
        {
            var template = Track(new GameObject("BulletTemplate"));
            template.AddComponent<Projectile>();
            template.SetActive(false);
            return template;
        }

        private CharacterHealth CreateDummyTarget(Vector3 position)
        {
            var go = Track(new GameObject("DummyTarget"));
            go.transform.position = position;
            var health = go.AddComponent<CharacterHealth>();
            // 阶段十起子弹按阵营过滤（玩家弹丸只命中带 EnemyHealth 的目标），dummy 需模拟真实敌人
            go.AddComponent<EnemyHealth>();
            var collider = go.AddComponent<CircleCollider2D>();
            collider.radius = 0.35f;
            return health;
        }

        private PlayerConfig CreatePlayerConfig(
            int maxHealth = 100,
            float moveSpeed = 4.5f,
            float damage = 1f,
            float fireRate = 1f,
            float reloadSpeed = 1f,
            int magazineBonus = 0,
            float critChance = 0f,
            float critDamage = 1.5f,
            float experienceGain = 1f)
        {
            PlayerConfig config = Track(ScriptableObject.CreateInstance<PlayerConfig>());
            SetField(config, "baseMaxHealth", maxHealth);
            SetField(config, "baseMoveSpeed", moveSpeed);
            SetField(config, "baseDamageMultiplier", damage);
            SetField(config, "baseFireRate", fireRate);
            SetField(config, "baseReloadSpeed", reloadSpeed);
            SetField(config, "baseMagazineBonus", magazineBonus);
            SetField(config, "baseCritChance", critChance);
            SetField(config, "baseCritDamage", critDamage);
            SetField(config, "baseExperienceGain", experienceGain);
            return config;
        }

        private WeaponDefinition CreateWeaponDefinition(
            GameObject projectilePrefab,
            float damage = 10f,
            float fireInterval = 0.2f,
            int magazineSize = 5,
            float reloadTime = 0.2f,
            float projectileSpeed = 20f,
            float range = 10f,
            int startingReserve = 20,
            int maxReserve = 40)
        {
            WeaponDefinition definition = Track(ScriptableObject.CreateInstance<WeaponDefinition>());
            SetField(definition, "id", "test_weapon");
            SetField(definition, "displayName", "Test Weapon");
            SetField(definition, "baseDamage", damage);
            SetField(definition, "fireInterval", fireInterval);
            SetField(definition, "magazineSize", magazineSize);
            SetField(definition, "reloadTime", reloadTime);
            SetField(definition, "range", range);
            SetField(definition, "projectileSpeed", projectileSpeed);
            SetField(definition, "pierceCount", 0);
            SetField(definition, "firePattern", FirePattern.Single);
            SetField(definition, "projectilesPerShot", 1);
            SetField(definition, "spreadAngle", 0f);
            SetField(definition, "burstCount", 1);
            SetField(definition, "burstInterval", 0.05f);
            SetField(definition, "startingReserveAmmo", startingReserve);
            SetField(definition, "maxReserveAmmo", maxReserve);
            SetField(definition, "projectilePrefab", projectilePrefab);
            SetField(definition, "projectileHitRadius", 0.12f);
            return definition;
        }

        /// <summary>搭建带武器组件 + 属性组件（+ 可选其它组件）的测试玩家。</summary>
        private WeaponController CreatePlayerWithWeapon(
            WeaponDefinition weapon,
            PlayerConfig config,
            out WeaponInventory inventory,
            out CharacterStats stats,
            out GameObject playerGo)
        {
            playerGo = Track(new GameObject("TestPlayer"));
            playerGo.SetActive(false);
            playerGo.transform.position = Vector3.zero;

            inventory = playerGo.AddComponent<WeaponInventory>();
            SetField(inventory, "startingWeapons", new List<WeaponDefinition> { weapon });

            var input = playerGo.AddComponent<PlayerInputReader>();
            stats = playerGo.AddComponent<CharacterStats>();
            SetField(stats, "config", config);

            var controller = playerGo.AddComponent<WeaponController>();
            SetField(controller, "inventory", inventory);
            SetField(controller, "input", input);
            SetField(controller, "stats", stats);
            SetField(controller, "muzzleOffset", Vector2.zero);

            playerGo.SetActive(true);
            return controller;
        }

        private UpgradeDefinition CreateUpgrade(
            string id,
            string displayName,
            (StatType stat, ModifierOperation operation, float value)[] modifiers,
            int maxStacks = 5)
        {
            UpgradeDefinition definition = Track(ScriptableObject.CreateInstance<UpgradeDefinition>());
            SetField(definition, "id", id);
            SetField(definition, "displayName", displayName);
            SetField(definition, "description", displayName + " description");
            SetField(definition, "maxStacks", maxStacks);

            var list = new List<StatModifier>();
            foreach ((StatType stat, ModifierOperation operation, float value) modifier in modifiers)
            {
                list.Add(new StatModifier(modifier.stat, modifier.operation, modifier.value));
            }

            SetField(definition, "modifiers", list);
            return definition;
        }

        private UpgradePoolConfig CreatePoolConfig(params (UpgradeDefinition upgrade, float weight)[] entries)
        {
            UpgradePoolConfig config = Track(ScriptableObject.CreateInstance<UpgradePoolConfig>());
            var list = new List<UpgradePoolEntry>();
            foreach ((UpgradeDefinition upgrade, float weight) entry in entries)
            {
                var poolEntry = new UpgradePoolEntry();
                SetField(poolEntry, "upgrade", entry.upgrade);
                SetField(poolEntry, "weight", entry.weight);
                list.Add(poolEntry);
            }

            SetField(config, "entries", list);
            return config;
        }

        // ------------------------------------------------------------------
        // CharacterStats
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator CharacterStats_ModifiersAffectFinalValuesAndSyncHealth()
        {
            var go = Track(new GameObject("StatsHost"));
            go.SetActive(false);

            var health = go.AddComponent<CharacterHealth>();
            PlayerConfig config = CreatePlayerConfig(maxHealth: 100, moveSpeed: 4.5f, damage: 1f, critChance: 0.05f);

            var stats = go.AddComponent<CharacterStats>();
            SetField(stats, "config", config);
            SetField(stats, "linkedHealth", health);

            go.SetActive(true);

            Assert.AreEqual(100f, stats.Get(StatType.MaxHealth), 0.0001f);
            Assert.AreEqual(4.5f, stats.Get(StatType.MoveSpeed), 0.0001f);
            Assert.AreEqual(1f, stats.Get(StatType.Damage), 0.0001f);
            Assert.AreEqual(0.05f, stats.Get(StatType.CritChance), 0.0001f);
            Assert.AreEqual(1.5f, stats.Get(StatType.CritDamage), 0.0001f);
            Assert.AreEqual(1f, stats.Get(StatType.ExperienceGain), 0.0001f);
            Assert.AreEqual(100, health.MaxHealth);
            Assert.AreEqual(100, health.CurrentHealth);

            int statEvents = 0;
            stats.OnStatsChanged += () => statEvents++;

            // 最大生命 Flat +20：上限与当前生命都 +20
            stats.AddModifier(new StatModifier(StatType.MaxHealth, ModifierOperation.Flat, 20f), "hp_up");
            Assert.AreEqual(120f, stats.Get(StatType.MaxHealth), 0.0001f);
            Assert.AreEqual(120, health.MaxHealth);
            Assert.AreEqual(120, health.CurrentHealth);
            Assert.AreEqual(1, statEvents);

            // 百分比加成在 Flat 之后结算：(100+20) * 1.1 = 132
            stats.AddModifier(new StatModifier(StatType.MaxHealth, ModifierOperation.PercentAdd, 0.1f), "hp_pct");
            Assert.AreEqual(132f, stats.Get(StatType.MaxHealth), 0.0001f);
            Assert.AreEqual(132, health.MaxHealth);
            Assert.AreEqual(132, health.CurrentHealth);

            // 移速乘算倍率：4.5 * 1.2 = 5.4
            stats.AddModifier(new StatModifier(StatType.MoveSpeed, ModifierOperation.PercentMultiply, 0.2f), "speed_mult");
            Assert.AreEqual(5.4f, stats.Get(StatType.MoveSpeed), 0.0001f);

            // 暴击率封顶 1.0
            stats.AddModifier(new StatModifier(StatType.CritChance, ModifierOperation.Flat, 1f), "crit_cap");
            Assert.AreEqual(1f, stats.Get(StatType.CritChance), 0.0001f);
            Assert.AreEqual(4, statEvents);

            // 移除来源后精确还原：基础值未变，hp_up 移除后 = 100 * 1.1 = 110
            stats.RemoveModifiersBySource("hp_up");
            Assert.AreEqual(110f, stats.Get(StatType.MaxHealth), 0.0001f);
            Assert.AreEqual(110, health.MaxHealth);
            Assert.AreEqual(110, health.CurrentHealth);
            Assert.AreEqual(5, statEvents);

            // 移除不存在的来源不触发事件
            stats.RemoveModifiersBySource("not_exists");
            Assert.AreEqual(5, statEvents);

            yield return null;
        }

        // ------------------------------------------------------------------
        // 属性对武器生效
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator WeaponController_AppliesStats_ToDamageFireRateReloadAndMagazine()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 4, 8));
            WeaponDefinition weapon = CreateWeaponDefinition(bulletTemplate, damage: 10f, fireInterval: 0.2f, magazineSize: 5, reloadTime: 0.2f);

            PlayerConfig config = CreatePlayerConfig();
            WeaponController controller = CreatePlayerWithWeapon(weapon, config, out WeaponInventory inventory, out CharacterStats stats, out _);

            // 伤害 +50%、射速 +100%、装弹 +100%、弹匣 +2
            stats.AddModifier(new StatModifier(StatType.Damage, ModifierOperation.PercentAdd, 0.5f), "dmg");
            stats.AddModifier(new StatModifier(StatType.FireRate, ModifierOperation.PercentAdd, 1.0f), "rate");
            stats.AddModifier(new StatModifier(StatType.ReloadSpeed, ModifierOperation.PercentAdd, 1.0f), "reload");
            stats.AddModifier(new StatModifier(StatType.MagazineSize, ModifierOperation.Flat, 2f), "mag");

            CharacterHealth target = CreateDummyTarget(new Vector3(1.5f, 0f, 0f));

            // 等一帧让 WeaponController.Update 同步弹匣容量
            yield return null;

            WeaponInstance active = inventory.ActiveWeapon;
            Assert.AreEqual(7, active.MagazineCapacity, "容量 = 配置 5 + 弹匣增幅 2");
            Assert.AreEqual(5, active.AmmoInMagazine, "提升容量不直接补满当前弹匣");

            Assert.IsTrue(controller.TryFire(Vector2.right));
            Assert.IsFalse(active.CanFire);

            // 有效冷却 = 0.2 / 2 = 0.1s：0.05s 时仍冷却；0.13s 时应已冷却（基础 0.2s 尚未结束）
            yield return new WaitForSeconds(0.05f);
            Assert.IsFalse(active.CanFire, "射速翻倍后冷却 0.1s，0.05s 时仍在冷却");

            yield return new WaitForSeconds(0.08f);
            Assert.IsTrue(active.CanFire, "0.13s 后应已冷却（基础间隔 0.2s 未到，证明射速增幅生效）");
            Assert.AreEqual(85, target.CurrentHealth, "伤害 = 10 × 1.5 = 15");

            // 换弹：有效时长 = 0.2 / 2 = 0.1s，补满到新容量 7（消耗备弹 3）
            Assert.IsTrue(controller.TryReload());
            Assert.AreEqual(0.1f, active.ReloadDuration, 0.01f);
            yield return new WaitForSeconds(0.15f);
            Assert.IsFalse(active.IsReloading);
            Assert.AreEqual(7, active.AmmoInMagazine);
            Assert.AreEqual(17, active.ReserveAmmo);
        }

        [UnityTest]
        public IEnumerator WeaponController_CriticalHit_MultipliesDamage()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 4, 8));
            WeaponDefinition weapon = CreateWeaponDefinition(bulletTemplate, damage: 10f, fireInterval: 0.2f);

            // 暴击率 100%、暴击伤害 200%
            PlayerConfig config = CreatePlayerConfig(critChance: 1f, critDamage: 2f);
            WeaponController controller = CreatePlayerWithWeapon(weapon, config, out _, out _, out _);

            CharacterHealth target = CreateDummyTarget(new Vector3(1.5f, 0f, 0f));

            Assert.IsTrue(controller.TryFire(Vector2.right));
            yield return new WaitForSeconds(0.2f);

            Assert.AreEqual(80, target.CurrentHealth, "暴击伤害 = 10 × 2 = 20");
        }

        // ------------------------------------------------------------------
        // 升级与增幅
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator UpgradeManager_LevelUp_PausesOffersDistinctChoicesAndResumes()
        {
            UpgradeDefinition upgradeA = CreateUpgrade("up_a", "Damage Up", new[] { (StatType.Damage, ModifierOperation.PercentAdd, 0.1f) }, maxStacks: 2);
            UpgradeDefinition upgradeB = CreateUpgrade("up_b", "Move Up", new[] { (StatType.MoveSpeed, ModifierOperation.PercentAdd, 0.1f) });
            UpgradeDefinition upgradeC = CreateUpgrade("up_c", "HP Up", new[] { (StatType.MaxHealth, ModifierOperation.Flat, 20f) });
            UpgradeDefinition upgradeD = CreateUpgrade("up_d", "Crit Up", new[] { (StatType.CritChance, ModifierOperation.Flat, 0.05f) });
            UpgradePoolConfig pool = CreatePoolConfig((upgradeA, 1f), (upgradeB, 1f), (upgradeC, 1f), (upgradeD, 1f));

            var gmGo = Track(new GameObject("TestGameManager"));
            var gameManager = gmGo.AddComponent<GameManager>();

            LevelCurveConfig curve = Track(ScriptableObject.CreateInstance<LevelCurveConfig>());
            SetField(curve, "baseExperience", 20);
            SetField(curve, "experienceGrowthPerLevel", 15);
            PlayerConfig config = CreatePlayerConfig();

            var playerGo = Track(new GameObject("TestUpgradePlayer"));
            playerGo.SetActive(false);

            var experience = playerGo.AddComponent<ExperienceManager>();
            SetField(experience, "curveConfig", curve);

            var stats = playerGo.AddComponent<CharacterStats>();
            SetField(stats, "config", config);

            var upgradeManager = playerGo.AddComponent<UpgradeManager>();
            SetField(upgradeManager, "poolConfig", pool);
            SetField(upgradeManager, "experienceManager", experience);
            SetField(upgradeManager, "characterStats", stats);
            SetField(upgradeManager, "gameManager", gameManager);
            SetField(upgradeManager, "offersPerLevel", 3);
            SetField(upgradeManager, "randomSeed", 20261227);

            playerGo.SetActive(true);

            int offersEvents = 0;
            int appliedEvents = 0;
            upgradeManager.OnOffersReady += _ => offersEvents++;
            upgradeManager.OnUpgradeApplied += _ => appliedEvents++;

            // 获得 20 经验 → 升到 2 级 → 暂停并给出 3 个不重复候选
            experience.AddExperience(20);
            Assert.AreEqual(2, experience.Level);
            Assert.AreEqual(GameState.LevelUp, gameManager.CurrentState, "升级应立即暂停游戏");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(1, offersEvents);
            Assert.AreEqual(3, upgradeManager.CurrentOffers.Count);
            Assert.AreEqual(3, new HashSet<UpgradeDefinition>(upgradeManager.CurrentOffers).Count, "候选增幅不能重复");

            // 选择第 1 个：应用修饰器、叠层 +1、恢复 Playing
            UpgradeDefinition firstChosen = upgradeManager.CurrentOffers[0];
            Assert.IsTrue(upgradeManager.SelectUpgrade(0));
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(1, upgradeManager.GetStacks(firstChosen));
            Assert.AreEqual(1, appliedEvents);
            Assert.AreEqual(firstChosen.Modifiers.Count, stats.Modifiers.CountBySource(firstChosen.Id));

            // 非法索引
            Assert.IsFalse(upgradeManager.SelectUpgrade(5));
            Assert.IsFalse(upgradeManager.SelectUpgrade(-1));

            // 一次获得 90 经验：从 2 级起 2→3 需 35、3→4 需 50，连续升到 4 级（余 5）→ 排队两次选择
            experience.AddExperience(90);
            Assert.AreEqual(4, experience.Level);
            Assert.AreEqual(GameState.LevelUp, gameManager.CurrentState);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(3, upgradeManager.CurrentOffers.Count);
            Assert.AreEqual(2, offersEvents, "连续升级时先展示一组，第二次升级排队等待");

            // 第一次选择后仍停在 LevelUp 并刷新下一组候选
            Assert.IsTrue(upgradeManager.SelectUpgrade(0));
            Assert.AreEqual(GameState.LevelUp, gameManager.CurrentState, "还有一次升级待选择，不应恢复游戏");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(3, upgradeManager.CurrentOffers.Count);
            Assert.AreEqual(3, offersEvents, "选完一次后应为排队的第二次升级刷新候选");

            // 第二次选择后恢复 Playing
            Assert.IsTrue(upgradeManager.SelectUpgrade(0));
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(3, upgradeManager.GetStacks(upgradeA) + upgradeManager.GetStacks(upgradeB) + upgradeManager.GetStacks(upgradeC) + upgradeManager.GetStacks(upgradeD),
                "三次选择累计叠层应正好为 3");

            yield return null;
        }

        [UnityTest]
        public IEnumerator UpgradeManager_WhenNoUpgradeAvailable_SkipsPauseWithoutDeadlock()
        {
            UpgradeDefinition capped = CreateUpgrade("up_capped", "Capped", new[] { (StatType.Damage, ModifierOperation.PercentAdd, 0.1f) }, maxStacks: 1);
            UpgradePoolConfig pool = CreatePoolConfig((capped, 1f));

            var gmGo = Track(new GameObject("TestGameManager"));
            var gameManager = gmGo.AddComponent<GameManager>();

            LevelCurveConfig curve = Track(ScriptableObject.CreateInstance<LevelCurveConfig>());
            SetField(curve, "baseExperience", 20);
            SetField(curve, "experienceGrowthPerLevel", 15);
            PlayerConfig config = CreatePlayerConfig();

            var playerGo = Track(new GameObject("TestCappedPlayer"));
            playerGo.SetActive(false);
            var experience = playerGo.AddComponent<ExperienceManager>();
            SetField(experience, "curveConfig", curve);
            var stats = playerGo.AddComponent<CharacterStats>();
            SetField(stats, "config", config);
            var upgradeManager = playerGo.AddComponent<UpgradeManager>();
            SetField(upgradeManager, "poolConfig", pool);
            SetField(upgradeManager, "experienceManager", experience);
            SetField(upgradeManager, "characterStats", stats);
            SetField(upgradeManager, "gameManager", gameManager);
            playerGo.SetActive(true);

            int offersEvents = 0;
            upgradeManager.OnOffersReady += _ => offersEvents++;

            // 先通过商店/奖励同款入口用掉唯一一层
            PurchaseResult applyResult = upgradeManager.ApplyUpgrade(capped);
            Assert.IsTrue(applyResult.Success);
            Assert.AreEqual(1, upgradeManager.GetStacks(capped));
            Assert.IsFalse(upgradeManager.CanApplyUpgrade(capped, out string reason));
            Assert.IsNotNull(reason);

            // 再次升级：池中已无可叠加增幅 → 不暂停、不死锁
            int levelUps = 0;
            experience.OnLevelUp += _ => levelUps++;
            experience.AddExperience(20);
            Assert.AreEqual(1, levelUps);
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(0, upgradeManager.CurrentOffers.Count);
            Assert.AreEqual(0, offersEvents);

            yield return null;
        }

        // ------------------------------------------------------------------
        // 商店
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator ShopManager_PurchaseFlow_HandlesAllCategoriesOwnershipFundsAndLimits()
        {
            WeaponDefinition pistol = CreateWeaponDefinition(null, damage: 10f);
            WeaponDefinition rifle = CreateWeaponDefinition(null, damage: 20f, magazineSize: 24, startingReserve: 30, maxReserve: 60);
            SetField(rifle, "id", "rifle");

            UpgradeDefinition shopUpgrade = CreateUpgrade("shop_up_damage", "Shop Damage", new[] { (StatType.Damage, ModifierOperation.PercentAdd, 0.15f) }, maxStacks: 1);

            // 玩家侧系统
            var playerGo = Track(new GameObject("TestShopPlayer"));
            playerGo.SetActive(false);

            var wallet = playerGo.AddComponent<Wallet>();
            SetField(wallet, "startingCoins", 50);

            var inventory = playerGo.AddComponent<WeaponInventory>();
            SetField(inventory, "startingWeapons", new List<WeaponDefinition> { pistol });

            PlayerConfig config = CreatePlayerConfig();
            var stats = playerGo.AddComponent<CharacterStats>();
            SetField(stats, "config", config);

            var upgradeManager = playerGo.AddComponent<UpgradeManager>();
            SetField(upgradeManager, "characterStats", stats);

            playerGo.SetActive(true);

            // 商品（运行时构造）
            var rifleItem = Track(ScriptableObject.CreateInstance<WeaponShopItem>());
            SetField(rifleItem, "id", "shop_rifle");
            SetField(rifleItem, "displayName", "Rifle");
            SetField(rifleItem, "price", 30);
            SetField(rifleItem, "weapon", rifle);

            var ammoItem = Track(ScriptableObject.CreateInstance<AmmoShopItem>());
            SetField(ammoItem, "id", "shop_ammo");
            SetField(ammoItem, "displayName", "Ammo");
            SetField(ammoItem, "price", 8);
            SetField(ammoItem, "ammoAmount", 10);

            var upgradeItem = Track(ScriptableObject.CreateInstance<UpgradeShopItem>());
            SetField(upgradeItem, "id", "shop_upgrade");
            SetField(upgradeItem, "displayName", "Upgrade");
            SetField(upgradeItem, "price", 12);
            SetField(upgradeItem, "upgrade", shopUpgrade);

            var catalog = Track(ScriptableObject.CreateInstance<ShopCatalog>());
            SetField(catalog, "items", new List<ShopItemDefinition> { rifleItem, ammoItem, upgradeItem });

            var shopGo = Track(new GameObject("TestShopManager"));
            var shopManager = shopGo.AddComponent<ShopManager>();
            SetField(shopManager, "catalog", catalog);
            SetField(shopManager, "wallet", wallet);
            SetField(shopManager, "weaponInventory", inventory);
            SetField(shopManager, "upgradeManager", upgradeManager);
            SetField(shopManager, "characterStats", stats);

            int completedEvents = 0;
            PurchaseResult lastResult = default;
            shopManager.OnPurchaseCompleted += (_, result) =>
            {
                completedEvents++;
                lastResult = result;
            };

            Assert.AreEqual(3, shopManager.Items.Count);
            Assert.AreEqual(50, wallet.Coins);

            // 1) 购买步枪成功：扣 30，加入背包并自动装备
            PurchaseResult buyRifle = shopManager.TryPurchase(rifleItem);
            Assert.IsTrue(buyRifle.Success, buyRifle.Message);
            Assert.AreEqual(20, wallet.Coins);
            Assert.IsTrue(inventory.HasWeapon(rifle));
            Assert.AreEqual(2, inventory.Weapons.Count);
            Assert.AreSame(rifle, inventory.ActiveWeapon.Definition, "新购买的武器应自动装备");
            Assert.AreEqual(1, completedEvents);

            // 2) 重复购买步枪：已拥有 → 拒绝，不扣款
            PurchaseResult buyRifleAgain = shopManager.TryPurchase(rifleItem);
            Assert.IsFalse(buyRifleAgain.Success);
            Assert.AreEqual(PurchaseFailureReason.AlreadyOwned, buyRifleAgain.FailureReason);
            Assert.AreEqual(20, wallet.Coins);
            Assert.AreEqual(2, inventory.Weapons.Count);
            Assert.AreEqual(2, completedEvents);
            Assert.AreEqual(PurchaseFailureReason.AlreadyOwned, lastResult.FailureReason);

            // 3) 购买弹药成功：当前武器（步枪）备弹 30 → 40，扣 8
            PurchaseResult buyAmmo = shopManager.TryPurchase(ammoItem);
            Assert.IsTrue(buyAmmo.Success, buyAmmo.Message);
            Assert.AreEqual(12, wallet.Coins);
            Assert.AreEqual(40, inventory.ActiveWeapon.ReserveAmmo);

            // 4) 购买增幅成功：扣 12，属性提升 15%，叠层 1
            PurchaseResult buyUpgrade = shopManager.TryPurchase(upgradeItem);
            Assert.IsTrue(buyUpgrade.Success, buyUpgrade.Message);
            Assert.AreEqual(0, wallet.Coins);
            Assert.AreEqual(1.15f, stats.Get(StatType.Damage), 0.0001f);
            Assert.AreEqual(1, upgradeManager.GetStacks(shopUpgrade));

            // 5) 已达叠加上限：条件检查先于金币检查 → RequirementsNotMet，不扣款
            PurchaseResult buyUpgradeAgain = shopManager.TryPurchase(upgradeItem);
            Assert.IsFalse(buyUpgradeAgain.Success);
            Assert.AreEqual(PurchaseFailureReason.RequirementsNotMet, buyUpgradeAgain.FailureReason);
            Assert.AreEqual(0, wallet.Coins);
            Assert.AreEqual(1, upgradeManager.GetStacks(shopUpgrade));

            // 6) 金币不足：弹药条件满足（备弹 40 < 上限 60）但余额 0 → InsufficientFunds，不扣款不发货
            int ammoBefore = inventory.ActiveWeapon.ReserveAmmo;
            PurchaseResult buyAmmoNoMoney = shopManager.TryPurchase(ammoItem);
            Assert.IsFalse(buyAmmoNoMoney.Success);
            Assert.AreEqual(PurchaseFailureReason.InsufficientFunds, buyAmmoNoMoney.FailureReason);
            Assert.AreEqual(0, wallet.Coins);
            Assert.AreEqual(ammoBefore, inventory.ActiveWeapon.ReserveAmmo, "失败时不得应用商品效果");
            Assert.AreEqual(PurchaseFailureReason.InsufficientFunds, lastResult.FailureReason);
            Assert.AreEqual(6, completedEvents, "成功与失败都应触发 OnPurchaseCompleted");

            // 7) 空商品：安全失败
            PurchaseResult invalid = shopManager.TryPurchase(null);
            Assert.IsFalse(invalid.Success);
            Assert.AreEqual(PurchaseFailureReason.InvalidItem, invalid.FailureReason);

            yield return null;
        }
    }
}
