using System;
using UnityEngine;

namespace UndeadSurvivor.Experience
{
    /// <summary>
    /// 玩家经验与等级管理：累计经验、按曲线结算升级、保留溢出经验。
    /// 本类只负责数值与事件（OnLevelUp / OnProgressChanged）；
    /// 升级时暂停游戏并弹出增幅选择由阶段五的 GameManager/UpgradeManager 订阅 OnLevelUp 完成，
    /// 因此阶段四单独运行时升级不会打断游戏。
    /// 一次获得大量经验可能连续升多级：每升一级触发一次 OnLevelUp，订阅方需能处理连续事件。
    /// </summary>
    [DisallowMultipleComponent]
    public class ExperienceManager : MonoBehaviour
    {
        [SerializeField] private LevelCurveConfig curveConfig;

        /// <summary>当前等级（从 1 开始）。</summary>
        public int Level { get; private set; } = 1;

        /// <summary>当前等级已累积的经验（不含已消耗的升级部分）。</summary>
        public int CurrentExperience { get; private set; }

        /// <summary>升到下一级所需经验。</summary>
        public int ExperienceToNextLevel { get; private set; }

        /// <summary>升级事件，参数为升级后的新等级。</summary>
        public event Action<int> OnLevelUp;

        /// <summary>经验或等级变化：(当前经验, 升级所需经验, 当前等级)。</summary>
        public event Action<int, int, int> OnProgressChanged;

        private void Awake()
        {
            if (curveConfig == null)
            {
                // 兜底：未配置资产时按默认曲线运行，避免空引用（Inspector 应始终配置 LevelCurveConfig）
                curveConfig = ScriptableObject.CreateInstance<LevelCurveConfig>();
            }

            Level = 1;
            CurrentExperience = 0;
            ExperienceToNextLevel = curveConfig.GetRequiredExperience(Level);
        }

        /// <summary>
        /// 增加经验并结算升级（可连续升多级，溢出经验保留）。
        /// </summary>
        public void AddExperience(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            CurrentExperience += amount;

            while (CurrentExperience >= ExperienceToNextLevel)
            {
                CurrentExperience -= ExperienceToNextLevel;
                Level++;
                ExperienceToNextLevel = curveConfig.GetRequiredExperience(Level);
                OnLevelUp?.Invoke(Level);
            }

            OnProgressChanged?.Invoke(CurrentExperience, ExperienceToNextLevel, Level);
        }
    }
}
