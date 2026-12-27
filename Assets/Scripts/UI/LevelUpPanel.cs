using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 升级增幅选择面板：展示 UpgradeManager.CurrentOffers 对应数量的增幅卡，点击卡片调用 SelectUpgrade(index)。
    /// 面板显隐由 UIManager 按 GameState.LevelUp 控制；候选刷新由 OnOffersReady 驱动（含连续升级排队）。
    /// 卡片从 UpgradeCard 预制体动态实例化，因此增幅池数量变化不需要改 UI 结构。
    /// </summary>
    [DisallowMultipleComponent]
    public class LevelUpPanel : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private UpgradeManager upgradeManager;
        [SerializeField] private RectTransform cardContainer;
        [SerializeField] private UpgradeCardView cardPrefab;

        private readonly List<UpgradeCardView> _cards = new List<UpgradeCardView>();

        private void OnEnable()
        {
            // 候选内容统一由 OnOffersReady 驱动（UpgradeManager 先 RequestState 再广播，激活后事件紧接到来），
            // 避免激活时与事件各构建一次导致重复实例化
            if (upgradeManager != null)
            {
                upgradeManager.OnOffersReady += HandleOffersReady;
            }
        }

        private void OnDisable()
        {
            if (upgradeManager != null)
            {
                upgradeManager.OnOffersReady -= HandleOffersReady;
            }

            ClearCards();
        }

        private void HandleOffersReady(IReadOnlyList<UpgradeDefinition> offers)
        {
            Build(offers);
        }

        private void Build(IReadOnlyList<UpgradeDefinition> offers)
        {
            ClearCards();

            if (upgradeManager == null || cardPrefab == null || cardContainer == null || offers == null || offers.Count == 0)
            {
                return;
            }

            const float cardWidth = 340f;
            const float gap = 28f;
            float totalWidth = offers.Count * cardWidth + (offers.Count - 1) * gap;

            for (int i = 0; i < offers.Count; i++)
            {
                UpgradeDefinition offer = offers[i];
                if (offer == null)
                {
                    continue;
                }

                UpgradeCardView card = Instantiate(cardPrefab, cardContainer);
                card.gameObject.SetActive(true);
                card.name = $"UpgradeCard_{i}";

                int index = i; // 闭包捕获：选择时按索引交回 UpgradeManager
                card.RectTransform.anchoredPosition = new Vector2(
                    -totalWidth * 0.5f + cardWidth * 0.5f + i * (cardWidth + gap),
                    0f);
                card.RectTransform.sizeDelta = new Vector2(cardWidth, 380f);

                card.Bind(offer, upgradeManager.GetStacks(offer), () =>
                {
                    AudioManager.PlaySfx(SfxId.UiClick);
                    upgradeManager.SelectUpgrade(index);
                }, upgradeManager.IsEndlessMode());
                _cards.Add(card);
            }
        }

        private void ClearCards()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] != null)
                {
                    Destroy(_cards[i].gameObject);
                }
            }

            _cards.Clear();
        }
    }
}
