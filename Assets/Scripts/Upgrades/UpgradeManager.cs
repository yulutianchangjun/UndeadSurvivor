using System;
using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;

namespace UndeadSurvivor.Upgrades
{
    /// <summary>
    /// 增幅管理器：负责「升级时暂停并让玩家选一个增幅」以及「商店/宝箱直接购买增幅」两条入口。
    /// 与其它系统的协作：
    /// - 订阅 ExperienceManager.OnLevelUp（每升 1 级触发一次，可连续触发 → 内部排队，逐次展示候选）；
    /// - 通过 GameManager.RequestState 把 Playing/Resting 切到 LevelUp（timeScale=0），选完后切回原状态；
    /// - 修饰器写入 CharacterStats（来源 id = 增幅 id），属性重算由 CharacterStats 完成；
    /// - 商店购买增幅调用 ApplyUpgrade，与升级共用同一套叠层上限与效果。
    /// 私有随机源（可设种子）让抽取可复现、可测试。
    /// </summary>
    [DisallowMultipleComponent]
    public class UpgradeManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private UpgradePoolConfig poolConfig;
        [SerializeField] private ExperienceManager experienceManager;
        [SerializeField] private CharacterStats characterStats;
        [SerializeField] private GameManager gameManager;

        [Header("Offers")]
        [SerializeField, Min(1)] private int offersPerLevel = 3;

        [Header("Random")]
        [Tooltip("0 表示每次运行使用时间种子；非 0 用于复现问题。")]
        [SerializeField] private int randomSeed = 0;

        private readonly List<UpgradeDefinition> _currentOffers = new List<UpgradeDefinition>();
        private readonly Dictionary<string, int> _stacksByUpgrade = new Dictionary<string, int>();
        private System.Random _random;
        private int _pendingSelections;
        private GameState _returnState = GameState.Playing;

        /// <summary>当前展示给玩家选择的候选增幅（无候选时为空列表）。</summary>
        public IReadOnlyList<UpgradeDefinition> CurrentOffers => _currentOffers;

        /// <summary>候选增幅准备好时触发（UI 显示选择面板）。</summary>
        public event Action<IReadOnlyList<UpgradeDefinition>> OnOffersReady;

        /// <summary>任一增幅成功应用后触发（升级选择或商店购买通用）。</summary>
        public event Action<UpgradeDefinition> OnUpgradeApplied;

        private void Awake()
        {
            _random = randomSeed != 0 ? new System.Random(randomSeed) : new System.Random();

            // 允许组件同物体自动查找（Player 预制体上 ExperienceManager / CharacterStats 与它在一起）
            if (experienceManager == null) experienceManager = GetComponent<ExperienceManager>();
            if (characterStats == null) characterStats = GetComponent<CharacterStats>();
            if (gameManager == null) gameManager = GameManager.Instance;
        }

        private void OnEnable()
        {
            if (experienceManager != null)
            {
                experienceManager.OnLevelUp += HandleLevelUp;
            }
        }

        private void OnDisable()
        {
            if (experienceManager != null)
            {
                experienceManager.OnLevelUp -= HandleLevelUp;
            }
        }

        /// <summary>查询某个增幅已应用的层数。</summary>
        public int GetStacks(UpgradeDefinition upgrade)
        {
            if (upgrade == null)
            {
                return 0;
            }

            string key = GetKey(upgrade);
            return _stacksByUpgrade.TryGetValue(key, out int stacks) ? stacks : 0;
        }

        private static string GetKey(UpgradeDefinition upgrade)
        {
            // 优先用 id；未填 id 时退回资产名，保证同一增幅的读写键一致
            return string.IsNullOrEmpty(upgrade.Id) ? upgrade.name : upgrade.Id;
        }

        /// <summary>某个增幅当前是否还能继续叠加。</summary>
        public bool CanApplyUpgrade(UpgradeDefinition upgrade, out string failureMessage)
        {
            failureMessage = null;

            if (upgrade == null)
            {
                failureMessage = "增幅配置为空";
                return false;
            }

            if (characterStats == null)
            {
                failureMessage = "角色属性组件缺失";
                return false;
            }

            // 无尽模式：增幅没有叠加上限（「主角无限增益」的一部分）；普通模式仍受 maxStacks 约束
            if (!IsEndlessMode() && GetStacks(upgrade) >= upgrade.MaxStacks)
            {
                failureMessage = $"「{upgrade.DisplayName}」已达叠加上限";
                return false;
            }

            return true;
        }

        /// <summary>当前是否为无尽模式（读取场景 GameManager 缓存；无 GameManager 的测试环境退回 GameSession）。</summary>
        public bool IsEndlessMode()
        {
            GameManager manager = ResolveGameManager();
            return manager != null ? manager.IsEndlessMode : GameSession.SelectedMode == GameMode.Endless;
        }

        /// <summary>
        /// 直接应用一个增幅（商店购买 / 阶段六宝箱奖励复用）。
        /// 不扣金币：扣款由 ShopManager 在调用前完成；领取资格由调用方检查。
        /// </summary>
        /// <returns>成功或失败的结果对象。</returns>
        public PurchaseResult ApplyUpgrade(UpgradeDefinition upgrade)
        {
            if (!CanApplyUpgrade(upgrade, out string failureMessage))
            {
                return PurchaseResult.Fail(PurchaseFailureReason.RequirementsNotMet, failureMessage);
            }

            ApplyUpgradeInternal(upgrade);
            return PurchaseResult.Ok($"已获得增幅：{upgrade.DisplayName}");
        }

