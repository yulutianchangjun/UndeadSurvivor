using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人攻击组件：按攻击间隔对目标玩家造成伤害。
    /// 只负责「攻击判定与冷却」，是否处于攻击范围由 EnemyController 判断后调用 TryAttack。
    /// 冷却使用 Time.time（缩放时间），暂停时不会继续计时/出手。
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyAttack : MonoBehaviour
    {
        private CharacterHealth _targetHealth;
        private float _damage;
        private float _interval;
        private float _nextAttackTime;

        /// <summary>设置攻击参数，并重置冷却（新出生的敌人可立即攻击）。</summary>
        public void Initialize(CharacterHealth targetHealth, float damage, float interval)
        {
            _targetHealth = targetHealth;
            _damage = Mathf.Max(0f, damage);
            _interval = Mathf.Max(0.05f, interval);
            _nextAttackTime = 0f;
        }

        /// <summary>
        /// 尝试攻击一次：目标存在、未死亡且冷却结束时造成伤害并进入冷却。
        /// </summary>
        /// <returns>本次是否成功出手。</returns>
        public bool TryAttack()
        {
            if (_targetHealth == null || _targetHealth.IsDead || _damage <= 0f)
            {
                return false;
            }

            if (Time.time < _nextAttackTime)
            {
                return false;
            }

            _nextAttackTime = Time.time + _interval;
            _targetHealth.TakeDamage(new DamageInfo(_damage, gameObject, _targetHealth.transform.position));
            return true;
        }
    }
}
