using UnityEngine;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 冲刺突进技能（迅捷怪）：在中距离朝玩家方向高速冲刺一段短时间，快速拉近距离。
    /// 复用 EnemyMovement.ApplyKnockback 的速度覆盖机制：冲刺期间无视正常追击并保留冲量。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Enemies/Skills/Charge Skill", fileName = "Skill_Charge")]
    public class ChargeSkillDefinition : EnemySkillDefinition
    {
        [Tooltip("小于该距离时不再冲刺（已贴身，直接普攻）。")]
        [SerializeField, Min(0f)] private float minRange = 2.2f;

        [Tooltip("冲刺速度 = 敌人移速 × 本倍率。")]
        [SerializeField, Min(1f)] private float speedMultiplier = 3.2f;

        [Tooltip("冲刺持续时间（秒）。")]
        [SerializeField, Min(0.05f)] private float chargeDuration = 0.3f;

        public override bool CanTrigger(EnemySkillContext context)
        {
            return base.CanTrigger(context) && context.Distance >= minRange;
        }

        public override void Execute(EnemySkillContext context)
        {
            if (context.Stats == null || context.Movement == null || context.Distance <= 0.0001f)
            {
                return;
            }

            context.Movement.ApplyKnockback(
                context.ToTarget,
                context.Stats.MoveSpeed * speedMultiplier,
                chargeDuration);
        }
    }
}
