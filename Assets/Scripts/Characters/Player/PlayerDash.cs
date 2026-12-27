using System;
using UnityEngine;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 玩家冲刺（闪避）：双击同一方向移动键触发，短暂无敌并沿该方向高速位移。
    /// 设计要点：
    /// - 为什么独立组件：输入在 PlayerInputReader、移动在 PlayerController、无敌在 CharacterHealth，
    ///   冲刺只是协调三者的一段短时行为，不应把 PlayerController 撑大；
    /// - 无敌通过 CharacterHealth.SetInvulnerable(持续时间) 实现，期间 TakeDamage 被忽略（不触发受伤事件/闪烁）；
    /// - 速度在 FixedUpdate 覆盖刚体速度（执行顺序 20 晚于 PlayerController），冲刺结束自动把速度清零交还控制权；
    /// - 冷却与持续时间使用缩放时间：暂停/升级时自然冻结，恢复后继续。
    /// </summary>
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public class PlayerDash : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private CharacterHealth health;
        [SerializeField] private CharacterStateController stateController;
        [SerializeField] private CharacterAnimation characterAnimation;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private SpriteRenderer bodyRenderer;

        [Header("Dash")]
        [Tooltip("一次冲刺移动的总距离（世界单位）。")]
        [SerializeField, Min(0.1f)] private float dashDistance = 4.3f;

        [Tooltip("冲刺持续时间（秒）；期间速度 = dashDistance / dashDuration。")]
        [SerializeField, Min(0.02f)] private float dashDuration = 0.16f;

        [Tooltip("两次冲刺之间的冷却（秒，从本次冲刺开始计算）。")]
        [SerializeField, Min(0f)] private float cooldown = 0.9f;

        [Tooltip("冲刺结束后额外保留的无敌时间（秒），容忍擦身而过的攻击。")]
        [SerializeField, Min(0f)] private float invulnerabilityGrace = 0.06f;

        [Tooltip("冲刺期间角色贴图透明度（提供即时视觉反馈）。")]
        [SerializeField, Range(0.2f, 1f)] private float dashAlpha = 0.55f;

        /// <summary>是否正在冲刺位移中。</summary>
        public bool IsDashing => _dashRemaining > 0f;

        /// <summary>当前是否处于无敌（冲刺中或无敌宽限期）。</summary>
        public bool IsInvulnerable => (health != null && health.IsInvulnerable) || IsDashing;

        /// <summary>冷却剩余（秒）。</summary>
        public float CooldownRemaining => Mathf.Max(0f, _cooldownRemaining);

        /// <summary>本次/最近一次冲刺的方向（单位向量）。</summary>
        public Vector2 DashDirection => _dashDirection;

        /// <summary>累计成功冲刺次数（调试/测试用）。</summary>
        public int DashCount { get; private set; }

        /// <summary>冲刺开始时触发，参数为单位方向；表现层可据此播放音效/拖尾。</summary>
        public event Action<Vector2> OnDashStarted;

        /// <summary>冲刺位移结束时触发。</summary>
        public event Action OnDashEnded;

        private Rigidbody2D _body;
        private Vector2 _dashDirection = Vector2.right;
        private float _dashRemaining;
        private float _cooldownRemaining;
        private Color _baseColor = Color.white;
        private bool _tintCaptured;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            if (input == null) input = GetComponent<PlayerInputReader>();
            if (health == null) health = GetComponent<CharacterHealth>();
            if (stateController == null) stateController = GetComponent<CharacterStateController>();
            if (characterAnimation == null) characterAnimation = GetComponent<CharacterAnimation>();
            if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
            CaptureBaseColor();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.OnDied += HandleDied;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.OnDied -= HandleDied;
            }

            RestoreColor();
        }

        private void Update()
        {
            if (input == null || health == null)
            {
                return;
            }

            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return; // 暂停/升级/商店/宝箱/结算：冷却与输入均不推进
            }

            if (_cooldownRemaining > 0f)
            {
                _cooldownRemaining = Mathf.Max(0f, _cooldownRemaining - deltaTime);
            }

            bool canAct = (gameManager == null || GameStateRules.AllowsPlayerInput(gameManager.CurrentState))
                && !health.IsDead;
            if (!canAct)
            {
                return;
            }

            if (input.DashPressed && !IsDashing && _cooldownRemaining <= 0f)
            {
                TryStart(input.DashDirection);
            }
        }

        private void FixedUpdate()
        {
            if (_dashRemaining <= 0f)
            {
                return;
            }

            float speed = dashDistance / Mathf.Max(0.02f, dashDuration);
            _body.velocity = _dashDirection * speed;
            _dashRemaining -= Time.fixedDeltaTime;
            if (_dashRemaining <= 0f)
            {
                EndDash();
            }
        }

        /// <summary>
        /// 尝试开始一次冲刺（输入触发或测试直接调用）。
        /// 规则：未死亡、不在冲刺中、冷却已结束、方向非零时成功；成功后立即获得无敌并进入冷却。
        /// </summary>
        /// <param name="direction">冲刺方向（非零向量，内部归一化）。</param>
        public bool TryStart(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0.0001f || _dashRemaining > 0f || _cooldownRemaining > 0f)
            {
                return false;
            }

            if (health == null || health.IsDead)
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

            _dashDirection = direction.normalized;
            _dashRemaining = dashDuration;
            _cooldownRemaining = Mathf.Max(dashDuration, cooldown);
            DashCount++;

            // 冲刺全程 + 短宽限期无敌：CharacterHealth.TakeDamage 期间直接忽略
            health.SetInvulnerable(dashDuration + invulnerabilityGrace);

            if (stateController != null)
            {
                stateController.TryChangeState(CharacterState.Move);
            }

            if (characterAnimation != null && Mathf.Abs(_dashDirection.x) > 0.01f)
            {
                characterAnimation.SetFacing(_dashDirection.x);
            }

            if (bodyRenderer != null)
            {
                if (!_tintCaptured)
                {
                    CaptureBaseColor();
                }

                bodyRenderer.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, dashAlpha);
            }

            OnDashStarted?.Invoke(_dashDirection);
            return true;
        }

        /// <summary>取消当前冲刺（死亡时调用），不返还冷却。</summary>
        public void Cancel()
        {
            if (_dashRemaining > 0f)
            {
                _dashRemaining = 0f;
                if (_body != null)
                {
                    _body.velocity = Vector2.zero;
                }
            }

            RestoreColor();
        }

        private void EndDash()
        {
            _dashRemaining = 0f;
            if (_body != null && (health == null || !health.IsDead))
            {
                _body.velocity = Vector2.zero;
            }

            RestoreColor();
            OnDashEnded?.Invoke();
        }

        private void HandleDied()
        {
            _dashRemaining = 0f;
            _cooldownRemaining = 0f;
            RestoreColor();
        }

        private void CaptureBaseColor()
        {
            if (bodyRenderer != null)
            {
                _baseColor = new Color(bodyRenderer.color.r, bodyRenderer.color.g, bodyRenderer.color.b, 1f);
                _tintCaptured = true;
            }
        }

        private void RestoreColor()
        {
            if (bodyRenderer != null && _tintCaptured)
            {
                bodyRenderer.color = _baseColor;
            }
        }
    }
}
