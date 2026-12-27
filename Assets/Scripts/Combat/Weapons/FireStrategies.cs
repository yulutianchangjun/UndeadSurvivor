using System.Collections;
using UnityEngine;

namespace UndeadSurvivor.Combat
{
    /// <summary>单发策略：每次触发沿瞄准方向发射 1 枚弹丸。</summary>
    public sealed class SingleShotStrategy : IFireStrategy
    {
        public void Fire(in FireContext context)
        {
            Projectile.Spawn(context.Definition, context.Origin, context.Direction, context.Damage, context.Owner, context.IsCritical);
        }
    }

    /// <summary>散射策略：在总扩散角内均匀分布发射 N 枚弹丸（霰弹枪）。</summary>
    public sealed class SpreadShotStrategy : IFireStrategy
    {
        public void Fire(in FireContext context)
        {
            int count = Mathf.Max(1, context.Definition.ProjectilesPerShot);
            float totalSpread = context.Definition.SpreadAngle;

            for (int i = 0; i < count; i++)
            {
                // 单发弹丸不偏转；多发时从 -半角 到 +半角 均匀分布
                float t = count == 1 ? 0.5f : (float)i / (count - 1);
                float angle = Mathf.Lerp(-totalSpread * 0.5f, totalSpread * 0.5f, t);
                Vector2 direction = Quaternion.Euler(0f, 0f, angle) * context.Direction;
                Projectile.Spawn(context.Definition, context.Origin, direction, context.Damage, context.Owner, context.IsCritical);
            }
        }
    }

    /// <summary>
    /// 点射策略：一次触发按 BurstInterval 连续发射 BurstCount 枚弹丸。
    /// 间隔使用 WaitForSeconds（受 timeScale 影响），因此暂停/升级/商店界面会自动冻结点射过程。
    /// 没有协程宿主（例如无 MonoBehaviour 的单元测试环境）时退化为单发，保证不抛异常。
    /// </summary>
    public sealed class BurstShotStrategy : IFireStrategy
    {
        public void Fire(in FireContext context)
        {
            if (context.CoroutineHost == null || !context.CoroutineHost.isActiveAndEnabled)
            {
                Projectile.Spawn(context.Definition, context.Origin, context.Direction, context.Damage, context.Owner, context.IsCritical);
                return;
            }

            context.CoroutineHost.StartCoroutine(BurstRoutine(context));
        }

        private static IEnumerator BurstRoutine(FireContext context)
        {
            int count = Mathf.Max(1, context.Definition.BurstCount);
            for (int i = 0; i < count; i++)
            {
                Projectile.Spawn(context.Definition, context.Origin, context.Direction, context.Damage, context.Owner, context.IsCritical);
                if (i < count - 1)
                {
                    yield return new WaitForSeconds(context.Definition.BurstInterval);
                }
            }
        }
    }

    /// <summary>按 FirePattern 返回策略单例（策略无状态，可以共享实例）。</summary>
    public static class FireStrategyFactory
    {
        private static readonly IFireStrategy SingleShot = new SingleShotStrategy();
        private static readonly IFireStrategy SpreadShot = new SpreadShotStrategy();
        private static readonly IFireStrategy BurstShot = new BurstShotStrategy();

        /// <summary>获取与开火方式对应的策略实现。</summary>
        public static IFireStrategy Get(FirePattern pattern)
        {
            switch (pattern)
            {
                case FirePattern.Spread:
                    return SpreadShot;
                case FirePattern.Burst:
                    return BurstShot;
                case FirePattern.Single:
                default:
                    return SingleShot;
            }
        }
    }
}
