using System;
using UnityEngine;
using UndeadSurvivor.Characters;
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
        [SerializeField] private CharacterStats stats;
        [SerializeField] private CharacterHealth health;

        /// <summary>成功拾取金币/经验/弹药后触发（宝箱除外），参数为奖励类型与实际入账数量；音效等表现层订阅。</summary>
        public event Action<PickupType, int> OnPickupCollected;

        /// <summary>
        /// 玩家拾取了宝箱拾取物。发布者：本组件（Collect 中 TreasureChest 分支）；
        /// 订阅者：TreasureManager（抽取奖励并打开奖励界面）。
        /// 用事件解耦：Drops 模块不认识 Treasure 模块，宝箱语义由订阅方处理。
        /// </summary>
        public event Action OnTreasureChestCollected;

        private void Awake()
        {
            if (wallet == null) wallet = GetComponent<Wallet>();
            if (experienceManager == null) experienceManager = GetComponent<ExperienceManager>();
            if (weaponInventory == null) weaponInventory = GetComponent<WeaponInventory>();
            if (stats == null) stats = GetComponent<CharacterStats>();
            if (health == null) health = GetComponent<CharacterHealth>();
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
                    OnPickupCollected?.Invoke(PickupType.Coin, pickup.Amount);
                    return true;

                case PickupType.Experience:
                    if (experienceManager == null) return false;
                    // 经验获取倍率（ExperienceGain）在此生效：实际经验 = 掉落数量 × 倍率（取整，至少 1）
                    int gained = pickup.Amount;
                    if (stats != null)
                    {
                        gained = Mathf.Max(1, Mathf.RoundToInt(pickup.Amount * stats.Get(StatType.ExperienceGain)));
                    }

                    experienceManager.AddExperience(gained);
                    OnPickupCollected?.Invoke(PickupType.Experience, gained);
                    return true;

                case PickupType.Ammo:
                    if (weaponInventory == null) return false;
                    int added = weaponInventory.AddReserveAmmoToActive(pickup.Amount);
                    if (added <= 0) return false;
                    OnPickupCollected?.Invoke(PickupType.Ammo, added);
                    return true;

                case PickupType.Health:
                    if (health == null || health.IsDead || health.CurrentHealth >= health.MaxHealth) return false;
                    int before = health.CurrentHealth;
                    health.Heal(pickup.Amount);
                    int healed = health.CurrentHealth - before;
                    if (healed <= 0) return false;
                    OnPickupCollected?.Invoke(PickupType.Health, healed);
                    return true;

                case PickupType.TreasureChest:
                    // 宝箱本身不直接结算奖励：交回宝箱系统打开奖励界面；返回 true 让宝箱拾取物被回收
                    OnTreasureChestCollected?.Invoke();
                    return true;

                default:
                    return false;
            }
        }
    }
}
