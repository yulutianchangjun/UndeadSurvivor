using UnityEngine;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.Shop
{
    /// <summary>枪械商品：购买后把该武器加入玩家武器背包（已拥有则不能重复购买）。</summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Shop/Weapon Shop Item", fileName = "ShopItem_Weapon_New")]
    public class WeaponShopItem : ShopItemDefinition
    {
        [SerializeField] private WeaponDefinition weapon;

        public override ShopItemCategory Category => ShopItemCategory.Weapon;

        /// <summary>售卖的武器配置。</summary>
        public WeaponDefinition Weapon => weapon;

        public override bool CanPurchase(ShopContext context, out PurchaseFailureReason reason)
        {
            if (weapon == null || context == null || context.WeaponInventory == null)
            {
                reason = PurchaseFailureReason.InvalidItem;
                return false;
            }

            if (context.WeaponInventory.HasWeapon(weapon))
            {
                reason = PurchaseFailureReason.AlreadyOwned;
                return false;
            }

            reason = PurchaseFailureReason.None;
            return true;
        }

        public override PurchaseResult ApplyPurchase(ShopContext context)
        {
            if (!CanPurchase(context, out PurchaseFailureReason reason))
            {
                return PurchaseResult.Fail(reason);
            }

            WeaponInstance added = context.WeaponInventory.AddWeapon(weapon);
            if (added == null)
            {
                return PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, "武器添加失败");
            }

            return PurchaseResult.Ok($"{DisplayName} 已加入武器栏");
        }
    }

    /// <summary>弹药商品：为当前装备的武器补充备用弹药（备用已满时不能购买）。</summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Shop/Ammo Shop Item", fileName = "ShopItem_Ammo_New")]
    public class AmmoShopItem : ShopItemDefinition
    {
        [SerializeField, Min(1)] private int ammoAmount = 20;

        public override ShopItemCategory Category => ShopItemCategory.Ammo;

        /// <summary>一次购买的备用弹药数量。</summary>
        public int AmmoAmount => ammoAmount;

        public override bool CanPurchase(ShopContext context, out PurchaseFailureReason reason)
        {
            if (context == null || context.WeaponInventory == null)
            {
                reason = PurchaseFailureReason.InvalidItem;
                return false;
            }

            if (!context.WeaponInventory.CanAddReserveAmmoToActive)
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
                return PurchaseResult.Fail(reason, "当前武器备用弹药已满");
            }

            int added = context.WeaponInventory.AddReserveAmmoToActive(ammoAmount);
            if (added <= 0)
            {
                return PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, "当前武器备用弹药已满");
            }

            return PurchaseResult.Ok($"补充 {added} 发备用弹药");
        }
    }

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
