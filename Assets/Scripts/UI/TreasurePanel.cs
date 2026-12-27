using UnityEngine;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Treasure;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 宝箱奖励面板：展示 TreasureManager.PendingReward（类别/名称/描述），点击「领取奖励」调用 ClaimPendingReward。
    /// 面板显隐由 UIManager 按 GameState.Treasure 控制；内容刷新由 OnRewardOffered 与 OnEnable 兜底驱动。
    /// 不持有任何奖励数据副本，奖励内容始终以 TreasureManager 为准。
    /// </summary>
    [DisallowMultipleComponent]
    public class TreasurePanel : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TreasureManager treasureManager;

        [Header("Widgets")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text hintText;
        [SerializeField] private Button claimButton;

        private void Awake()
        {
            if (claimButton != null)
            {
                claimButton.onClick.AddListener(HandleClaimClicked);
            }
        }

        private void OnDestroy()
        {
            if (claimButton != null)
            {
                claimButton.onClick.RemoveListener(HandleClaimClicked);
            }
        }

        private void OnEnable()
        {
            if (treasureManager != null)
            {
                treasureManager.OnRewardOffered += HandleRewardOffered;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (treasureManager != null)
            {
                treasureManager.OnRewardOffered -= HandleRewardOffered;
            }
        }

        private void HandleRewardOffered(ShopItemDefinition reward)
        {
            Refresh();
        }

        private void HandleClaimClicked()
        {
            if (treasureManager != null)
            {
                // 结果提示由 UIManager 统一订阅 ShopManager.OnPurchaseCompleted 展示
                // （ClaimPendingReward → ClaimFree 会广播该事件），面板不重复提示
                AudioManager.PlaySfx(SfxId.UiClick);
                treasureManager.ClaimPendingReward();
            }
        }

        /// <summary>按当前待领取奖励刷新面板文本。</summary>
        public void Refresh()
        {
            if (treasureManager == null)
            {
                return;
            }

            ShopItemDefinition reward = treasureManager.PendingReward;
            if (reward == null)
            {
                if (titleText != null) titleText.text = "宝箱奖励！";
                if (descriptionText != null) descriptionText.text = "正在生成奖励…";
                if (hintText != null) hintText.text = string.Empty;
                return;
            }

            if (titleText != null)
            {
                titleText.text = $"宝箱奖励！免费领取：{reward.DisplayName}";
            }

            if (descriptionText != null)
            {
                descriptionText.text = $"[{UiFormat.CategoryLabel(reward.Category)}]\n\n{reward.Description}\n\n原价 {reward.Price} 金币 —— 宝箱奖励免费领取";
            }

            if (hintText != null)
            {
                hintText.text = "奖励从商店全部商品中随机抽取（已排除已拥有/已达上限的商品），不会扣除金币。";
            }
        }
    }
}
