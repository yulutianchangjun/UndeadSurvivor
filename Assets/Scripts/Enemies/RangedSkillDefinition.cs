using UnityEngine;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 远程射击技能（喷吐者）：在触发距离内朝玩家发射 1 枚或多枚敌方弹丸。
    /// 弹丸通过 Projectile.SpawnHostile 生成（池化、只会伤害玩家阵营、不会误伤其它敌人），
    /// 伤害按敌人攻击力 × damageMultiplier 缩放，随波次成长同步变强。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Enemies/Skills/Ranged Skill", fileName = "Skill_Ranged")]
    public class RangedSkillDefinition : EnemySkillDefinition
    {
        [Header("Projectile")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField, Min(1)] private int projectileCount = 1;
        [Tooltip("多发时的总扩散角度（度）；单发忽略。")]
        [SerializeField, Range(0f, 180f)] private float spreadAngle = 0f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 6.5f;
        [SerializeField, Min(0.1f)] private float projectileRange = 9f;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.16f;
        [SerializeField, Min(0f)] private float damageMultiplier = 0.7f;

        [Header("Range")]
        [Tooltip("小于该距离时不再远程射击（避免贴脸放风筝）。")]
        [SerializeField, Min(0f)] private float minRange = 1.8f;

        public override bool CanTrigger(EnemySkillContext context)
        {
            return base.CanTrigger(context) && context.Distance >= minRange;
        }

        public override void Execute(EnemySkillContext context)
        {
            if (projectilePrefab == null || context.Stats == null || context.Controller == null || context.Target == null)
            {
                return;
            }

            Vector2 direction = context.ToTarget.sqrMagnitude > 0.0001f ? context.ToTarget.normalized : Vector2.right;
            Vector2 origin = (Vector2)context.Controller.transform.position + direction * 0.35f;
            float damage = Mathf.Max(1f, context.Stats.AttackDamage * damageMultiplier);
            int count = Mathf.Max(1, projectileCount);

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : (float)i / (count - 1);
                float angle = Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, t);
                Vector2 shotDirection = Quaternion.Euler(0f, 0f, angle) * direction;

                Projectile.SpawnHostile(
                    projectilePrefab,
                    origin,
                    shotDirection,
                    projectileSpeed,
                    projectileRange,
                    damage,
                    hitRadius,
                    context.Controller.gameObject);
            }
        }
    }
}
