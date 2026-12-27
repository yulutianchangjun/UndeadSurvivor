using System;
using UnityEngine;

namespace UndeadSurvivor.Spawning
{
    /// <summary>
    /// 刷怪点提供器（可序列化的普通类，由 SpawnManager 持有）。
    /// 规则：在地图四周边缘的矩形周界上取点（边距 edgeInset 向内缩进），并避免敌人在玩家附近出现。
    /// 采用「多次采样取最远点」策略：在周界上采样 maxAttempts 个候选点，返回其中离玩家最远的那个；
    /// 一旦某个候选点已经足够远（≥ minDistanceFromTarget × 1.35）就提前结束采样，兼顾随机性与效率。
    /// 相比旧版「重试到满足最小距离、否则用最后一次结果」，最远点策略永远不会把怪刷到玩家脸上
    /// （即使玩家贴在地图边缘，也会选到对侧/对角的周界位置）。
    /// 随机数由外部传入，便于使用同一个随机源与测试复现。
    /// </summary>
    [Serializable]
    public class SpawnPointProvider
    {
        [Tooltip("允许生成敌人的矩形范围（世界坐标，通常比可行走地图略小一圈）。")]
        [SerializeField] private Rect spawnBounds = new Rect(-15f, -8f, 30f, 16f);

        [Tooltip("沿地图边界向内缩进的距离。")]
        [SerializeField, Min(0f)] private float edgeInset = 0.6f;

        [Tooltip("期望的最小生成距离：采样到足够远（≥ 本值 × 1.35）的候选点会提前接受；最终始终返回采样中最远的点。")]
        [SerializeField, Min(0f)] private float minDistanceFromTarget = 7.5f;

        [Tooltip("周界采样次数（越多越容易选到接近最远的位置）。")]
        [SerializeField, Min(1)] private int maxAttempts = 24;

        /// <summary>期望最小距离（只读，测试/调试用）。</summary>
        public float MinDistanceFromTarget => minDistanceFromTarget;

        /// <summary>生成范围（调试/测试用）。</summary>
        public Rect SpawnBounds => spawnBounds;

        /// <summary>
        /// 在矩形周界上取一个离玩家尽量远的生成点（最远点策略，绝不返回比已采样点更近的位置）。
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

            int attempts = Mathf.Max(1, maxAttempts);
            Vector2 best = SampleOnPerimeter(inner, random);
            float bestDistance = Vector2.Distance(best, targetPosition);
            float acceptDistance = Mathf.Max(0f, minDistanceFromTarget) * 1.35f;

            for (int attempt = 1; attempt < attempts; attempt++)
            {
                Vector2 candidate = SampleOnPerimeter(inner, random);
                float distance = Vector2.Distance(candidate, targetPosition);
                if (distance > bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }

                if (bestDistance >= acceptDistance)
                {
                    break;
                }
            }

            return best;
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
