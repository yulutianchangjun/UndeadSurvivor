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
using UndeadSurvivor.Experience;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Spawning;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段四 PlayMode 测试：波次完整循环（三计数器 + 状态机 + GameState 联动）、
    /// 刷怪点与波次成长、掉落与拾取奖励入账、钱包与经验规则。
    /// 所有对象在测试内用代码搭建，不依赖场景与磁盘资产。
    /// </summary>
    public class StageFourFlowTests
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
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"在 {target.GetType().Name} 上找不到字段 {fieldName}");
            field.SetValue(target, value);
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

        private EnemyDefinition CreateEnemyDefinition(
            GameObject prefab,
            int maxHealth = 30,
            float moveSpeed = 1.8f,
            float damage = 10f,
            float interval = 1f,
            float range = 0.9f)
        {
            EnemyDefinition definition = Track(ScriptableObject.CreateInstance<EnemyDefinition>());
            SetField(definition, "id", "test_enemy");
            SetField(definition, "displayName", "Test Enemy");
            SetField(definition, "prefab", prefab);
            SetField(definition, "maxHealth", maxHealth);
            SetField(definition, "moveSpeed", moveSpeed);
            SetField(definition, "attackDamage", damage);
            SetField(definition, "attackInterval", interval);
            SetField(definition, "attackRange", range);
            return definition;
        }

        private CharacterHealth CreatePlayerTarget(Vector3 position)
        {
            var go = Track(new GameObject("PlayerTarget"));
            go.transform.position = position;
            return go.AddComponent<CharacterHealth>();
        }

        private WaveConfig CreateWaveConfig(
            List<int> waveCounts,
            EnemyDefinition enemyDefinition,
            float initialDelay = 0.02f,
            float spawnInterval = 0.02f,
            float restDuration = 0.2f)
        {
            WaveConfig config = Track(ScriptableObject.CreateInstance<WaveConfig>());
            SetField(config, "explicitWaveCounts", waveCounts);
            SetField(config, "enemiesAddedPerWave", 5);
            SetField(config, "initialDelay", initialDelay);
            SetField(config, "spawnInterval", spawnInterval);
            SetField(config, "restDuration", restDuration);
            SetField(config, "specialWaveInterval", 5);
            SetField(config, "enableSpecialWaves", true);

            var group = new WaveEnemyGroup();
            SetField(group, "enemy", enemyDefinition);
            SetField(group, "minWave", 1);
            SetField(group, "weight", 1f);
            SetField(config, "enemyPool", new List<WaveEnemyGroup> { group });
            return config;
        }

        private GameObject CreatePickupTemplate(PickupType type)
        {
            var go = Track(new GameObject($"PickupTemplate_{type}"));
            var pickup = go.AddComponent<Pickup>();
            SetField(pickup, "type", type);
            SetField(pickup, "magnetRadius", 1.8f);
            SetField(pickup, "collectRadius", 0.55f);
            SetField(pickup, "magnetSpeed", 6f);
            SetField(pickup, "maxLifetime", 20f);
            go.SetActive(false);
            return go;
        }

        private DropEntry CreateDropEntry(PickupType type, int minAmount, int maxAmount, float chance)
        {
            var entry = new DropEntry();
            SetField(entry, "type", type);
            SetField(entry, "minAmount", minAmount);
            SetField(entry, "maxAmount", maxAmount);
            SetField(entry, "chance", chance);
            return entry;
        }

        private WeaponDefinition CreateWeaponDefinition()
        {
            WeaponDefinition definition = Track(ScriptableObject.CreateInstance<WeaponDefinition>());
            SetField(definition, "id", "test_weapon");
            SetField(definition, "displayName", "Test Weapon");
            SetField(definition, "baseDamage", 10f);
            SetField(definition, "fireInterval", 0.2f);
            SetField(definition, "magazineSize", 5);
            SetField(definition, "reloadTime", 1f);
            SetField(definition, "range", 10f);
            SetField(definition, "projectileSpeed", 10f);
            SetField(definition, "pierceCount", 0);
            SetField(definition, "firePattern", FirePattern.Single);
            SetField(definition, "projectilesPerShot", 1);
            SetField(definition, "spreadAngle", 0f);
            SetField(definition, "burstCount", 1);
            SetField(definition, "burstInterval", 0.05f);
            SetField(definition, "startingReserveAmmo", 20);
            SetField(definition, "maxReserveAmmo", 40);
            SetField(definition, "projectileHitRadius", 0.12f);
            return definition;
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

        // ------------------------------------------------------------------
        // 波次流程
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator WaveManager_FullCycle_TracksCountersAndGameStates()
        {
            GameObject template = CreateEnemyTemplate();
            CreatePool((template, 4, 16));

            // 移速 0，让敌人在出生点附近保持存活，便于观察计数
            EnemyDefinition definition = CreateEnemyDefinition(template, maxHealth: 30, moveSpeed: 0f);
            WaveConfig config = CreateWaveConfig(new List<int> { 2, 1 }, definition, initialDelay: 0.02f, spawnInterval: 0.02f, restDuration: 0.2f);
            WaveScalingConfig scaling = Track(ScriptableObject.CreateInstance<WaveScalingConfig>());

            CharacterHealth targetHealth = CreatePlayerTarget(Vector3.zero);

            var gameManagerGo = Track(new GameObject("TestGameManager"));
            var gameManager = gameManagerGo.AddComponent<GameManager>();

            var spawnGo = Track(new GameObject("TestSpawnManager"));
            var spawnManager = spawnGo.AddComponent<SpawnManager>();
            SetField(spawnManager, "playerTarget", targetHealth.transform);
            SetField(spawnManager, "scalingConfig", scaling);

            var waveGo = Track(new GameObject("TestWaveManager"));
            var waveManager = waveGo.AddComponent<WaveManager>();
            SetField(waveManager, "config", config);
            SetField(waveManager, "spawnManager", spawnManager);
            SetField(waveManager, "gameManager", gameManager);
            SetField(waveManager, "randomSeed", 12345);

            int startedCount = 0;
            int completedWave = -1;
            waveManager.OnWaveStarted += _ => startedCount++;
            waveManager.OnWaveCompleted += wave => completedWave = wave;

            // 首波延迟 + 生成两只（间隔 0.02s）
            yield return new WaitForSeconds(0.15f);

            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.AreEqual(1, waveManager.CurrentWave);
            Assert.AreEqual(2, waveManager.TotalToSpawn, "第 1 波应生成 2 只（显式配置）");
            Assert.AreEqual(0, waveManager.RemainingToSpawn, "两只都应已生成");
            Assert.AreEqual(2, waveManager.AliveCount);
            Assert.AreEqual(WavePhase.Fighting, waveManager.Phase);
            Assert.AreEqual(1, startedCount);
            Assert.AreEqual(-1, completedWave);

            List<EnemyController> enemies = GetActiveEnemies();
            Assert.AreEqual(2, enemies.Count, "对象池应实际生成 2 只敌人");

            // 击杀第 1 只：AliveCount-1，但本波未结束
            enemies[0].GetComponent<CharacterHealth>().TakeDamage(999);
            Assert.AreEqual(1, waveManager.AliveCount);
            Assert.AreEqual(WavePhase.Fighting, waveManager.Phase);
            Assert.AreEqual(-1, completedWave, "还有存活敌人时不应判定本波完成");

            // 击杀第 2 只：AliveCount=0 且 RemainingToSpawn=0 → 本波完成，进入休整
            enemies[1].GetComponent<CharacterHealth>().TakeDamage(999);
            Assert.AreEqual(0, waveManager.AliveCount);
            Assert.AreEqual(0, waveManager.RemainingToSpawn);
            Assert.AreEqual(WavePhase.Resting, waveManager.Phase);
            Assert.AreEqual(1, completedWave);
            Assert.AreEqual(GameState.Resting, gameManager.CurrentState, "本波清空后全局状态应进入 Resting");
            Assert.Greater(waveManager.RestTimeRemaining, 0f);

            // 休整结束自动开始第 2 波（数量 1）并恢复 Playing
            yield return new WaitForSeconds(0.35f);

            Assert.AreEqual(GameState.Playing, gameManager.CurrentState, "休整结束应恢复 Playing");
            Assert.AreEqual(2, waveManager.CurrentWave);
            Assert.AreEqual(1, waveManager.TotalToSpawn, "第 2 波应按显式配置生成 1 只");
            Assert.AreEqual(0, waveManager.RemainingToSpawn);
            Assert.AreEqual(1, waveManager.AliveCount);
            Assert.AreEqual(2, startedCount);
            Assert.AreEqual(WavePhase.Fighting, waveManager.Phase);
        }

        // ------------------------------------------------------------------
        // 生成点与波次成长
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator SpawnManager_Spawn_AppliesWaveScalingAndEdgeSpawnPoint()
        {
            GameObject template = CreateEnemyTemplate();
            CreatePool((template, 2, 8));

            EnemyDefinition definition = CreateEnemyDefinition(template, maxHealth: 30, moveSpeed: 2f, damage: 10f, interval: 1f, range: 0.9f);

            WaveScalingConfig scaling = Track(ScriptableObject.CreateInstance<WaveScalingConfig>());
            SetField(scaling, "healthGrowthPerWave", 0.5f);
            SetField(scaling, "damageGrowthPerWave", 0.25f);
            SetField(scaling, "moveSpeedGrowthPerWave", 0.1f);
            SetField(scaling, "moveSpeedGrowthCap", 0.5f);

            CharacterHealth targetHealth = CreatePlayerTarget(Vector3.zero);

            var spawnGo = Track(new GameObject("TestSpawnManager"));
            var spawnManager = spawnGo.AddComponent<SpawnManager>();
            SetField(spawnManager, "playerTarget", targetHealth.transform);
            SetField(spawnManager, "scalingConfig", scaling);
            SetField(spawnManager, "randomSeed", 42);

            // 第 1 波：基础属性
            EnemyController waveOne = spawnManager.Spawn(definition, 1);
            Assert.IsNotNull(waveOne);
            EnemyStats statsOne = waveOne.GetComponent<EnemyStats>();
            Assert.AreEqual(30, statsOne.MaxHealth);
            Assert.AreEqual(10f, statsOne.AttackDamage, 0.0001f);
            Assert.AreEqual(2f, statsOne.MoveSpeed, 0.0001f);
            Assert.AreEqual(30, waveOne.GetComponent<CharacterHealth>().CurrentHealth);

            // 第 3 波：生命 ×2、伤害 ×1.5、移速 ×1.2
            EnemyController waveThree = spawnManager.Spawn(definition, 3);
            Assert.IsNotNull(waveThree);
            EnemyStats statsThree = waveThree.GetComponent<EnemyStats>();
            Assert.AreEqual(60, statsThree.MaxHealth);
            Assert.AreEqual(15f, statsThree.AttackDamage, 0.0001f);
            Assert.AreEqual(2.4f, statsThree.MoveSpeed, 0.0001f);
            Assert.AreEqual(60, waveThree.GetComponent<CharacterHealth>().CurrentHealth);

            // 生成点位于地图四周边缘（矩形周界，向内缩进 0.6）
            Vector3 spawnPosition = waveThree.transform.position;
            Assert.LessOrEqual(Mathf.Abs(spawnPosition.x), 14.4001f);
            Assert.LessOrEqual(Mathf.Abs(spawnPosition.y), 7.4001f);
            bool onVerticalEdge = Mathf.Abs(Mathf.Abs(spawnPosition.x) - 14.4f) < 0.01f;
            bool onHorizontalEdge = Mathf.Abs(Mathf.Abs(spawnPosition.y) - 7.4f) < 0.01f;
            Assert.IsTrue(onVerticalEdge || onHorizontalEdge, $"生成点应在地图边缘周界上，实际为 {spawnPosition}");

            yield return null;
        }

        // ------------------------------------------------------------------
        // 掉落与拾取
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator DropManager_EnemyDeath_DropsPickupsThatGrantRewards()
        {
            GameObject coinTemplate = CreatePickupTemplate(PickupType.Coin);
            GameObject experienceTemplate = CreatePickupTemplate(PickupType.Experience);
            GameObject ammoTemplate = CreatePickupTemplate(PickupType.Ammo);
            CreatePool(
                (coinTemplate, 2, 8),
                (experienceTemplate, 2, 8),
                (ammoTemplate, 2, 8));

            // 掉落表：三种都必掉，数量固定便于断言
            DropTable table = Track(ScriptableObject.CreateInstance<DropTable>());
            SetField(table, "entries", new List<DropEntry>
            {
                CreateDropEntry(PickupType.Coin, 3, 3, 1f),
                CreateDropEntry(PickupType.Experience, 5, 5, 1f),
                CreateDropEntry(PickupType.Ammo, 4, 4, 1f)
            });

            // 玩家：钱包 / 经验 / 武器背包 / 拾取收集器
            var playerGo = Track(new GameObject("TestPlayer"));
            playerGo.SetActive(false);
            playerGo.transform.position = Vector3.zero;

            var wallet = playerGo.AddComponent<Wallet>();
            var curve = Track(ScriptableObject.CreateInstance<LevelCurveConfig>());
            var experience = playerGo.AddComponent<ExperienceManager>();
            SetField(experience, "curveConfig", curve);

            var inventory = playerGo.AddComponent<WeaponInventory>();
            SetField(inventory, "startingWeapons", new List<WeaponDefinition> { CreateWeaponDefinition() });

            var collector = playerGo.AddComponent<PlayerPickupCollector>();
            playerGo.SetActive(true);

            // 掉落管理器
            var dropGo = Track(new GameObject("TestDropManager"));
            var dropManager = dropGo.AddComponent<DropManager>();
            SetField(dropManager, "pickupTarget", playerGo.transform);
            SetField(dropManager, "pickupCollector", collector);
            SetField(dropManager, "coinPrefab", coinTemplate);
            SetField(dropManager, "experiencePrefab", experienceTemplate);
            SetField(dropManager, "ammoPrefab", ammoTemplate);
            SetField(dropManager, "dropScatterRadius", 0f);
            SetField(dropManager, "randomSeed", 7);

            // 敌人（死亡位置与玩家重合，便于拾取）
            EnemyDefinition enemyDefinition = CreateEnemyDefinition(null, maxHealth: 30, moveSpeed: 1f);
            SetField(enemyDefinition, "dropTable", table);

            var enemyGo = Track(new GameObject("TestEnemy"));
            enemyGo.transform.position = Vector3.zero;
            var body = enemyGo.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            enemyGo.AddComponent<CharacterHealth>();
            enemyGo.AddComponent<CharacterStateController>();
            enemyGo.AddComponent<CharacterAnimation>();
            enemyGo.AddComponent<EnemyStats>();
            enemyGo.AddComponent<EnemyMovement>();
            enemyGo.AddComponent<EnemyAttack>();
            enemyGo.AddComponent<EnemyHealth>();
            var enemy = enemyGo.AddComponent<EnemyController>();
            enemy.Initialize(enemyDefinition, null);

            // 击杀触发掉落：金币 3 + 经验 5 + 弹药 4
            enemyGo.GetComponent<CharacterHealth>().TakeDamage(999);
            Assert.AreEqual(3, GetActivePickups().Count, "三种掉落物都应生成（概率 100%）");

            yield return new WaitForSeconds(0.1f);

            Assert.AreEqual(3, wallet.Coins, "金币应入账");
            Assert.AreEqual(5, experience.CurrentExperience, "经验应入账（未达 20 升级线）");
            Assert.AreEqual(1, experience.Level);
            Assert.AreEqual(24, inventory.ActiveWeapon.ReserveAmmo, "备用弹药应从 20 增加到 24");
            Assert.AreEqual(0, GetActivePickups().Count, "被拾取的掉落物应回收到对象池");
        }

        // ------------------------------------------------------------------
        // 钱包与经验
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator WalletAndExperience_RulesAndLevelUps()
        {
            var go = Track(new GameObject("TestEconomy"));
            go.SetActive(false);

            var wallet = go.AddComponent<Wallet>();
            SetField(wallet, "startingCoins", 5);

            LevelCurveConfig curve = Track(ScriptableObject.CreateInstance<LevelCurveConfig>());
            SetField(curve, "baseExperience", 20);
            SetField(curve, "experienceGrowthPerLevel", 15);

            var experience = go.AddComponent<ExperienceManager>();
            SetField(experience, "curveConfig", curve);
            go.SetActive(true);

            // --- 钱包 ---
            int walletEvents = 0;
            int lastCoins = -1;
            wallet.OnCurrencyChanged += coins =>
            {
                walletEvents++;
                lastCoins = coins;
            };

            Assert.AreEqual(5, wallet.Coins);
            wallet.Add(10);
            Assert.AreEqual(15, wallet.Coins);
            Assert.AreEqual(15, lastCoins);
            Assert.AreEqual(1, walletEvents);

            Assert.IsFalse(wallet.TrySpend(20), "余额不足应拒绝扣款");
            Assert.AreEqual(15, wallet.Coins, "失败时不得改变余额");
            Assert.AreEqual(1, walletEvents, "失败时不得广播事件");

            Assert.IsTrue(wallet.TrySpend(5));
            Assert.AreEqual(10, wallet.Coins);
            Assert.AreEqual(2, walletEvents);

            wallet.Add(-3);
            wallet.Add(0);
            Assert.AreEqual(10, wallet.Coins);
            Assert.AreEqual(2, walletEvents);

            // --- 经验 ---
            int levelUps = 0;
            int lastLevel = 0;
            int progressEvents = 0;
            experience.OnLevelUp += level =>
            {
                levelUps++;
                lastLevel = level;
            };
            experience.OnProgressChanged += (_, _, _) => progressEvents++;

            Assert.AreEqual(1, experience.Level);
            Assert.AreEqual(20, experience.ExperienceToNextLevel);

            // 25 经验：升 2 级，溢出 5 保留，下一级需 35
            experience.AddExperience(25);
            Assert.AreEqual(2, experience.Level);
            Assert.AreEqual(5, experience.CurrentExperience);
            Assert.AreEqual(35, experience.ExperienceToNextLevel);
            Assert.AreEqual(1, levelUps);
            Assert.AreEqual(2, lastLevel);
            Assert.AreEqual(1, progressEvents);

            // 35 经验：升 3 级，溢出 5，下一级需 50
            experience.AddExperience(35);
            Assert.AreEqual(3, experience.Level);
            Assert.AreEqual(5, experience.CurrentExperience);
            Assert.AreEqual(50, experience.ExperienceToNextLevel);
            Assert.AreEqual(2, levelUps);

            // 200 经验一次连续升多级：5 + 200 = 205
            // L3→4 扣 50 余 155；L4→5 扣 65 余 90；L5→6 扣 80 余 10；下一级需 95
            experience.AddExperience(200);
            Assert.AreEqual(6, experience.Level);
            Assert.AreEqual(10, experience.CurrentExperience);
            Assert.AreEqual(95, experience.ExperienceToNextLevel);
            Assert.AreEqual(5, levelUps, "连续升 3 级应触发 3 次 OnLevelUp");

            // 0 / 负数经验忽略
            int before = progressEvents;
            experience.AddExperience(0);
            experience.AddExperience(-10);
            Assert.AreEqual(before, progressEvents);
            Assert.AreEqual(6, experience.Level);

            yield return null;
        }
    }
}
