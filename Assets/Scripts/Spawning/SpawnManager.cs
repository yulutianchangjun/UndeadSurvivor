using System;
using UnityEngine;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Spawning
{
    /// <summary>
    /// 敌人生成执行器：负责「在哪里生成、如何从对象池取用并初始化」。
    /// 不决定「什么时候生成、生成多少只」——那由 WaveManager 控制，保持单一职责。
    /// 生成的敌人从对象池取出后调用 EnemyController.Initialize(definition, target, wave, scaling)，
    /// 把波次成长快照写入这只敌人（不修改共享的 EnemyDefinition）。
    /// </summary>
    [DisallowMultipleComponent]
    public class SpawnManager : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("玩家 Transform，敌人出生后以其为追击目标。")]
        [SerializeField] private Transform playerTarget;

        [Tooltip("波次成长配置；为空时使用基础属性。")]
        [SerializeField] private WaveScalingConfig scalingConfig;

        [Header("Spawn Points")]
        [SerializeField] private SpawnPointProvider spawnPointProvider = new SpawnPointProvider();

        [Header("Random")]
        [Tooltip("0 表示每次运行使用时间种子；非 0 用于复现问题。")]
        [SerializeField] private int randomSeed = 0;

        private System.Random _random;

        /// <summary>每成功生成一只敌人后触发（刷怪点特效、音效等可订阅）。</summary>
        public event Action<EnemyController> OnEnemySpawned;

        private void Awake()
        {
            _random = randomSeed != 0 ? new System.Random(randomSeed) : new System.Random();
        }

        /// <summary>
        /// 在刷怪点生成一只敌人并完成初始化。
        /// </summary>
        /// <param name="definition">敌人配置。</param>
        /// <param name="wave">当前波次（用于成长计算）。</param>
        /// <returns>生成并初始化完成的敌人；配置缺失或对象池不可用时返回 null。</returns>
        public EnemyController Spawn(EnemyDefinition definition, int wave)
        {
            if (definition == null || definition.Prefab == null)
            {
                Debug.LogWarning("[SpawnManager] EnemyDefinition 或 Prefab 为空，无法生成。");
                return null;
            }

            if (PoolManager.Instance == null)
            {
                Debug.LogWarning("[SpawnManager] 场景中缺少 PoolManager。");
                return null;
            }

            Vector2 targetPosition = playerTarget != null ? (Vector2)playerTarget.position : Vector2.zero;
            Vector2 spawnPosition = spawnPointProvider.GetSpawnPosition(targetPosition, _random);

            EnemyController enemy = PoolManager.Instance.Spawn<EnemyController>(
                definition.Prefab,
                spawnPosition,
                Quaternion.identity);

            if (enemy == null)
            {
                return null;
            }

            // 无尽模式下敌人成长不设上限（普通模式受 WaveScalingConfig 中移速上限约束）
            bool endless = GameManager.Instance != null
                ? GameManager.Instance.IsEndlessMode
                : GameSession.SelectedMode == GameMode.Endless;
            enemy.Initialize(definition, playerTarget, wave, scalingConfig, endless);
            OnEnemySpawned?.Invoke(enemy);
            return enemy;
        }
    }
}
