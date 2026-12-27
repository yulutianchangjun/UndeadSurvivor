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

        /// <summary>死亡掉落表（可为 null）。</summary>
        public DropTable DropTable => dropTable;
    }
}
