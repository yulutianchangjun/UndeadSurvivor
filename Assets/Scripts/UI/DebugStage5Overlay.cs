using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 【阶段五临时交互层】用 OnGUI 提供升级三选一与商店购买的最小可操作界面，便于在阶段七正式 UGUI 面板之前验证业务流程。
    /// - LevelUp 状态：显示 UpgradeManager.CurrentOffers，点击卡片调用 SelectUpgrade(i)；
    /// - Resting 状态：按 B 调用 GameManager.RequestState(Shopping) 打开商店；Shopping 状态按 B 返回 Resting；
    /// - 商店中点击「购买」调用 ShopManager.TryPurchase(item) 并用底部消息条展示成功/失败原因（含金币不足、已达上限等）。
    /// 阶段七实现正式 UI 后应删除本组件及其在场景中的对象。
    /// </summary>
    [DisallowMultipleComponent]
    public class DebugStage5Overlay : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private UpgradeManager upgradeManager;
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private KeyCode shopKey = KeyCode.B;

        private string _message = string.Empty;
        private float _messageUntil;
        private bool _messageSuccess;

        private GUIStyle _panelTitleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _messageStyle;

        private void Update()
        {
            if (gameManager == null)
            {
                return;
            }

            if (Input.GetKeyDown(shopKey))
            {
                if (gameManager.CurrentState == GameState.Resting)
                {
                    gameManager.RequestState(GameState.Shopping);
                }
                else if (gameManager.CurrentState == GameState.Shopping)
                {
                    gameManager.RequestState(GameState.Resting);
                }
            }
        }

        private void OnGUI()
        {
            if (gameManager == null)
            {
                return;
            }

            EnsureStyles();

            GameState state = gameManager.CurrentState;

            if (state == GameState.Resting)
            {
                DrawRestHint();
            }
            else if (state == GameState.LevelUp)
            {
                DrawLevelUpPanel();
            }
            else if (state == GameState.Shopping)
            {
                DrawShopPanel();
            }

            DrawMessage();
        }

        // ------------------------------------------------------------------
        // 休整提示
        // ------------------------------------------------------------------

        private void DrawRestHint()
        {
            const float width = 460f;
            const float height = 44f;
            Rect rect = new Rect(Screen.width - width - 20f, 190f, width, height);

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;

            string coins = shopManager != null ? $"（金币 {shopManager.Coins}）" : string.Empty;
            GUI.Label(rect, $"休整中 — 按 {shopKey} 打开商店 {coins}", _bodyStyle);
        }

        // ------------------------------------------------------------------
        // 升级三选一
        // ------------------------------------------------------------------

        private void DrawLevelUpPanel()
        {
            float width = Mathf.Min(980f, Screen.width - 60f);
            float height = 430f;
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            DimBackground();
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x, panel.y + 14f, panel.width, 40f), "升级！选择一个增幅", _panelTitleStyle);

            if (upgradeManager == null)
            {
                GUI.Label(new Rect(panel.x, panel.y + 80f, panel.width, 40f), "缺少 UpgradeManager 引用", _bodyStyle);
                return;
            }

            var offers = upgradeManager.CurrentOffers;
            if (offers == null || offers.Count == 0)
            {
                GUI.Label(new Rect(panel.x, panel.y + 80f, panel.width, 40f), "当前没有可选增幅……", _bodyStyle);
                return;
            }

            float gap = 14f;
            float cardWidth = (panel.width - gap * (offers.Count + 1)) / offers.Count;
            float cardHeight = height - 90f;

            for (int i = 0; i < offers.Count; i++)
            {
                UpgradeDefinition offer = offers[i];
                if (offer == null)
                {
                    continue;
                }

                Rect card = new Rect(panel.x + gap + i * (cardWidth + gap), panel.y + 66f, cardWidth, cardHeight);
                int stacks = upgradeManager.GetStacks(offer);
                string text = $"{offer.DisplayName}\n\n{offer.Description}\n\n已叠加 {stacks}/{offer.MaxStacks} 层\n\n[ 点击选择 ]";

                if (GUI.Button(card, text, _cardStyle))
                {
                    upgradeManager.SelectUpgrade(i);
                }
            }
        }

        // ------------------------------------------------------------------
        // 商店
        // ------------------------------------------------------------------

        private void DrawShopPanel()
        {
            if (shopManager == null)
            {
                return;
            }

            float width = Mathf.Min(920f, Screen.width - 80f);
            var items = shopManager.Items;
            float height = Mathf.Min(Screen.height - 80f, 150f + items.Count * 64f);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            DimBackground();
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 12f, panel.width - 40f, 34f),
                $"商店 — 金币：{shopManager.Coins}    （按 {shopKey} 关闭）", _panelTitleStyle);

            float y = panel.y + 58f;
            for (int i = 0; i < items.Count; i++)
            {
                ShopItemDefinition item = items[i];
                if (item == null)
                {
                    continue;
                }

                Rect row = new Rect(panel.x + 18f, y, panel.width - 36f, 56f);
                GUI.Box(row, GUIContent.none);

                bool canBuy = shopManager.CanPurchase(item, out PurchaseFailureReason reason);
                string desc = string.IsNullOrEmpty(item.Description) ? string.Empty : $"  {item.Description}";
                string stateText = canBuy ? string.Empty : $"  [不可购买：{PurchaseResult.GetDefaultMessage(reason)}]";

                GUI.Label(new Rect(row.x + 12f, row.y, row.width - 150f, row.height),
                    $"[{CategoryName(item.Category)}] {item.DisplayName} — {item.Price} 金币{desc}{stateText}", _bodyStyle);

                Rect button = new Rect(row.xMax - 128f, row.y + 9f, 116f, 38f);
                if (GUI.Button(button, "购买"))
                {
                    PurchaseResult result = shopManager.TryPurchase(item);
                    ShowMessage(result.Message, result.Success);
                }

                y += 64f;
            }
        }

        private static string CategoryName(ShopItemCategory category)
        {
            switch (category)
            {
                case ShopItemCategory.Weapon:
                    return "武器";
                case ShopItemCategory.Ammo:
                    return "弹药";
                case ShopItemCategory.Upgrade:
                    return "增幅";
                default:
                    return "商品";
            }
        }

        // ------------------------------------------------------------------
        // 通用绘制
        // ------------------------------------------------------------------

        private void DimBackground()
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void ShowMessage(string message, bool success)
        {
            _message = message;
            _messageSuccess = success;
            _messageUntil = Time.unscaledTime + 2.5f;
        }

        private void DrawMessage()
        {
            if (Time.unscaledTime >= _messageUntil || string.IsNullOrEmpty(_message))
            {
                return;
            }

            const float width = 560f;
            const float height = 46f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 90f, width, height);

            Color previous = GUI.color;
            GUI.color = _messageSuccess ? new Color(0.08f, 0.35f, 0.18f, 0.92f) : new Color(0.42f, 0.1f, 0.1f, 0.92f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Label(rect, _message, _messageStyle);
        }

        private void EnsureStyles()
        {
            if (_panelTitleStyle != null)
            {
                return;
            }

            int baseSize = Mathf.Max(16, Screen.height / 46);

            _panelTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize + 10,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _panelTitleStyle.normal.textColor = Color.white;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize - 2,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = Color.white;

            _cardStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = baseSize,
                alignment = TextAnchor.UpperCenter,
                wordWrap = true
            };
            _cardStyle.normal.textColor = Color.white;

            _messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            _messageStyle.normal.textColor = Color.white;
        }
    }
}
