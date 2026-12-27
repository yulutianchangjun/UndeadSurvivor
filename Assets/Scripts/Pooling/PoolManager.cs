using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Pooling
{
    /// <summary>
    /// 场景级对象池管理器（每个游戏场景一个实例）。
    /// 用途：统一管理高频生成对象（敌人、子弹、掉落物）的预热、借出与回收，避免频繁 Instantiate/Destroy 造成 GC 峰值。
    /// 设计说明：
    /// - 以「预制体」为池的键，同一预制体复用同一个池；
    /// - 池内对象全部作为本对象的子物体，随场景卸载自动销毁，无需手工清理；
    /// - 超出上限时允许临时扩容并给出警告，保证玩法不因池容量配置失误而中断。
    /// </summary>
    [DisallowMultipleComponent]
    public class PoolManager : MonoBehaviour
    {
        [System.Serializable]
        public class PoolEntry
        {
            [Tooltip("带 PooledObject 派生组件的预制体。")]
            public GameObject prefab;

            [Tooltip("场景开始时预先创建并禁用的数量。")]
            [Min(0)] public int prewarmCount = 8;

            [Tooltip("池允许创建的最大实例数；借空后会临时扩容，仅用于提示容量配置过小。")]
            [Min(1)] public int maxSize = 32;
        }

        [Header("Pools")]
        [SerializeField] private List<PoolEntry> entries = new List<PoolEntry>();

        /// <summary>当前场景的池管理器。可在运行时调用前判空；场景卸载时自动清空。</summary>
        public static PoolManager Instance { get; private set; }

        private sealed class Pool
        {
            public GameObject Prefab;
            public int MaxSize;
            public int Created;
            public readonly Queue<PooledObject> Inactive = new Queue<PooledObject>();
        }

        private readonly Dictionary<GameObject, Pool> _poolsByPrefab = new Dictionary<GameObject, Pool>();
        private readonly Dictionary<PooledObject, Pool> _poolByInstance = new Dictionary<PooledObject, Pool>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"[PoolManager] 场景中存在重复的 PoolManager，已销毁 {name}。");
                Destroy(gameObject);
                return;
            }

            Instance = this;

            foreach (PoolEntry entry in entries)
            {
                if (entry == null || entry.prefab == null)
                {
                    continue;
                }

                Pool pool = GetOrCreatePool(entry.prefab, entry.maxSize);
                pool.MaxSize = Mathf.Max(1, entry.maxSize);
                Prewarm(pool, entry.prewarmCount);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// 从池中取出一个对象并激活，随后回调 OnSpawn。
        /// </summary>
        /// <typeparam name="T">期望的 PooledObject 派生类型。</typeparam>
        /// <param name="prefab">预制体（池的键）。</param>
        /// <param name="position">世界坐标。</param>
        /// <param name="rotation">世界旋转。</param>
        /// <returns>取出的对象；预制体为空或缺少 PooledObject 组件时返回 null。</returns>
        public T Spawn<T>(GameObject prefab, Vector3 position, Quaternion rotation) where T : PooledObject
        {
            if (prefab == null)
            {
                return null;
            }

            Pool pool = GetOrCreatePool(prefab, 64);

            PooledObject instance;
            if (pool.Inactive.Count > 0)
            {
                instance = pool.Inactive.Dequeue();
            }
            else
            {
                if (pool.Created >= pool.MaxSize)
                {
                    Debug.LogWarning($"[PoolManager] 池 {prefab.name} 已达到上限 {pool.MaxSize}，临时扩容。请检查预热/上限配置。");
                }

                instance = CreateInstance(pool);
                if (instance == null)
                {
                    return null;
                }
            }

            // 借出的对象仍挂在池管理器下（不脱离父子关系），这样管理器销毁/场景卸载时能一并回收
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.gameObject.SetActive(true);
            instance.OnSpawn();

            return instance as T;
        }

        /// <summary>从池中取出一个对象（非泛型重载）。</summary>
        public PooledObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            return Spawn<PooledObject>(prefab, position, rotation);
        }

        /// <summary>
        /// 把对象归还对象池：先回调 OnDespawn，再禁用并挂回池管理器下。
        /// 对不属于任何池的对象会直接禁用，对已归还的对象重复调用会被忽略。
        /// </summary>
        public void Despawn(PooledObject instance)
        {
            if (instance == null)
            {
                return;
            }

            if (!_poolByInstance.TryGetValue(instance, out Pool pool))
            {
                if (instance.gameObject.activeSelf)
                {
                    instance.OnDespawn();
                    instance.gameObject.SetActive(false);
                }

                return;
            }

            if (!instance.gameObject.activeSelf)
            {
                return;
            }

            instance.OnDespawn();
            instance.gameObject.SetActive(false);
            instance.transform.SetParent(transform, false);
            pool.Inactive.Enqueue(instance);
        }

        /// <summary>查询某预制体当前空闲（未借出）的数量，主要用于测试与调试。</summary>
        public int GetInactiveCount(GameObject prefab)
        {
            return prefab != null && _poolsByPrefab.TryGetValue(prefab, out Pool pool)
                ? pool.Inactive.Count
                : 0;
        }

        private Pool GetOrCreatePool(GameObject prefab, int maxSize)
        {
            if (_poolsByPrefab.TryGetValue(prefab, out Pool pool))
            {
                return pool;
            }

            pool = new Pool
            {
                Prefab = prefab,
                MaxSize = Mathf.Max(1, maxSize)
            };
            _poolsByPrefab.Add(prefab, pool);
            return pool;
        }

        private void Prewarm(Pool pool, int count)
        {
            for (int i = pool.Created; i < count; i++)
            {
                PooledObject instance = CreateInstance(pool);
                if (instance == null)
                {
                    return;
                }

                instance.gameObject.SetActive(false);
                pool.Inactive.Enqueue(instance);
            }
        }

        private PooledObject CreateInstance(Pool pool)
        {
            PooledObject pooled = null;

            if (pool.Prefab.TryGetComponent(out PooledObject component))
            {
                pooled = Instantiate(component, transform);
                pooled.gameObject.SetActive(false);
                _poolByInstance[pooled] = pool;
                pool.Created++;
            }
            else
            {
                Debug.LogError($"[PoolManager] 预制体 {pool.Prefab.name} 上没有 PooledObject 组件，无法入池。");
            }

            return pooled;
        }
    }
}
