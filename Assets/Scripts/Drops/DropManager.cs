using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Drops
{
    /// <summary>
    /// 掉落管理器：监听敌人死亡，按敌人的 DropTable 掷骰，从对象池生成对应拾取物。
    /// 职责边界：
    /// - 只负责「掉落判定与生成拾取物」，不处理敌人逻辑（通过 GameEvents.EnemyDied 获知死亡）；
    /// - 拾取物实际加金币/经验/弹药在 PlayerPickupCollector 中完成；
    /// - 掉落表来自 EnemyDefinition.DropTable，掉落规则不写在任何敌人代码里。
    /// 设计为场景对象，引用玩家的 Transform 与收集器由 Inspector 接线（测试可代码注入）。
    /// </summary>
    [DisallowMultipleComponent]
    public class DropManager : MonoBehaviour
    {
        [Header("Player")]
        [SerializeField] private Transform pickupTarget;
        [SerializeField] private PlayerPickupCollector pickupCollector;

        [Header("Wave End Auto Collect")]
        [Tooltip("波次清空时通知掉落物自动飞向玩家；新生成的最后一只怪的掉落物也会自动吸附。")]
        [SerializeField] private WaveManager waveManager;

        [Header("Pickup Prefabs")]
        [SerializeField] private GameObject coinPrefab;
        [SerializeField] private GameObject experiencePrefab;
        [SerializeField] private GameObject ammoPrefab;
        [SerializeField] private GameObject healthPrefab;

        [Header("Random")]
        [Tooltip("0 表示每次运行使用时间种子；非 0 用于复现问题。")]
        [SerializeField] private int randomSeed = 0;

        [Tooltip("掉落物的生成位置相对死亡位置的随机偏移范围（避免多个掉落物完全重叠）。")]
        [SerializeField, Min(0f)] private float dropScatterRadius = 0.35f;

        private System.Random _random;
        private readonly List<Pickup> _spawnedPickups = new List<Pickup>();
        private bool _autoCollectEnabled;

        /// <summary>当前是否处于波次清空后的自动吸附窗口（测试/调试用）。</summary>
        public bool AutoCollectEnabled => _autoCollectEnabled;

        private void Awake()
        {
            _random = randomSeed != 0 ? new System.Random(randomSeed) : new System.Random();
        }

        private void OnEnable()
        {
            GameEvents.EnemyDied += HandleEnemyDied;
            if (waveManager != null)
            {
                waveManager.OnWaveCompleted += HandleWaveCompleted;
                waveManager.OnWaveStarted += HandleWaveStarted;
            }
        }

        private void OnDisable()
        {
            GameEvents.EnemyDied -= HandleEnemyDied;
            if (waveManager != null)
            {
                waveManager.OnWaveCompleted -= HandleWaveCompleted;
                waveManager.OnWaveStarted -= HandleWaveStarted;
            }
        }

        /// <summary>波次清空：标记自动吸附，并让场上残留掉落物立即飞向玩家。</summary>
        private void HandleWaveCompleted(int wave)
        {
            _autoCollectEnabled = true;
            AutoCollectAllPickups();
        }

        /// <summary>新一波开始：关闭自动吸附窗口（新掉落物恢复普通磁吸规则）。</summary>
        private void HandleWaveStarted(int wave)
        {
            _autoCollectEnabled = false;
        }

        /// <summary>
        /// 让当前场上所有非宝箱拾取物进入自动吸附状态（可重复调用，已吸附的不会重复处理）。
        /// 波次清空时自动调用；测试也可直接调用验证。
        /// </summary>
        /// <returns>本次新开始自动吸附的拾取物数量。</returns>
        public int AutoCollectAllPickups()
        {
            int started = 0;
            for (int i = _spawnedPickups.Count - 1; i >= 0; i--)
            {
                Pickup pickup = _spawnedPickups[i];
                if (pickup == null)
                {
                    _spawnedPickups.RemoveAt(i);
                    continue;
                }

                if (!pickup.gameObject.activeSelf)
                {
                    continue;
                }

                if (pickup.Type == PickupType.TreasureChest || pickup.IsAutoCollecting)
                {
                    continue;
                }

                pickup.BeginAutoCollect();
                started++;
            }

            return started;
        }

        /// <summary>敌人死亡事件处理：读取其配置的 DropTable 并掷掉落。</summary>
        private void HandleEnemyDied(GameObject enemyObject)
        {
            if (enemyObject == null)
            {
                return;
            }

            EnemyController enemy = enemyObject.GetComponent<EnemyController>();
            if (enemy == null || enemy.Definition == null)
            {
                return;
            }

            RollDrops(enemy.Definition.DropTable, enemyObject.transform.position);
        }

        /// <summary>
        /// 按掉落表在指定位置掷出掉落物（各条目独立判定概率）。
        /// </summary>
        /// <param name="table">掉落表，可为 null（直接返回 0）。</param>
        /// <param name="position">掉落的中心世界坐标（通常是敌人死亡位置）。</param>
        /// <returns>实际生成的拾取物数量。</returns>
        public int RollDrops(DropTable table, Vector3 position)
        {
            if (table == null)
            {
                return 0;
            }

            int spawned = 0;
            var entries = table.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                DropEntry entry = entries[i];
                if (entry == null || entry.Chance <= 0f)
                {
                    continue;
                }

                // chance = 1 时必定掉落，避免随机数边界值影响必掉条目
                if (entry.Chance < 1f && _random.NextDouble() >= entry.Chance)
                {
                    continue;
                }

                int amount = entry.RollAmount(_random);
                if (amount <= 0)
                {
                    continue;
                }

                Vector3 scatter = dropScatterRadius > 0f
                    ? new Vector3(
                        ((float)_random.NextDouble() - 0.5f) * 2f * dropScatterRadius,
                        ((float)_random.NextDouble() - 0.5f) * 2f * dropScatterRadius,
                        0f)
                    : Vector3.zero;

                if (SpawnPickup(entry.Type, amount, position + scatter) != null)
                {
                    spawned++;
                }
            }

            return spawned;
        }

        /// <summary>生成一个指定类型/数量的拾取物（从对象池取）。</summary>
        public Pickup SpawnPickup(PickupType type, int amount, Vector3 position)
        {
            GameObject prefab = GetPickupPrefab(type);
            if (prefab == null)
            {
                Debug.LogWarning($"[DropManager] 未配置 {type} 类型的拾取物预制体。");
                return null;
            }

            if (PoolManager.Instance == null)
            {
                Debug.LogWarning("[DropManager] 场景中缺少 PoolManager。");
                return null;
            }

            Pickup pickup = PoolManager.Instance.Spawn<Pickup>(prefab, position, Quaternion.identity);
            if (pickup == null)
            {
                return null;
            }

            pickup.Launch(amount, pickupTarget, pickupCollector);
            if (_autoCollectEnabled && type != PickupType.TreasureChest)
            {
                // 波次清空的那一帧生成的掉落物（最后一只怪的掉落）也立即自动吸附
                pickup.BeginAutoCollect();
            }

            _spawnedPickups.Add(pickup);
            return pickup;
        }

        private GameObject GetPickupPrefab(PickupType type)
        {
            switch (type)
            {
                case PickupType.Coin:
                    return coinPrefab;
                case PickupType.Experience:
                    return experiencePrefab;
                case PickupType.Ammo:
                    return ammoPrefab;
                case PickupType.Health:
                    return healthPrefab;
                default:
                    return null;
            }
        }
    }
}
