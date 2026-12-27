using UnityEngine;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 震地重击技能（重甲巨怪）：前摇结束时若玩家仍在以自身为圆心的范围内，造成高额伤害。
    /// 前摇时间由技能基类 castTime 控制（此时敌人停下蓄力），玩家可通过走位或冲刺躲避。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Enemies/Skills/Slam Skill", fileName = "Skill_Slam")]
    public class SlamSkillDefinition : EnemySkillDefinition
    {
        [Tooltip("震击半径（单位）。")]
        [SerializeField, Min(0.5f)] private float radius = 2.2f;

        [Tooltip("伤害 = 敌人攻击力 × 本倍率。")]
        [SerializeField, Min(0f)] private float damageMultiplier = 1.5f;

        public override void Execute(EnemySkillContext context)
        {
            if (context.Target == null || context.TargetHealth == null || context.Stats == null || context.Controller == null)
            {
                return;
            }

            if (context.TargetHealth.IsDead)
            {
                return;
            }

            Vector2 selfPosition = context.Controller.transform.position;
            Vector2 targetPosition = context.Target.position;
            if (Vector2.Distance(selfPosition, targetPosition) > radius)
            {
                return; // 前摇期间玩家已离开范围
            }

            float damage = Mathf.Max(1f, context.Stats.AttackDamage * damageMultiplier);
            context.TargetHealth.TakeDamage(new DamageInfo(damage, context.Controller.gameObject, targetPosition));
        }
    }
}
