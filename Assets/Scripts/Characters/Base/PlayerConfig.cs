using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 玩家基础属性配置（ScriptableObject）。
    /// 为什么用配置资产：基础值属于数值设定，与增幅逻辑解耦；
    /// 运行时由 CharacterStats 读取为只读基准值，增幅只写入「修饰器」，基础值永不被修改。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Characters/Player Config", fileName = "PlayerConfig")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("Base Stats")]
        [SerializeField, Min(1)] private int baseMaxHealth = 100;
        [SerializeField, Min(0.1f)] private float baseMoveSpeed = 4.5f;
        [SerializeField, Min(0.1f)] private float baseDamageMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float baseFireRate = 1f;
        [SerializeField, Min(0.1f)] private float baseReloadSpeed = 1f;
        [SerializeField, Min(0)] private int baseMagazineBonus = 0;
        [SerializeField, Range(0f, 1f)] private float baseCritChance = 0.05f;
        [SerializeField, Min(1f)] private float baseCritDamage = 1.5f;
        [SerializeField, Min(0f)] private float baseExperienceGain = 1f;

        /// <summary>按属性类型返回基础值。</summary>
        public float GetBaseValue(StatType type)
        {
            switch (type)
            {
                case StatType.MaxHealth:
                    return baseMaxHealth;
                case StatType.MoveSpeed:
                    return baseMoveSpeed;
                case StatType.Damage:
                    return baseDamageMultiplier;
                case StatType.FireRate:
                    return baseFireRate;
                case StatType.ReloadSpeed:
                    return baseReloadSpeed;
                case StatType.MagazineSize:
                    return baseMagazineBonus;
                case StatType.CritChance:
                    return baseCritChance;
                case StatType.CritDamage:
                    return baseCritDamage;
                case StatType.ExperienceGain:
                    return baseExperienceGain;
                default:
                    return 0f;
            }
        }
    }
}
