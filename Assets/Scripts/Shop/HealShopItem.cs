using UnityEngine;
using UndeadSurvivor.Economy;

namespace UndeadSurvivor.Shop
{
    /// <summary>
    /// 治疗商品：花费金币回复固定生命值（满血/已死亡时无法购买，避免浪费金币）。
    /// 与其它商品共用 ShopItemDefinition 的购买事务（条件检查 → 扣款 → 效果 → 广播），
    /// 宝箱免费领取走同一套 ApplyPurchase，不需要额外代码。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Shop/Heal Shop Item", fileName = "ShopItem_Heal_New")]
    public class HealShopItem : ShopItemDefinition
    {
        [SerializeField, Min(1)] private int healAmount = 40;

        public override ShopItemCategory Category => ShopItemCategory.Heal;

        /// <summary>一次购买回复的生命值。</summary>
        public int HealAmount => healAmount;

        public override bool CanPurchase(ShopContext context, out PurchaseFailureReason reason)
        {
            if (context == null || context.Health == null)
            {
                reason = PurchaseFailureReason.InvalidItem;
                return false;
            }

            if (context.Health.IsDead || context.Health.CurrentHealth >= context.Health.MaxHealth)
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
                return PurchaseResult.Fail(reason, "生命值已满，无需治疗");
            }

            int before = context.Health.CurrentHealth;
            context.Health.Heal(healAmount);
            int healed = context.Health.CurrentHealth - before;
            if (healed <= 0)
            {
                return PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, "生命值已满，无需治疗");
            }

            return PurchaseResult.Ok($"恢复 {healed} 点生命");
        }
    }
}
