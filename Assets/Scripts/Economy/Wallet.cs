using System;
using UnityEngine;

namespace UndeadSurvivor.Economy
{
    /// <summary>
    /// 玩家钱包：金币的唯一持有者与修改入口。
    /// 为什么单独成组件：金币会被掉落、商店、宝箱奖励、调试/存档等多处读写；
    /// 集中管理可保证「余额不会变成负数」「扣款与加款都经过同一处校验并广播事件」。
    /// 阶段三的 ShopManager 将通过 TrySpend 扣款，失败时不得改变余额。
    /// </summary>
    [DisallowMultipleComponent]
    public class Wallet : MonoBehaviour
    {
        [SerializeField, Min(0)] private int startingCoins = 0;

        /// <summary>当前金币数量（不会小于 0）。</summary>
        public int Coins { get; private set; }

        /// <summary>金币数量变化事件，参数为变化后的余额。</summary>
        public event Action<int> OnCurrencyChanged;

        private void Awake()
        {
            Coins = Mathf.Max(0, startingCoins);
        }

        /// <summary>增加金币（负数或 0 会被忽略）。</summary>
        public void Add(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Coins += amount;
            OnCurrencyChanged?.Invoke(Coins);
        }

        /// <summary>
        /// 尝试扣除金币。金额为负、余额不足时返回 false 且不改变余额、不广播事件。
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || Coins < amount)
            {
                return false;
            }

            Coins -= amount;
            OnCurrencyChanged?.Invoke(Coins);
            return true;
        }
    }
}
