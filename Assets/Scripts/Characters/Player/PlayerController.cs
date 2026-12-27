using UnityEngine;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 玩家行为协调器。
    /// 只做「把输入翻译为移动意图、推动角色状态、通知动画」，
    /// 血量在 CharacterHealth、状态机在 CharacterStateController、动画在 CharacterAnimation、
    /// 输入在 PlayerInputReader、全局状态在 GameManager——它不重复实现这些职责。
    /// 移动使用 Rigidbody2D.velocity，确保暂停（timeScale = 0）时物理自然停止。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public class PlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private CharacterHealth health;
        [SerializeField] private CharacterStateController stateController;
        [SerializeField] private CharacterAnimation characterAnimation;
        [SerializeField] private GameManager gameManager;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 4.5f;

        /// <summary>最近一次移动的水平朝向（1 右 / -1 左），供后续武器瞄准参考。</summary>
        public Vector2 FacingDirection { get; private set; } = Vector2.right;

        private Rigidbody2D _body;
        private Vector2 _moveDirection;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();

            // Prefab 不能持久引用场景对象：若 Inspector 未连接（从预制体实例化时必为空），回退到场景内的 GameManager
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.OnDied += HandleDied;
                health.OnDamaged += HandleDamaged;
            }

            if (stateController != null)
            {
                stateController.OnStateChanged += HandleStateChanged;
            }

            if (gameManager != null)
            {
                gameManager.OnGameStateChanged += HandleGameStateChanged;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.OnDied -= HandleDied;
                health.OnDamaged -= HandleDamaged;
            }

            if (stateController != null)
            {
                stateController.OnStateChanged -= HandleStateChanged;
            }

            if (gameManager != null)
            {
                gameManager.OnGameStateChanged -= HandleGameStateChanged;
            }
        }

        private void Update()
        {
            if (input == null || stateController == null || health == null)
            {
                return;
            }

            // 暂停切换由玩家输入驱动，但最终状态转移仍由 GameManager 校验
            if (input.PausePressed && gameManager != null)
            {
                gameManager.TogglePause();
            }

            if (health.IsDead)
            {
                return;
            }

            bool canControl = CanControl();
            if (!canControl)
            {
                StopMoving();
                return;
            }

            Vector2 direction = input.MoveDirection;
            _moveDirection = direction;

            CharacterState targetState = direction.sqrMagnitude > 0.0001f
                ? CharacterState.Move
                : CharacterState.Idle;

            stateController.TryChangeState(targetState);

            if (Mathf.Abs(direction.x) > 0.01f)
            {
                FacingDirection = new Vector2(direction.x > 0f ? 1f : -1f, 0f);
                characterAnimation.SetFacing(direction.x);
            }
        }

        private void FixedUpdate()
        {
            // 暂停时 timeScale = 0，FixedUpdate 不会执行；恢复后 _moveDirection 已在停用时清零
            _body.velocity = _moveDirection * moveSpeed;
        }

        /// <summary>当前是否允许玩家操作：全局状态允许输入，且角色状态允许移动。</summary>
        private bool CanControl()
        {
            bool stateAllows = gameManager == null || GameStateRules.AllowsPlayerInput(gameManager.CurrentState);
            return stateAllows && stateController.CanMove;
        }

        /// <summary>立即停止移动并回到 Idle（未死亡时）。</summary>
        private void StopMoving()
        {
            _moveDirection = Vector2.zero;

            if (_body != null)
            {
                _body.velocity = Vector2.zero;
            }

            if (health != null && !health.IsDead)
            {
                stateController.TryChangeState(CharacterState.Idle);
            }
        }

        private void HandleGameStateChanged(GameState previousState, GameState newState)
        {
            // 进入暂停/升级/商店/结束等状态时，立即停住并清空移动意图
            if (!GameStateRules.AllowsPlayerInput(newState))
            {
                StopMoving();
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
            StopMoving();
            stateController.TryChangeState(CharacterState.Dead);

            // 由玩家协调器发布全局事件，GameManager 通过事件响应，避免反向引用
            GameEvents.RaisePlayerDied();
        }

        private void HandleStateChanged(CharacterState previousState, CharacterState newState)
        {
            switch (newState)
            {
                case CharacterState.Idle:
                    characterAnimation.SetMoving(false);
                    break;

                case CharacterState.Move:
                    characterAnimation.SetMoving(true);
                    break;

                case CharacterState.Dead:
                    characterAnimation.PlayDeath();
                    break;
            }
        }
    }
}
