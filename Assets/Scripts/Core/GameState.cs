namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 全局游戏流程状态。
    /// 注意：它只描述「整个游戏是否在运行」，不是单个角色的状态（角色状态见 CharacterState）。
    /// </summary>
    public enum GameState
    {
        /// <summary>主菜单场景或游戏内主菜单覆盖层。</summary>
        MainMenu,

        /// <summary>正常游戏：时间流动、玩家可操作、波次可推进。</summary>
        Playing,

        /// <summary>玩家按 Esc 暂停：时间停止、玩家不可操作，UI 可操作。</summary>
        Paused,

        /// <summary>波次间歇：时间流动、玩家可移动，波次停止生成，商店可打开。</summary>
        Resting,

        /// <summary>升级选择中：时间停止，等待玩家从若干增幅中选择一个。</summary>
        LevelUp,

        /// <summary>商店界面打开中：仅能从 Resting 进入，时间停止。</summary>
        Shopping,

        /// <summary>玩家死亡，游戏结束：时间停止，等待重开或返回主菜单。</summary>
        GameOver,

        /// <summary>
        /// 阶段六：宝箱奖励界面打开中。时间停止、玩家不可操作，
        /// 玩家确认领取随机奖励后回到打开宝箱前的状态（Playing 或 Resting）。
        /// </summary>
        Treasure,

        /// <summary>
        /// 普通模式通关：清空最终波次后进入，时间停止、等待重开或返回主菜单（结算面板与 GameOver 共用）。
        /// </summary>
        Victory
    }
}
