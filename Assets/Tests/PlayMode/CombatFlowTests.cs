using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段三战斗系统 PlayMode 测试：对象池复用、武器开火/冷却/换弹/切枪、散射与点射策略、
    /// 子弹命中与穿透、敌人追击/攻击/死亡事件。
    /// 测试用对象全部在运行时用代码搭建，不依赖场景与磁盘资产。
    /// </summary>
    public class CombatFlowTests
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

        private GameObject CreateBulletTemplate()
        {
            var template = Track(new GameObject("BulletTemplate"));
            template.AddComponent<Projectile>();
            template.SetActive(false);
            return template;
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
            poolGo.SetActive(true); // 触发 Awake → 创建池
            return poolManager;
        }

        private WeaponDefinition CreateWeaponDefinition(
            FirePattern pattern,
            GameObject projectilePrefab,
            float damage = 10f,
            float fireInterval = 0.05f,
            int magazineSize = 5,
            float reloadTime = 0.1f,
            float range = 10f,
            float projectileSpeed = 20f,
            int pierceCount = 0,
            int projectilesPerShot = 1,
            float spreadAngle = 0f,
            int burstCount = 1,
            float burstInterval = 0.02f,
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
            SetField(definition, "pierceCount", pierceCount);
            SetField(definition, "firePattern", pattern);
            SetField(definition, "projectilesPerShot", projectilesPerShot);
            SetField(definition, "spreadAngle", spreadAngle);
            SetField(definition, "burstCount", burstCount);
            SetField(definition, "burstInterval", burstInterval);
            SetField(definition, "startingReserveAmmo", startingReserve);
            SetField(definition, "maxReserveAmmo", maxReserve);
            SetField(definition, "projectilePrefab", projectilePrefab);
            SetField(definition, "projectileHitRadius", 0.12f);
            return definition;
        }

        private WeaponController CreatePlayer(params WeaponDefinition[] weapons)
        {
            var playerGo = Track(new GameObject("TestPlayer"));
            playerGo.SetActive(false); // 先禁用，保证 startingWeapons 在 Awake 前注入
            playerGo.transform.position = Vector3.zero;

            var inventory = playerGo.AddComponent<WeaponInventory>();
            SetField(inventory, "startingWeapons", new List<WeaponDefinition>(weapons));

            var input = playerGo.AddComponent<PlayerInputReader>();

            var controller = playerGo.AddComponent<WeaponController>();
            SetField(controller, "inventory", inventory);
            SetField(controller, "input", input);
            SetField(controller, "muzzleOffset", Vector2.zero);

            playerGo.SetActive(true); // 触发 Awake（读取起始武器）
            return controller;
        }

        private WeaponInventory GetInventory(WeaponController controller)
        {
            return controller.GetComponent<WeaponInventory>();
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

        private EnemyDefinition CreateEnemyDefinition(int maxHealth, float moveSpeed, float damage, float interval, float range)
        {
            EnemyDefinition definition = Track(ScriptableObject.CreateInstance<EnemyDefinition>());
            SetField(definition, "id", "test_enemy");
            SetField(definition, "displayName", "Test Enemy");
            SetField(definition, "maxHealth", maxHealth);
            SetField(definition, "moveSpeed", moveSpeed);
            SetField(definition, "attackDamage", damage);
            SetField(definition, "attackInterval", interval);
            SetField(definition, "attackRange", range);
            return definition;
        }

        private EnemyController CreateEnemy(Vector3 position)
        {
            var go = Track(new GameObject("TestEnemy"));
            go.transform.position = position;

            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;

            var collider = go.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = 0.3f;

            go.AddComponent<CharacterHealth>();
            go.AddComponent<CharacterStateController>();
            go.AddComponent<CharacterAnimation>();
            go.AddComponent<EnemyStats>();
            go.AddComponent<EnemyMovement>();
            go.AddComponent<EnemyAttack>();
            go.AddComponent<EnemyHealth>();
            return go.AddComponent<EnemyController>();
        }

        // ------------------------------------------------------------------
        // 对象池
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator PoolManager_ReusesDespawnedInstance()
        {
            GameObject template = CreateBulletTemplate();
            PoolManager pool = CreatePool((template, 1, 4));

            Assert.AreEqual(1, pool.GetInactiveCount(template), "预热 1 个后应有 1 个空闲实例");

            Projectile first = pool.Spawn<Projectile>(template, Vector3.zero, Quaternion.identity);
            Assert.IsNotNull(first);
            Assert.AreEqual(0, pool.GetInactiveCount(template));
            Assert.IsTrue(first.gameObject.activeSelf);

            pool.Despawn(first);
            Assert.AreEqual(1, pool.GetInactiveCount(template));
            Assert.IsFalse(first.gameObject.activeSelf);

            Projectile second = pool.Spawn<Projectile>(template, Vector3.one, Quaternion.identity);
            Assert.AreSame(first, second, "再次取出应复用同一个实例而不是重新实例化");

            yield return null;
        }

        // ------------------------------------------------------------------
        // 武器控制器
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator WeaponController_Fire_ConsumesAmmoRunsCooldownAndSpawnsProjectile()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 2, 8));
            WeaponDefinition definition = CreateWeaponDefinition(FirePattern.Single, bulletTemplate);
            WeaponController controller = CreatePlayer(definition);
            WeaponInventory inventory = GetInventory(controller);
            WeaponInstance weapon = inventory.ActiveWeapon;

            Assert.AreEqual(5, weapon.AmmoInMagazine);
            Assert.IsTrue(controller.TryFire(Vector2.right));
            Assert.AreEqual(4, weapon.AmmoInMagazine);
            Assert.AreEqual(1, Object.FindObjectsOfType<Projectile>().Length);
            Assert.IsFalse(weapon.CanFire, "开火后应进入冷却");

            // 冷却未结束：再次开火失败且不耗弹
            Assert.IsFalse(controller.TryFire(Vector2.right));
            Assert.AreEqual(4, weapon.AmmoInMagazine);

            yield return new WaitForSeconds(definition.FireInterval + 0.05f);
            Assert.IsTrue(weapon.CanFire);
            Assert.IsTrue(controller.TryFire(Vector2.right));
            Assert.AreEqual(3, weapon.AmmoInMagazine);
            Assert.AreEqual(2, Object.FindObjectsOfType<Projectile>().Length);
        }

        [UnityTest]
        public IEnumerator WeaponController_Reload_TopsUpMagazineAfterReloadTime()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 2, 8));
            WeaponDefinition definition = CreateWeaponDefinition(FirePattern.Single, bulletTemplate, reloadTime: 0.15f, fireInterval: 0.02f);
            WeaponController controller = CreatePlayer(definition);
            WeaponInventory inventory = GetInventory(controller);
            WeaponInstance weapon = inventory.ActiveWeapon;

            Assert.IsTrue(controller.TryFire(Vector2.right));
            Assert.AreEqual(4, weapon.AmmoInMagazine);

            Assert.IsTrue(controller.TryReload());
            Assert.IsTrue(weapon.IsReloading);
            Assert.IsFalse(controller.TryFire(Vector2.right), "换弹期间不能开火");

            yield return new WaitForSeconds(0.2f);

            Assert.IsFalse(weapon.IsReloading);
            Assert.AreEqual(5, weapon.AmmoInMagazine);
            Assert.AreEqual(19, weapon.ReserveAmmo);
            Assert.IsTrue(controller.TryFire(Vector2.right), "换弹完成后应可再次开火");
        }

        [UnityTest]
        public IEnumerator WeaponController_EmptyMagazine_AutoStartsReloadOnTriggerPull()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 2, 8));
            WeaponDefinition definition = CreateWeaponDefinition(FirePattern.Single, bulletTemplate, magazineSize: 1, fireInterval: 0.01f, reloadTime: 0.1f);
            WeaponController controller = CreatePlayer(definition);
            WeaponInstance weapon = GetInventory(controller).ActiveWeapon;

            Assert.IsTrue(controller.TryFire(Vector2.right));
            Assert.AreEqual(0, weapon.AmmoInMagazine);

            yield return new WaitForSeconds(0.05f);

            // 空仓扣扳机：自动开始换弹
            Assert.IsFalse(controller.TryFire(Vector2.right));
            Assert.IsTrue(weapon.IsReloading);

            yield return new WaitForSeconds(0.15f);
            Assert.AreEqual(1, weapon.AmmoInMagazine);
            Assert.IsTrue(controller.TryFire(Vector2.right));
        }

        [UnityTest]
        public IEnumerator WeaponInventory_NextWeapon_SwitchesAndCancelsReload()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 4, 8));
            WeaponDefinition first = CreateWeaponDefinition(FirePattern.Single, bulletTemplate);
            WeaponDefinition second = CreateWeaponDefinition(FirePattern.Single, bulletTemplate, damage: 20f);
            WeaponController controller = CreatePlayer(first, second);
            WeaponInventory inventory = GetInventory(controller);

            Assert.AreEqual(0, inventory.ActiveIndex);
            Assert.AreSame(first, inventory.ActiveWeapon.Definition);

            // 当前武器开火并开始换弹，然后切枪：换弹应被取消
            controller.TryFire(Vector2.right);
            controller.TryReload();
            Assert.IsTrue(inventory.ActiveWeapon.IsReloading);

            Assert.IsTrue(inventory.NextWeapon());
            Assert.AreEqual(1, inventory.ActiveIndex);
            Assert.AreSame(second, inventory.ActiveWeapon.Definition);
            Assert.IsFalse(inventory.Weapons[0].IsReloading, "切走的武器应中断换弹");

            Assert.IsFalse(inventory.Equip(1), "装备当前武器应返回 false");
            Assert.IsTrue(inventory.Equip(0));
            Assert.AreEqual(0, inventory.ActiveIndex);

            yield return null;
        }

        // ------------------------------------------------------------------
        // 开火策略
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator SpreadStrategy_SpawnsConfiguredPellets_WithDifferentAngles()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 8, 16));
            WeaponDefinition definition = CreateWeaponDefinition(
                FirePattern.Spread, bulletTemplate,
                projectilesPerShot: 3, spreadAngle: 30f, projectileSpeed: 1f, range: 5f);
            WeaponController controller = CreatePlayer(definition);
            WeaponInstance weapon = GetInventory(controller).ActiveWeapon;

            Assert.IsTrue(controller.TryFire(Vector2.right));

            Projectile[] spawned = Object.FindObjectsOfType<Projectile>();
            Assert.AreEqual(3, spawned.Length, "散射应一次生成 3 枚弹丸");
            Assert.AreEqual(4, weapon.AmmoInMagazine, "散射一次只消耗 1 发弹药");

            var angles = new HashSet<int>();
            foreach (Projectile projectile in spawned)
            {
                angles.Add(Mathf.RoundToInt(projectile.transform.eulerAngles.z));
            }

            Assert.AreEqual(3, angles.Count, "三枚弹丸的飞行角度应互不相同");

            yield return null;
        }

        [UnityTest]
        public IEnumerator BurstStrategy_FiresConfiguredShotsOverTime()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 8, 16));
            WeaponDefinition definition = CreateWeaponDefinition(
                FirePattern.Burst, bulletTemplate,
                burstCount: 3, burstInterval: 0.03f, projectileSpeed: 1f, range: 5f);
            WeaponController controller = CreatePlayer(definition);
            WeaponInstance weapon = GetInventory(controller).ActiveWeapon;

            Assert.IsTrue(controller.TryFire(Vector2.right));
            Assert.AreEqual(4, weapon.AmmoInMagazine, "一次点射只消耗 1 发弹药");

            yield return new WaitForSeconds(0.15f);

            Assert.AreEqual(3, Object.FindObjectsOfType<Projectile>().Length, "点射应共发射 3 枚弹丸");
            Assert.IsFalse(weapon.IsReloading);
        }

        // ------------------------------------------------------------------
        // 子弹命中
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Projectile_HitsAndPiercesEnemies_DealsDamageAndDespawns()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 4, 8));
            WeaponDefinition definition = CreateWeaponDefinition(
                FirePattern.Single, bulletTemplate,
                damage: 15f, projectileSpeed: 25f, range: 8f, pierceCount: 1);
            WeaponController controller = CreatePlayer(definition);

            CharacterHealth nearEnemy = CreateDummyTarget(new Vector3(1.5f, 0f, 0f));
            CharacterHealth farEnemy = CreateDummyTarget(new Vector3(2.5f, 0f, 0f));

            Assert.IsTrue(controller.TryFire(Vector2.right));

            yield return new WaitForSeconds(0.3f);

            Assert.AreEqual(85, nearEnemy.CurrentHealth, "近距离敌人应受到 15 点伤害");
            Assert.AreEqual(85, farEnemy.CurrentHealth, "穿透后远距离敌人也应受到 15 点伤害");
            Assert.AreEqual(0, Object.FindObjectsOfType<Projectile>().Length, "穿透耗尽后子弹应回收到对象池");
        }

        [UnityTest]
        public IEnumerator Projectile_SpawnsOnOwner_IgnoresOwner()
        {
            GameObject bulletTemplate = CreateBulletTemplate();
            CreatePool((bulletTemplate, 4, 8));
            WeaponDefinition definition = CreateWeaponDefinition(FirePattern.Single, bulletTemplate, damage: 15f);
            WeaponController controller = CreatePlayer(definition);
            CharacterHealth ownerHealth = controller.GetComponent<CharacterHealth>();

            // 玩家自己也有 CharacterHealth（带了碰撞体）时不能被自己的子弹打中
            if (ownerHealth == null)
            {
                ownerHealth = controller.gameObject.AddComponent<CharacterHealth>();
            }

            var ownCollider = controller.gameObject.AddComponent<CircleCollider2D>();
            ownCollider.radius = 0.4f;

            Assert.IsTrue(controller.TryFire(Vector2.right));

            yield return new WaitForSeconds(0.15f);

            Assert.AreEqual(100, ownerHealth.CurrentHealth, "开火者不应被自己的子弹伤害");
        }

        // ------------------------------------------------------------------
        // 敌人
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Enemy_FollowsTargetAndAttacksInRange()
        {
            CharacterHealth targetHealth = CreateDummyTarget(Vector3.zero);
            EnemyDefinition definition = CreateEnemyDefinition(maxHealth: 30, moveSpeed: 6f, damage: 10f, interval: 0.15f, range: 0.9f);
            EnemyController enemy = CreateEnemy(new Vector3(3f, 0f, 0f));

            enemy.Initialize(definition, targetHealth.transform);

            var stats = enemy.GetComponent<EnemyStats>();
            var enemyHealth = enemy.GetComponent<CharacterHealth>();
            Assert.AreEqual(30, stats.MaxHealth);
            Assert.AreEqual(30, enemyHealth.CurrentHealth);
            Assert.AreEqual(30, enemyHealth.MaxHealth);

            float startX = enemy.transform.position.x;

            yield return new WaitForSeconds(0.25f);
            Assert.Less(enemy.transform.position.x, startX - 0.3f, "敌人应朝目标移动");

            yield return new WaitForSeconds(1.0f);
            Assert.Less(Mathf.Abs(enemy.transform.position.x), 1.5f, "敌人应接近并停在攻击距离附近");
            Assert.Less(targetHealth.CurrentHealth, 100, "进入攻击距离后应开始对玩家造成伤害");
            Assert.AreEqual(CharacterState.Attack, enemy.GetComponent<CharacterStateController>().CurrentState);
        }

        [UnityTest]
        public IEnumerator Enemy_Death_RaisesEnemyDiedOnce_DisablesColliderAndEntersDeadState()
        {
            EnemyDefinition definition = CreateEnemyDefinition(30, 2f, 5f, 1f, 0.9f);
            EnemyController enemy = CreateEnemy(new Vector3(2f, 0f, 0f));
            enemy.Initialize(definition, null);

            var enemyHealth = enemy.GetComponent<EnemyHealth>();
            var health = enemy.GetComponent<CharacterHealth>();
            var collider = enemy.GetComponent<Collider2D>();
            var stateController = enemy.GetComponent<CharacterStateController>();

            int diedEvents = 0;
            GameObject diedObject = null;
            System.Action<GameObject> handler = go =>
            {
                diedEvents++;
                diedObject = go;
            };

            GameEvents.EnemyDied += handler;
            try
            {
                Assert.IsNotNull(enemyHealth);
                Assert.IsTrue(collider.enabled);

                health.TakeDamage(999);

                Assert.IsTrue(health.IsDead);
                Assert.AreEqual(1, diedEvents, "死亡事件应只触发一次");
                Assert.AreSame(enemy.gameObject, diedObject);
                Assert.IsFalse(collider.enabled, "死亡后碰撞体应关闭，避免尸体挡子弹");
                Assert.AreEqual(CharacterState.Dead, stateController.CurrentState);
                Assert.AreEqual(0, health.CurrentHealth);

                // 再次受伤不应重复触发
                health.TakeDamage(10);
                Assert.AreEqual(1, diedEvents);
            }
            finally
            {
                GameEvents.EnemyDied -= handler;
            }

            yield return null;
        }
    }
}
