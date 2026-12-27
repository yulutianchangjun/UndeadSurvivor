using System;
using UnityEngine;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Spawning;

namespace UndeadSurvivor.Waves
{
    /// <summary>
    /// 波次管理器：波次流程的唯一决策者。
    /// 状态机：Waiting（首波延迟）→ Spawning（按间隔生成）→ Fighting（等待清场）→ Resting（休整倒计时）→ 下一波 Spawning。
    ///
    /// 三个计数器（为什么必须区分）：
    /// - TotalToSpawn    ：本波计划总数；
    /// - RemainingToSpawn：尚未生成的怪数（生成成功才递减）；
    /// - AliveCount      ：场上存活的怪数（由 GameEvents.EnemyDied 递减）。
    /// 只有当 RemainingToSpawn == 0 且 AliveCount == 0 才判定本波结束，不能靠查找场景内 Enemy 对象。
    ///
    /// 与其它系统的协作：
    /// - SpawnManager：本类决定「何时、生成哪种」，调用 SpawnManager.Spawn 完成「在哪、如何生成」；
    /// - GameManager ：本波清空时请求切到 Resting；休整结束请求切回 Playing；
    /// - UI / 调试   ：通过 OnWaveStarted / OnWaveCompleted / OnPhaseChanged 与属性读取；
    /// - 阶段六：IsSpecialWave / 最后一个怪判定（依赖三个计数器）将由这里扩展宝箱触发。
    /// </summary>
    [DisallowMultipleComponent]
    public class WaveManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WaveConfig config;
        [SerializeField] private SpawnManager spawnManager;
        [SerializeField] private GameManager gameManager;

        [Header("Startup")]
        [Tooltip("是否在场景开始时自动等待首波延迟后开始第 1 波。")]
        [SerializeField] private bool autoStart = true;

        [Tooltip("0 表示每次运行使用时间种子；非 0 用于复现问题。")]
        [SerializeField] private int randomSeed = 0;

        /// <summary>当前波次（第 1 波起；尚未开始时为 0）。</summary>
        public int CurrentWave { get; private set; }

        /// <summary>当前波次阶段。</summary>
        public WavePhase Phase { get; private set; } = WavePhase.Waiting;

        /// <summary>本波计划生成的怪物总数。</summary>
        public int TotalToSpawn { get; private set; }

        /// <summary>本波尚未生成的怪物数。</summary>
        public int RemainingToSpawn { get; private set; }

        /// <summary>本波当前存活的怪物数。</summary>
        public int AliveCount { get; private set; }

        /// <summary>休整阶段剩余时间（秒）；非休整阶段为 0。</summary>
        public float RestTimeRemaining { get; private set; }

        /// <summary>当前波次是否为特殊波次（每 specialWaveInterval 波一次；阶段六宝箱使用）。</summary>
        public bool IsCurrentWaveSpecial => config != null && config.IsSpecialWave(CurrentWave);

        /// <summary>本波还没被击败的怪物总数 = 尚未生成 + 场上存活。</summary>
        public int RemainingEnemies => RemainingToSpawn + AliveCount;

        /// <summary>本局是否为无尽模式（优先读取 GameManager 缓存的模式）。</summary>
        public bool IsEndlessMode => gameManager != null
            ? gameManager.IsEndlessMode
            : GameSession.SelectedMode == GameMode.Endless;

        /// <summary>普通模式的最终波次（无尽模式无意义；未配置时为 0）。</summary>
        public int FinalWave => config != null ? config.NormalModeFinalWave : 0;

        /// <summary>本波开始生成时触发，参数为波次号。</summary>
        public event Action<int> OnWaveStarted;

        /// <summary>本波清空进入休整时触发，参数为波次号。</summary>
        public event Action<int> OnWaveCompleted;

        /// <summary>阶段变化事件。</summary>
        public event Action<WavePhase> OnPhaseChanged;

        private System.Random _random;
        private float _timer;
        private bool _flowActive;

        /// <summary>本波是否已经请求过宝箱掉落（保证每个特殊波次只生成一个宝箱）。</summary>
        private bool _treasureDroppedThisWave;

        private void Awake()
        {
            _random = randomSeed != 0 ? new System.Random(randomSeed) : new System.Random();
        }

        private void OnEnable()
        {
            GameEvents.EnemyDied += HandleEnemyDied;
        }

        private void OnDisable()
        {
            GameEvents.EnemyDied -= HandleEnemyDied;
        }

        private void Start()
        {
            if (!autoStart || config == null)
            {
                return;
            }

            _flowActive = true;
            SetPhase(WavePhase.Waiting);
            _timer = config.InitialDelay;
        }

        private void Update()
        {
            if (!_flowActive || config == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return; // 暂停（timeScale = 0）时不推进任何波次计时
            }

            switch (Phase)
            {
                case WavePhase.Waiting:
                    if (!IsGameplayState()) return;
                    _timer -= deltaTime;
                    if (_timer <= 0f)
                    {
                        StartWave(CurrentWave + 1);
                    }

                    break;

                case WavePhase.Spawning:
                    if (!IsGameplayState()) return;
                    UpdateSpawning(deltaTime);
                    break;

                case WavePhase.Fighting:
                    // 等待 GameEvents.EnemyDied 把 AliveCount 减到 0，再在 HandleEnemyDied 中完成本波
                    break;

                case WavePhase.Resting:
                    UpdateResting(deltaTime);
                    break;
            }
        }

