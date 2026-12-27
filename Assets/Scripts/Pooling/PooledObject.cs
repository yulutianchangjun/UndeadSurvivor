using UnityEngine;

namespace UndeadSurvivor.Pooling
{
    /// <summary>
    /// 可池化对象基类。
    /// 为什么需要：对象从池中取出/放回时必须重置运行时状态（朝向、命中记录、协程等），
    /// 通过 OnSpawn / OnDespawn 统一生命周期，避免在每个使用方手写重置逻辑。
    /// 注意：OnDespawn 只负责清理，不要在 Update 中手动调用 Despawn 后继续访问自身。
    /// </summary>
    public abstract class PooledObject : MonoBehaviour
    {
        /// <summary>从对象池取出、启用对象后回调（此时 GameObject 已激活）。</summary>
        public virtual void OnSpawn()
        {
        }

        /// <summary>放回对象池、禁用对象前回调。</summary>
        public virtual void OnDespawn()
        {
        }

        /// <summary>把自身归还对象池。</summary>
        public void Despawn()
        {
            if (PoolManager.Instance != null)
            {
                PoolManager.Instance.Despawn(this);
            }
            else
            {
                // 场景里没有 PoolManager 时的兜底，避免对象永远留在场景中
                gameObject.SetActive(false);
            }
        }
    }
}
