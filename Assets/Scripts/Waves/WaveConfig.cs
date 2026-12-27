using System;
using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Enemies;

namespace UndeadSurvivor.Waves
{
    /// <summary>波次流程阶段。Wait → Spawning（生成中）→ Fighting（全部生成完毕、清场中）→ Resting（休整）→ 下一波</summary>
    public enum WavePhase
    {
        /// <summary>等待开始（首批延迟或初始化）。</summary>
        Waiting,

        /// <summary>正在按间隔生成本波敌人。</summary>
        Spawning,

        /// <summary>本波敌人已全部生成，等待玩家清场。</summary>
        Fighting,

        /// <summary>本波已清空，休整倒计时中（可打开商店）。</summary>
        Resting
    }

    /// <summary>
    /// 波次成长配置（ScriptableObject）。
    /// 为什么单独成资产：敌人成长曲线是全局难度旋钮，集中在一处调整即可，不需要改 Enemy 脚本或逐波配置每个怪。
    /// 公式（wave 从 1 开始）：
    ///   生命 = round(base * (1 + healthGrowthPerWave * (wave - 1)))
    ///   伤害 = base * (1 + damageGrowthPerWave * (wave - 1))
    ///   移速 = base * (1 + min(moveSpeedGrowthPerWave * (wave - 1), moveSpeedGrowthCap))
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Waves/Wave Scaling Config", fileName = "WaveScalingConfig")]
    public class WaveScalingConfig : ScriptableObject
    {
        [Header("Per-Wave Growth")]
        [SerializeField, Min(0f)] private float healthGrowthPerWave = 0.12f;
        [SerializeField, Min(0f)] private float damageGrowthPerWave = 0.08f;
        [SerializeField, Min(0f)] private float moveSpeedGrowthPerWave = 0.03f;

        [Header("Caps")]
        [Tooltip("移速成长上限（相对基础值的最大增幅，例如 0.5 表示最多 +50%）。")]
        [SerializeField, Min(0f)] private float moveSpeedGrowthCap = 0.5f;

        /// <summary>按波次计算敌人生命值。</summary>
        public int ScaleHealth(int baseHealth, int wave)
        {
            float factor = 1f + healthGrowthPerWave * StepsFromWaveOne(wave);
            return Mathf.Max(1, Mathf.RoundToInt(baseHealth * factor));
        }

        /// <summary>按波次计算敌人攻击伤害。</summary>
        public float ScaleDamage(float baseDamage, int wave)
        {
            return baseDamage * (1f + damageGrowthPerWave * StepsFromWaveOne(wave));
        }

        /// <summary>按波次计算敌人移动速度（受上限约束）。</summary>
        public float ScaleMoveSpeed(float baseSpeed, int wave)
        {
            float growth = Mathf.Min(moveSpeedGrowthPerWave * StepsFromWaveOne(wave), moveSpeedGrowthCap);
            return baseSpeed * (1f + growth);
        }

        private static int StepsFromWaveOne(int wave)
        {
            return Mathf.Max(0, wave - 1);
        }
    }

    /// <summary>敌人池中的一组：某类敌人从第几波开始出现、被选中的权重。</summary>
    [Serializable]
    public class WaveEnemyGroup
    {
        [SerializeField] private EnemyDefinition enemy;

        [Tooltip("从第几波开始可以出现。")]
        [SerializeField, Min(1)] private int minWave = 1;

        [Tooltip("加权随机权重，越大越容易出现。")]
        [SerializeField, Min(0f)] private float weight = 1f;

        public EnemyDefinition Enemy => enemy;
        public int MinWave => minWave;
        public float Weight => weight;
    }

    /// <summary>
    /// 波次规则配置（ScriptableObject）。
    /// - 每波怪物总数：优先读 explicitWaveCounts（第 1..N 波显式数量），之后的波次按 enemiesAddedPerWave 线性递增；
    /// - 波次组成：按敌人池的权重与解锁波次随机；
    /// - 时间参数：首波延迟、生成间隔、休整时长、特殊波次间隔（阶段六宝箱使用）。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Waves/Wave Config", fileName = "WaveConfig")]
    public class WaveConfig : ScriptableObject
    {
        [Header("Enemy Count Per Wave")]
        [Tooltip("第 1..N 波的固定怪物数量（例如 10/15/20/25/30）。")]
        [SerializeField] private List<int> explicitWaveCounts = new List<int> { 10, 15, 20, 25, 30 };

