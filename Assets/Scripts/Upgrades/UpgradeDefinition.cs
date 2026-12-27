using System;
using System.Collections.Generic;
using UnityEngine;
using UndeadSurvivor.Characters;

namespace UndeadSurvivor.Upgrades
{
    /// <summary>
    /// 一条增幅配置（ScriptableObject）。
    /// 数据驱动：新增一种增幅只需新建资产（名称、描述、图标、修饰器列表、叠加上限），无需改 UpgradeManager。
    /// 修饰器列表决定它影响哪些属性及数值；同类增幅可叠加多层，每层由 UpgradeManager 以「来源 id = 本增幅 id」再次写入修饰器。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Upgrades/Upgrade Definition", fileName = "Upgrade_New")]
    public class UpgradeDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string id = "upgrade_new";
        [SerializeField] private string displayName = "New Upgrade";
        [TextArea, SerializeField] private string description = "";
        [SerializeField] private Sprite icon;

        [Header("Effect")]
        [Tooltip("每层提供的属性修饰器；可同时修改多个属性。")]
        [SerializeField] private List<StatModifier> modifiers = new List<StatModifier>();

        [Header("Stacking")]
        [Tooltip("最多可叠加的层数（1 表示只能获得一次）。")]
        [SerializeField, Min(1)] private int maxStacks = 5;

        /// <summary>唯一 ID（用作修饰器来源标识与叠层统计键，必须全局唯一）。</summary>
        public string Id => id;

        /// <summary>显示名称。</summary>
        public string DisplayName => displayName;

        /// <summary>描述文本。</summary>
        public string Description => description;

        /// <summary>图标（UI 用）。</summary>
        public Sprite Icon => icon;

        /// <summary>每层修饰器（只读）。</summary>
        public IReadOnlyList<StatModifier> Modifiers => modifiers;

        /// <summary>叠加上限。</summary>
        public int MaxStacks => maxStacks;
    }

    /// <summary>增幅池中的一条：增幅定义与抽取权重。</summary>
    [Serializable]
    public class UpgradePoolEntry
    {
        [SerializeField] private UpgradeDefinition upgrade;
        [SerializeField, Min(0f)] private float weight = 1f;

        public UpgradeDefinition Upgrade => upgrade;
        public float Weight => weight;
    }

    /// <summary>
    /// 增幅池配置（ScriptableObject）：升级界面从池中按权重抽取候选。
    /// 抽到已叠满的增幅时会被跳过（由 UpgradeManager 检查）。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Upgrades/Upgrade Pool Config", fileName = "UpgradePoolConfig")]
    public class UpgradePoolConfig : ScriptableObject
    {
        [SerializeField] private List<UpgradePoolEntry> entries = new List<UpgradePoolEntry>();

        /// <summary>增幅条目（只读）。</summary>
        public IReadOnlyList<UpgradePoolEntry> Entries => entries;
    }
}
