using System;
using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Drops
{
    /// <summary>掉落表中的一条独立规则：按概率掷出某种拾取物及数量区间。</summary>
    [Serializable]
    public class DropEntry
    {
        [SerializeField] private PickupType type = PickupType.Coin;
        [SerializeField, Min(0)] private int minAmount = 1;
        [SerializeField, Min(0)] private int maxAmount = 1;
        [Tooltip("独立判定概率（0~1）。各条目分别掷骰，互不影响。")]
        [SerializeField, Range(0f, 1f)] private float chance = 1f;

        public PickupType Type => type;
        public int MinAmount => minAmount;
        public int MaxAmount => maxAmount;
        public float Chance => chance;

        /// <summary>在 [MinAmount, MaxAmount] 区间内取随机数量（包含两端；参数颠倒时会自动纠正）。</summary>
        public int RollAmount(System.Random random)
        {
            int min = Mathf.Max(0, Mathf.Min(minAmount, maxAmount));
            int max = Mathf.Max(min, Mathf.Max(minAmount, maxAmount));
            return random == null ? min : random.Next(min, max + 1);
        }
    }

    /// <summary>
    /// 掉落表（ScriptableObject）。
    /// 为什么独立于 Enemy：掉落规则是数据，多个敌人可以共用同一张表，调整掉落不需要改代码；
    /// EnemyDefinition 只持有对本表的引用。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Drops/Drop Table", fileName = "DropTable_New")]
    public class DropTable : ScriptableObject
    {
        [SerializeField] private List<DropEntry> entries = new List<DropEntry>();

        /// <summary>掉落条目（只读）。</summary>
        public IReadOnlyList<DropEntry> Entries => entries;
    }
}
