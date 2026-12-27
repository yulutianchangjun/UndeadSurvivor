using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.Shop
{
    /// <summary>商品类型（数据驱动的分类标签，用于 UI 分组与筛选）。</summary>
    public enum ShopItemCategory
    {
        /// <summary>枪械。</summary>
        Weapon,

        /// <summary>弹药。</summary>
        Ammo,

        /// <summary>玩家增幅。</summary>
        Upgrade,

        /// <summary>治疗/恢复类消耗品。</summary>
        Heal
    }

    /// <summary>
    /// 商品统一抽象（ScriptableObject）。
    /// 设计要点：
    /// - 商店购买、升级商店、宝箱奖励都共用本抽象：区别只是「是否扣金币」由 ShopManager 决定，
    ///   商品本身只描述数据与效果 ApplyPurchase(ShopContext)，不关心支付方式；
    /// - 每种商品是一个子类（各自独立文件，保证 m_Script 绑定）：新增商品类型只需新建子类实现 CanPurchase / ApplyPurchase；
    /// - CanPurchase 与实际应用分离：UI 可以在不扣款的情况下预检并提示原因。
    /// </summary>
    public abstract class ShopItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string id = "item_new";
        [SerializeField] private string displayName = "New Item";
        [SerializeField] private Sprite icon;
        [TextArea, SerializeField] private string description = "";
        [SerializeField, Min(0)] private int price = 10;

        /// <summary>唯一 ID。</summary>
        public string Id => id;

        /// <summary>显示名称。</summary>
        public string DisplayName => displayName;

        /// <summary>图标。</summary>
        public Sprite Icon => icon;

        /// <summary>描述文本。</summary>
        public string Description => description;

        /// <summary>售价（金币）。</summary>
        public int Price => price;

        /// <summary>商品类型。</summary>
        public abstract ShopItemCategory Category { get; }

        /// <summary>
        /// 检查当前是否满足该商品的购买条件（不含金币是否足够——金币由 ShopManager 用 Wallet 校验）。
        /// </summary>
        /// <param name="context">玩家侧相关系统的访问入口。</param>
        /// <param name="reason">不满足时返回失败原因；满足时为 None。</param>
        public abstract bool CanPurchase(ShopContext context, out PurchaseFailureReason reason);

        /// <summary>
        /// 应用商品效果（不扣金币、不校验金币；扣款由 ShopManager 负责）。
        /// 阶段六宝箱奖励会跳过扣款直接调用本方法。
        /// </summary>
        public abstract PurchaseResult ApplyPurchase(ShopContext context);
    }

    /// <summary>
    /// 商店/奖励结算上下文：把商品效果需要访问的玩家系统打包传入，
    /// 避免每个商品自己去 FindObjectOfType 或依赖具体 Manager 单例。
    /// </summary>
    public sealed class ShopContext
    {
        public ShopContext(
            WeaponInventory weaponInventory,
            UpgradeManager upgradeManager,
            CharacterStats characterStats,
            CharacterHealth health = null)
        {
            WeaponInventory = weaponInventory;
            UpgradeManager = upgradeManager;
            CharacterStats = characterStats;
            Health = health;
        }

        /// <summary>玩家武器背包（购买武器、补充弹药）。</summary>
        public WeaponInventory WeaponInventory { get; }

        /// <summary>增幅管理器（购买增幅、叠层校验）。</summary>
        public UpgradeManager UpgradeManager { get; }

        /// <summary>玩家属性组件。</summary>
        public CharacterStats CharacterStats { get; }

        /// <summary>玩家生命值组件（治疗类商品使用）。</summary>
        public CharacterHealth Health { get; }
    }
}
