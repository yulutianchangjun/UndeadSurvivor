using UnityEngine;
using UnityEngine.UI;
using UndeadSurvivor.Shop;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 商店商品行视图（对应 Prefab：Assets/Prefabs/UI/ShopItemRow.prefab）。
    /// 只显示信息并暴露购买按钮，点击后由 ShopPanel 调用 ShopManager。
    /// </summary>
    [DisallowMultipleComponent]
    public class ShopItemRowView : MonoBehaviour
    {
        [SerializeField] private Text infoText;
        [SerializeField] private Text buttonText;
        [SerializeField] private Button buyButton;

        /// <summary>用于面板纵向排列定位。</summary>
        public RectTransform RectTransform => (RectTransform)transform;

        /// <summary>购买按钮（由 ShopPanel 在克隆后绑定一次点击事件）。</summary>
        public Button BuyButton => buyButton;

        /// <summary>刷新该行显示（名称/类别/描述/价格/不可购买原因）。</summary>
        public void Bind(ShopItemDefinition item, bool canBuy, string unavailableReason)
        {
            if (item == null)
            {
                return;
            }

            if (infoText != null)
            {
                string state = canBuy ? string.Empty : $"  （{unavailableReason}）";
                infoText.text = $"[{UiFormat.CategoryLabel(item.Category)}] {item.DisplayName}{state}\n{item.Description}";
            }

            if (buttonText != null)
            {
                buttonText.text = $"{item.Price} 金币";
            }
        }
    }
}