        [Tooltip("超出显式列表后的波次，每波增加的数量。")]
        [SerializeField, Min(0)] private int enemiesAddedPerWave = 5;

        [Header("Timing")]
        [SerializeField, Min(0f)] private float initialDelay = 1f;
        [SerializeField, Min(0.05f)] private float spawnInterval = 0.6f;
        [SerializeField, Min(0f)] private float restDuration = 8f;

        [Header("Special Waves")]
        [Tooltip("每隔多少波触发一次特殊波次（默认每 5 波；阶段六宝箱使用）。")]
        [SerializeField, Min(1)] private int specialWaveInterval = 5;
        [SerializeField] private bool enableSpecialWaves = true;

        [Header("Enemy Pool")]
        [SerializeField] private List<WaveEnemyGroup> enemyPool = new List<WaveEnemyGroup>();

        /// <summary>首波开始前的等待时间（秒）。</summary>
        public float InitialDelay => initialDelay;

        /// <summary>相邻两只敌人的生成间隔（秒）。</summary>
        public float SpawnInterval => spawnInterval;

        /// <summary>每波结束后的休整时长（秒）。</summary>
        public float RestDuration => restDuration;

        /// <summary>特殊波次间隔（波）。</summary>
        public int SpecialWaveInterval => specialWaveInterval;

        /// <summary>是否启用特殊波次。</summary>
        public bool EnableSpecialWaves => enableSpecialWaves;

        /// <summary>敌人池配置（只读）。</summary>
        public IReadOnlyList<WaveEnemyGroup> EnemyPool => enemyPool;

        /// <summary>
        /// 计算指定波次（从 1 开始）的怪物总数。
        /// 显式列表内直接返回，超出后按最后一波数量 + 每波增量线性递增。
        /// </summary>
        public int GetWaveEnemyCount(int wave)
        {
            wave = Mathf.Max(1, wave);

            if (explicitWaveCounts != null && explicitWaveCounts.Count > 0)
            {
                if (wave <= explicitWaveCounts.Count)
                {
                    return Mathf.Max(1, explicitWaveCounts[wave - 1]);
                }

                int lastCount = Mathf.Max(1, explicitWaveCounts[explicitWaveCounts.Count - 1]);
                return Mathf.Max(1, lastCount + enemiesAddedPerWave * (wave - explicitWaveCounts.Count));
            }

            // 未配置显式列表时的兜底公式：第 1 波 10 只，每波 +enemiesAddedPerWave
            return Mathf.Max(1, 10 + enemiesAddedPerWave * (wave - 1));
        }

        /// <summary>判断某波是否为特殊波次（如每 5 波）。</summary>
        public bool IsSpecialWave(int wave)
        {
            return enableSpecialWaves && specialWaveInterval > 0 && wave > 0 && wave % specialWaveInterval == 0;
        }

        /// <summary>
        /// 按权重从敌人池中选一个本波可用的敌人。
        /// 为什么把随机数作为参数传入：让抽选逻辑保持纯函数，EditMode 测试可以直接给定 roll 验证边界与权重。
        /// </summary>
        /// <param name="wave">当前波次（决定哪些敌人已解锁）。</param>
        /// <param name="roll01">[0,1) 的随机数。</param>
        /// <returns>选中的敌人配置；没有可用敌人时返回 null。</returns>
        public EnemyDefinition PickEnemy(int wave, double roll01)
        {
            if (enemyPool == null || enemyPool.Count == 0)
            {
                return null;
            }

            double totalWeight = 0d;
            for (int i = 0; i < enemyPool.Count; i++)
            {
                WaveEnemyGroup group = enemyPool[i];
                if (group != null && group.Enemy != null && group.MinWave <= wave && group.Weight > 0f)
                {
                    totalWeight += group.Weight;
                }
            }

            if (totalWeight <= 0d)
            {
                return null;
            }

            double target = Mathf.Clamp01((float)roll01) * totalWeight;
            double accumulated = 0d;
            EnemyDefinition lastValid = null;

            for (int i = 0; i < enemyPool.Count; i++)
            {
                WaveEnemyGroup group = enemyPool[i];
                if (group == null || group.Enemy == null || group.MinWave > wave || group.Weight <= 0f)
                {
                    continue;
                }

                lastValid = group.Enemy;
                accumulated += group.Weight;
                if (target < accumulated)
                {
                    return group.Enemy;
                }
            }

            return lastValid;
        }
    }
}
