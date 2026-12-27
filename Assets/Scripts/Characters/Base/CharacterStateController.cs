using System;
using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 单个角色（玩家或敌人）的状态机控制器。
    /// 职责：保存当前 CharacterState、校验合法转移、在状态变化时广播事件。
    /// 它不实现任何移动/动画逻辑，只回答「这个角色现在允许做什么」。
    /// 与 CharacterHealth 的协作：监听 OnDied，自动进入 Dead 终态。
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterStateController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CharacterHealth health;

        /// <summary>当前角色状态。</summary>
        public CharacterState CurrentState { get; private set; } = CharacterState.Idle;

        /// <summary>状态变化事件：(旧状态, 新状态)。</summary>
        public event Action<CharacterState, CharacterState> OnStateChanged;

        /// <summary>当前状态是否允许移动（Idle / Move）。</summary>
        public bool CanMove => CurrentState == CharacterState.Idle || CurrentState == CharacterState.Move;

        private void Awake()
        {
            // 允许通过 Inspector 注入（Prefab 中显式引用）；未注入时自动取同物体上的生命组件，便于单独测试/复用
            if (health == null)
            {
                health = GetComponent<CharacterHealth>();
            }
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
        }

        private void Start()
        {
            // 兜底：如果组件启用前角色已经死亡，补切到 Dead，保证状态与血量一致
            if (health != null && health.IsDead)
            {
                TryChangeState(CharacterState.Dead);
            }
        }

        /// <summary>
        /// 尝试切换到目标状态。
        /// </summary>
        /// <param name="newState">目标状态。</param>
        /// <returns>是否已处于/成功切换到目标状态。非法转移返回 false 且不广播事件。</returns>
        public bool TryChangeState(CharacterState newState)
        {
            // 同状态直接视为成功，不重复广播（避免每帧刷事件）
            if (CurrentState == newState)
            {
                return true;
            }

            // 死亡是终态，不允许离开
            if (CurrentState == CharacterState.Dead)
            {
                return false;
            }

            // 只有生命值确实归零后才能进入 Dead
            if (newState == CharacterState.Dead && (health == null || !health.IsDead))
            {
                return false;
            }

            // 已死亡的角色不能进入其他状态
            if (health != null && health.IsDead && newState != CharacterState.Dead)
            {
                return false;
            }

            if (!CanTransition(CurrentState, newState))
            {
                Debug.LogWarning($"[CharacterStateController] 非法状态转移被拒绝：{name} {CurrentState} -> {newState}");
                return false;
            }

            CharacterState previousState = CurrentState;
            CurrentState = newState;
            OnStateChanged?.Invoke(previousState, CurrentState);
            return true;
        }

        /// <summary>状态转移表。集中维护，新增状态只需改这里。</summary>
        /// <summary>
        /// 对象池复用/重新出生时把状态静默重置为 Idle。
        /// 不广播 OnStateChanged（此时调用方通常正在批量重置表现），且仅在存活时生效。
        /// </summary>
        public void ResetToIdle()
        {
            if (health != null && health.IsDead)
            {
                return;
            }

            CurrentState = CharacterState.Idle;
        }

        private static bool CanTransition(CharacterState from, CharacterState to)
        {
            switch (from)
            {
                case CharacterState.Idle:
                case CharacterState.Move:
                    return to == CharacterState.Idle
                        || to == CharacterState.Move
                        || to == CharacterState.Attack
                        || to == CharacterState.Reload
                        || to == CharacterState.Hurt
                        || to == CharacterState.Dead;

                case CharacterState.Attack:
                    return to == CharacterState.Idle
                        || to == CharacterState.Move
                        || to == CharacterState.Reload
                        || to == CharacterState.Hurt
                        || to == CharacterState.Dead;

                case CharacterState.Reload:
                    return to == CharacterState.Idle
                        || to == CharacterState.Move
                        || to == CharacterState.Hurt
                        || to == CharacterState.Dead;

                case CharacterState.Hurt:
                    return to == CharacterState.Idle
                        || to == CharacterState.Move
                        || to == CharacterState.Dead;

                case CharacterState.Dead:
                default:
                    return false;
            }
        }

        /// <summary>生命值组件发出死亡事件时自动进入 Dead。</summary>
        private void HandleDied()
        {
            TryChangeState(CharacterState.Dead);
        }
    }
}
