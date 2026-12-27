using UnityEngine;
using UndeadSurvivor.Characters;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人技能执行时的只读上下文快照（每帧由 EnemyController 组装）。
    /// 技能配置（ScriptableObject）只读取快照里的引用与数值，不持有运行时状态，
    /// 运行时冷却/吟唱计时由 EnemySkillRunner 组件维护，避免污染共享资产。
    /// </summary>
    public readonly struct EnemySkillContext
    {
        public EnemySkillContext(
            EnemyController controller,
            EnemyStats stats,
            EnemyMovement movement,
            Transform target,
            CharacterHealth targetHealth,
            Vector2 toTarget,
            float distance)
        {
            Controller = controller;
            Stats = stats;
            Movement = movement;
            Target = target;
            TargetHealth = targetHealth;
            ToTarget = toTarget;
            Distance = distance;
        }

        /// <summary>施放技能的敌人控制器。</summary>
        public EnemyController Controller { get; }

        /// <summary>敌人的运行时属性（已含波次成长）。</summary>
        public EnemyStats Stats { get; }

        /// <summary>敌人移动组件（冲刺/停下用）。</summary>
        public EnemyMovement Movement { get; }

        /// <summary>目标（玩家）Transform。</summary>
        public Transform Target { get; }

        /// <summary>目标生命组件；目标已死亡时技能不触发。</summary>
        public CharacterHealth TargetHealth { get; }

        /// <summary>从敌人指向目标的向量（未归一化）。</summary>
        public Vector2 ToTarget { get; }

        /// <summary>敌人与目标的距离。</summary>
        public float Distance { get; }
    }
}
