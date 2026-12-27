using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 池化子弹：沿固定方向飞行，命中 IDamageable 造成伤害，支持穿透与射程耗尽后自动回收。
    /// 为什么不用物理触发器：用 CircleCast 主动查询并忽略开火者自身，行为确定、无物理层级配置依赖，
    /// 也不会因为高速子弹穿透碰撞体而漏判；同时便于测试。
    /// 使用 Time.deltaTime 推进：暂停（timeScale = 0）时步长为 0，子弹自然冻结。
    /// </summary>
    [DisallowMultipleComponent]
    public class Projectile : PooledObject
    {
        private readonly RaycastHit2D[] _castHits = new RaycastHit2D[16];
        private readonly HashSet<Collider2D> _alreadyHit = new HashSet<Collider2D>();

        private Vector2 _direction = Vector2.right;
        private float _speed;
        private float _damage;
        private float _remainingRange;
        private int _pierceRemaining;
        private float _hitRadius = 0.12f;
        private GameObject _owner;
        private bool _isCritical;
        private bool _damageEnemies = true; // true=玩家子弹（只伤敌人），false=敌人弹丸（只伤玩家）

        /// <summary>
        /// 从对象池生成一枚已发射的子弹。
        /// </summary>
        /// <param name="definition">武器配置（提供弹丸预制体、速度、射程、穿透与命中半径）。</param>
        /// <param name="origin">起始世界坐标（枪口）。</param>
        /// <param name="direction">飞行方向（非零向量，内部会归一化）。</param>
        /// <param name="damage">伤害值（正数）。</param>
        /// <param name="owner">开火者，命中检测时忽略它自身；后续击杀归属也用它。</param>
        /// <returns>生成的子弹；参数缺失或对象池不可用时返回 null。</returns>
        public static Projectile Spawn(WeaponDefinition definition, Vector2 origin, Vector2 direction, float damage, GameObject owner, bool isCritical = false)
        {
            if (definition == null || definition.ProjectilePrefab == null || PoolManager.Instance == null)
            {
                return null;
            }

            var projectile = PoolManager.Instance.Spawn<Projectile>(
                definition.ProjectilePrefab,
                origin,
                Quaternion.identity);

            if (projectile == null)
            {
                return null;
            }

            projectile.Launch(definition, origin, direction, damage, owner, isCritical);
            return projectile;
        }

        /// <summary>
        /// 生成一枚敌方弹丸（从对象池取指定预制体，只伤害玩家阵营，不会击中其它敌人）。
        /// </summary>
        public static Projectile SpawnHostile(
            GameObject prefab,
            Vector2 origin,
            Vector2 direction,
            float speed,
            float range,
            float damage,
            float hitRadius,
            GameObject owner)
        {
            if (prefab == null || PoolManager.Instance == null)
            {
                return null;
            }

            var projectile = PoolManager.Instance.Spawn<Projectile>(prefab, origin, Quaternion.identity);
            if (projectile == null)
            {
                return null;
            }

            projectile.LaunchHostile(origin, direction, speed, range, damage, hitRadius, owner);
            return projectile;
        }

        /// <summary>初始化敌方弹丸飞行参数。</summary>
        public void LaunchHostile(
            Vector2 origin,
            Vector2 direction,
            float speed,
            float range,
            float damage,
            float hitRadius,
            GameObject owner)
        {
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            _speed = Mathf.Max(0.1f, speed);
            _damage = damage;
            _remainingRange = Mathf.Max(0.1f, range);
            _pierceRemaining = 0;
            _hitRadius = Mathf.Max(0.01f, hitRadius);
            _owner = owner;
            _isCritical = false;
            _damageEnemies = false;
            _alreadyHit.Clear();

            transform.position = origin;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg);
        }

        /// <summary>初始化飞行参数（由 Spawn 调用，或由测试直接调用）。</summary>
        public void Launch(WeaponDefinition definition, Vector2 origin, Vector2 direction, float damage, GameObject owner, bool isCritical = false)
        {
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            _speed = definition.ProjectileSpeed;
            _damage = damage;
            _remainingRange = definition.Range;
            _pierceRemaining = definition.PierceCount;
            _hitRadius = definition.ProjectileHitRadius;
            _owner = owner;
            _isCritical = isCritical;
            _damageEnemies = true;
            _alreadyHit.Clear();

            transform.position = origin;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg);
        }

        public override void OnSpawn()
        {
            _alreadyHit.Clear();
        }

        public override void OnDespawn()
        {
            _owner = null;
            _damageEnemies = true;
            _alreadyHit.Clear();
        }

        private void Update()
        {
            if (_remainingRange <= 0f)
            {
                return;
            }

            float step = Mathf.Min(_speed * Time.deltaTime, _remainingRange);
            if (step <= 0f)
            {
                return; // 暂停时 timeScale = 0
            }

            Vector2 position = transform.position;

            int hitCount = Physics2D.CircleCastNonAlloc(position, _hitRadius, _direction, _castHits, step);
            if (hitCount > 0)
            {
                // 穿透时按命中距离由近到远处理，保证先打中近的目标
                SortHitsByFraction(hitCount);

                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit2D hit = _castHits[i];
                    Collider2D hitCollider = hit.collider;
                    if (hitCollider == null || _alreadyHit.Contains(hitCollider))
                    {
                        continue;
                    }

                    // 忽略开火者自身（玩家/敌人的碰撞体）
                    if (_owner != null && hitCollider.gameObject == _owner)
                    {
                        continue;
                    }

                    // 阵营过滤：玩家子弹只伤敌人（带 EnemyHealth），敌方弹丸只伤玩家（不带 EnemyHealth）
                    bool targetIsEnemy = hitCollider.GetComponentInParent<EnemyHealth>() != null;
                    if (targetIsEnemy != _damageEnemies)
                    {
                        continue;
                    }

                    var damageable = hitCollider.GetComponentInParent<IDamageable>();
                    if (damageable == null || damageable.IsDead)
                    {
                        continue;
                    }

                    _alreadyHit.Add(hitCollider);
                    damageable.TakeDamage(new DamageInfo(_damage, _owner, hit.point, _isCritical));

                    if (_pierceRemaining <= 0)
                    {
                        Despawn();
                        return;
                    }

                    _pierceRemaining--;
                }
            }

            transform.position = position + _direction * step;
            _remainingRange -= step;

            if (_remainingRange <= 0f)
            {
                Despawn();
            }
        }

        private void SortHitsByFraction(int count)
        {
            // 命中数量最多 16，插入排序足够且无额外分配
            for (int i = 1; i < count; i++)
            {
                RaycastHit2D current = _castHits[i];
                int j = i - 1;
                while (j >= 0 && _castHits[j].fraction > current.fraction)
                {
                    _castHits[j + 1] = _castHits[j];
                    j--;
                }

                _castHits[j + 1] = current;
            }
        }
    }
}
