using System;
using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>属性修饰器的运算方式。</summary>
    public enum ModifierOperation
    {
        /// <summary>加算：直接加到基础值上。</summary>
        Flat,

        /// <summary>百分比加算：多个 PercentAdd 先相加，再整体乘到 (基础 + Flat) 上。</summary>
        PercentAdd,

        /// <summary>百分比乘算：每个修饰器独立乘 (1 + value)，多个之间连乘。</summary>
        PercentMultiply
    }

    /// <summary>
    /// 一条属性修饰器（数据描述，不可变）。
    /// 为什么用结构体：修饰器是纯数据，可能很多（每级增幅、每件装备），值类型可避免额外 GC；
    /// 同时可被 UpgradeDefinition 的 List 在 Inspector 中直接配置。
    /// 最终属性公式见 StatCalculator：final = (base + ΣFlat) × (1 + ΣPercentAdd) × Π(1 + PercentMultiply)
    /// </summary>
    [Serializable]
    public struct StatModifier
    {
        [SerializeField] private StatType stat;
        [SerializeField] private ModifierOperation operation;
        [SerializeField] private float value;

        /// <summary>构造一条修饰器。</summary>
        /// <param name="stat">作用的属性。</param>
        /// <param name="operation">运算方式。</param>
        /// <param name="value">数值：Flat 为单位增量，PercentAdd / PercentMultiply 用小数（0.15 表示 +15%）。</param>
        public StatModifier(StatType stat, ModifierOperation operation, float value)
        {
            this.stat = stat;
            this.operation = operation;
            this.value = value;
        }

        /// <summary>作用的属性。</summary>
        public StatType Stat => stat;

        /// <summary>运算方式。</summary>
        public ModifierOperation Operation => operation;

        /// <summary>修饰数值。</summary>
        public float Value => value;

        public override string ToString()
        {
            return $"{stat} {operation} {value:+#0.##;-#0.##}";
        }
    }
}
