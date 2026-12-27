using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 全局游戏流程管理器（每个游戏场景一个实例）。
    /// 职责边界（为什么不大包大揽）：
    /// - 只负责：持有当前 GameState、校验并执行状态转移、应用 Time.timeScale、广播状态变化事件、响应全局流程事件（玩家死亡等）。
    /// - 不负责：玩家移动、射击、敌人生成、波次、商店、UI 绘制——这些属于各自系统。
    /// 场景切换统一走本类，由场景内的新 GameManager 在 Awake 中接管状态。
    /// </summary>
    [DisallowMultipleComponent]
    public class GameManager : MonoBehaviour
    {
        [Header("Initial State")]
        [Tooltip("进入本场景时游戏的初始状态。Game 场景应为 Playing。")]
        [SerializeField] private GameState initialState = GameState.Playing;

        /// <summary>
        /// 当前场景的 GameManager 实例。仅用于场景内方便的引用；核心系统（波次、商店等）
        /// 应优先通过序列化引用或事件协作，而不是到处写 GameManager.Instance。
        /// </summary>
        public static GameManager Instance { get; private set; }

        /// <summary>当前全局游戏状态。</summary>
        public GameState CurrentState { get; private set; }

        /// <summary>本局模式（Awake 时从 GameSession 读取并固定，局内不随静态值变化）。</summary>
        public GameMode CurrentMode { get; private set; } = GameMode.Normal;

        /// <summary>本局是否为无尽模式。</summary>
        public bool IsEndlessMode => CurrentMode == GameMode.Endless;

        /// <summary>状态变化事件：参数为 (旧状态, 新状态)。仅在状态真正变化时触发。</summary>
        public event Action<GameState, GameState> OnGameStateChanged;

        private void Awake()
        {
            // 防止场景里误放两个 GameManager；只保留第一个并销毁多余的
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"[GameManager] 场景中存在重复的 GameManager，已销毁 {name}。");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            CurrentMode = GameSession.SelectedMode;

            // 初始化状态：不广播事件（此时其他组件尚未完成订阅），但必须保证 timeScale 与初始状态一致
            CurrentState = initialState;
            Time.timeScale = GameStateRules.TimeScaleFor(initialState);
        }

        private void OnEnable()
        {
            // 玩家死亡通过事件通知，GameManager 不直接引用 Player 对象
            GameEvents.PlayerDied += HandlePlayerDied;
        }

        private void OnDisable()
        {
            GameEvents.PlayerDied -= HandlePlayerDied;

            if (Instance == this)
            {
                Instance = null;

                // 离开场景时恢复时间流速，避免下次加载场景继承 timeScale = 0。
                // 放在 OnDisable 而不是 OnDestroy：OnDisable 先执行并先清空了 Instance，
                // 若在 OnDestroy 里再判断 Instance == this 将永远不成立。
                Time.timeScale = 1f;
            }
        }

        /// <summary>
        /// 请求切换到新的全局状态。
        /// 只有本方法能修改 CurrentState；非法转移会被拒绝并返回 false。
        /// </summary>
        /// <param name="newState">目标状态。</param>
        /// <returns>转移是否成功（目标与当前相同视为成功，且不重复广播事件）。</returns>
        public bool RequestState(GameState newState)
        {
            if (CurrentState == newState)
            {
                return true;
            }

            if (!GameStateRules.CanTransition(CurrentState, newState))
            {
                Debug.LogWarning($"[GameManager] 非法状态转移被拒绝：{CurrentState} -> {newState}");
                return false;
            }

            GameState previousState = CurrentState;
            CurrentState = newState;

            // 暂停类状态统一通过 timeScale 冻结物理与计时；UI 使用 unscaledDeltaTime 不受影响
            Time.timeScale = GameStateRules.TimeScaleFor(newState);

            OnGameStateChanged?.Invoke(previousState, CurrentState);
            return true;
        }

        /// <summary>
        /// Esc 触发的暂停切换：仅在 Playing 与 Paused 之间有组切换。
        /// </summary>
        public void TogglePause()
        {
            if (CurrentState == GameState.Playing)
            {
                RequestState(GameState.Paused);
            }
            else if (CurrentState == GameState.Paused)
            {
                RequestState(GameState.Playing);
            }
        }

        /// <summary>重新开始游戏：恢复时间流速并重新加载游戏场景（所有对象重建，数值回到初始状态）。</summary>
        public void RestartGame()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneNames.Game);
        }

        /// <summary>返回主菜单场景。</summary>
        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneNames.MainMenu);
        }

        /// <summary>退出游戏（编辑器下停止播放模式）。</summary>
        public void QuitGame()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        /// <summary>玩家死亡处理：仅在游戏进行中/休整中进入 GameOver。</summary>
        private void HandlePlayerDied()
        {
            if (CurrentState == GameState.Playing || CurrentState == GameState.Resting)
            {
                RequestState(GameState.GameOver);
            }
        }
    }
}
