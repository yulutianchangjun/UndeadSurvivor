using UnityEngine;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Economy;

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
}
