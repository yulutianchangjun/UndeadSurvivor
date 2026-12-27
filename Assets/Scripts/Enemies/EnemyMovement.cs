using UnityEngine;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人移动组件：通过 Rigidbody2D.velocity 朝目标位置移动，或原地停止。
    /// 只负责「怎么移动」，不判断该不该追（由 EnemyController 根据距离与状态决定）。
    /// 物理速度在 FixedUpdate 生效：暂停（timeScale = 0）时自然静止。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public class EnemyMovement : MonoBehaviour
    {
        private Rigidbody2D _body;
        private float _moveSpeed;
        private float _overriddenUntil;
        private Vector2 _overrideVelocity;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
        }

        /// <summary>设置移动速度（由 EnemyController 从 EnemyStats 注入）。</summary>
        public void Initialize(float moveSpeed)
        {
            _moveSpeed = Mathf.Max(0f, moveSpeed);
            _overriddenUntil = 0f;
            _overrideVelocity = Vector2.zero;
            Stop();
        }

        /// <summary>当前是否处于外部速度覆盖状态（被击退或技能冲刺中）。</summary>
        public bool IsSpeedOverridden => Time.time < _overriddenUntil;

        /// <summary>
        /// 施加击退/冲刺：在 duration 秒内以 overrideVelocity 覆盖正常追击速度。
        /// 冲刺技能可复用同一接口（给一个朝向玩家的高速速度）；击退结束后自动恢复普通移动。
        /// </summary>
        public void ApplyKnockback(Vector2 direction, float speed, float duration)
        {
            if (direction.sqrMagnitude <= 0.0001f || speed <= 0f || duration <= 0f)
            {
                return;
            }

            _overrideVelocity = direction.normalized * speed;
            _overriddenUntil = Time.time + duration;
            if (_body != null)
            {
                _body.velocity = _overrideVelocity;
            }
        }

        /// <summary>以当前速度朝目标世界坐标移动。</summary>
        public void MoveToward(Vector2 targetPosition)
        {
            if (IsSpeedOverridden)
            {
                // 击退/冲刺期间不允许普通追击覆盖速度
                return;
            }

            Vector2 toTarget = targetPosition - (Vector2)transform.position;
            if (toTarget.sqrMagnitude <= 0.0001f)
            {
                Stop();
                return;
            }

            _body.velocity = toTarget.normalized * _moveSpeed;
        }

        /// <summary>立即停止移动（进入攻击距离、死亡或退出生效范围时调用）。</summary>
        public void Stop()
        {
            if (IsSpeedOverridden)
            {
                // 击退/冲刺期间保持覆盖速度，不被攻击距离判定停下
                return;
            }

            if (_body != null)
            {
                _body.velocity = Vector2.zero;
            }
        }
    }
}
