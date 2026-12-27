using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UndeadSurvivor.Upgrades;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 升级增幅卡片视图（对应 Prefab：Assets/Prefabs/UI/UpgradeCard.prefab）。
    /// 只负责显示一条 UpgradeDefinition 与把点击转发为 UnityAction；点击后的业务由 LevelUpPanel 决定。
    /// </summary>
    [DisallowMultipleComponent]
    public class UpgradeCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Text nameText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text stackText;

        /// <summary>用于动态布局定位。</summary>
        public RectTransform RectTransform => (RectTransform)transform;

        /// <summary>绑定显示内容与点击回调（会替换旧监听，避免复用卡片时重复触发）。</summary>
        /// <param name="unlimited">无尽模式：不显示叠加上限。</param>
        public void Bind(UpgradeDefinition definition, int currentStacks, UnityAction onClick, bool unlimited = false)
        {
            if (nameText != null)
            {
                nameText.text = definition != null ? definition.DisplayName : string.Empty;
            }

            if (descriptionText != null)
            {
                descriptionText.text = definition != null ? definition.Description : string.Empty;
            }

            if (stackText != null && definition != null)
            {
                stackText.text = unlimited
                    ? $"已叠加 {currentStacks} 层（无尽模式 · 无上限）"
                    : $"已叠加 {currentStacks}/{definition.MaxStacks} 层";
            }

            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                if (onClick != null)
                {
                    button.onClick.AddListener(onClick);
                }
            }
        }
    }
}
