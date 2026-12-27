using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 修饰器容器：管理所有已生效的属性修饰器及其来源（sourceId）。
    /// 为什么需要 sourceId：
    /// - 同一个增幅可能叠加多份，需要按来源统计层数；
    /// - 未来需要移除某件装备/某个临时 Buff 的全部修饰器时，可按来源一次性移除，基础属性本身从未被改动，天然可还原。
    /// 本类只负责存储，不负责计算（计算交给 StatCalculator）。
    /// </summary>
    public sealed class ModifierContainer
    {
        /// <summary>一条已登记的修饰器及其来源。</summary>
        public readonly struct Entry
        {
            public Entry(StatModifier modifier, string sourceId)
            {
                Modifier = modifier;
                SourceId = sourceId;
            }

            /// <summary>修饰器数据。</summary>
            public StatModifier Modifier { get; }

            /// <summary>来源标识（例如增幅/装备的唯一 id）。</summary>
            public string SourceId { get; }
        }

        private readonly List<Entry> _entries = new List<Entry>();

        /// <summary>当前所有修饰器（只读）。</summary>
        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>添加一条修饰器。sourceId 为空时存为空字符串（不可按来源移除）。</summary>
        public void Add(StatModifier modifier, string sourceId)
        {
            _entries.Add(new Entry(modifier, sourceId ?? string.Empty));
        }

        /// <summary>移除指定来源的全部修饰器，返回移除条数。</summary>
        public int RemoveBySource(string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId))
            {
                return 0;
            }

            int removed = 0;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i].SourceId == sourceId)
                {
                    _entries.RemoveAt(i);
                    removed++;
                }
            }

            return removed;
        }

        /// <summary>查询某来源当前登记了多少条修饰器（用于测试与调试）。</summary>
        public int CountBySource(string sourceId)
        {
            int count = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].SourceId == sourceId)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>
    /// 属性最终值计算器（纯静态，便于 EditMode 单元测试）。
    /// 公式：final = (base + ΣFlat) × (1 + ΣPercentAdd) × Π(1 + PercentMultiply)，最后按属性类型做合法范围约束。
    /// </summary>
    public static class StatCalculator
    {
        /// <summary>按基础值与修饰器列表计算某属性的最终值。</summary>
        public static float Calculate(float baseValue, IReadOnlyList<ModifierContainer.Entry> entries, StatType stat)
        {
            float flatSum = 0f;
            float percentAddSum = 0f;
            float percentMultiplier = 1f;

            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    ModifierContainer.Entry entry = entries[i];
                    if (entry.Modifier.Stat != stat)
                    {
                        continue;
                    }

                    float value = entry.Modifier.Value;
                    switch (entry.Modifier.Operation)
                    {
                        case ModifierOperation.Flat:
                            flatSum += value;
                            break;
                        case ModifierOperation.PercentAdd:
                            percentAddSum += value;
                            break;
                        case ModifierOperation.PercentMultiply:
                            percentMultiplier *= 1f + value;
                            break;
                    }
                }
            }

            float finalValue = (baseValue + flatSum) * (1f + percentAddSum) * percentMultiplier;
            return Clamp(stat, finalValue);
        }

        /// <summary>按属性语义约束取值范围。</summary>
        public static float Clamp(StatType stat, float value)
        {
            switch (stat)
            {
                case StatType.MaxHealth:
                    return Mathf.Max(1f, Mathf.Floor(value));
                case StatType.MagazineSize:
                    return Mathf.Max(0f, Mathf.Floor(value));
                case StatType.CritChance:
                    return Mathf.Clamp01(value);
                case StatType.CritDamage:
                    return Mathf.Max(1f, value);
                case StatType.MoveSpeed:
                    return Mathf.Max(0f, value);
                case StatType.Damage:
                case StatType.FireRate:
                case StatType.ReloadSpeed:
                case StatType.ExperienceGain:
                    // 倍率类属性保底 0.05，避免除以 0 或伤害为 0
                    return Mathf.Max(0.05f, value);
                default:
                    return value;
            }
        }
    }
}
