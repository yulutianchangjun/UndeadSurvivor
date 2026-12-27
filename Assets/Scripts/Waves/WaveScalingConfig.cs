using UnityEngine;

namespace UndeadSurvivor.Waves
{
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

        /// <summary>按波次计算敌人生命值（线性成长，本身无上限；uncapped 预留给未来可能的上限参数）。</summary>
        public int ScaleHealth(int baseHealth, int wave, bool uncapped = false)
        {
            float factor = 1f + healthGrowthPerWave * StepsFromWaveOne(wave);
            return Mathf.Max(1, Mathf.RoundToInt(baseHealth * factor));
        }

        /// <summary>按波次计算敌人攻击伤害（线性成长，本身无上限）。</summary>
        public float ScaleDamage(float baseDamage, int wave, bool uncapped = false)
        {
            return baseDamage * (1f + damageGrowthPerWave * StepsFromWaveOne(wave));
        }

        /// <summary>
        /// 按波次计算敌人移动速度。
        /// 普通模式受 moveSpeedGrowthCap 上限约束；无尽模式（uncapped = true）忽略上限，无限成长。
        /// </summary>
        public float ScaleMoveSpeed(float baseSpeed, int wave, bool uncapped = false)
        {
            float rawGrowth = moveSpeedGrowthPerWave * StepsFromWaveOne(wave);
            float growth = uncapped ? rawGrowth : Mathf.Min(rawGrowth, moveSpeedGrowthCap);
            return baseSpeed * (1f + growth);
        }

        private static int StepsFromWaveOne(int wave)
        {
            return Mathf.Max(0, wave - 1);
        }
    }
}
