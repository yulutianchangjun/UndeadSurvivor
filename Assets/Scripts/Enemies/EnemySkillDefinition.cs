using UnityEngine;
using UndeadSurvivor.Audio;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人技能配置基类（ScriptableObject）。
    /// 设计：敌人能力用「数据 + 策略」表达——每种技能是一个子类（各自独立文件，保证 Unity 能正确绑定 m_Script），
    /// EnemyDefinition 只引用一个技能资产，EnemySkillRunner 负责通用冷却/吟唱流程并调用 Execute。
    /// 新增技能：继承本类 → 填参数与 Execute → 在敌人配置里指定即可，不需要改 EnemyController。
    /// </summary>
    public abstract class EnemySkillDefinition : ScriptableObject
    {
        [Header("Skill Timing")]
        [Tooltip("技能冷却（秒，从本次施放完成后开始计算）。")]
        [SerializeField, Min(0.1f)] private float cooldown = 3f;

        [Tooltip("进入该距离以内才会尝试施放。")]
        [SerializeField, Min(0f)] private float triggerRange = 5f;

        [Tooltip("施放前摇（秒）：大于 0 时敌人先停下蓄力，时间到才执行效果，给玩家躲避窗口。")]
        [SerializeField, Min(0f)] private float castTime = 0f;

        [Header("Audio")]
        [Tooltip("技能生效时的音效（由 EnemySkillRunner 在施放时交给 GameSfxListener 播放）。")]
        [SerializeField] private SfxId castSfx = SfxId.None;

        /// <summary>冷却时间（秒）。</summary>
        public float Cooldown => Mathf.Max(0.1f, cooldown);

        /// <summary>触发距离。</summary>
        public float TriggerRange => Mathf.Max(0f, triggerRange);

        /// <summary>前摇时间（秒）；0 表示瞬发。</summary>
        public float CastTime => Mathf.Max(0f, castTime);

        /// <summary>施放音效。</summary>
        public SfxId CastSfx => castSfx;

        /// <summary>
        /// 额外触发条件（基类只要求目标有效且在触发距离内）；子类可加入最小距离等约束。
        /// </summary>
        public virtual bool CanTrigger(EnemySkillContext context)
        {
            return context.Controller != null
                && context.Target != null
                && context.TargetHealth != null
                && !context.TargetHealth.IsDead
                && context.Distance <= TriggerRange;
        }

        /// <summary>执行技能效果（前摇结束时由 EnemySkillRunner 调用；此时目标可能已经移动）。</summary>
        public abstract void Execute(EnemySkillContext context);
    }
}
