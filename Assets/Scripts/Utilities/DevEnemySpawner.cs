using UnityEngine;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Pooling;

namespace UndeadSurvivor.Utilities
{
    /// <summary>
    /// 【临时调试工具】阶段三手动验证用：按 E 在玩家周围生成敌人（从对象池取）。
    /// 阶段四接入 WaveManager / SpawnManager 后应删除本组件及其在场景中的对象。
    /// 正式生成逻辑将放在 SpawnManager 中，并复用 EnemyController.Initialize 同一套初始化流程。
    /// </summary>
    [DisallowMultipleComponent]
    public class DevEnemySpawner : MonoBehaviour
    {
        [SerializeField] private EnemyDefinition enemyDefinition;
        [SerializeField] private Transform target;
        [SerializeField] private KeyCode spawnKey = KeyCode.E;
        [SerializeField, Min(1)] private int countPerPress = 2;
        [SerializeField, Min(1f)] private float spawnRadius = 4.5f;

        private float _angleDegrees;

        private void Update()
        {
            if (enemyDefinition == null || target == null || PoolManager.Instance == null)
            {
                return;
            }

            if (GameManager.Instance != null && !GameStateRules.AllowsPlayerInput(GameManager.Instance.CurrentState))
            {
                return;
            }

            if (!Input.GetKeyDown(spawnKey))
            {
                return;
            }

            for (int i = 0; i < countPerPress; i++)
            {
                SpawnOne();
            }
        }

        private void SpawnOne()
        {
            if (enemyDefinition.Prefab == null)
            {
                Debug.LogWarning("[DevEnemySpawner] EnemyDefinition 没有配置 Prefab。");
                return;
            }

            // 使用黄金角步进，让每次生成的敌人分布在玩家四周不同方向
            _angleDegrees += 137.5f;
            float radians = _angleDegrees * Mathf.Deg2Rad;
            Vector3 spawnPosition = target.position + new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * spawnRadius;

            // 限制在地图范围内（与 Game 场景 32x18 地图的可行走区域一致）
            spawnPosition.x = Mathf.Clamp(spawnPosition.x, -15f, 15f);
            spawnPosition.y = Mathf.Clamp(spawnPosition.y, -8f, 8f);

            EnemyController enemy = PoolManager.Instance.Spawn<EnemyController>(
                enemyDefinition.Prefab,
                spawnPosition,
                Quaternion.identity);

            if (enemy == null)
            {
                return;
            }

            enemy.Initialize(enemyDefinition, target);
        }
    }
}
