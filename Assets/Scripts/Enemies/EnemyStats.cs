using UnityEngine;
using UndeadSurvivor.Waves;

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

        /// <summary>按敌人配置计算第 1 波基础属性。</summary>
        public void Apply(EnemyDefinition definition)
        {
            Apply(definition, 1, null);
        }

        /// <summary>
        /// 按敌人配置 + 波次 + 成长配置计算本只怪的属性快照。
        /// 只在敌人生成时调用一次；成长结果不写回 EnemyDefinition。
        /// </summary>
        /// <param name="definition">敌人基础配置。</param>
        /// <param name="wave">当前波次（从 1 开始）。</param>
        /// <param name="scaling">波次成长配置；为 null 时使用基础值。</param>
        /// <param name="uncapped">无尽模式：忽略移动速度成长上限（生命/伤害线性成长本身无上限）。</param>
        public void Apply(EnemyDefinition definition, int wave, WaveScalingConfig scaling, bool uncapped = false)
        {
            if (definition == null)
            {
                Debug.LogWarning("[EnemyStats] 传入了空的 EnemyDefinition，属性保持原值。");
                return;
            }

            if (scaling != null)
            {
                MaxHealth = scaling.ScaleHealth(definition.MaxHealth, wave, uncapped);
                MoveSpeed = scaling.ScaleMoveSpeed(definition.MoveSpeed, wave, uncapped);
                AttackDamage = scaling.ScaleDamage(definition.AttackDamage, wave, uncapped);
            }
            else
            {
                MaxHealth = Mathf.Max(1, definition.MaxHealth);
                MoveSpeed = definition.MoveSpeed;
                AttackDamage = definition.AttackDamage;
            }

            AttackInterval = definition.AttackInterval;
            AttackRange = definition.AttackRange;
        }
    }
}
