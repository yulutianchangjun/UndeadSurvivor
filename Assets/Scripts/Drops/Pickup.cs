using UnityEngine;
using UndeadSurvivor.Pooling;

namespace UndeadSurvivor.Drops
{
    /// <summary>
    /// 池化掉落物：在地面等待玩家靠近，进入拾取半径后交给 PlayerPickupCollector 结算。
    /// 行为：
    /// - 玩家进入 magnetRadius 时向玩家吸附（使用缩放时间，暂停自动冻结）；
    /// - 进入 collectRadius 时尝试领取：Collect 返回 true 才回收（例如弹药已满时不会消耗）；
    /// - 超过 maxLifetime 未被拾取则自动回收，避免掉落物在地面无限堆积。
    /// 本组件不直接修改金币/经验/弹药，只把「我是谁、多少数量」交给收集器，避免掉落与多个系统耦合。
    /// </summary>
    [DisallowMultipleComponent]
    public class Pickup : PooledObject
    {
        [SerializeField] private PickupType type = PickupType.Coin;

        [Header("Magnet")]
        [SerializeField, Min(0f)] private float magnetRadius = 1.8f;
        [SerializeField, Min(0f)] private float collectRadius = 0.55f;
        [SerializeField, Min(0f)] private float magnetSpeed = 6f;

        [Header("Lifetime")]
        [SerializeField, Min(0.1f)] private float maxLifetime = 25f;

        /// <summary>本掉落物的类型（由预制体决定）。</summary>
        public PickupType Type => type;

        /// <summary>本掉落物携带的数量（由 DropManager 在生成时写入）。</summary>
        public int Amount { get; private set; }

        private Transform _target;
        private PlayerPickupCollector _collector;
        private float _lifeRemaining;

        /// <summary>
        /// 由 DropManager 在从对象池取出后调用，写入数量和拾取目标。
        /// </summary>
        public void Launch(int amount, Transform target, PlayerPickupCollector collector)
        {
            Amount = Mathf.Max(1, amount);
            _target = target;
            _collector = collector;
            _lifeRemaining = maxLifetime;
        }

        public override void OnDespawn()
        {
            Amount = 0;
            _target = null;
            _collector = null;
        }

        private void Update()
        {
            if (_target == null || _collector == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return; // 暂停
            }

            _lifeRemaining -= deltaTime;
            if (_lifeRemaining <= 0f)
            {
                Despawn();
                return;
            }

            Vector2 targetPosition = _target.position;
            Vector2 position = transform.position;
            float distance = Vector2.Distance(position, targetPosition);

            if (distance <= collectRadius)
            {
                if (_collector.Collect(this))
                {
                    Despawn();
                }

                return;
            }

            if (distance <= magnetRadius)
            {
                transform.position = Vector3.MoveTowards(transform.position, targetPosition, magnetSpeed * deltaTime);
            }
        }
    }
}
