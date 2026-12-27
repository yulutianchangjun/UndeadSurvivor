using UnityEngine;

namespace UndeadSurvivor.Utilities
{
    /// <summary>
    /// 窗口模式辅助（主菜单与游戏场景各挂一个，挂在场景对象上而不是跨场景单例）：
    /// 1. 按 F11 在「无边框全屏（FullScreenWindow）」与「可缩放窗口」之间切换；按 Alt+Enter 由 Player Settings 的
    ///    Allow Fullscreen Switch 原生支持；
    /// 2. 切回窗口时恢复进入全屏前的窗口尺寸（首次为 1600×900，并适配当前显示器 90% 以内）；
    /// 3. 启动兜底：Unity 会把上次运行的窗口模式与尺寸记进系统（如无头冒烟测试用 -screen-width 960 -screen-height 540 启动过，
    ///    之后正常启动会沿用 960×540 的窗口模式）。因此若以窗口模式启动且窗口过小（< 1280×720）或大于显示器，
    ///    自动恢复为默认窗口尺寸（1600×900，按显示器 90% 收敛），保证首屏可读；
    /// 4. 窗口拖动缩放与点击标题栏最大化/还原由 Player Settings 的 resizableWindow 原生支持，
    ///    UI 缩放由 CanvasScaler（ScaleWithScreenSize + Expand）自动跟随窗口尺寸变化，无需在此处理。
    /// 编辑器内不调用 Screen.SetResolution，避免干扰 Game 视图。
    /// </summary>
    [DisallowMultipleComponent]
    public class WindowModeController : MonoBehaviour
    {
        [Header("Keys")]
        [SerializeField] private KeyCode toggleFullscreenKey = KeyCode.F11;

        [Header("Window")]
        [Tooltip("窗口模式的默认/还原尺寸（16:9，与 UI 设计分辨率同比例）。")]
        [SerializeField, Min(640)] private int defaultWindowWidth = 1600;
        [SerializeField, Min(480)] private int defaultWindowHeight = 900;

        [Tooltip("启动时若记住的是窗口模式且小于该尺寸，自动恢复为默认窗口尺寸。")]
        [SerializeField, Min(640)] private int minComfortableWidth = 1280;
        [SerializeField, Min(480)] private int minComfortableHeight = 720;

        private int _windowedWidth;
        private int _windowedHeight;

        /// <summary>切换全屏的按键（默认 F11）。</summary>
        public KeyCode ToggleKey => toggleFullscreenKey;

        /// <summary>当前记住的窗口模式宽度（切回窗口时使用）。</summary>
        public int WindowedWidth => _windowedWidth;

        /// <summary>当前记住的窗口模式高度。</summary>
        public int WindowedHeight => _windowedHeight;

        private void Awake()
        {
            _windowedWidth = Mathf.Max(640, defaultWindowWidth);
            _windowedHeight = Mathf.Max(480, defaultWindowHeight);
        }

        private void Start()
        {
            if (Application.isEditor)
            {
                return;
            }

            Debug.Log($"[WindowModeController] Start mode={Screen.fullScreenMode} window={Screen.width}x{Screen.height} display={Screen.currentResolution.width}x{Screen.currentResolution.height}");

            // 启动时若是窗口模式，记住实际窗口尺寸（例如用户上次自己调过的 1600×900）；过小/全屏/最大化不覆盖
            RememberWindowedSize();

            // 启动兜底：上次记住的窗口模式窗口过小（如测试残留 960×540）或超出显示器 → 恢复默认窗口尺寸
            // 注意：实测 Screen.SetResolution(..., FullScreenMode.MaximizedWindow) 在窗口模式下不会真正最大化，
            // 因此这里直接重设为可读的默认窗口（默认 1600×900，按显示器 90% 收敛）；标题栏最大化按钮由系统原生支持。
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                Resolution display = Screen.currentResolution;
                if (display.width > 0 && display.height > 0)
                {
                    bool tooSmall = Screen.width < minComfortableWidth || Screen.height < minComfortableHeight;
                    bool oversized = Screen.width > display.width || Screen.height > display.height;
                    if (tooSmall || oversized)
                    {
                        Debug.Log($"[WindowModeController] 窗口过小或超出屏幕（{Screen.width}x{Screen.height}, tooSmall={tooSmall}, oversized={oversized}），恢复默认窗口尺寸");
                        RestoreComfortableWindow();
                    }
                }
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleFullscreenKey))
            {
                ToggleFullscreen();
            }
        }

        /// <summary>
        /// 在全屏（FullScreenWindow）与窗口模式之间切换。窗口 → 全屏时记住当前窗口尺寸；
        /// 全屏/最大化 → 窗口时用记住的尺寸恢复（并适配显示器 90% 以内）。编辑器内为空操作。
        /// </summary>
        public void ToggleFullscreen()
        {
            if (Application.isEditor)
            {
                return;
            }

            bool isFullscreen = Screen.fullScreenMode == FullScreenMode.FullScreenWindow
                || Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen;

            if (isFullscreen)
            {
                Resolution display = Screen.currentResolution;
                int width = _windowedWidth;
                int height = _windowedHeight;
                if (display.width > 0 && display.height > 0)
                {
                    width = Mathf.Min(width, Mathf.Max(640, Mathf.RoundToInt(display.width * 0.9f)));
                    height = Mathf.Min(height, Mathf.Max(480, Mathf.RoundToInt(display.height * 0.9f)));
                }

                Screen.SetResolution(width, height, FullScreenMode.Windowed);
            }
            else
            {
                RememberWindowedSize();
                Resolution display = Screen.currentResolution;
                Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
            }
        }

        /// <summary>
        /// 恢复为可读的默认窗口尺寸（1600×900，按当前显示器 90% 收敛）并切到窗口模式。
        /// 用于兜底 Unity 记住的过小/超出屏幕窗口，或需要手动还原窗口大小时调用；编辑器内为空操作。
        /// </summary>
        public void RestoreComfortableWindow()
        {
            if (Application.isEditor)
            {
                return;
            }

            Resolution display = Screen.currentResolution;
            int width = defaultWindowWidth;
            int height = defaultWindowHeight;
            if (display.width > 0 && display.height > 0)
            {
                width = Mathf.Min(width, Mathf.Max(640, Mathf.RoundToInt(display.width * 0.9f)));
                height = Mathf.Min(height, Mathf.Max(480, Mathf.RoundToInt(display.height * 0.9f)));
            }

            width = Mathf.Max(640, width);
            height = Mathf.Max(480, height);
            _windowedWidth = width;
            _windowedHeight = height;
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
        }

        private void RememberWindowedSize()
        {
            // 只记住「可读的窗口尺寸」：过小窗口（如测试残留的 960×540）不覆盖默认 1600×900
            if (Screen.fullScreenMode == FullScreenMode.Windowed
                && Screen.width >= minComfortableWidth
                && Screen.height >= minComfortableHeight)
            {
                _windowedWidth = Screen.width;
                _windowedHeight = Screen.height;
            }
        }
    }
}