        /// <summary>
        /// 玩家从当前候选列表中选择了第 offerIndex 个增幅。
        /// 成功应用后：若还有排队中的升级（一次获得大量经验连续升级）则继续展示下一组候选，否则恢复游戏。
        /// </summary>
        public bool SelectUpgrade(int offerIndex)
        {
            if (offerIndex < 0 || offerIndex >= _currentOffers.Count)
            {
                return false;
            }

            UpgradeDefinition chosen = _currentOffers[offerIndex];
            if (!CanApplyUpgrade(chosen, out _))
            {
                return false;
            }

            ApplyUpgradeInternal(chosen);
            _currentOffers.Clear();
            _pendingSelections = Mathf.Max(0, _pendingSelections - 1);

            if (_pendingSelections > 0)
            {
                PresentNextOffers();
            }
            else
            {
                ResumeGame();
            }

            return true;
        }

        /// <summary>
        /// 延迟解析场景内的 GameManager。
        /// 为什么不在 Awake 只取一次：场景加载时各对象的 Awake 顺序不受保证，
        /// 本组件的 Awake 可能早于 GameManager.Awake（此时 Instance 仍为 null），
        /// 导致升级时拿不到流程管理器而无法进入 LevelUp。使用时再取即可避免时序依赖。
        /// </summary>
        private GameManager ResolveGameManager()
        {
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }

            return gameManager;
        }

        private void HandleLevelUp(int newLevel)
        {
            // 记录升级发生时的全局状态：休整期间捡到经验升级，选择完应回到 Resting，而不是强制进入 Playing
            GameManager manager = ResolveGameManager();
            if (manager != null && manager.CurrentState == GameState.Resting)
            {
                _returnState = GameState.Resting;
            }
            else
            {
                _returnState = GameState.Playing;
            }

            _pendingSelections++;
            if (_currentOffers.Count > 0)
            {
                // 当前正展示候选（例如一次升级多级），等待本次选择后继续
                return;
            }

            PresentNextOffers();
        }

        private void PresentNextOffers()
        {
            if (_pendingSelections <= 0)
            {
                ResumeGame();
                return;
            }

            List<UpgradeDefinition> offers = RollOffers(offersPerLevel);
            if (offers.Count == 0)
            {
                // 没有可叠加的增幅：跳过本次选择（避免进入无选项的暂停死锁）
                _pendingSelections = 0;
                ResumeGame();
                return;
            }

            _currentOffers.Clear();
            _currentOffers.AddRange(offers);

            GameManager manager = ResolveGameManager();
            if (manager != null)
            {
                GameState state = manager.CurrentState;
                if (state == GameState.Playing || state == GameState.Resting)
                {
                    manager.RequestState(GameState.LevelUp);
                }
            }

            OnOffersReady?.Invoke(_currentOffers);
        }

        /// <summary>按权重从池中不重复地抽取最多 count 个「未满层」增幅。</summary>
        private List<UpgradeDefinition> RollOffers(int count)
        {
            var offers = new List<UpgradeDefinition>();
            if (poolConfig == null || poolConfig.Entries == null || count <= 0)
            {
                return offers;
            }

            var candidates = new List<UpgradePoolEntry>();
            var seen = new HashSet<UpgradeDefinition>();

            for (int i = 0; i < poolConfig.Entries.Count; i++)
            {
                UpgradePoolEntry entry = poolConfig.Entries[i];
                if (entry == null || entry.Upgrade == null || entry.Weight <= 0f)
                {
                    continue;
                }

                if (!CanApplyUpgrade(entry.Upgrade, out _) || !seen.Add(entry.Upgrade))
                {
                    continue;
                }

                candidates.Add(entry);
            }

            while (offers.Count < count && candidates.Count > 0)
            {
                float totalWeight = 0f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    totalWeight += candidates[i].Weight;
                }

                if (totalWeight <= 0f)
                {
                    break;
                }

                double roll = _random.NextDouble() * totalWeight;
                float accumulated = 0f;
                int pickedIndex = candidates.Count - 1;

                for (int i = 0; i < candidates.Count; i++)
                {
                    accumulated += candidates[i].Weight;
                    if (roll < accumulated)
                    {
                        pickedIndex = i;
                        break;
                    }
                }

                offers.Add(candidates[pickedIndex].Upgrade);
                candidates.RemoveAt(pickedIndex);
            }

            return offers;
        }

        private void ApplyUpgradeInternal(UpgradeDefinition upgrade)
        {
            if (characterStats != null && upgrade.Modifiers != null)
            {
                IReadOnlyList<StatModifier> modifiers = upgrade.Modifiers;
                for (int i = 0; i < modifiers.Count; i++)
                {
                    // 以增幅 id 作为来源：同层/多层的修饰器共享来源，便于统计与将来整体移除
                    characterStats.AddModifier(modifiers[i], upgrade.Id);
                }
            }

            string key = GetKey(upgrade);
            _stacksByUpgrade[key] = (_stacksByUpgrade.TryGetValue(key, out int stacks) ? stacks : 0) + 1;

            OnUpgradeApplied?.Invoke(upgrade);
        }

        private void ResumeGame()
        {
            _currentOffers.Clear();

            GameManager manager = ResolveGameManager();
            if (manager == null)
            {
                return;
            }

            GameState target = _returnState == GameState.Resting ? GameState.Resting : GameState.Playing;
            if (manager.CurrentState == GameState.LevelUp)
            {
                manager.RequestState(target);
            }

            _returnState = GameState.Playing;
        }
    }
}
