namespace UndeadSurvivor.Audio
{
    /// <summary>
    /// 音效标识（表现层枚举）：逻辑系统只发布「发生了什么」，由 GameSfxListener 决定播放哪个音效；
    /// 具体音频片段、音量在 AudioLibrary（ScriptableObject）中配置，因此替换音色/调整音量不需要改代码。
    /// None = 0 作为缺省值（未配置音效时不播放），新增音效时在 AudioLibrary 增加条目即可。
    /// </summary>
    public enum SfxId
    {
        /// <summary>未配置 / 静音占位（不播放任何片段）。</summary>
        None = 0,

        /// <summary>手枪开火。</summary>
        PistolShot = 1,

        /// <summary>步枪开火。</summary>
        RifleShot = 2,

        /// <summary>霰弹枪开火。</summary>
        ShotgunShot = 3,

        /// <summary>开始换弹。</summary>
        Reload = 4,

        /// <summary>空仓扣扳机（无备用弹药可换）。</summary>
        DryFire = 5,

        /// <summary>子弹命中敌人。</summary>
        HitEnemy = 6,

        /// <summary>敌人死亡。</summary>
        EnemyDie = 7,

        /// <summary>玩家受伤。</summary>
        PlayerHurt = 8,

        /// <summary>玩家死亡（游戏结束）。</summary>
        PlayerDie = 9,

        /// <summary>拾取金币。</summary>
        Coin = 10,

        /// <summary>拾取经验。</summary>
        Experience = 11,

        /// <summary>拾取弹药。</summary>
        AmmoPickup = 12,

        /// <summary>升级（弹出增幅选择）。</summary>
        LevelUp = 13,

        /// <summary>购买 / 领取奖励成功。</summary>
        Purchase = 14,

        /// <summary>购买失败（金币不足、已拥有、已达上限等）。</summary>
        PurchaseFail = 15,

        /// <summary>新波次开始。</summary>
        WaveStart = 16,

        /// <summary>一波清空（进入休整）。</summary>
        WaveComplete = 17,

        /// <summary>特殊宝箱掉落。</summary>
        TreasureDrop = 18,

        /// <summary>打开宝箱奖励界面。</summary>
        TreasureOpen = 19,

        /// <summary>UI 按钮点击 / 打开关闭面板。</summary>
        UiClick = 20,

        /// <summary>双击方向键冲刺闪避。</summary>
        Dash = 21,

        /// <summary>近战挥击（未命中）。</summary>
        MeleeSwing = 22,

        /// <summary>近战命中敌人。</summary>
        MeleeHit = 23,

        /// <summary>治疗药水/回血。</summary>
        Heal = 24,

        /// <summary>远程敌人发射弹丸。</summary>
        EnemyShoot = 25,

        /// <summary>重甲怪震地重击。</summary>
        EnemySlam = 26,

        /// <summary>迅捷怪冲刺突进。</summary>
        EnemyCharge = 27,

        /// <summary>普通模式通关（胜利）。</summary>
        Victory = 28
    }
}
