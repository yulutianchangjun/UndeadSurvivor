using UndeadSurvivor.Shop;

namespace UndeadSurvivor.UI
{
    /// <summary>UI 文本格式化小工具（统一商品类别的中文标签，避免多个面板各写一份）。</summary>
    public static class UiFormat
    {
        /// <summary>商品类别中文名。</summary>
        public static string CategoryLabel(ShopItemCategory category)
        {
            switch (category)
            {
                case ShopItemCategory.Weapon:
                    return "武器";
                case ShopItemCategory.Ammo:
                    return "弹药";
                case ShopItemCategory.Upgrade:
                    return "增幅";
                case ShopItemCategory.Heal:
                    return "治疗";
                default:
                    return "商品";
            }
        }
    }
}
