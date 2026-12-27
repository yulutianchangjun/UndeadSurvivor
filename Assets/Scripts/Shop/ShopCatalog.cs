using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Shop
{
    /// <summary>
    /// 商店商品目录（ScriptableObject）。
    /// 同一份目录同时服务于：商店 UI（付费购买）与阶段六宝箱奖励（随机抽 1 件免费领取），
    /// 不为宝箱另建商品数据系统。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Shop/Shop Catalog", fileName = "ShopCatalog")]
    public class ShopCatalog : ScriptableObject
    {
        [SerializeField] private List<ShopItemDefinition> items = new List<ShopItemDefinition>();

        /// <summary>目录中的全部商品（只读，含 null 以外的有效项由 UI/Managers 过滤）。</summary>
        public IReadOnlyList<ShopItemDefinition> Items => items;
    }
}
