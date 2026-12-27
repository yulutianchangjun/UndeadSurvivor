using System;
using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Upgrades
{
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
    /// 注意：Unity 要求每个 ScriptableObject 类放在同名文件中，否则 CreateAsset 得到的资产 m_Script 会丢失；
    /// 因此本类单独成文件（UpgradePoolEntry 为普通 [Serializable] 类，可与其同文件）。
    /// </summary>
    [CreateAssetMenu(menuName = "UndeadSurvivor/Upgrades/Upgrade Pool Config", fileName = "UpgradePoolConfig")]
    public class UpgradePoolConfig : ScriptableObject
    {
        [SerializeField] private List<UpgradePoolEntry> entries = new List<UpgradePoolEntry>();

        /// <summary>增幅条目（只读）。</summary>
        public IReadOnlyList<UpgradePoolEntry> Entries => entries;
    }
}
