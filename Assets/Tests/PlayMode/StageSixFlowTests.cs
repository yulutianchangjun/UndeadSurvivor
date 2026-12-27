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
using UndeadSurvivor.Drops;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Spawning;
using UndeadSurvivor.Treasure;
using UndeadSurvivor.Upgrades;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段六 PlayMode 测试：特殊波次最后一只怪掉宝箱（非最后一只/非特殊波不掉）、
    /// 宝箱拾取后进入 Treasure 状态并随机抽 1 件商品、确认后免费领取（复用商店效果、不扣金币、不可重复领取）、
    /// 奖励抽取排除已拥有/不可领取商品。
    /// </summary>
    public class StageSixFlowTests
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

        private GameObject CreateEnemyTemplate()
        {
            var template = Track(new GameObject("EnemyTemplate"));
            var body = template.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;

            var collider = template.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = 0.3f;

            template.AddComponent<CharacterHealth>();
            template.AddComponent<CharacterStateController>();
            template.AddComponent<CharacterAnimation>();
            template.AddComponent<EnemyStats>();
            template.AddComponent<EnemyMovement>();
            template.AddComponent<EnemyAttack>();
            template.AddComponent<EnemyHealth>();
            template.AddComponent<EnemyController>();
            template.SetActive(false);
            return template;
        }

        private GameObject CreatePickupTemplate(PickupType type, float magnetRadius, float collectRadius, float maxLifetime)
        {
            var go = Track(new GameObject($"PickupTemplate_{type}"));
            var pickup = go.AddComponent<Pickup>();
            SetField(pickup, "type", type);
            SetField(pickup, "magnetRadius", magnetRadius);
            SetField(pickup, "collectRadius", collectRadius);
            SetField(pickup, "magnetSpeed", 6f);
            SetField(pickup, "maxLifetime", maxLifetime);
            go.SetActive(false);
            return go;
        }

        private EnemyDefinition CreateEnemyDefinition(GameObject prefab, int maxHealth = 30)
        {
            EnemyDefinition definition = Track(ScriptableObject.CreateInstance<EnemyDefinition>());
            SetField(definition, "id", "test_enemy");
            SetField(definition, "displayName", "Test Enemy");
            SetField(definition, "prefab", prefab);
            SetField(definition, "maxHealth", maxHealth);
            SetField(definition, "moveSpeed", 0f);
            SetField(definition, "attackDamage", 10f);
            SetField(definition, "attackInterval", 1f);
            SetField(definition, "attackRange", 0.9f);
            return definition;
        }

        private WaveConfig CreateWaveConfig(List<int> waveCounts, EnemyDefinition enemy, float specialWaveInterval, bool enableSpecialWaves, float restDuration = 0.8f)
        {
            WaveConfig config = Track(ScriptableObject.CreateInstance<WaveConfig>());
            SetField(config, "explicitWaveCounts", waveCounts);
            SetField(config, "enemiesAddedPerWave", 5);
            SetField(config, "initialDelay", 0.02f);
            SetField(config, "spawnInterval", 0.02f);
            SetField(config, "restDuration", restDuration);
            SetField(config, "specialWaveInterval", Mathf.Max(1, Mathf.RoundToInt(specialWaveInterval)));
            SetField(config, "enableSpecialWaves", enableSpecialWaves);

            var group = new WaveEnemyGroup();
            SetField(group, "enemy", enemy);
            SetField(group, "minWave", 1);
            SetField(group, "weight", 1f);
            SetField(config, "enemyPool", new List<WaveEnemyGroup> { group });
            return config;
        }

        private PlayerConfig CreatePlayerConfig()
        {
            PlayerConfig config = Track(ScriptableObject.CreateInstance<PlayerConfig>());
            SetField(config, "baseMaxHealth", 100);
            SetField(config, "baseMoveSpeed", 4.5f);
            SetField(config, "baseDamageMultiplier", 1f);
            SetField(config, "baseFireRate", 1f);
            SetField(config, "baseReloadSpeed", 1f);
            SetField(config, "baseMagazineBonus", 0);
            SetField(config, "baseCritChance", 0f);
            SetField(config, "baseCritDamage", 1.5f);
            SetField(config, "baseExperienceGain", 1f);
            return config;
        }

        private WeaponDefinition CreateWeaponDefinition(string id, int magazineSize = 5, int startingReserve = 20, int maxReserve = 40)
        {
            WeaponDefinition definition = Track(ScriptableObject.CreateInstance<WeaponDefinition>());
            SetField(definition, "id", id);
            SetField(definition, "displayName", id);
            SetField(definition, "baseDamage", 10f);
            SetField(definition, "fireInterval", 0.2f);
            SetField(definition, "magazineSize", magazineSize);
            SetField(definition, "reloadTime", 1f);
            SetField(definition, "range", 10f);
            SetField(definition, "projectileSpeed", 10f);
            SetField(definition, "pierceCount", 0);
            SetField(definition, "firePattern", FirePattern.Single);
            SetField(definition, "projectilesPerShot", 1);
            SetField(definition, "spreadAngle", 0f);
            SetField(definition, "burstCount", 1);
            SetField(definition, "burstInterval", 0.05f);
            SetField(definition, "startingReserveAmmo", startingReserve);
            SetField(definition, "maxReserveAmmo", maxReserve);
            SetField(definition, "projectileHitRadius", 0.12f);
            return definition;
        }

        private WeaponShopItem CreateWeaponShopItem(string id, int price, WeaponDefinition weapon)
        {
            var item = Track(ScriptableObject.CreateInstance<WeaponShopItem>());
            SetField(item, "id", id);
            SetField(item, "displayName", "Weapon " + id);
            SetField(item, "description", "weapon item");
            SetField(item, "price", price);
            SetField(item, "weapon", weapon);
            return item;
        }

        private AmmoShopItem CreateAmmoShopItem(string id, int price, int ammoAmount)
        {
            var item = Track(ScriptableObject.CreateInstance<AmmoShopItem>());
            SetField(item, "id", id);
            SetField(item, "displayName", "Ammo " + id);
            SetField(item, "description", "ammo item");
            SetField(item, "price", price);
            SetField(item, "ammoAmount", ammoAmount);
            return item;
        }

        private ShopManager CreateShopManager(ShopCatalog catalog, Wallet wallet, WeaponInventory inventory, UpgradeManager upgradeManager, CharacterStats stats)
        {
            var go = Track(new GameObject("TestShopManager"));
            var manager = go.AddComponent<ShopManager>();
            SetField(manager, "catalog", catalog);
            SetField(manager, "wallet", wallet);
            SetField(manager, "weaponInventory", inventory);
            SetField(manager, "upgradeManager", upgradeManager);
            SetField(manager, "characterStats", stats);
            return manager;
        }

        private ShopCatalog CreateCatalog(params ShopItemDefinition[] items)
        {
            var catalog = Track(ScriptableObject.CreateInstance<ShopCatalog>());
            SetField(catalog, "items", new List<ShopItemDefinition>(items));
            return catalog;
        }

        /// <summary>搭建一个只含宝箱/商店所需系统的测试玩家。</summary>
        private GameObject CreatePlayer(
            WeaponDefinition[] startingWeapons,
            out Wallet wallet,
            out WeaponInventory inventory,
            out CharacterStats stats,
            out UpgradeManager upgradeManager,
            out PlayerPickupCollector collector,
            int startingCoins = 0)
        {
            var go = Track(new GameObject("TestPlayer"));
            go.SetActive(false);
            go.transform.position = Vector3.zero;

            wallet = go.AddComponent<Wallet>();
            SetField(wallet, "startingCoins", startingCoins);

            stats = go.AddComponent<CharacterStats>();
            SetField(stats, "config", CreatePlayerConfig());

            inventory = go.AddComponent<WeaponInventory>();
            SetField(inventory, "startingWeapons", new List<WeaponDefinition>(startingWeapons));

            upgradeManager = go.AddComponent<UpgradeManager>();
            SetField(upgradeManager, "characterStats", stats);

            collector = go.AddComponent<PlayerPickupCollector>();

            go.SetActive(true);
            return go;
        }

        private TreasureManager CreateTreasureManager(
            ShopManager shopManager,
            GameObject chestPrefab,
            Transform pickupTarget,
            PlayerPickupCollector pickupCollector,
            GameManager gameManager,
            int randomSeed = 777)
        {
            var go = Track(new GameObject("TestTreasureManager"));
            go.SetActive(false);
            var manager = go.AddComponent<TreasureManager>();
            SetField(manager, "shopManager", shopManager);
            SetField(manager, "chestPrefab", chestPrefab);
            SetField(manager, "pickupTarget", pickupTarget);
            SetField(manager, "pickupCollector", pickupCollector);
            SetField(manager, "gameManager", gameManager);
            SetField(manager, "randomSeed", randomSeed);
            go.SetActive(true);
            return manager;
        }

        private static List<Pickup> GetActivePickups()
        {
            var result = new List<Pickup>();
            foreach (Pickup pickup in UnityEngine.Object.FindObjectsOfType<Pickup>())
            {
                if (pickup.gameObject.activeInHierarchy)
                {
                    result.Add(pickup);
                }
            }

            return result;
        }

        private static List<EnemyController> GetActiveEnemies()
        {
            var result = new List<EnemyController>();
            foreach (EnemyController enemy in UnityEngine.Object.FindObjectsOfType<EnemyController>())
            {
                if (enemy.gameObject.activeInHierarchy)
                {
                    result.Add(enemy);
                }
            }

            return result;
        }

        // ------------------------------------------------------------------
        // 特殊波次 → 宝箱 → 奖励 → 免费领取
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator SpecialWave_LastEnemyDropsChest_OpensRandomReward_AndClaimsFree()
        {
            GameObject enemyTemplate = CreateEnemyTemplate();
            GameObject chestTemplate = CreatePickupTemplate(PickupType.TreasureChest, magnetRadius: 0f, collectRadius: 0.9f, maxLifetime: 120f);
            CreatePool((enemyTemplate, 4, 16), (chestTemplate, 2, 4));

            EnemyDefinition enemyDefinition = CreateEnemyDefinition(enemyTemplate);
            // 第 1 波 2 只；特殊波次间隔设为 1 → 第 1 波即为特殊波
            WaveConfig waveConfig = CreateWaveConfig(new List<int> { 2 }, enemyDefinition, specialWaveInterval: 1, enableSpecialWaves: true, restDuration: 0.8f);
            WaveScalingConfig scaling = Track(ScriptableObject.CreateInstance<WaveScalingConfig>());

            var gameManagerGo = Track(new GameObject("TestGameManager"));
            var gameManager = gameManagerGo.AddComponent<GameManager>();

            GameObject playerGo = CreatePlayer(
                new[] { CreateWeaponDefinition("pistol") },
                out Wallet wallet,
                out WeaponInventory inventory,
                out CharacterStats stats,
                out UpgradeManager upgradeManager,
                out PlayerPickupCollector collector,
                startingCoins: 0);

            WeaponDefinition rifleDefinition = CreateWeaponDefinition("rifle", magazineSize: 24, startingReserve: 30, maxReserve: 60);
            WeaponShopItem rifleItem = CreateWeaponShopItem("shop_rifle", 30, rifleDefinition);
            AmmoShopItem ammoItem = CreateAmmoShopItem("shop_ammo", 8, 10);
            ShopCatalog catalog = CreateCatalog(rifleItem, ammoItem);
            ShopManager shopManager = CreateShopManager(catalog, wallet, inventory, upgradeManager, stats);

            var spawnGo = Track(new GameObject("TestSpawnManager"));
            var spawnManager = spawnGo.AddComponent<SpawnManager>();
            SetField(spawnManager, "playerTarget", playerGo.transform);
            SetField(spawnManager, "scalingConfig", scaling);
            SetField(spawnManager, "randomSeed", 42);

            var waveGo = Track(new GameObject("TestWaveManager"));
            var waveManager = waveGo.AddComponent<WaveManager>();
            SetField(waveManager, "config", waveConfig);
            SetField(waveManager, "spawnManager", spawnManager);
            SetField(waveManager, "gameManager", gameManager);
            SetField(waveManager, "randomSeed", 123);

            TreasureManager treasureManager = CreateTreasureManager(shopManager, chestTemplate, playerGo.transform, collector, gameManager);

            int treasureRequests = 0;
            Action<Vector3> requestHandler = _ => treasureRequests++;
            int rewardOfferedEvents = 0;
            int rewardClaimedEvents = 0;
            treasureManager.OnRewardOffered += _ => rewardOfferedEvents++;
            treasureManager.OnRewardClaimed += (_, _) => rewardClaimedEvents++;

            GameEvents.TreasureRequested += requestHandler;
            try
            {
                // 首波延迟 + 生成两只
                yield return new WaitForSeconds(0.15f);

                List<EnemyController> enemies = GetActiveEnemies();
                Assert.AreEqual(2, enemies.Count, "第 1 波应生成 2 只敌人");
                Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
                Assert.AreEqual(0, treasureRequests, "尚未击杀敌人，不应请求宝箱");

                // 击杀第 1 只：不是最后一只 → 不掉宝箱
                enemies[0].GetComponent<CharacterHealth>().TakeDamage(999);
                Assert.AreEqual(1, waveManager.AliveCount);
                Assert.AreEqual(0, treasureRequests, "还有存活敌人时不应掉落宝箱");
                Assert.IsFalse(treasureManager.HasChestOnGround);
                Assert.AreEqual(0, GetActivePickups().Count);

                // 击杀最后一只（本波已全部生成且只剩它）→ 请求掉落宝箱一次
                Vector3 lastEnemyPosition = enemies[1].transform.position;
                enemies[1].GetComponent<CharacterHealth>().TakeDamage(999);

                Assert.AreEqual(1, treasureRequests, "最后一只死亡应请求宝箱，且仅一次");
                Assert.AreEqual(0, waveManager.AliveCount);
                Assert.IsTrue(treasureManager.HasChestOnGround, "宝箱应在死亡位置生成");

                List<Pickup> pickups = GetActivePickups();
                Assert.AreEqual(1, pickups.Count);
                Pickup chest = pickups[0];
                Assert.AreEqual(PickupType.TreasureChest, chest.Type);
                Assert.AreEqual(lastEnemyPosition.x, chest.transform.position.x, 0.01f);
                Assert.AreEqual(lastEnemyPosition.y, chest.transform.position.y, 0.05f);
                Assert.AreEqual(WavePhase.Resting, waveManager.Phase);
                Assert.AreEqual(GameState.Resting, gameManager.CurrentState);
                Assert.AreEqual(0, rewardOfferedEvents, "尚未拾取宝箱时不应弹出奖励");

                // 玩家走到宝箱位置 → 下一帧拾取 → 打开奖励界面并暂停
                playerGo.transform.position = chest.transform.position;
                yield return null;
                yield return null;

                Assert.IsFalse(treasureManager.HasChestOnGround, "宝箱被拾取后应从场上回收");
                Assert.AreEqual(0, GetActivePickups().Count);
                Assert.IsTrue(treasureManager.HasPendingReward, "应生成一件待领取的随机奖励");
                Assert.AreEqual(1, rewardOfferedEvents);
                Assert.AreEqual(GameState.Treasure, gameManager.CurrentState, "打开宝箱应进入 Treasure 状态");
                Assert.AreEqual(0f, Time.timeScale, "宝箱奖励界面期间游戏暂停");

                ShopItemDefinition reward = treasureManager.PendingReward;
                Assert.IsTrue(reward == rifleItem || reward == ammoItem, "奖励必须来自商店目录中的可领取商品");

                // 奖励已生成时再次请求生成宝箱/重复开箱不会产生第二份奖励
                Pickup extraChest = treasureManager.SpawnChest(playerGo.transform.position);
                Assert.IsNull(extraChest, "奖励待领取期间不应再生成宝箱");
                Assert.IsFalse(treasureManager.HasChestOnGround);
                Assert.AreSame(reward, treasureManager.PendingReward, "待领取奖励不能被替换或重复生成");

                // 确认领取：免费（金币仍为 0），效果来自商品 ApplyPurchase
                int coinsBefore = wallet.Coins;
                int weaponsBefore = inventory.Weapons.Count;
                int reserveBefore = inventory.ActiveWeapon.ReserveAmmo;

                PurchaseResult claim = treasureManager.ClaimPendingReward();
                Assert.IsTrue(claim.Success, claim.Message);
                Assert.IsFalse(treasureManager.HasPendingReward);
                Assert.IsNull(treasureManager.PendingReward);
                Assert.AreEqual(1, rewardClaimedEvents);
                Assert.AreEqual(coinsBefore, wallet.Coins, "宝箱奖励不应消耗金币");
                Assert.AreEqual(0, wallet.Coins);

                if (reward == rifleItem)
                {
                    Assert.IsTrue(inventory.HasWeapon(rifleDefinition), "随机到步枪应加入武器背包");
                    Assert.AreEqual(weaponsBefore + 1, inventory.Weapons.Count);
                }
                else
                {
                    Assert.AreEqual(ammoItem.AmmoAmount, inventory.ActiveWeapon.ReserveAmmo - reserveBefore, "随机到弹药应补充备用弹药");
                    Assert.AreEqual(weaponsBefore, inventory.Weapons.Count);
                }

                // 恢复开箱前状态（休整期开的箱 → 回到 Resting，时间恢复流动）
                Assert.AreEqual(GameState.Resting, gameManager.CurrentState);
                Assert.AreEqual(1f, Time.timeScale);

                // 不能重复领取同一份奖励
                int coinsAfter = wallet.Coins;
                int weaponsAfter = inventory.Weapons.Count;
                int reserveAfter = inventory.ActiveWeapon.ReserveAmmo;
                PurchaseResult secondClaim = treasureManager.ClaimPendingReward();
                Assert.IsFalse(secondClaim.Success, "同一奖励不能重复领取");
                Assert.AreEqual(coinsAfter, wallet.Coins);
                Assert.AreEqual(weaponsAfter, inventory.Weapons.Count);
                Assert.AreEqual(reserveAfter, inventory.ActiveWeapon.ReserveAmmo);
                Assert.AreEqual(1, rewardClaimedEvents, "重复领取失败不应再次产生领取事件");
            }
            finally
            {
                GameEvents.TreasureRequested -= requestHandler;
            }
        }

        // ------------------------------------------------------------------
        // 非特殊波次 / 关闭特殊波次
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator NonSpecialWave_LastEnemyDeath_DoesNotDropChest()
        {
            GameObject enemyTemplate = CreateEnemyTemplate();
            CreatePool((enemyTemplate, 4, 16));

            EnemyDefinition enemyDefinition = CreateEnemyDefinition(enemyTemplate);
            // 特殊波次间隔 5，第 1 波不是特殊波
            WaveConfig waveConfig = CreateWaveConfig(new List<int> { 2 }, enemyDefinition, specialWaveInterval: 5, enableSpecialWaves: true);
            WaveScalingConfig scaling = Track(ScriptableObject.CreateInstance<WaveScalingConfig>());

            var gameManagerGo = Track(new GameObject("TestGameManager"));
            var gameManager = gameManagerGo.AddComponent<GameManager>();

            var playerGo = Track(new GameObject("TestPlayerTarget"));
            playerGo.AddComponent<CharacterHealth>();

            var spawnGo = Track(new GameObject("TestSpawnManager"));
            var spawnManager = spawnGo.AddComponent<SpawnManager>();
            SetField(spawnManager, "playerTarget", playerGo.transform);
            SetField(spawnManager, "scalingConfig", scaling);
            SetField(spawnManager, "randomSeed", 7);

            var waveGo = Track(new GameObject("TestWaveManager"));
            var waveManager = waveGo.AddComponent<WaveManager>();
            SetField(waveManager, "config", waveConfig);
            SetField(waveManager, "spawnManager", spawnManager);
            SetField(waveManager, "gameManager", gameManager);
            SetField(waveManager, "randomSeed", 7);

            int treasureRequests = 0;
            Action<Vector3> handler = _ => treasureRequests++;
            GameEvents.TreasureRequested += handler;
            try
            {
                yield return new WaitForSeconds(0.15f);

                List<EnemyController> enemies = GetActiveEnemies();
                Assert.AreEqual(2, enemies.Count);
                Assert.IsFalse(waveManager.IsCurrentWaveSpecial, "第 1 波在间隔 5 时不是特殊波");

                enemies[0].GetComponent<CharacterHealth>().TakeDamage(999);
                enemies[1].GetComponent<CharacterHealth>().TakeDamage(999);

                Assert.AreEqual(0, treasureRequests, "非特殊波次最后一只死亡不应请求宝箱");
                Assert.AreEqual(0, GetActivePickups().Count);
                Assert.AreEqual(WavePhase.Resting, waveManager.Phase);
                Assert.AreEqual(GameState.Resting, gameManager.CurrentState);
            }
            finally
            {
                GameEvents.TreasureRequested -= handler;
            }
        }

        // ------------------------------------------------------------------
        // 奖励过滤：已拥有武器不进入随机池；重复领取防护
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator TreasureReward_ExcludesOwnedWeapon_AlwaysOffersEligibleAmmo()
        {
            GameObject chestTemplate = CreatePickupTemplate(PickupType.TreasureChest, magnetRadius: 0f, collectRadius: 0.9f, maxLifetime: 120f);
            CreatePool((chestTemplate, 2, 4));

            WeaponDefinition pistol = CreateWeaponDefinition("pistol");
            WeaponDefinition rifle = CreateWeaponDefinition("rifle", magazineSize: 24, startingReserve: 30, maxReserve: 60);

            // 玩家已经拥有步枪 + 一把手枪，步枪商品不可再领取
            GameObject playerGo = CreatePlayer(
                new[] { pistol, rifle },
                out Wallet wallet,
                out WeaponInventory inventory,
                out CharacterStats stats,
                out _,
                out PlayerPickupCollector collector,
                startingCoins: 0);

            WeaponShopItem rifleItem = CreateWeaponShopItem("shop_rifle", 30, rifle);
            AmmoShopItem ammoItem = CreateAmmoShopItem("shop_ammo", 8, 10);
            ShopCatalog catalog = CreateCatalog(rifleItem, ammoItem);
            ShopManager shopManager = CreateShopManager(catalog, wallet, inventory, null, stats);

            // gameManager 传 null：不改变全局状态，仅验证奖励过滤与领取
            TreasureManager treasureManager = CreateTreasureManager(shopManager, chestTemplate, playerGo.transform, collector, null, randomSeed: 999);

            int offered = 0;
            treasureManager.OnRewardOffered += _ => offered++;

            Pickup chest = treasureManager.SpawnChest(playerGo.transform.position);
            Assert.IsNotNull(chest);
            Assert.IsTrue(treasureManager.HasChestOnGround);

            // 玩家站在宝箱上 → 自动拾取 → 打开奖励
            yield return null;
            yield return null;

            Assert.IsTrue(treasureManager.HasPendingReward);
            Assert.AreEqual(1, offered);
            Assert.AreSame(ammoItem, treasureManager.PendingReward, "唯一可领取商品是弹药，已拥有的步枪必须被排除");

            int reserveBefore = inventory.ActiveWeapon.ReserveAmmo;
            PurchaseResult result = treasureManager.ClaimPendingReward();
            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual(ammoItem.AmmoAmount, inventory.ActiveWeapon.ReserveAmmo - reserveBefore);
            Assert.AreEqual(0, wallet.Coins, "免费领取不改变金币");
            Assert.AreEqual(2, inventory.Weapons.Count, "不应重复获得步枪");
        }
    }
}
