using UnityEngine;

namespace UndeadSurvivor.Waves
{
    /// <summary>
    /// 模式与波次循环配置（ScriptableObject）。
    /// 集中管理：
    /// - 每波清空时的回血比例（普通/无尽模式通用，提供稳定回血手段之一）；
    /// - 无尽模式下的「主角无限成长」：每清空一波，通过 CharacterStats 叠加一层永久修饰器；
    /// 怪物的无限成长由 WaveScalingConfig 在无尽模式下忽略移速上限实现（生命/伤害本身线性无上限）。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Waves/Game Mode Config", fileName = "GameModeConfig")]
    public class GameModeConfig : ScriptableObject
    {
        [Header("Wave Clear Recovery")]
        [Tooltip("每波清空时回复最大生命值的比例（例如 0.08 = 8%）。")]
        [SerializeField, Range(0f, 1f)] private float waveClearHealPercent = 0.08f;

        [Tooltip("每波清空时至少回复的生命值（避免最大生命很低时取整为 0；设为 0 则按比例取整）。")]
        [SerializeField, Min(0)] private int waveClearMinHeal = 3;

        [Header("Endless Player Growth (per cleared wave)")]
        [Tooltip("每清空一波，主角最大生命 +N（Flat；上限提升同时补足当前生命）。")]
        [SerializeField, Min(0f)] private float endlessHealthPerWave = 12f;

        [Tooltip("每清空一波，伤害倍率 +N（PercentAdd，0.06 = +6%）。")]
        [SerializeField, Range(0f, 2f)] private float endlessDamagePercentPerWave = 0.06f;

        [Tooltip("每清空一波，射速倍率 +N（PercentAdd）。")]
        [SerializeField, Range(0f, 2f)] private float endlessFireRatePercentPerWave = 0.03f;

        [Tooltip("每清空一波，移动速度 +N（PercentAdd）。")]
        [SerializeField, Range(0f, 2f)] private float endlessMoveSpeedPercentPerWave = 0.02f;

        /// <summary>每波清空回复最大生命的比例。</summary>
        public float WaveClearHealPercent => waveClearHealPercent;

        /// <summary>无尽模式每波永久成长：最大生命（Flat）。</summary>
        public float EndlessHealthPerWave => endlessHealthPerWave;

        /// <summary>无尽模式每波永久成长：伤害倍率（PercentAdd）。</summary>
        public float EndlessDamagePercentPerWave => endlessDamagePercentPerWave;

        /// <summary>无尽模式每波永久成长：射速倍率（PercentAdd）。</summary>
        public float EndlessFireRatePercentPerWave => endlessFireRatePercentPerWave;

        /// <summary>无尽模式每波永久成长：移动速度（PercentAdd）。</summary>
        public float EndlessMoveSpeedPercentPerWave => endlessMoveSpeedPercentPerWave;

        /// <summary>
        /// 计算一次波次清空回复量：max(最小回复值, round(最大生命 × 比例))，且不超过最大生命。
        /// </summary>
        public int GetWaveClearHeal(int maxHealth)
        {
            if (maxHealth <= 0 || (waveClearHealPercent <= 0f && waveClearMinHeal <= 0))
            {
                return 0;
            }

            int scaled = Mathf.RoundToInt(maxHealth * waveClearHealPercent);
            int heal = Mathf.Max(waveClearMinHeal, scaled);
            return Mathf.Clamp(heal, 0, maxHealth);
        }
    }
}
