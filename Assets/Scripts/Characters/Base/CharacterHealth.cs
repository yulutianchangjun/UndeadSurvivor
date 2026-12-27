using System;
using UnityEngine;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 角色生命值组件（玩家与敌人共用的基础组件）。
    /// 为什么独立出来：
    /// 生命值、受伤、治疗、死亡是独立职责；任何拥有它的角色都不必把血量逻辑写进自己的 Controller，
    /// 同时其他系统（UI、GameManager、掉落）只依赖 OnHealthChanged / OnDied 事件即可。
    /// 阶段五接入 CharacterStats 后，MaxHealth 将由属性系统通过 SetMaxHealth 同步。
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterHealth : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField, Min(1)] private int maxHealth = 100;

        /// <summary>最大生命值。</summary>
        public int MaxHealth => maxHealth;

        /// <summary>当前生命值。</summary>
        public int CurrentHealth { get; private set; }

        /// <summary>是否已死亡（死亡是终态，不会自动复活）。</summary>
        public bool IsDead { get; private set; }

        /// <summary>生命值变化事件：(当前生命值, 最大生命值)。初始化完成后的任何变化都会触发。</summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary>受到伤害事件：参数为本次实际扣除的伤害值。用于受击闪烁等反馈，不改变血量。</summary>
        public event Action<int> OnDamaged;

        /// <summary>死亡事件：仅触发一次。</summary>
        public event Action OnDied;

        private float _invulnerableUntil;

        /// <summary>当前是否处于无敌（冲刺/闪避等），无敌期间受到的任何伤害都会被忽略。</summary>
        public bool IsInvulnerable => !IsDead && Time.time < _invulnerableUntil;

        private void Awake()
        {
            CurrentHealth = maxHealth;
        }

        /// <summary>
        /// 受到一次伤害（IDamageable 接口实现）。
        /// 小于等于 0 的伤害与已死亡状态会被直接忽略。
        /// </summary>
        public void TakeDamage(DamageInfo damage)
        {
            if (IsDead || IsInvulnerable || damage.Amount <= 0f)
            {
                return;
            }

            // 生命值以整数结算：至少扣 1 点，避免小数伤害被四舍五入成 0
            int applied = Mathf.Max(1, Mathf.RoundToInt(damage.Amount));
            ApplyDamage(applied);
        }

        /// <summary>受到固定数值的伤害。</summary>
        public void TakeDamage(int amount)
        {
            if (IsDead || IsInvulnerable || amount <= 0)
            {
                return;
            }

            ApplyDamage(amount);
        }

        /// <summary>
        /// 进入/延长无敌状态（例如冲刺闪避）。
        /// 使用缩放时间 Time.time 计时：暂停/升级等界面期间自然冻结；重复调用取更晚的结束时刻。
        /// </summary>
        public void SetInvulnerable(float duration)
        {
            if (duration <= 0f || IsDead)
            {
                return;
            }

            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + duration);
        }

        /// <summary>立即解除无敌。</summary>
        public void ClearInvulnerability()
        {
            _invulnerableUntil = 0f;
        }

        /// <summary>恢复生命值，不会超过上限；死亡后无效。</summary>
        public void Heal(int amount)
        {
            if (IsDead || amount <= 0)
            {
                return;
            }

            int previous = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);

            if (CurrentHealth != previous)
            {
                OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            }
        }

        /// <summary>
        /// 修改最大生命值（阶段五属性系统提升 MaxHealth 时调用）。
        /// 规则：上限提高时把增量补进当前生命值；上限降低时当前生命值被压到新上限。
        /// </summary>
        public void SetMaxHealth(int newMaxHealth)
        {
            int clamped = Mathf.Max(1, newMaxHealth);
            if (clamped == maxHealth)
            {
                return;
            }

            int delta = clamped - maxHealth;
            maxHealth = clamped;

            if (!IsDead)
            {
                CurrentHealth = delta > 0
                    ? Mathf.Min(maxHealth, CurrentHealth + delta)
                    : Mathf.Min(CurrentHealth, maxHealth);
            }

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        private void ApplyDamage(int amount)
        {
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            OnDamaged?.Invoke(amount);

            if (CurrentHealth <= 0)
            {
                Die();
            }
        }

        /// <summary>
        /// 满血复活并清除死亡标记。仅用于对象池复用（敌人重新出生）场景：
        /// 不重置 MaxHealth，由调用方按配置先调用 SetMaxHealth。
        /// </summary>
        public void ResetHealth()
        {
            IsDead = false;
            _invulnerableUntil = 0f;
            CurrentHealth = maxHealth;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>直接触发死亡（例如脚本处决）。重复调用无效。</summary>
        public void Die()
        {
            if (IsDead)
            {
                return;
            }

            IsDead = true;
            OnDied?.Invoke();
        }
    }
}
