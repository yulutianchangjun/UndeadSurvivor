namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 游戏模式。
    /// Normal：有限波次（由 WaveConfig.NormalModeFinalWave 决定终点），清空最后一波即胜利；
    /// Endless：无尽波次，敌人成长不设上限，玩家每清空一波获得永久成长，增幅叠层也不设上限。
    /// 模式在进入 Game 场景前由主菜单写入 GameSession，局内不可更改。
    /// </summary>
    public enum GameMode
    {
        /// <summary>普通模式：有限波次，通关后进入胜利结算。</summary>
        Normal,

        /// <summary>无尽模式：怪物与主角无限成长，直到玩家死亡。</summary>
        Endless
    }
}
