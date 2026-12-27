using System;
using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 角色属性组件：读取 PlayerConfig 基础值 + 修饰器容器 → 计算最终属性。
    /// 设计要点（为什么这样拆分）：
    /// 1. 基础值只读（来自 PlayerConfig），增幅永远通过 AddModifier 叠加，不直接改基础值，因此移除来源可精确还原；
    /// 2. ModifierContainer 只存数据，StatCalculator 只算公式，本组件负责把两者和事件/生命同步串起来；
    /// 3. 其它系统（移动、武器、经验、拾取）只调用 Get(StatType) 读取最终值，不关心增幅从哪来；
    /// 4. 可选同步 CharacterHealth 的最大生命（玩家需要；敌人不进这个组件，由 EnemyStats 处理）。
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterStats : MonoBehaviour
    {
        private static readonly StatType[] AllStatTypes = (StatType[])Enum.GetValues(typeof(StatType));

        [Header("Config")]
        [SerializeField] private PlayerConfig config;

        [Header("Linked Components")]
        [Tooltip("可选：最大生命最终值变化时同步同步给该生命组件（提升上限会补差额）。")]
        [SerializeField] private CharacterHealth linkedHealth;

        private readonly ModifierContainer _modifiers = new ModifierContainer();
        private readonly Dictionary<StatType, float> _baseValues = new Dictionary<StatType, float>();
        private readonly Dictionary<StatType, float> _finalValues = new Dictionary<StatType, float>();

        /// <summary>最终属性或修饰器发生变化后触发（UI 刷新用）。</summary>
        public event Action OnStatsChanged;

        /// <summary>修饰器容器（只读访问，增删通过本组件方法）。</summary>
        public ModifierContainer Modifiers => _modifiers;

        private void Awake()
        {
            if (config == null)
            {
                // 兜底：未配置资产时使用 PlayerConfig 默认值，避免空引用（Inspector 应始终配置）
                config = ScriptableObject.CreateInstance<PlayerConfig>();
            }

            if (linkedHealth == null)
            {
                linkedHealth = GetComponent<CharacterHealth>();
            }

            foreach (StatType type in AllStatTypes)
            {
                _baseValues[type] = config.GetBaseValue(type);
            }

            RecalculateInternal(false);
        }

        /// <summary>只读基础值（未叠加任何修饰器）。</summary>
        public float GetBase(StatType type)
        {
            return _baseValues.TryGetValue(type, out float value) ? value : 0f;
        }

        /// <summary>当前最终值（基础值 + 修饰器计算）。</summary>
        public float Get(StatType type)
        {
            return _finalValues.TryGetValue(type, out float value) ? value : 0f;
        }

        /// <summary>
        /// 添加一条修饰器并重算最终属性。
        /// </summary>
        /// <param name="modifier">修饰器数据。</param>
        /// <param name="sourceId">来源标识（如增幅 id）；同来源多条修饰器会一起叠加，可按来源整体移除。</param>
        public void AddModifier(StatModifier modifier, string sourceId)
        {
            _modifiers.Add(modifier, sourceId);
            Recalculate();
        }

        /// <summary>移除指定来源的全部修饰器并重算（新增不影响其它来源的增幅）。</summary>
        /// <returns>是否确实移除了修饰器。</returns>
        public void RemoveModifiersBySource(string sourceId)
        {
            if (_modifiers.RemoveBySource(sourceId) > 0)
            {
                Recalculate();
            }
        }

        /// <summary>按当前修饰器重新计算全部最终属性并广播 OnStatsChanged。</summary>
        public void Recalculate()
        {
            RecalculateInternal(true);
        }

        private void RecalculateInternal(bool notify)
        {
            for (int i = 0; i < AllStatTypes.Length; i++)
            {
                StatType type = AllStatTypes[i];
                _finalValues[type] = StatCalculator.Calculate(GetBase(type), _modifiers.Entries, type);
            }

            SyncLinkedHealth();

            if (notify)
            {
                OnStatsChanged?.Invoke();
            }
        }

        private void SyncLinkedHealth()
        {
            if (linkedHealth == null)
            {
                return;
            }

            int targetMax = Mathf.Max(1, Mathf.RoundToInt(Get(StatType.MaxHealth)));
            linkedHealth.SetMaxHealth(targetMax);
        }
    }
}
