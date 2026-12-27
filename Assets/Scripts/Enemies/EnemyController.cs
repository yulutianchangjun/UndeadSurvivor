using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Enemies
{
    /// <summary>
    /// 敌人行为协调器。
    /// 只做「决策与编排」：根据与目标的距离决定追击还是攻击，驱动状态机与动画；
    /// 具体移动在 EnemyMovement、攻击在 EnemyAttack、属性在 EnemyStats、血量与死亡广播在 EnemyHealth/CharacterHealth。
    /// 同时是对象池中的可复用对象：出生时由 SpawnManager（阶段四）或临时调试生成器调用 Initialize。
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyController : PooledObject
    {
        [Header("Components")]
        [SerializeField] private EnemyStats stats;
        [SerializeField] private EnemyMovement movement;
        [SerializeField] private EnemyAttack attack;
        [SerializeField] private EnemyHealth enemyHealth;
        [SerializeField] private CharacterHealth health;
        [SerializeField] private CharacterStateController stateController;
        [SerializeField] private CharacterAnimation characterAnimation;
        [SerializeField] private EnemySkillRunner skillRunner;

        [Header("Death")]
        [Tooltip("死亡动画播放后延迟回收进对象池的时间（秒）。")]
        [SerializeField, Min(0f)] private float deathDespawnDelay = 0.6f;

        private Transform _target;
        private CharacterHealth _targetHealth;
        private bool _initialized;
        private float _deathTimer = -1f;

        /// <summary>本只敌人使用的配置。</summary>
        public EnemyDefinition Definition { get; private set; }

        /// <summary>当前是否已初始化并在场。</summary>
        public bool IsInitialized => _initialized;

        /// <summary>生命值是否已归零。</summary>
        public bool IsDead => health != null && health.IsDead;

        private void Awake()
        {
            // 允许 Inspector 显式装配；未注入时自动取同物体组件，便于复用与单元测试
            if (enemyHealth == null) enemyHealth = GetComponent<EnemyHealth>();
            if (health == null) health = GetComponent<CharacterHealth>();
            if (stateController == null) stateController = GetComponent<CharacterStateController>();
            if (characterAnimation == null) characterAnimation = GetComponent<CharacterAnimation>();
            if (stats == null) stats = GetComponent<EnemyStats>();
            if (movement == null) movement = GetComponent<EnemyMovement>();
            if (attack == null) attack = GetComponent<EnemyAttack>();
            if (skillRunner == null) skillRunner = GetComponent<EnemySkillRunner>();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.OnDamaged += HandleDamaged;
                health.OnDied += HandleDied;
            }

            if (stateController != null)
            {
                stateController.OnStateChanged += HandleStateChanged;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.OnDamaged -= HandleDamaged;
                health.OnDied -= HandleDied;
            }

            if (stateController != null)
            {
                stateController.OnStateChanged -= HandleStateChanged;
            }
        }

        /// <summary>初始化/重置一只敌人（第 1 波、无成长配置的简化重载，供测试或调试使用）。</summary>
        public void Initialize(EnemyDefinition definition, Transform target)
        {
            Initialize(definition, target, 1, null);
        }

        /// <summary>
        /// 初始化/重置一只敌人（出生或从对象池复用时调用）。
        /// 顺序：按配置与波次成长算属性 → 同步最大生命并回满 → 重置状态机/动画/攻击冷却/移动速度。
        /// </summary>
        /// <param name="definition">敌人配置。</param>
        /// <param name="target">追击目标（玩家 Transform），可为 null（用于纯测试）。</param>
        /// <param name="wave">当前波次（从 1 开始），用于成长计算。</param>
        /// <param name="scaling">波次成长配置；为 null 时使用基础属性。</param>
        public void Initialize(EnemyDefinition definition, Transform target, int wave, WaveScalingConfig scaling, bool uncapped = false)
        {
            Definition = definition;
            _target = target;
            _targetHealth = target != null ? target.GetComponent<CharacterHealth>() : null;
            _deathTimer = -1f;

            // 从对象池复用：死亡时关闭的受击碰撞体必须在这里恢复（否则子弹无法再命中）
            if (enemyHealth != null)
            {
                enemyHealth.ResetForReuse();
            }

            if (stats != null)
            {
                stats.Apply(definition, wave, scaling, uncapped);
            }

            if (health != null)
            {
                if (stats != null)
                {
                    health.SetMaxHealth(stats.MaxHealth);
                }

                health.ResetHealth();
            }

            if (stateController != null)
            {
                stateController.ResetToIdle();
            }

            if (characterAnimation != null)
            {
                characterAnimation.ResetVisual();

                // 占位差异化：同一套敌人素材通过色调 + 缩放区分普通/迅捷/重甲/远程（旧资产缺字段时回退白/1）
                Color tint = definition != null ? definition.TintColor : Color.white;
                if (tint.a <= 0.001f)
                {
                    tint = Color.white;
                }

                float visualScale = definition != null && definition.VisualScale > 0.01f ? definition.VisualScale : 1f;
                characterAnimation.SetLook(tint, visualScale);
            }

            if (skillRunner != null)
            {
                skillRunner.Initialize(definition != null ? definition.Skill : null, this);
            }

            if (movement != null)
            {
                movement.Initialize(stats != null ? stats.MoveSpeed : 0f);
            }

            if (attack != null)
            {
                attack.Initialize(_targetHealth, stats != null ? stats.AttackDamage : 0f, stats != null ? stats.AttackInterval : 1f);
            }

            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (IsDead)
            {
                // 死亡后等待一小段时间让死亡动画被看到，再归还对象池
                if (_deathTimer > 0f)
                {
                    _deathTimer -= Time.deltaTime;
                    if (_deathTimer <= 0f)
                    {
                        _deathTimer = -1f;
                        Despawn();
                    }
                }

                return;
            }

            if (_target == null || stats == null)
            {
                if (movement != null) movement.Stop();
                return;
            }

            Vector2 toTarget = (Vector2)_target.position - (Vector2)transform.position;
            float distance = toTarget.magnitude;

            if (Mathf.Abs(toTarget.x) > 0.01f && characterAnimation != null)
            {
                characterAnimation.SetFacing(toTarget.x);
            }

            // 技能：前摇中停下蓄力；否则按冷却与距离自动触发（冲刺/远程弹/震地）
            if (skillRunner != null)
            {
                var skillContext = new EnemySkillContext(this, stats, movement, _target, _targetHealth, toTarget, distance);
                skillRunner.Tick(skillContext, Time.deltaTime);
                if (skillRunner.IsCasting)
                {
                    if (movement != null) movement.Stop();
                    if (stateController != null) stateController.TryChangeState(CharacterState.Attack);
                    return;
                }
            }

            if (distance <= stats.AttackRange)
            {
                // 进入攻击距离：停下并进入 Attack 状态；冷却未好时 TryAttack 返回 false 但不影响站桩
                if (movement != null) movement.Stop();
                if (stateController != null) stateController.TryChangeState(CharacterState.Attack);
                if (attack != null) attack.TryAttack();
            }
            else
            {
                if (stateController != null) stateController.TryChangeState(CharacterState.Move);
                if (movement != null) movement.MoveToward(_target.position);
            }
        }

        public override void OnDespawn()
        {
            _initialized = false;
            _deathTimer = -1f;

            if (skillRunner != null)
            {
                skillRunner.Cancel();
            }

            if (movement != null)
            {
                movement.Stop();
            }
        }

        private void HandleDamaged(int amount)
        {
            if (characterAnimation != null)
            {
                characterAnimation.FlashHurt();
            }
        }

        private void HandleDied()
        {
            if (skillRunner != null)
            {
                skillRunner.Cancel();
            }

            if (movement != null)
            {
                movement.Stop();
            }

            _deathTimer = Mathf.Max(0.01f, deathDespawnDelay);
        }

        private void HandleStateChanged(CharacterState previousState, CharacterState newState)
        {
            if (characterAnimation == null)
            {
                return;
            }

            switch (newState)
            {
                case CharacterState.Move:
                    characterAnimation.SetMoving(true);
                    break;

                case CharacterState.Attack:
                case CharacterState.Idle:
                    characterAnimation.SetMoving(false);
                    break;

                case CharacterState.Dead:
                    characterAnimation.SetMoving(false);
                    characterAnimation.PlayDeath();
                    break;
            }
        }
    }
}
