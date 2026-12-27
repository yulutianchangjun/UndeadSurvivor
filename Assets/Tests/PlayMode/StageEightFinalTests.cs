using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Drops;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.UI;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段八最终集成与生命周期测试（针对最终源码补齐的回归保护）：
    /// 1. 对象池复用敌人：死亡时关闭的碰撞体在重新出生时恢复，复用后的敌人仍能被子弹命中；
    /// 2. 暂停（timeScale = 0）：敌人、子弹、掉落物寿命全部冻结，恢复后继续推进；
    /// 3. 场景卸载：静态事件订阅全部退订、静态实例清空、即使卸载前处于暂停态也恢复 timeScale；
    /// 4. 对象池压力：大量借出/归还后实例数量保持稳定（不随使用次数增长）。
    /// </summary>
    public class StageEightFinalTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();
        private bool _gameSceneLoaded;
        private bool _menuSceneLoaded;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_menuSceneLoaded)
            {
                Scene menu = SceneManager.GetSceneByName(SceneNames.MainMenu);
                if (menu.IsValid() && menu.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(menu);
                }

                _menuSceneLoaded = false;
                yield return null;
            }

            if (_gameSceneLoaded)
            {
                Scene scene = SceneManager.GetSceneByName(SceneNames.Game);
                if (scene.IsValid() && scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }

                _gameSceneLoaded = false;
                yield return null;
            }

            if (SceneManager.GetActiveScene().name == SceneNames.Game || SceneManager.GetActiveScene().name == SceneNames.MainMenu)
            {
                Scene fallback = SceneManager.CreateScene("StageEightFallback");
                SceneManager.SetActiveScene(fallback);
            }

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
            poolGo.SetActive(false); // 先禁用，保证 entries 在 Awake 前注入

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
            poolGo.SetActive(true); // 触发 Awake → 建池并预热
            return poolManager;
        }

        private GameObject CreateBulletTemplate()
        {
            var template = Track(new GameObject("BulletTemplate"));
            template.AddComponent<Projectile>();
            template.SetActive(false);
            return template;
        }

        private GameObject CreateEnemyTemplate(float deathDespawnDelay = 0.02f)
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
            var controller = template.AddComponent<EnemyController>();
            SetField(controller, "deathDespawnDelay", deathDespawnDelay);

            template.SetActive(false);
            return template;
        }

        private EnemyDefinition CreateEnemyDefinition(GameObject prefab, int maxHealth, float moveSpeed, float damage, float interval, float range)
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

        private WeaponDefinition CreateWeaponDefinition(GameObject bulletPrefab, float damage, float range, float speed)
        {
            WeaponDefinition definition = Track(ScriptableObject.CreateInstance<WeaponDefinition>());
            SetField(definition, "id", "test_weapon");
            SetField(definition, "displayName", "Test Weapon");
            SetField(definition, "baseDamage", damage);
            SetField(definition, "fireInterval", 0.05f);
            SetField(definition, "magazineSize", 5);
            SetField(definition, "reloadTime", 0.1f);
            SetField(definition, "range", range);
            SetField(definition, "projectileSpeed", speed);
            SetField(definition, "pierceCount", 0);
            SetField(definition, "projectilePrefab", bulletPrefab);
            SetField(definition, "projectileHitRadius", 0.15f);
            SetField(definition, "startingReserveAmmo", 10);
            SetField(definition, "maxReserveAmmo", 20);
            return definition;
        }

        private GameObject CreatePickupTemplate(PickupType type, float magnetRadius, float collectRadius, float magnetSpeed, float maxLifetime)
        {
            var go = Track(new GameObject($"PickupTemplate_{type}"));
            var pickup = go.AddComponent<Pickup>();
            SetField(pickup, "type", type);
            SetField(pickup, "magnetRadius", magnetRadius);
            SetField(pickup, "collectRadius", collectRadius);
            SetField(pickup, "magnetSpeed", magnetSpeed);
            SetField(pickup, "maxLifetime", maxLifetime);
            go.SetActive(false);
            return go;
        }

        // ------------------------------------------------------------------
        // 1. 对象池复用的敌人：碰撞体恢复与再次被击杀
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator ReusedEnemy_RestoresCollider_AndCanBeHitByProjectilesAgain()
        {
            GameObject enemyTemplate = CreateEnemyTemplate();
            GameObject bulletTemplate = CreateBulletTemplate();
            PoolManager pool = CreatePool((enemyTemplate, 1, 4), (bulletTemplate, 2, 8));
            EnemyDefinition enemyDefinition = CreateEnemyDefinition(enemyTemplate, 30, 0f, 10f, 1f, 0.9f);
            WeaponDefinition weaponDefinition = CreateWeaponDefinition(bulletTemplate, 10f, range: 2f, speed: 30f);
            var enemyPosition = new Vector3(1.5f, 0f, 0f);

            // 第一次出生：应可被子弹命中（30 → 20）
            EnemyController first = pool.Spawn<EnemyController>(enemyTemplate, enemyPosition, Quaternion.identity);
            Assert.IsNotNull(first);
            first.Initialize(enemyDefinition, null, 1, null);
            yield return null;

            CharacterHealth firstHealth = first.GetComponent<CharacterHealth>();
            Collider2D firstCollider = first.GetComponent<Collider2D>();
            Assert.AreEqual(30, firstHealth.CurrentHealth);
            Assert.IsTrue(firstCollider.enabled, "新生敌人碰撞体应启用");

            Assert.IsNotNull(Projectile.Spawn(weaponDefinition, Vector2.zero, Vector2.right, 10f, null));
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(20, firstHealth.CurrentHealth, "第一只敌人应被子弹命中扣 10 血");

            // 击杀 → 碰撞体关闭 → 延迟后归还对象池
            firstHealth.TakeDamage(999);
            Assert.IsTrue(firstHealth.IsDead);
            Assert.IsFalse(firstCollider.enabled, "死亡瞬间碰撞体应关闭（避免尸体挡子弹）");

            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(first.gameObject.activeSelf, "死亡动画延迟后应归还对象池");

            // 复用同一实例：必须恢复血量/状态/碰撞体，并且能再次被子弹命中（阶段八修复点）
            EnemyController second = pool.Spawn<EnemyController>(enemyTemplate, enemyPosition, Quaternion.identity);
            Assert.AreSame(first, second, "对象池应复用之前的敌人实例");
            second.Initialize(enemyDefinition, null, 1, null);
            yield return null;

            CharacterHealth secondHealth = second.GetComponent<CharacterHealth>();
            Assert.IsFalse(secondHealth.IsDead, "复用后应恢复存活");
            Assert.AreEqual(30, secondHealth.CurrentHealth, "复用后应回满生命");
            Assert.IsTrue(firstCollider.enabled, "复用后必须重新启用碰撞体（否则子弹 CircleCast 永远打不中）");
            Assert.AreEqual(CharacterState.Idle, second.GetComponent<CharacterStateController>().CurrentState, "复用后状态应重置为 Idle");

            Assert.IsNotNull(Projectile.Spawn(weaponDefinition, Vector2.zero, Vector2.right, 10f, null));
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(20, secondHealth.CurrentHealth, "复用后的敌人应再次被子弹命中扣 10 血");
        }

        // ------------------------------------------------------------------
        // 2. 暂停冻结：敌人移动、子弹飞行、掉落物寿命
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Pause_FreezesEnemyProjectileAndPickupLifetime_ThenResumes()
        {
            var managerGo = Track(new GameObject("TestGameManager"));
            var gameManager = managerGo.AddComponent<GameManager>();
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);

            GameObject enemyTemplate = CreateEnemyTemplate(deathDespawnDelay: 0.1f);
            GameObject bulletTemplate = CreateBulletTemplate();
            GameObject pickupTemplate = CreatePickupTemplate(PickupType.Coin, magnetRadius: 2f, collectRadius: 0.5f, magnetSpeed: 5f, maxLifetime: 0.4f);
            PoolManager pool = CreatePool((enemyTemplate, 1, 2), (bulletTemplate, 2, 4), (pickupTemplate, 1, 2));

            // 目标：让敌人向右移动的假玩家；掉落物目标放在远处，避免吸附/拾取干扰寿命测试
            var targetGo = Track(new GameObject("Target"));
            targetGo.transform.position = new Vector3(5f, 0f, 0f);
            targetGo.AddComponent<CharacterHealth>();
            var pickupTargetGo = Track(new GameObject("PickupTarget"));
            pickupTargetGo.transform.position = new Vector3(-5f, 0f, 0f);
            var collector = pickupTargetGo.AddComponent<PlayerPickupCollector>();

            EnemyDefinition enemyDefinition = CreateEnemyDefinition(enemyTemplate, 30, 2f, 1f, 1f, 0.9f);
            EnemyController enemy = pool.Spawn<EnemyController>(enemyTemplate, Vector3.zero, Quaternion.identity);
            enemy.Initialize(enemyDefinition, targetGo.transform, 1, null);

            WeaponDefinition weaponDefinition = CreateWeaponDefinition(bulletTemplate, 5f, range: 10f, speed: 10f);
            Projectile projectile = Projectile.Spawn(weaponDefinition, new Vector2(0f, 2f), Vector2.right, 5f, null);
            Assert.IsNotNull(projectile);

            Pickup pickup = pool.Spawn<Pickup>(pickupTemplate, new Vector3(0f, -2f, 0f), Quaternion.identity);
            pickup.Launch(3, pickupTargetGo.transform, collector);

            yield return new WaitForSeconds(0.12f);
            Assert.IsTrue(pickup.gameObject.activeSelf, "暂停前掉落物应仍在场");

            // 暂停：冻结一切（timeScale = 0）
            Assert.IsTrue(gameManager.RequestState(GameState.Paused));
            Assert.AreEqual(0f, Time.timeScale);
            float enemyX = enemy.transform.position.x;
            float bulletX = projectile.transform.position.x;
            Vector3 pickupPosition = pickup.transform.position;
            Assert.Greater(enemyX, 0.05f, "暂停前敌人应已开始移动");

            // 用真实时间等待 0.3 秒（超过掉落物 0.4 秒寿命的一半以上）：不应发生任何变化
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(enemyX, enemy.transform.position.x, 0.0005f, "暂停时敌人不应移动");
            Assert.AreEqual(bulletX, projectile.transform.position.x, 0.0005f, "暂停时子弹不应飞行");
            Assert.IsTrue(pickup.gameObject.activeSelf, "暂停时掉落物寿命不应流逝");
            Assert.AreEqual(pickupPosition, pickup.transform.position, "暂停时掉落物不应移动");

            // 恢复：继续推进；掉落物剩余寿命约 0.28 秒，再等 0.35 秒应自然回收
            Assert.IsTrue(gameManager.RequestState(GameState.Playing));
            Assert.AreEqual(1f, Time.timeScale);
            yield return new WaitForSeconds(0.35f);
            Assert.Greater(enemy.transform.position.x, enemyX + 0.2f, "恢复后敌人应继续追击");
            Assert.Greater(projectile.transform.position.x, bulletX + 1f, "恢复后子弹应继续飞行");
            Assert.IsFalse(pickup.gameObject.activeSelf, "恢复后掉落物寿命继续计时并超时回收");
        }

        // ------------------------------------------------------------------
        // 3. 场景卸载：静态事件订阅退订、静态实例清空、timeScale 恢复
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator UnloadingGameScene_ReleasesStaticEventsAndInstances_AndRestoresTimeScale()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneNames.Game, LoadSceneMode.Additive);
            Assert.IsNotNull(load, "Game 场景应已加入 Build Settings");
            while (!load.isDone)
            {
                yield return null;
            }

            Scene gameScene = SceneManager.GetSceneByName(SceneNames.Game);
            SceneManager.SetActiveScene(gameScene);
            _gameSceneLoaded = true;
            yield return null;
            yield return null;

            // 场景对象在 OnEnable 中订阅了全局事件
            Assert.IsNotNull(GetStaticEventHandlers("PlayerDied"), "GameManager 应订阅 PlayerDied");
            Assert.IsNotNull(GetStaticEventHandlers("EnemyDied"), "WaveManager/DropManager 应订阅 EnemyDied");
            Assert.IsNotNull(GetStaticEventHandlers("TreasureRequested"), "TreasureManager 应订阅 TreasureRequested");

            Assert.IsNotNull(GameManager.Instance);
            Assert.IsNotNull(PoolManager.Instance);
            Assert.IsNotNull(UndeadSurvivor.Treasure.TreasureManager.Instance);

            // 以暂停态离开场景，验证卸载后时间流速被恢复（避免下一次加载继承 timeScale = 0）
            Assert.IsTrue(GameManager.Instance.RequestState(GameState.Paused));
            Assert.AreEqual(0f, Time.timeScale);

            yield return SceneManager.UnloadSceneAsync(gameScene);
            _gameSceneLoaded = false;
            yield return null;
            yield return null;

            Assert.IsNull(GameManager.Instance, "卸载后 GameManager.Instance 应清空");
            Assert.IsNull(PoolManager.Instance, "卸载后 PoolManager.Instance 应清空");
            Assert.IsNull(UndeadSurvivor.Treasure.TreasureManager.Instance, "卸载后 TreasureManager.Instance 应清空");
            Assert.IsNull(GetStaticEventHandlers("PlayerDied"), "卸载后不应残留 PlayerDied 订阅");
            Assert.IsNull(GetStaticEventHandlers("EnemyDied"), "卸载后不应残留 EnemyDied 订阅");
            Assert.IsNull(GetStaticEventHandlers("TreasureRequested"), "卸载后不应残留 TreasureRequested 订阅");
            Assert.AreEqual(1f, Time.timeScale, "卸载场景后应恢复 timeScale = 1");
        }

        private static Delegate GetStaticEventHandlers(string eventName)
        {
            FieldInfo field = typeof(GameEvents).GetField(eventName, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"GameEvents 中找不到事件 {eventName}");
            return field.GetValue(null) as Delegate;
        }

        // ------------------------------------------------------------------
        // 4. 对象池压力：反复借出归还后实例数不增长
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Pool_RepeatedSpawnDespawn_KeepsInstanceCountStable()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            PoolManager pool = CreatePool((bulletTemplate, 4, 16));
            int baselineInstances = pool.GetComponentsInChildren<Projectile>(includeInactive: true).Length;
            Assert.AreEqual(4, baselineInstances, "预热后应恰好创建 4 个实例");

            // 同时借出全部 4 个（取完池内空闲对象），验证互不相同
            var borrowed = new HashSet<Projectile>();
            for (int i = 0; i < 4; i++)
            {
                Projectile p = pool.Spawn<Projectile>(bulletTemplate, Vector3.zero, Quaternion.identity);
                Assert.IsNotNull(p);
                Assert.IsTrue(borrowed.Add(p), "同时借出的实例应互不相同");
            }

            foreach (Projectile p in borrowed)
            {
                pool.Despawn(p);
            }

            // 300 次借出/归还循环：复用空闲实例，不应再创建新实例
            for (int i = 0; i < 300; i++)
            {
                Projectile p = pool.Spawn<Projectile>(bulletTemplate, new Vector3(i * 0.01f, 0f, 0f), Quaternion.identity);
                Assert.IsNotNull(p);
                pool.Despawn(p);
            }

            Assert.AreEqual(4, pool.GetInactiveCount(bulletTemplate), "全部归还后空闲实例应回到 4");
            Assert.AreEqual(4, pool.GetComponentsInChildren<Projectile>(includeInactive: true).Length, "反复借出归还后实例总数不应增长");

            yield return null;
        }

        // ------------------------------------------------------------------
        // 5. 主菜单场景：标题、按钮接线与最终版操作提示
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator MainMenuScene_Loads_WithWiredButtonsAndFinalHintText()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneNames.MainMenu, LoadSceneMode.Additive);
            Assert.IsNotNull(load, "MainMenu 场景应已加入 Build Settings");
            while (!load.isDone)
            {
                yield return null;
            }

            Scene menuScene = SceneManager.GetSceneByName(SceneNames.MainMenu);
            SceneManager.SetActiveScene(menuScene);
            _menuSceneLoaded = true;
            yield return null;
            yield return null;

            Assert.IsNotNull(GameObject.Find("Canvas"), "主菜单应包含 Canvas");
            Assert.IsNotNull(GameObject.Find("Global Light 2D"), "主菜单应包含 Global Light 2D");
            Assert.IsNotNull(GameObject.Find("TitleUndead"), "主菜单应包含标题（上）");
            Assert.IsNotNull(GameObject.Find("TitleSurvivor"), "主菜单应包含标题（下）");

            var controller = UnityEngine.Object.FindObjectOfType<MainMenuController>();
            Assert.IsNotNull(controller, "主菜单应包含 MainMenuController");

            // 按钮在 Inspector 中应已接线（否则点击无反应）
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Button startButton = GameObject.Find("StartButton").GetComponent<Button>();
            Button quitButton = GameObject.Find("QuitButton").GetComponent<Button>();
            Assert.IsNotNull(startButton, "主菜单应包含开始按钮");
            Assert.IsNotNull(quitButton, "主菜单应包含退出按钮");
            Assert.AreSame(startButton, typeof(MainMenuController).GetField("startButton", flags).GetValue(controller), "开始按钮应已接线");
            Assert.AreSame(quitButton, typeof(MainMenuController).GetField("quitButton", flags).GetValue(controller), "退出按钮应已接线");

            Text footer = GameObject.Find("Footer").GetComponent<Text>();
            Assert.IsNotNull(footer, "主菜单应包含底部提示");
            Assert.IsTrue(footer.text.Contains("B 商店"), $"底部提示应为最终操作说明：{footer.text}");
            Assert.IsFalse(footer.text.Contains("阶段二"), "底部提示不应残留开发阶段文案");

            Assert.IsNull(GameManager.Instance, "主菜单场景不应创建 GameManager");
            Assert.AreEqual(1f, Time.timeScale, "主菜单时间流速应为 1");
        }
    }
}
