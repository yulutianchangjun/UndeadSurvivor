using System;
using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.Shop
{
    /// <summary>
    /// 商店管理器：执行「检查条件 → 校验并扣除金币 → 应用商品效果 → 广播结果」的购买事务。
    /// 职责边界：
    /// - 商品是什么、效果怎么应用，由 ShopItemDefinition 子类决定，本类不写商品类型分支；
    /// - 金币只通过 Wallet.TrySpend 扣除；条件不满足或扣款失败时绝不扣钱、不应用效果；
    /// - 若应用效果失败（理论上 CanPurchase 已拦截），回滚已扣金币；
    /// - 通过 OnPurchaseCompleted 广播成功/失败结果，UI 据此刷新并显示提示。
    /// 阶段六宝箱奖励只需复用商品效果（ApplyPurchase），不经过本类的扣款流程。
    /// </summary>
    [DisallowMultipleComponent]
    public class ShopManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ShopCatalog catalog;
        [SerializeField] private Wallet wallet;
        [SerializeField] private WeaponInventory weaponInventory;
        [SerializeField] private UpgradeManager upgradeManager;
        [SerializeField] private CharacterStats characterStats;
        [SerializeField] private CharacterHealth characterHealth;

        private static readonly IReadOnlyList<ShopItemDefinition> EmptyItems = new List<ShopItemDefinition>();
        private ShopContext _context;

        /// <summary>购买完成事件（成功与失败都会触发）：(商品, 结果)。</summary>
        public event Action<ShopItemDefinition, PurchaseResult> OnPurchaseCompleted;

        /// <summary>在售商品列表（来自 ShopCatalog）。</summary>
        public IReadOnlyList<ShopItemDefinition> Items
        {
            get
            {
                IReadOnlyList<ShopItemDefinition> items = catalog != null ? catalog.Items : null;
                return items ?? EmptyItems;
            }
        }

        /// <summary>当前金币（便捷读取，UI 用；实际扣款走 Wallet）。</summary>
        public int Coins => wallet != null ? wallet.Coins : 0;

        /// <summary>只读检查：当前是否买得起且满足条件（UI 灰显/提示用，不扣款）。</summary>
        public bool CanPurchase(ShopItemDefinition item, out PurchaseFailureReason reason)
        {
            if (item == null)
            {
                reason = PurchaseFailureReason.InvalidItem;
                return false;
            }

            if (!item.CanPurchase(Context, out reason))
            {
                return false;
            }

            if (wallet == null || wallet.Coins < item.Price)
            {
                reason = PurchaseFailureReason.InsufficientFunds;
                return false;
            }

            reason = PurchaseFailureReason.None;
            return true;
        }

        private ShopContext Context
        {
            get
            {
                if (_context == null)
                {
                    _context = new ShopContext(weaponInventory, upgradeManager, characterStats, characterHealth);
                }

                return _context;
            }
        }

        /// <summary>
        /// 只校验「是否具备领取条件」（不含金币是否足够），供阶段六宝箱奖励抽选与预检使用。
        /// </summary>
        public bool CanReceiveFree(ShopItemDefinition item, out PurchaseFailureReason reason)
        {
            if (item == null)
            {
                reason = PurchaseFailureReason.InvalidItem;
                return false;
            }

            return item.CanPurchase(Context, out reason);
        }

        /// <summary>
        /// 免费领取指定商品（阶段六宝箱奖励）：与 TryPurchase 走同一套条件检查与 ApplyPurchase 效果，
        /// 唯一区别是跳过钱包校验与扣款，不消耗金币。
        /// </summary>
        public PurchaseResult ClaimFree(ShopItemDefinition item)
        {
            if (item == null)
            {
                return PurchaseResult.Fail(PurchaseFailureReason.InvalidItem);
            }

            if (!CanReceiveFree(item, out PurchaseFailureReason reason))
            {
                string message = reason == PurchaseFailureReason.RequirementsNotMet
                    ? $"「{item.DisplayName}」当前无法领取（已达上限或不满足条件）"
                    : null;
                PurchaseResult failure = PurchaseResult.Fail(reason, message);
                OnPurchaseCompleted?.Invoke(item, failure);
                return failure;
            }

            PurchaseResult result = item.ApplyPurchase(Context);
            if (!result.Success && result.FailureReason == PurchaseFailureReason.None)
            {
                result = PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, result.Message);
            }

            OnPurchaseCompleted?.Invoke(item, result);
            return result;
        }

        /// <summary>
        /// 尝试购买指定商品。
        /// 规则：
        /// 1. 商品条件不满足 → 返回失败，不扣金币；
        /// 2. 金币不足 → 返回 InsufficientFunds，不扣金币、不应用效果；
        /// 3. 扣款成功后应用效果；若效果失败则退回金币并返回失败；
        /// 4. 无论成功失败都会触发 OnPurchaseCompleted。
        /// </summary>
        public PurchaseResult TryPurchase(ShopItemDefinition item)
        {
            if (item == null)
            {
                return PurchaseResult.Fail(PurchaseFailureReason.InvalidItem);
            }

            ShopContext context = Context;

            // 1. 条件检查（不涉及金币）
            if (!item.CanPurchase(context, out PurchaseFailureReason reason))
            {
                string message = reason == PurchaseFailureReason.RequirementsNotMet
                    ? $"「{item.DisplayName}」当前不满足购买条件"
                    : null;
                PurchaseResult failure = PurchaseResult.Fail(reason, message);
                OnPurchaseCompleted?.Invoke(item, failure);
                return failure;
            }

            // 2. 金币校验与扣除（Wallet 内部保证余额不足时不改变余额）
            if (wallet == null)
            {
                PurchaseResult failure = PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, "缺少钱包组件");
                OnPurchaseCompleted?.Invoke(item, failure);
                return failure;
            }

            int price = item.Price;
            if (wallet.Coins < price || !wallet.TrySpend(price))
            {
                PurchaseResult failure = PurchaseResult.Fail(
                    PurchaseFailureReason.InsufficientFunds,
                    $"金币不足：需要 {price}，当前只有 {wallet.Coins}");
                OnPurchaseCompleted?.Invoke(item, failure);
                return failure;
            }

            // 3. 应用效果；失败则回滚金币
            PurchaseResult result = item.ApplyPurchase(context);
            if (!result.Success)
            {
                wallet.Add(price);
                if (result.FailureReason == PurchaseFailureReason.None)
                {
                    result = PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, result.Message);
                }
            }

            OnPurchaseCompleted?.Invoke(item, result);
            return result;
        }
    }
}
