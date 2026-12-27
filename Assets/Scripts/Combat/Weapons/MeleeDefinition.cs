using UnityEngine;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 近战武器配置（ScriptableObject）。
    /// 为什么需要近战：弹匣打空且备用弹药耗尽时，玩家仍有不依赖弹药的自我防卫手段。
    /// 与枪械一样采用数据驱动：伤害/范围/扇形角度/冷却/击退都在资产中配置，可扩展不同近战武器。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Weapons/Melee Definition", fileName = "Melee_New")]
    public class MeleeDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string id = "melee_pitchfork";
        [SerializeField] private string displayName = "干草叉";
        [TextArea, SerializeField] private string description = "近战挥击，无需弹药，可击退敌人。";

        [Header("Combat")]
        [SerializeField, Min(0f)] private float baseDamage = 18f;
        [Tooltip("攻击距离（单位，从角色中心算起）。")]
        [SerializeField, Min(0.2f)] private float range = 1.9f;
        [Tooltip("扇形攻击角度（度）；范围内且与挥击方向夹角不超过一半的敌人会被命中。")]
        [SerializeField, Range(10f, 360f)] private float arcAngle = 120f;
        [Tooltip("基础冷却（秒）；实际冷却 = 本值 ÷ CharacterStats.FireRate。")]
        [SerializeField, Min(0.05f)] private float cooldown = 0.55f;

        [Header("Knockback")]
        [Tooltip("命中后把敌人推开的初速度（单位/秒）。")]
        [SerializeField, Min(0f)] private float knockbackSpeed = 7f;

        [Tooltip("击退持续时间（秒）；期间敌人无法按自身速度追击。")]
        [SerializeField, Min(0f)] private float knockbackDuration = 0.18f;

        /// <summary>唯一 ID。</summary>
        public string Id => id;

        /// <summary>显示名称。</summary>
        public string DisplayName => displayName;

        /// <summary>描述文本。</summary>
        public string Description => description;

        /// <summary>基础伤害（会乘以 CharacterStats.Damage）。</summary>
        public float BaseDamage => baseDamage;

        /// <summary>攻击距离。</summary>
        public float Range => range;

        /// <summary>扇形攻击角度（度）。</summary>
        public float ArcAngle => arcAngle;

        /// <summary>基础冷却（秒）。</summary>
        public float Cooldown => cooldown;

        /// <summary>击退初速度。</summary>
        public float KnockbackSpeed => knockbackSpeed;

        /// <summary>击退持续时间（秒）。</summary>
        public float KnockbackDuration => knockbackDuration;
    }
}
