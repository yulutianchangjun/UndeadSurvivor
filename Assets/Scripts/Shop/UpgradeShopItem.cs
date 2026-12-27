using UnityEngine;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.Shop
{
    /// <summary>增幅商品：效果与升级时选择的增幅共用 UpgradeDefinition 与 UpgradeManager 的叠层状态。</summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Shop/Upgrade Shop Item", fileName = "ShopItem_Upgrade_New")]
    public class UpgradeShopItem : ShopItemDefinition
    {
        [SerializeField] private UpgradeDefinition upgrade;

        public override ShopItemCategory Category => ShopItemCategory.Upgrade;

        /// <summary>售卖的增幅定义。</summary>
        public UpgradeDefinition Upgrade => upgrade;

        public override bool CanPurchase(ShopContext context, out PurchaseFailureReason reason)
        {
            if (upgrade == null || context == null || context.UpgradeManager == null)
            {
                reason = PurchaseFailureReason.InvalidItem;
                return false;
            }

            if (!context.UpgradeManager.CanApplyUpgrade(upgrade, out _))
            {
                reason = PurchaseFailureReason.RequirementsNotMet;
                return false;
            }

            reason = PurchaseFailureReason.None;
            return true;
        }

        public override PurchaseResult ApplyPurchase(ShopContext context)
        {
            if (!CanPurchase(context, out PurchaseFailureReason reason))
            {
                return PurchaseResult.Fail(reason, "该增幅已达叠加上限");
            }

            return context.UpgradeManager.ApplyUpgrade(upgrade);
        }
    }
}
