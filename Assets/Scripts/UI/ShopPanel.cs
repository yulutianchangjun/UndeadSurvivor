using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Shop;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 商店面板：按 ShopCatalog 动态生成商品行（模板为 ShopItemRow 预制体），显示金币与可购买状态。
    /// 购买行为只调用 ShopManager.TryPurchase(item)（结果由 UIManager 的提示条展示并触发刷新）；
    /// 关闭按钮调用 GameManager.RequestState(Resting)（商店只从休整期进入、退出后回到休整）。
    /// </summary>
    [DisallowMultipleComponent]
    public class ShopPanel : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private GameManager gameManager;

        [Header("Widgets")]
        [SerializeField] private Text coinsText;
        [SerializeField] private RectTransform rowContainer;
        [SerializeField] private ShopItemRowView rowPrefab;
        [SerializeField] private Button closeButton;

        private const float RowHeight = 92f;

        private readonly List<ShopItemRowView> _rows = new List<ShopItemRowView>();

        /// <summary>已创建的商品行数量（测试/调试用）。</summary>
        public int RowCount => _rows.Count;

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(HandleCloseClicked);
            }
        }

        private void OnDestroy()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
            }
        }

        private void OnEnable()
        {
            if (shopManager != null)
            {
                shopManager.OnPurchaseCompleted += HandlePurchaseCompleted;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (shopManager != null)
            {
                shopManager.OnPurchaseCompleted -= HandlePurchaseCompleted;
            }
        }

        private void HandleCloseClicked()
        {
            if (gameManager != null && gameManager.CurrentState == GameState.Shopping)
            {
                AudioManager.PlaySfx(SfxId.UiClick);
                gameManager.RequestState(GameState.Resting);
            }
        }

        private void HandlePurchaseCompleted(ShopItemDefinition item, PurchaseResult result)
        {
            Refresh();
        }

        /// <summary>刷新金币、商品行文本与可购买提示（不改变数据）。</summary>
        public void Refresh()
        {
            if (shopManager == null)
            {
                return;
            }

            EnsureRows();

            if (coinsText != null)
            {
                coinsText.text = $"金币: {shopManager.Coins}";
            }

            IReadOnlyList<ShopItemDefinition> items = shopManager.Items;
            for (int i = 0; i < _rows.Count; i++)
            {
                bool hasItem = i < items.Count && items[i] != null;
                if (_rows[i].gameObject.activeSelf != hasItem)
                {
                    _rows[i].gameObject.SetActive(hasItem);
                }

                if (!hasItem)
                {
                    continue;
                }

                ShopItemDefinition item = items[i];
                bool canBuy = shopManager.CanPurchase(item, out PurchaseFailureReason reason);
                _rows[i].Bind(item, canBuy, canBuy ? string.Empty : PurchaseResult.GetDefaultMessage(reason));
            }
        }

        private void EnsureRows()
        {
            if (_rows.Count > 0 || rowPrefab == null || rowContainer == null)
            {
                return;
            }

            IReadOnlyList<ShopItemDefinition> items = shopManager.Items;
            for (int i = 0; i < items.Count; i++)
            {
                ShopItemRowView row = Instantiate(rowPrefab, rowContainer);
                row.gameObject.SetActive(true);
                row.name = $"ShopRow_{i}";
                row.RectTransform.anchoredPosition = new Vector2(0f, -i * RowHeight);

                int index = i; // 闭包捕获索引：购买时以当前目录同一索引项为准
                if (row.BuyButton != null)
                {
                    row.BuyButton.onClick.AddListener(() => HandleBuyClicked(index));
                }

                _rows.Add(row);
            }
        }

        private void HandleBuyClicked(int itemIndex)
        {
            if (shopManager == null)
            {
                return;
            }

            IReadOnlyList<ShopItemDefinition> items = shopManager.Items;
            if (itemIndex < 0 || itemIndex >= items.Count)
            {
                return;
            }

            // 结果消息/音效由 UIManager 与 GameSfxListener 订阅 OnPurchaseCompleted 统一处理；本面板只负责发起购买
            AudioManager.PlaySfx(SfxId.UiClick);
            shopManager.TryPurchase(items[itemIndex]);
        }
    }
}
