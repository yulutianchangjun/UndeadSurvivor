using UnityEngine;

namespace UndeadSurvivor.Drops
{
    /// <summary>
    /// 掉落物/拾取物类型。新增类型时：枚举加值 → 对应 Pickup 预制体 → DropManager 里补充预制体引用
    /// → PlayerPickupCollector.Collect 里补充领取逻辑。
    /// </summary>
    public enum PickupType
    {
        /// <summary>金币：增加 Wallet.Coins。</summary>
        Coin,

        /// <summary>经验：增加 ExperienceManager 经验。</summary>
        Experience,

        /// <summary>弹药：补充当前武器备用弹药。</summary>
        Ammo,

        /// <summary>特殊宝箱（阶段六）：拾取后弹出免费奖励界面，由 TreasureManager 处理。</summary>
        TreasureChest,

        /// <summary>治疗药水：回复玩家生命值（满血时不消耗）。</summary>
        Health
    }
}
