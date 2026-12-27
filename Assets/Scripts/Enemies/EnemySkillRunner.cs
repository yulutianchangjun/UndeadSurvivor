using System;
using UnityEngine;
using UndeadSurvivor.Audio;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人技能运行器：持有技能冷却与前摇计时（运行时状态），每帧由 EnemyController 驱动。
    /// 为什么把计时放组件而不是 EnemySkillDefinition：SO 是共享配置资产，运行时状态写进去会污染所有同类敌人；
    /// 与 WeaponDefinition / WeaponInstance 的分离思路一致。
    /// 施放时通过 OnSkillCast 事件把音效标识交给 GameSfxListener，本组件不直接调用 AudioManager。
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemySkillRunner : MonoBehaviour
    {
        [SerializeField] private EnemyController controller;
        [SerializeField] private EnemyMovement movement;

        private EnemySkillDefinition _skill;
        private bool _casting;
        private float _castRemaining;
        private float _cooldownRemaining;

        /// <summary>当前技能是否处于前摇蓄力中（此时敌人不应追击）。</summary>
        public bool IsCasting => _casting;

        /// <summary>当前被分配的技能配置（可为 null 表示无技能）。</summary>
        public EnemySkillDefinition Skill => _skill;

        /// <summary>剩余冷却（秒）。</summary>
        public float CooldownRemaining => Mathf.Max(0f, _cooldownRemaining);

        /// <summary>技能实际生效（Execute 被调用）时触发，参数为配置的施放音效；表现层订阅。</summary>
        public event Action<SfxId> OnSkillCast;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<EnemyController>();
            if (movement == null) movement = GetComponent<EnemyMovement>();
        }

        /// <summary>出生/复用重置：写入技能并清空冷却与前摇。</summary>
        public void Initialize(EnemySkillDefinition skill, EnemyController owner)
        {
            _skill = skill;
            if (owner != null && controller == null)
            {
                controller = owner;
            }

            if (movement == null)
            {
                movement = GetComponent<EnemyMovement>();
            }

            _casting = false;
            _castRemaining = 0f;
            _cooldownRemaining = 0f;
        }

        /// <summary>对象池回收/死亡时取消前摇与冷却。</summary>
        public void Cancel()
        {
            _casting = false;
            _castRemaining = 0f;
            _cooldownRemaining = 0f;
        }

        /// <summary>
        /// 每帧推进：冷却计时 → 满足条件时开始前摇或直接执行 → 前摇结束执行效果并进入冷却。
        /// </summary>
        public void Tick(EnemySkillContext context, float deltaTime)
        {
            if (_skill == null || deltaTime <= 0f)
            {
                return;
            }

            if (context.Target == null || context.TargetHealth == null || context.TargetHealth.IsDead)
            {
                return;
            }

            if (_casting)
            {
                _castRemaining -= deltaTime;
                if (_castRemaining > 0f)
                {
                    return;
                }

                _casting = false;
                ExecuteSkill(context);
                return;
            }

            if (_cooldownRemaining > 0f)
            {
                _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - deltaTime);
                if (_cooldownRemaining > 0f)
                {
                    return;
                }
            }

            if (context.Distance > _skill.TriggerRange || !_skill.CanTrigger(context))
            {
                return;
            }

            if (_skill.CastTime > 0f)
            {
                // 前摇：停下蓄力，给玩家反应/躲避时间
                _casting = true;
                _castRemaining = _skill.CastTime;
                if (movement != null)
                {
                    movement.Stop();
                }
            }
            else
            {
                ExecuteSkill(context);
            }
        }

        private void ExecuteSkill(EnemySkillContext context)
        {
            _skill.Execute(context);
            _cooldownRemaining = _skill.Cooldown;
            OnSkillCast?.Invoke(_skill.CastSfx);
        }
    }
}
