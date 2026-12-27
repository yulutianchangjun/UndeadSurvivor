using System;
using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Core;
using UndeadSurvivor.Drops;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Shop;

namespace UndeadSurvivor.Treasure
{
    /// <summary>
    /// 特殊宝箱管理器（场景级，每个游戏场景一个实例）。
    /// 职责：
    /// 1. 监听 WaveManager 发出的 GameEvents.TreasureRequested，在死亡位置从对象池生成宝箱拾取物；
    /// 2. 监听玩家拾取收集器的 OnTreasureChestCollected（宝箱被拾取）→ 从商店目录中过滤可领取商品并随机抽 1 件；
    /// 3. 暂停游戏进入 GameState.Treasure 并广播 OnRewardOffered 供奖励面板展示；
    /// 4. 玩家确认后调用 ShopManager.ClaimFree 免费发放（复用商店商品与效果，跳过金币），恢复打开宝箱前的状态。
    /// 防重规则：同一时间只允许一个场上宝箱；奖励生成后标记待领取，重复的开箱事件不会再次抽奖；
    /// 领取只有一次，清空待领取状态后再调用 ClaimPendingReward 会返回失败。
    /// 依赖方向：Treasure → Drops / Shop / Core；Drops 不反向认识 Treasure（宝箱拾取通过 collector 事件通知）。
    /// </summary>
    [DisallowMultipleComponent]
    public class TreasureManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ShopManager shopManager;
        [Tooltip("PickupType = TreasureChest 的宝箱拾取物预制体（带 Pickup 组件）。")]
        [SerializeField] private GameObject chestPrefab;
        [SerializeField] private Transform pickupTarget;
        [SerializeField] private PlayerPickupCollector pickupCollector;
        [SerializeField] private GameManager gameManager;

        [Header("Random")]
        [Tooltip("0 表示每次运行使用时间种子；非 0 用于复现问题。")]
        [SerializeField] private int randomSeed = 0;

        /// <summary>当前场景的宝箱管理器（测试/查询用，可为 null）。</summary>
        public static TreasureManager Instance { get; private set; }

        private System.Random _random;
        private Pickup _activeChest;
        private bool _rewardPending;
        private ShopItemDefinition _pendingReward;
        private GameState _returnState = GameState.Playing;

        /// <summary>场上是否还有未被拾取的宝箱（依据对象存活状态实时判断，不会因宝箱超时消失而卡死）。</summary>
        public bool HasChestOnGround => _activeChest != null && _activeChest.gameObject.activeInHierarchy;

        /// <summary>是否已有随机奖励等待玩家确认领取。</summary>
        public bool HasPendingReward => _rewardPending && _pendingReward != null;

        /// <summary>当前待领取的奖励商品（没有时为 null）。</summary>
        public ShopItemDefinition PendingReward => _pendingReward;

        /// <summary>奖励已抽取、奖励面板应展示时触发。</summary>
        public event Action<ShopItemDefinition> OnRewardOffered;

