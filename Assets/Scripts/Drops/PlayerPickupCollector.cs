using UnityEngine;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;

namespace UndeadSurvivor.Drops
{
    /// <summary>
    /// 玩家拾取结算组件：把「拾取到一个掉落物」翻译为对应系统的入账。
    /// 为什么不让 Pickup 直接调用 Wallet / ExperienceManager：
    /// 掉落物不需要知道玩家身上有哪些系统；由玩家侧统一决定每类奖励如何结算（未来新增强化/暴击金币等只改这里）。
    /// 弹药已满时返回 false（不消耗拾取物），其余类型领取成功返回 true。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerPickupCollector : MonoBehaviour
    {
        [SerializeField] private Wallet wallet;
        [SerializeField] private ExperienceManager experienceManager;
        [SerializeField] private WeaponInventory weaponInventory;

        private void Awake()
        {
            if (wallet == null) wallet = GetComponent<Wallet>();
            if (experienceManager == null) experienceManager = GetComponent<ExperienceManager>();
            if (weaponInventory == null) weaponInventory = GetComponent<WeaponInventory>();
        }

        /// <summary>
        /// 结算一个拾取物。
        /// </summary>
        /// <param name="pickup">要领取的掉落物。</param>
        /// <returns>是否领取成功（成功时调用方负责回收掉落物）。</returns>
        public bool Collect(Pickup pickup)
        {
            if (pickup == null || pickup.Amount <= 0)
            {
                return false;
            }

            switch (pickup.Type)
            {
                case PickupType.Coin:
                    if (wallet == null) return false;
                    wallet.Add(pickup.Amount);
                    return true;

                case PickupType.Experience:
                    if (experienceManager == null) return false;
                    experienceManager.AddExperience(pickup.Amount);
                    return true;

                case PickupType.Ammo:
                    if (weaponInventory == null) return false;
                    return weaponInventory.AddReserveAmmoToActive(pickup.Amount) > 0;

                default:
                    return false;
            }
        }
    }
}
