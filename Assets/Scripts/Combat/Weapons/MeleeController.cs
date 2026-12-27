using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 玩家近战控制器：右键 / F 挥击前方扇形范围，不消耗弹药，命中造成伤害并击退敌人。
    /// 设计要点：
    /// - 伤害读取 CharacterStats.Damage、暴击读取 CritChance/CritDamage，冷却受 FireRate 缩短，
    ///   因此近战与枪械共享同一套成长属性，不会成为脱离成长曲线的死数值；
    /// - 命中检测用 Physics2D.OverlapCircleNonAlloc + 扇形角度过滤，只处理带 EnemyHealth 的碰撞体；
    /// - 表现层通过 OnMeleePerformed(hitCount) 通知音效，组件本身不直接依赖 Audio；
    /// - 挥击特效是可选的子物体 SpriteRenderer（干草叉贴图），用缩放时间做一次扇形挥动，没有配置时静默跳过。
    /// </summary>
    [DefaultExecutionOrder(15)]
    [DisallowMultipleComponent]
    public class MeleeController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MeleeDefinition definition;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private CharacterStats stats;
        [SerializeField] private CharacterAnimation characterAnimation;
        [SerializeField] private GameManager gameManager;

        [Header("Visual")]
        [Tooltip("可选：挥击时显示的干草叉子物体 SpriteRenderer（没有则无视觉特效）。")]
        [SerializeField] private SpriteRenderer swingRenderer;
        [SerializeField, Min(0f)] private float swingOffset = 0.7f;
        [SerializeField, Min(0.05f)] private float swingDuration = 0.16f;
        [SerializeField, Min(0.1f)] private float swingScale = 0.9f;

        /// <summary>近战冷却剩余（秒）。</summary>
        public float CooldownRemaining { get; private set; }

        /// <summary>累计挥击次数（调试/测试用）。</summary>
        public int TotalSwings { get; private set; }

        /// <summary>本次近战配置（只读，测试/UI 用）。</summary>
        public MeleeDefinition Definition => definition;

        /// <summary>一次挥击完成判定后触发，参数为命中敌人数（0 表示挥空）；音效等表现层订阅。</summary>
        public event Action<int> OnMeleePerformed;

        private readonly Collider2D[] _overlaps = new Collider2D[32];
        private readonly HashSet<EnemyHealth> _hitEnemies = new HashSet<EnemyHealth>();
        private Coroutine _swingRoutine;

        private void Awake()
        {
            if (input == null) input = GetComponent<PlayerInputReader>();
            if (stats == null) stats = GetComponent<CharacterStats>();
            if (characterAnimation == null) characterAnimation = GetComponent<CharacterAnimation>();
            if (gameManager == null) gameManager = GameManager.Instance;
            if (swingRenderer != null)
            {
                swingRenderer.enabled = false;
            }
        }

        private void OnDisable()
        {
            if (swingRenderer != null)
            {
                swingRenderer.enabled = false;
            }

            _swingRoutine = null;
        }

        private void Update()
        {
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            if (CooldownRemaining > 0f)
            {
                CooldownRemaining = Mathf.Max(0f, CooldownRemaining - deltaTime);
            }

            if (input == null)
            {
                return;
            }

            bool canAct = gameManager == null || GameStateRules.AllowsPlayerInput(gameManager.CurrentState);
            if (canAct && input.MeleePressed && CooldownRemaining <= 0f)
            {
                TryMelee(input.AimDirection);
            }
        }

        /// <summary>
        /// 尝试朝指定方向挥击一次（输入触发或测试直接调用）。
        /// 规则：存在配置、冷却结束、当前全局状态允许操作时成功；成功后进入冷却并结算扇形伤害/击退。
        /// </summary>
        /// <param name="direction">挥击方向（零向量时回退为向右）。</param>
        /// <returns>本次是否成功挥击。</returns>
        public bool TryMelee(Vector2 direction)
        {
            if (definition == null)
            {
                return false;
            }

            if (CooldownRemaining > 0f)
            {
                return false;
            }

            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }

            if (gameManager != null && !GameStateRules.AllowsPlayerInput(gameManager.CurrentState))
            {
                return false;
            }

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            float fireRate = stats != null ? Mathf.Max(0.05f, stats.Get(StatType.FireRate)) : 1f;
            CooldownRemaining = definition.Cooldown / fireRate;
            TotalSwings++;

            if (characterAnimation != null && Mathf.Abs(dir.x) > 0.01f)
            {
                characterAnimation.SetFacing(dir.x);
            }

            int hits = PerformHit(dir);

            if (swingRenderer != null && isActiveAndEnabled)
            {
                if (_swingRoutine != null)
                {
                    StopCoroutine(_swingRoutine);
                }

                _swingRoutine = StartCoroutine(SwingRoutine(dir));
            }

            OnMeleePerformed?.Invoke(hits);
            return true;
        }

        /// <summary>
        /// 球形范围查询 + 扇形角度过滤，对每个敌人造成一次伤害并施加击退。
        /// </summary>
        private int PerformHit(Vector2 direction)
        {
            Vector2 origin = transform.position;
            float range = definition.Range;
            float cosHalfArc = Mathf.Cos(definition.ArcAngle * 0.5f * Mathf.Deg2Rad);

            float damage = definition.BaseDamage * (stats != null ? stats.Get(StatType.Damage) : 1f);
            bool isCritical = false;
            if (stats != null)
            {
                float critChance = stats.Get(StatType.CritChance);
                if (critChance > 0f && UnityEngine.Random.value < critChance)
                {
                    isCritical = true;
                    damage *= stats.Get(StatType.CritDamage);
                }
            }

            _hitEnemies.Clear();
            int hitCount = Physics2D.OverlapCircleNonAlloc(origin, range, _overlaps);
            int hits = 0;
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = _overlaps[i];
                if (col == null)
                {
                    continue;
                }

                EnemyHealth enemyHealth = col.GetComponentInParent<EnemyHealth>();
                if (enemyHealth == null || _hitEnemies.Contains(enemyHealth))
                {
                    continue;
                }

                CharacterHealth enemyCharacterHealth = enemyHealth.Health;
                if (enemyCharacterHealth == null || enemyCharacterHealth.IsDead)
                {
                    continue;
                }

                Vector2 enemyPosition = enemyHealth.transform.position;
                Vector2 toEnemy = enemyPosition - origin;
                if (toEnemy.sqrMagnitude > 0.0001f && Vector2.Dot(toEnemy.normalized, direction) < cosHalfArc)
                {
                    continue;
                }

                _hitEnemies.Add(enemyHealth);
                hits++;

                enemyCharacterHealth.TakeDamage(new DamageInfo(damage, gameObject, enemyPosition, isCritical));

                EnemyMovement movement = enemyHealth.GetComponent<EnemyMovement>();
                if (movement != null)
                {
                    Vector2 knockDirection = toEnemy.sqrMagnitude > 0.0001f ? toEnemy.normalized : direction;
                    movement.ApplyKnockback(knockDirection, definition.KnockbackSpeed, definition.KnockbackDuration);
                }
            }

            return hits;
        }

        private IEnumerator SwingRoutine(Vector2 direction)
        {
            float baseAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            float duration = Mathf.Max(0.05f, swingDuration);
            Vector3 localOffset = new Vector3(direction.x * swingOffset, direction.y * swingOffset, 0f);
            float elapsed = 0f;

            swingRenderer.enabled = true;
            while (elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                swingRenderer.transform.localPosition = localOffset;
                swingRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, baseAngle + Mathf.Lerp(-65f, 65f, t));
                swingRenderer.transform.localScale = Vector3.one * swingScale;
                Color color = Color.white;
                color.a = Mathf.Lerp(0.95f, 0f, t);
                swingRenderer.color = color;

                elapsed += Time.deltaTime;
                yield return null;
            }

            swingRenderer.enabled = false;
            _swingRoutine = null;
        }
    }
}