        /// <summary>玩家确认领取后触发（成功或失败都通知，用于提示与关闭界面）。</summary>
        public event Action<ShopItemDefinition, PurchaseResult> OnRewardClaimed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"[TreasureManager] 场景中存在重复的 TreasureManager，已销毁 {name}。");
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _random = randomSeed != 0 ? new System.Random(randomSeed) : new System.Random();
        }

        /// <summary>
        /// 延迟解析场景内的 GameManager（Awake 顺序不受保证，本组件可能早于 GameManager.Awake）。
        /// 若在 Awake 中一次性读取 Instance 可能得到 null，导致开箱时无法进入 Treasure 状态（面板不显示、时间不暂停）。
        /// </summary>
        private GameManager ResolveGameManager()
        {
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }

            return gameManager;
        }

        private void OnEnable()
        {
            GameEvents.TreasureRequested += HandleTreasureRequested;

            if (pickupCollector != null)
            {
                pickupCollector.OnTreasureChestCollected += HandleChestCollected;
            }
        }

        private void OnDisable()
        {
            GameEvents.TreasureRequested -= HandleTreasureRequested;

            if (pickupCollector != null)
            {
                pickupCollector.OnTreasureChestCollected -= HandleChestCollected;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// 在指定位置生成宝箱拾取物（由 TreasureRequested 事件触发，或调试/测试直接调用）。
        /// 同一时间场上只保留一个宝箱；已有宝箱存活时不会重复生成。
        /// </summary>
        /// <returns>生成的宝箱拾取物；未生成时返回 null。</returns>
        public Pickup SpawnChest(Vector3 position)
        {
            // 奖励待确认期间不再生成新宝箱，避免奖励面板背后堆叠宝箱/重复开箱
            if (_rewardPending || HasChestOnGround)
            {
                return null;
            }

            if (chestPrefab == null || PoolManager.Instance == null)
            {
                Debug.LogWarning("[TreasureManager] 缺少宝箱预制体或 PoolManager，无法生成宝箱。");
                return null;
            }

            Pickup chest = PoolManager.Instance.Spawn<Pickup>(chestPrefab, position, Quaternion.identity);
            if (chest == null)
            {
                return null;
            }

            chest.Launch(1, pickupTarget, pickupCollector);
            _activeChest = chest;
            return chest;
        }

        private void HandleTreasureRequested(Vector3 position)
        {
            SpawnChest(position);
        }

        private void HandleChestCollected()
        {
            _activeChest = null;
            OpenChest();
        }

        /// <summary>宝箱开启：从商店目录中随机抽 1 件可领取商品，暂停并等待玩家确认。</summary>
        private void OpenChest()
        {
            // 奖励已生成但未确认：忽略新的开箱，避免重复生成奖励
            if (_rewardPending)
            {
                return;
            }

            if (shopManager == null)
            {
                Debug.LogWarning("[TreasureManager] 缺少 ShopManager，无法发放宝箱奖励。");
                return;
            }

            ShopItemDefinition reward = RollReward();
            if (reward == null)
            {
                Debug.LogWarning("[TreasureManager] 商店目录中没有可领取的商品，本次宝箱没有奖励。");
                return;
            }

            _pendingReward = reward;
            _rewardPending = true;

            // 记录开箱前的状态：休整期开的箱领完回休整，战斗期开的箱领完回战斗
            GameManager manager = ResolveGameManager();
            _returnState = manager != null && manager.CurrentState == GameState.Resting
                ? GameState.Resting
                : GameState.Playing;

            if (manager != null && (manager.CurrentState == GameState.Playing || manager.CurrentState == GameState.Resting))
            {
                manager.RequestState(GameState.Treasure);
            }

            OnRewardOffered?.Invoke(reward);
        }

        /// <summary>从商店目录全部商品中均匀随机抽取一件当前可领取的商品（排除已拥有武器、已满层增幅、备弹已满等）。</summary>
        private ShopItemDefinition RollReward()
        {
            IReadOnlyList<ShopItemDefinition> items = shopManager.Items;
            var eligible = new List<ShopItemDefinition>();

            for (int i = 0; i < items.Count; i++)
            {
                ShopItemDefinition item = items[i];
                if (item != null && shopManager.CanReceiveFree(item, out _))
                {
                    eligible.Add(item);
                }
            }

            if (eligible.Count == 0)
            {
                return null;
            }

            return eligible[_random.Next(eligible.Count)];
        }

        /// <summary>
        /// 玩家确认领取当前奖励：调用 ShopManager.ClaimFree 免费发放（不扣金币，复用商品效果），
        /// 清空待领取状态并恢复到开箱前状态。没有待领取奖励或重复调用时返回失败。
        /// </summary>
        public PurchaseResult ClaimPendingReward()
        {
            if (!_rewardPending || _pendingReward == null)
            {
                return PurchaseResult.Fail(PurchaseFailureReason.InvalidItem, "当前没有待领取的宝箱奖励");
            }

            ShopItemDefinition reward = _pendingReward;
            PurchaseResult result = shopManager != null
                ? shopManager.ClaimFree(reward)
                : PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, "缺少商店管理器，无法发放奖励");

            // 不论成功失败都结束本次展示，避免面板永久停留；失败消息通过 OnRewardClaimed 传给 UI
            _pendingReward = null;
            _rewardPending = false;

            OnRewardClaimed?.Invoke(reward, result);
            ResumeAfterReward();
            return result;
        }

        private void ResumeAfterReward()
        {
            GameManager manager = ResolveGameManager();
            if (manager != null && manager.CurrentState == GameState.Treasure)
            {
                manager.RequestState(_returnState == GameState.Resting ? GameState.Resting : GameState.Playing);
            }

            _returnState = GameState.Playing;
        }
    }
}
