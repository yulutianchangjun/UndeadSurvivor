using UnityEngine;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 单只敌人的运行时属性快照。
    /// 为什么独立且只在出生时计算：波次成长后的属性属于这一只怪的运行时状态，
    /// 不应写回共享的 EnemyDefinition；在 Initialize/Apply 时一次性算好，运行中保持不变。
    /// 阶段四会在这里接入 WaveScalingConfig 计算生命/伤害/移速的波次成长。
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyStats : MonoBehaviour
    {
        /// <summary>本只怪的最大生命值。</summary>
        public int MaxHealth { get; private set; }

        /// <summary>本只怪的移动速度。</summary>
        public float MoveSpeed { get; private set; }

        /// <summary>本只怪的单次攻击伤害。</summary>
        public float AttackDamage { get; private set; }

        /// <summary>本只怪的攻击间隔（秒）。</summary>
        public float AttackInterval { get; private set; }

        /// <summary>本只怪的攻击距离。</summary>
        public float AttackRange { get; private set; }

        /// <summary>按敌人配置计算属性（阶段三为基础值，阶段四在此叠加波次成长）。</summary>
        public void Apply(EnemyDefinition definition)
        {
            if (definition == null)
            {
                Debug.LogWarning("[EnemyStats] 传入了空的 EnemyDefinition，属性保持原值。");
                return;
            }

            MaxHealth = Mathf.Max(1, definition.MaxHealth);
            MoveSpeed = definition.MoveSpeed;
            AttackDamage = definition.AttackDamage;
            AttackInterval = definition.AttackInterval;
            AttackRange = definition.AttackRange;
        }
    }
}
