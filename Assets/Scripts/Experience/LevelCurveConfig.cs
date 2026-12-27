using UnityEngine;

namespace UndeadSurvivor.Experience
{
    /// <summary>
    /// 升级经验曲线配置（ScriptableObject）。
    /// 公式：升级所需经验 = baseExperience + experienceGrowthPerLevel * (level - 1)。
    /// 为什么独立成资产：曲线是数值策划参数，后续做不同难度/角色时可替换，不需要改升级逻辑。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Experience/Level Curve Config", fileName = "LevelCurveConfig")]
    public class LevelCurveConfig : ScriptableObject
    {
        [SerializeField, Min(1)] private int baseExperience = 20;
        [SerializeField, Min(0)] private int experienceGrowthPerLevel = 15;

        /// <summary>从 level 升到 level+1 所需经验。</summary>
        public int GetRequiredExperience(int level)
        {
            return Mathf.Max(1, baseExperience + experienceGrowthPerLevel * (Mathf.Max(1, level) - 1));
        }
    }
}
