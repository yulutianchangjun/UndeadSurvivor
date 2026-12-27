using System;
using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Waves
{
    /// <summary>
    /// 模式推进管理器：监听「一波清空」，负责两件事——
    /// 1. 回血：按 GameModeConfig 的比例回复玩家生命（普通/无尽通用，提供波次间恢复手段）；
    /// 2. 无尽成长：无尽模式下给 CharacterStats 叠加一份永久修饰器（同一来源 id，逐波累计，永不封顶）。
    ///
    /// 为什么独立于 WaveManager：
    /// - WaveManager 只决定「何时算清空」；玩家数值成长属于成长系统，避免波次状态机里混入属性计算；
    /// - 通过订阅 OnWaveCompleted 驱动，移除/替换成长规则不影响波次逻辑；
    /// - 成长结果通过事件广播（UI 可用 Toast 展示），不反向依赖 UI。
    /// </summary>
    [DisallowMultipleComponent]
    public class ModeProgressionManager : MonoBehaviour
    {
        /// <summary>无尽成长修饰器的统一来源标识（CharacterStats 可按此来源整体移除）。</summary>
        public const string EndlessGrowthSourceId = "endless_growth";

        [Header("References")]
        [SerializeField] private GameModeConfig config;
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private CharacterStats characterStats;
        [SerializeField] private CharacterHealth playerHealth;
        [SerializeField] private GameManager gameManager;

        /// <summary>无尽模式下已累计的成长层数（= 已清空的波次数）；普通模式恒为 0。</summary>
        public int EndlessGrowthStacks { get; private set; }

        /// <summary>最近一次波次清空实际回复的生命值（满血时为 0）。</summary>
        public int LastWaveHeal { get; private set; }

        /// <summary>一波清空并完成回血/成长后触发：(波次, 实际回血, 是否应用了无尽成长)。</summary>
        public event Action<int, int, bool> OnWaveRecovered;

        private void OnEnable()
        {
            if (waveManager != null)
            {
                waveManager.OnWaveCompleted += HandleWaveCompleted;
            }
        }

        private void OnDisable()
        {
            if (waveManager != null)
            {
                waveManager.OnWaveCompleted -= HandleWaveCompleted;
            }
        }

        /// <summary>当前是否无尽模式（优先读取场景 GameManager 缓存，测试/无 GameManager 时退回 GameSession）。</summary>
        public bool IsEndless
        {
            get
            {
                if (gameManager == null)
                {
                    gameManager = GameManager.Instance;
                }

                return gameManager != null
                    ? gameManager.IsEndlessMode
                    : GameSession.SelectedMode == GameMode.Endless;
            }
        }

        private void HandleWaveCompleted(int wave)
        {
            LastWaveHeal = ApplyWaveClearHeal();

            bool growthApplied = false;
            if (IsEndless && config != null && characterStats != null)
            {
                ApplyEndlessGrowth();
                EndlessGrowthStacks++;
                growthApplied = true;
            }

            OnWaveRecovered?.Invoke(wave, LastWaveHeal, growthApplied);
        }

        private int ApplyWaveClearHeal()
        {
            if (config == null || playerHealth == null || playerHealth.IsDead)
            {
                return 0;
            }

            int before = playerHealth.CurrentHealth;
            int heal = config.GetWaveClearHeal(playerHealth.MaxHealth);
            if (heal <= 0)
            {
                return 0;
            }

            playerHealth.Heal(heal);
            return playerHealth.CurrentHealth - before;
        }

        /// <summary>
        /// 施加一层无尽成长：四条修饰器共享来源 id，CharacterStats 每次叠加会重新计算最终值
        /// （MaxHealth 提升还会经同步逻辑补足当前生命）。
        /// </summary>
        private void ApplyEndlessGrowth()
        {
            characterStats.AddModifier(new StatModifier(StatType.MaxHealth, ModifierOperation.Flat, config.EndlessHealthPerWave), EndlessGrowthSourceId);
            characterStats.AddModifier(new StatModifier(StatType.Damage, ModifierOperation.PercentAdd, config.EndlessDamagePercentPerWave), EndlessGrowthSourceId);
            characterStats.AddModifier(new StatModifier(StatType.FireRate, ModifierOperation.PercentAdd, config.EndlessFireRatePercentPerWave), EndlessGrowthSourceId);
            characterStats.AddModifier(new StatModifier(StatType.MoveSpeed, ModifierOperation.PercentAdd, config.EndlessMoveSpeedPercentPerWave), EndlessGrowthSourceId);
        }
    }
}
