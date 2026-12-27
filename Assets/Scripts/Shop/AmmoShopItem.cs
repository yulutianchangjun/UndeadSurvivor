using UnityEngine;
using UndeadSurvivor.Economy;

namespace UndeadSurvivor.Shop
{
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
}
