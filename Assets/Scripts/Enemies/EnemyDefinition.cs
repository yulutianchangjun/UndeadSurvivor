using UnityEngine;
using UndeadSurvivor.Drops;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人配置（ScriptableObject）。
    /// 新增怪物只需要新建一个资产并填写数值/引用预制体，不需要为每种怪物复制脚本或继承新的控制器。
    /// 波次成长在阶段四通过 WaveScalingConfig 叠加，本资产只保存 1 波时的基础值。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Enemies/Enemy Definition", fileName = "Enemy_New")]
    public class EnemyDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string id = "enemy_new";
        [SerializeField] private string displayName = "New Enemy";

        [Header("Prefab")]
        [Tooltip("必须挂有 EnemyController 且实现 PooledObject 的预制体。")]
        [SerializeField] private GameObject prefab;

        [Header("Base Stats (Wave 1)")]
        [SerializeField, Min(1)] private int maxHealth = 30;
        [SerializeField, Min(0f)] private float moveSpeed = 1.8f;
        [SerializeField, Min(0f)] private float attackDamage = 10f;
        [SerializeField, Min(0.05f)] private float attackInterval = 1f;
        [SerializeField, Min(0.1f)] private float attackRange = 0.9f;

        [Header("Visual Differentiation (Placeholder)")]
        [Tooltip("贴图色调（复用同一套敌人素材，用色偏区分新怪物；白色 = 原色）。")]
        [SerializeField] private Color tintColor = Color.white;

        [Tooltip("视觉缩放（复用同一套敌人素材，用大小区分体型；1 = 原始大小）。")]
        [SerializeField, Min(0.1f)] private float visualScale = 1f;

        [Header("Skill")]
        [Tooltip("敌人技能配置（为空表示只会普通近战追击）；由 EnemySkillRunner 按冷却/前摇执行。")]
        [SerializeField] private EnemySkillDefinition skill;

        [Header("Rewards")]
        [Tooltip("死亡时使用的掉落表（由 DropManager 读取）；为空表示不掉落。")]
        [SerializeField] private DropTable dropTable;

        /// <summary>唯一 ID。</summary>
        public string Id => id;

        /// <summary>显示名称。</summary>
        public string DisplayName => displayName;

        /// <summary>生成使用的预制体。</summary>
        public GameObject Prefab => prefab;

        /// <summary>基础最大生命值。</summary>
        public int MaxHealth => maxHealth;

        /// <summary>基础移动速度（单位/秒）。</summary>
        public float MoveSpeed => moveSpeed;

        /// <summary>基础攻击伤害。</summary>
        public float AttackDamage => attackDamage;

        /// <summary>攻击间隔（秒）。</summary>
        public float AttackInterval => attackInterval;

        /// <summary>可发起攻击的距离（单位）。</summary>
        public float AttackRange => attackRange;

        /// <summary>视觉色调（占位差异化；旧资产未序列化该字段时 alpha 为 0，由 EnemyController 回退白色）。</summary>
        public Color TintColor => tintColor;

        /// <summary>视觉缩放（占位差异化；旧资产未序列化时为 0，由 EnemyController 回退 1）。</summary>
        public float VisualScale => visualScale;

        /// <summary>敌人技能配置（可为 null）。</summary>
        public EnemySkillDefinition Skill => skill;

        /// <summary>死亡掉落表（可为 null）。</summary>
        public DropTable DropTable => dropTable;
    }
}
