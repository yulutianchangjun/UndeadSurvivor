namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 角色可被增幅的属性枚举。
    /// 设计约定：
    /// - 数值类属性的基础值是「基准值」（如 MaxHealth=100、MoveSpeed=4.5）；
    /// - 倍率类属性的基础值是 1.0（如 Damage=1 表示 100% 伤害，FireRate=1 表示标准射速）；
    /// - 加成类属性的基础值是 0（如 MagazineSize=0 表示额外弹匣容量为 0，CritChance=0.05 为 5% 基础暴击）。
    /// 新增属性：这里加枚举值 → PlayerConfig 给基础值 → StatCalculator.Clamp 给合法范围 → 使用方读取。
    /// </summary>
    public enum StatType
    {
        /// <summary>最大生命值（基础 100）。</summary>
        MaxHealth,

        /// <summary>移动速度（基础 4.5 单位/秒）。</summary>
        MoveSpeed,

        /// <summary>伤害倍率（基础 1.0）：最终伤害 = 武器基础伤害 × 本属性。</summary>
        Damage,

        /// <summary>射速倍率（基础 1.0）：实际射击间隔 = 武器射击间隔 ÷ 本属性。</summary>
        FireRate,

        /// <summary>装弹速度倍率（基础 1.0）：实际换弹时间 = 武器换弹时间 ÷ 本属性。</summary>
        ReloadSpeed,

        /// <summary>额外弹匣容量（基础 0）：实际弹匣容量 = 武器弹匣容量 + 本属性（取整）。</summary>
        MagazineSize,

        /// <summary>暴击率（基础 0.05，范围 0~1）。</summary>
        CritChance,

        /// <summary>暴击伤害倍率（基础 1.5，最小 1）。</summary>
        CritDamage,

        /// <summary>经验获取倍率（基础 1.0）：拾取经验 = 掉落数量 × 本属性（取整）。</summary>
        ExperienceGain
    }
}