        /// <summary>
        /// 立即开始指定波次（从 1 开始）。会重置本波三个计数器与阶段。
        /// 一般由流程内部调用；测试或调试也可直接调用。
        /// </summary>
        public void StartWave(int wave)
        {
            if (config == null)
            {
                Debug.LogWarning("[WaveManager] 未配置 WaveConfig，无法开始波次。");
                return;
            }

            _flowActive = true;
            CurrentWave = Mathf.Max(1, wave);
            TotalToSpawn = config.GetWaveEnemyCount(CurrentWave);
            RemainingToSpawn = TotalToSpawn;
            AliveCount = 0;
            RestTimeRemaining = 0f;
            _timer = 0f;
            _treasureDroppedThisWave = false;

            SetPhase(WavePhase.Spawning);
            OnWaveStarted?.Invoke(CurrentWave);
            GameEvents.RaiseWaveStarted(CurrentWave);
        }

        /// <summary>生成间隔是否已到并成功生成一只（内部使用）。</summary>
        private void UpdateSpawning(float deltaTime)
        {
            if (RemainingToSpawn > 0)
            {
                _timer -= deltaTime;
                if (_timer <= 0f)
                {
                    if (SpawnOne())
                    {
                        RemainingToSpawn--;
                        AliveCount++;
                        _timer = config.SpawnInterval;
                    }
                    else
                    {
                        // 生成失败（配置/对象池问题）：稍后重试，不消耗本波数量
                        _timer = 0.2f;
                    }
                }
            }

            // 全部生成完毕 → 进入 Fighting 等待清场（若期间已无存活则由 HandleEnemyDied 完成）
            if (RemainingToSpawn == 0 && Phase == WavePhase.Spawning)
            {
                SetPhase(WavePhase.Fighting);
            }
        }

        private bool SpawnOne()
        {
            if (spawnManager == null)
            {
                return false;
            }

            EnemyDefinition definition = config.PickEnemy(CurrentWave, _random.NextDouble());
            if (definition == null)
            {
                Debug.LogWarning($"[WaveManager] 第 {CurrentWave} 波没有可用的敌人配置。");
                return false;
            }

            EnemyController enemy = spawnManager.Spawn(definition, CurrentWave);
            return enemy != null;
        }

        private void UpdateResting(float deltaTime)
        {
            // 休整倒计时只在 GameState.Resting 下推进：打开商店（Shopping）或暂停时自然停表
            if (gameManager != null && gameManager.CurrentState != GameState.Resting)
            {
                return;
            }

            RestTimeRemaining -= deltaTime;
            if (RestTimeRemaining > 0f)
            {
                return;
            }

            RestTimeRemaining = 0f;

            // 休整结束：恢复游戏并开始下一波
            if (gameManager != null && gameManager.CurrentState == GameState.Resting)
            {
                gameManager.RequestState(GameState.Playing);
            }

            StartWave(CurrentWave + 1);
        }

        private void HandleEnemyDied(GameObject enemyObject)
        {
            if (!_flowActive)
            {
                return;
            }

            // 只统计波次进行中的敌人死亡，防止其它来源（或重复事件）污染计数
            if (Phase != WavePhase.Spawning && Phase != WavePhase.Fighting)
            {
                return;
            }

            if (AliveCount <= 0)
            {
                return;
            }

            AliveCount--;
            TryDropTreasureIfLastEnemy(enemyObject);
            TryCompleteWave();
        }

        /// <summary>
        /// 阶段六特殊宝箱判定：仅当「特殊波次 + 本波已全部生成（RemainingToSpawn == 0）+ 最后一只存活敌人死亡」
        /// 同时满足时请求掉落宝箱；本波只允许触发一次。必须在 AliveCount-- 之后、TryCompleteWave 之前调用。
        /// </summary>
        private void TryDropTreasureIfLastEnemy(GameObject enemyObject)
        {
            if (_treasureDroppedThisWave || config == null || !config.IsSpecialWave(CurrentWave))
            {
                return;
            }

            if (RemainingToSpawn > 0 || AliveCount > 0)
            {
                return;
            }

            _treasureDroppedThisWave = true;
            Vector3 dropPosition = enemyObject != null ? enemyObject.transform.position : Vector3.zero;
            GameEvents.RaiseTreasureRequested(dropPosition);
        }

        private void TryCompleteWave()
        {
            if (RemainingToSpawn > 0 || AliveCount > 0)
            {
                return;
            }

            if (Phase != WavePhase.Spawning && Phase != WavePhase.Fighting)
            {
                return;
            }

            CompleteWave();
        }

        private void CompleteWave()
        {
            SetPhase(WavePhase.Resting);
            RestTimeRemaining = config.RestDuration;

            // 先广播完成事件：回血/无尽成长（ModeProgressionManager）、掉落自动吸附（DropManager）、音效等
            // 都依赖这一时刻；胜利判定放在事件之后，保证最后一波也能正常结算。
            OnWaveCompleted?.Invoke(CurrentWave);
            GameEvents.RaiseWaveCompleted(CurrentWave);

            // 普通模式：清空最终波次后不再进入休整，直接通关
            bool normalVictory = !IsEndlessMode && CurrentWave >= config.NormalModeFinalWave;
            if (normalVictory)
            {
                _flowActive = false;
                RestTimeRemaining = 0f;
                if (gameManager != null)
                {
                    gameManager.RequestState(GameState.Victory);
                }

                return;
            }

            // 让全局流程进入休整（商店只在 Resting 可打开）
            if (gameManager != null && gameManager.CurrentState == GameState.Playing)
            {
                gameManager.RequestState(GameState.Resting);
            }
        }

        private bool IsGameplayState()
        {
            return gameManager == null || gameManager.CurrentState == GameState.Playing;
        }

        private void SetPhase(WavePhase newPhase)
        {
            if (Phase == newPhase)
            {
                return;
            }

            Phase = newPhase;
            OnPhaseChanged?.Invoke(Phase);
        }
    }
}
