using System;
using UnityEngine;

namespace UndeadSurvivor.Spawning
{
    /// <summary>
    /// 刷怪点提供器（可序列化的普通类，由 SpawnManager 持有）。
    /// 规则：在地图四周边缘的矩形周界上随机取点（边距 edgeInset 向内缩进），
    /// 并尽量保证与玩家保持 minDistanceFromTarget 以上的距离，避免敌人贴脸生成。
    /// 随机数由外部传入，便于使用同一个随机源与测试复现。
    /// </summary>
    [Serializable]
    public class SpawnPointProvider
    {
        [Tooltip("允许生成敌人的矩形范围（世界坐标，通常比可行走地图略小一圈）。")]
        [SerializeField] private Rect spawnBounds = new Rect(-15f, -8f, 30f, 16f);

        [Tooltip("沿地图边界向内缩进的距离。")]
        [SerializeField, Min(0f)] private float edgeInset = 0.6f;

        [Tooltip("尽量保证生成点与玩家至少相距多远；重试若干次仍不满足则使用最后一次结果。")]
        [SerializeField, Min(0f)] private float minDistanceFromTarget = 4f;

        [SerializeField, Min(1)] private int maxAttempts = 8;

        /// <summary>生成范围（调试/测试用）。</summary>
        public Rect SpawnBounds => spawnBounds;

        /// <summary>
        /// 在矩形周界上取一个生成点。
        /// </summary>
        /// <param name="targetPosition">玩家当前位置，用于距离约束。</param>
        /// <param name="random">随机源，为 null 时新建一个。</param>
        public Vector2 GetSpawnPosition(Vector2 targetPosition, System.Random random)
        {
            random = random ?? new System.Random();

            Rect inner = new Rect(
                spawnBounds.xMin + edgeInset,
                spawnBounds.yMin + edgeInset,
                Mathf.Max(0.1f, spawnBounds.width - edgeInset * 2f),
                Mathf.Max(0.1f, spawnBounds.height - edgeInset * 2f));

            Vector2 result = SampleOnPerimeter(inner, random);
            for (int attempt = 0;
                 attempt < maxAttempts && Vector2.Distance(result, targetPosition) < minDistanceFromTarget;
                 attempt++)
            {
                result = SampleOnPerimeter(inner, random);
            }

            return result;
        }

        private static Vector2 SampleOnPerimeter(Rect rect, System.Random random)
        {
            int side = random.Next(4);
            float t = (float)random.NextDouble();

            switch (side)
            {
                case 0:
                    return new Vector2(rect.xMin, Mathf.Lerp(rect.yMin, rect.yMax, t));
                case 1:
                    return new Vector2(rect.xMax, Mathf.Lerp(rect.yMin, rect.yMax, t));
                case 2:
                    return new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, t), rect.yMin);
                default:
                    return new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, t), rect.yMax);
            }
        }
    }
}
