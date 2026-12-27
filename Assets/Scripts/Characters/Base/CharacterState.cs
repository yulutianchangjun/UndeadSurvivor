namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 单个角色的行为状态。
    /// 与 GameState 完全独立：游戏处于 Playing 时，玩家可以处于 Move，敌人可以处于 Attack；
    /// 游戏暂停（Paused）只冻结时间与输入，不会把角色状态改成 Paused。
    /// </summary>
    public enum CharacterState
    {
        /// <summary>待机。</summary>
        Idle,

        /// <summary>移动中。</summary>
        Move,

        /// <summary>攻击/射击中。</summary>
        Attack,

        /// <summary>换弹中。</summary>
        Reload,

        /// <summary>受击硬直（短暂不可行动）。</summary>
        Hurt,

        /// <summary>死亡（终态）。</summary>
        Dead
    }
}
