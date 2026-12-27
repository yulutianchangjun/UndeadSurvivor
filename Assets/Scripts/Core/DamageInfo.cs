using UnityEngine;

namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 一次伤害的完整描述。以结构体传递，避免每次命中产生 GC 分配。
    /// 为什么需要它而不是直接传 int：后续需要区分暴击、来源（用于击杀归属与掉落）、命中点（用于飘字/特效）。
    /// </summary>
    public readonly struct DamageInfo
    {
        /// <summary>伤害数值（正数表示伤害）。</summary>
        public float Amount { get; }

        /// <summary>伤害来源对象（玩家、敌人或子弹），可以为 null。</summary>
        public GameObject Source { get; }

        /// <summary>命中位置（世界坐标），用于特效与反馈。</summary>
        public Vector2 HitPoint { get; }

        /// <summary>是否为暴击伤害（仅作反馈/统计用途，数值已包含暴击倍率）。</summary>
        public bool IsCritical { get; }

        public DamageInfo(float amount, GameObject source = null, Vector2 hitPoint = default, bool isCritical = false)
        {
            Amount = amount;
            Source = source;
            HitPoint = hitPoint;
            IsCritical = isCritical;
        }
    }
}
