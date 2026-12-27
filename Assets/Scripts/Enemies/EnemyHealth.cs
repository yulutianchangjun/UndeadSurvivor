using System;
using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人的生命值语义层：包装共用组件 CharacterHealth。
    /// 为什么需要这一层：
    /// - CharacterHealth 是通用血量组件（不知道自己是玩家还是敌人）；
    /// - 敌人死亡需要额外动作：关闭受击碰撞体（避免尸体继续挡子弹）并广播 GameEvents.EnemyDied（阶段四波次计数/掉落监听）；
    /// - 对外提供 OnEnemyDied 局部事件，供同一敌人的其他组件（如 EnemyDropHandler）使用。
    /// </summary>
    [RequireComponent(typeof(CharacterHealth))]
    [DisallowMultipleComponent]
    public class EnemyHealth : MonoBehaviour
    {
        [SerializeField] private CharacterHealth health;
        [SerializeField] private Collider2D bodyCollider;

        /// <summary>共用的生命值组件。</summary>
        public CharacterHealth Health
        {
            get
            {
                if (health == null)
                {
                    health = GetComponent<CharacterHealth>();
                }

                return health;
            }
        }

        /// <summary>本敌人死亡事件（仅触发一次，参数为自身）。</summary>
        public event Action<EnemyHealth> OnEnemyDied;

        /// <summary>本敌人受到伤害（含致死一击）时触发，参数为自身；受击音效等表现层订阅。</summary>
        public event Action<EnemyHealth> OnEnemyDamaged;

        private void Awake()
        {
            if (health == null)
            {
                health = GetComponent<CharacterHealth>();
            }

            if (bodyCollider == null)
            {
                bodyCollider = GetComponent<Collider2D>();
            }
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.OnDied += HandleDied;
                health.OnDamaged += HandleDamaged;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.OnDied -= HandleDied;
                health.OnDamaged -= HandleDamaged;
            }
        }

        private void HandleDamaged(int amount)
        {
            OnEnemyDamaged?.Invoke(this);
        }

        /// <summary>
        /// 对象池复用/重新出生时恢复受击碰撞体（死亡时曾将其关闭，防止尸体继续挡子弹）。
        /// 为什么必须恢复：子弹通过 CircleCast 主动检测碰撞体，若复用后仍处于关闭状态，
        /// 这一只敌人将永远无法被命中。
        /// </summary>
        public void ResetForReuse()
        {
            if (bodyCollider != null)
            {
                bodyCollider.enabled = true;
            }
        }

        private void HandleDied()
        {
            // 尸体不再参与子弹命中检测（角色状态/动画由 EnemyController 处理）
            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
            }

            OnEnemyDied?.Invoke(this);

            // 通知波次/掉落等外部系统（阶段四接入订阅者）
            GameEvents.RaiseEnemyDied(gameObject);
        }
    }
}
