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

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
        }

        /// <summary>设置移动速度（由 EnemyController 从 EnemyStats 注入）。</summary>
        public void Initialize(float moveSpeed)
        {
            _moveSpeed = Mathf.Max(0f, moveSpeed);
            Stop();
        }

        /// <summary>以当前速度朝目标世界坐标移动。</summary>
        public void MoveToward(Vector2 targetPosition)
        {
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
            if (_body != null)
            {
                _body.velocity = Vector2.zero;
            }
        }
    }
}
