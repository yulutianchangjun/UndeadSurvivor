namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 跨场景的「本局选择」（目前只有模式）。
    /// 为什么用静态类而不是 DontDestroyOnLoad 单例：
    /// - 只保存进场景前选定的模式这一个值，没有生命周期、事件或资源需要管理；
    /// - 主菜单点击模式按钮写入，Game 场景的 GameManager 在 Awake 中读取并缓存到本局实例（CurrentMode），
    ///   之后静态值被修改也不会影响正在进行的对局；返回主菜单重新选择即可。
    /// </summary>
    public static class GameSession
    {
        /// <summary>当前选择的模式（默认普通模式）。</summary>
        public static GameMode SelectedMode { get; set; } = GameMode.Normal;

        /// <summary>重置为默认选择（测试/调试用）。</summary>
        public static void Reset()
        {
            SelectedMode = GameMode.Normal;
        }
    }
}
