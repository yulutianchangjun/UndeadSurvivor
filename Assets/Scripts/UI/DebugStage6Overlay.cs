using UnityEngine;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Treasure;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 【阶段六临时交互层】用 OnGUI 展示宝箱掉落提示与宝箱奖励面板（阶段七由正式 UGUI 面板替换后删除）。
    /// - 场上存在宝箱且处于可操作状态：顶部提示「宝箱已掉落，靠近拾取」；
    /// - TreasureManager.HasPendingReward：显示奖励面板（商品类别/名称/描述）与「领取奖励」按钮，
    ///   点击调用 TreasureManager.ClaimPendingReward()（免费领取）；
    /// - 领取结果通过 TreasureManager.OnRewardClaimed 以底部消息条展示成功/失败。
    /// </summary>
    [DisallowMultipleComponent]
    public class DebugStage6Overlay : MonoBehaviour
    {
        [SerializeField] private TreasureManager treasureManager;
        [SerializeField] private GameManager gameManager;

        private string _message = string.Empty;
        private float _messageUntil;
        private bool _messageSuccess;

        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _messageStyle;
        private GUIStyle _hintStyle;

        private void OnEnable()
        {
            if (treasureManager != null)
            {
                treasureManager.OnRewardClaimed += HandleRewardClaimed;
            }
        }

        private void OnDisable()
        {
            if (treasureManager != null)
            {
                treasureManager.OnRewardClaimed -= HandleRewardClaimed;
            }
        }

        private void HandleRewardClaimed(ShopItemDefinition item, PurchaseResult result)
        {
            _message = result.Message;
            _messageSuccess = result.Success;
            _messageUntil = Time.unscaledTime + 2.5f;
        }

        private void OnGUI()
        {
            if (treasureManager == null)
            {
                return;
            }

            EnsureStyles();

            if (treasureManager.HasPendingReward)
            {
                DrawRewardPanel();
            }
            else if (gameManager != null
                     && (gameManager.CurrentState == GameState.Playing || gameManager.CurrentState == GameState.Resting)
                     && treasureManager.HasChestOnGround)
            {
                DrawChestHint();
            }

            DrawMessage();
        }

        private void DrawChestHint()
        {
            const float width = 420f;
            const float height = 44f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, 96f, width, height);

            Color previous = GUI.color;
            GUI.color = new Color(0.28f, 0.2f, 0.04f, 0.9f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Label(rect, "特殊宝箱已掉落！靠近即可打开", _hintStyle);
        }

        private void DrawRewardPanel()
        {
            ShopItemDefinition reward = treasureManager.PendingReward;

            const float width = 640f;
            const float height = 380f;
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Box(panel, GUIContent.none);

            float x = panel.x + 36f;
            float contentWidth = width - 72f;

            GUI.Label(new Rect(panel.x, panel.y + 18f, width, 44f), "宝箱奖励！免费领取一件商品", _titleStyle);

            if (reward != null)
            {
                GUI.Label(new Rect(x, panel.y + 86f, contentWidth, 36f),
                    $"[{CategoryName(reward.Category)}]  {reward.DisplayName}", _bodyStyle);
                GUI.Label(new Rect(x, panel.y + 132f, contentWidth, 96f), reward.Description, _bodyStyle);
            }

            GUI.Label(new Rect(x, panel.y + 240f, contentWidth, 32f),
                "从商店全部商品中随机抽取（已自动排除已拥有 / 已满层的商品），不消耗金币。", _bodyStyle);

            Rect button = new Rect(panel.x + (width - 260f) * 0.5f, panel.yMax - 76f, 260f, 52f);
            if (GUI.Button(button, "领取奖励", _buttonStyle))
            {
                treasureManager.ClaimPendingReward();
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

        private void DrawMessage()
        {
            if (Time.unscaledTime >= _messageUntil || string.IsNullOrEmpty(_message))
            {
                return;
            }

            const float width = 560f;
            const float height = 46f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 96f, width, height);

            Color previous = GUI.color;
            GUI.color = _messageSuccess ? new Color(0.08f, 0.35f, 0.18f, 0.92f) : new Color(0.42f, 0.1f, 0.1f, 0.92f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.Label(rect, _message, _messageStyle);
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }

            int baseSize = Mathf.Max(16, Screen.height / 46);

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize + 8,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            _titleStyle.normal.textColor = Color.white;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize - 2,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = baseSize,
                fontStyle = FontStyle.Bold
            };
            _buttonStyle.normal.textColor = Color.white;

            _messageStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            _messageStyle.normal.textColor = Color.white;

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize - 2,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            _hintStyle.normal.textColor = Color.white;
        }
    }
}
