using UnityEngine;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// UI 总协调器（每个 Game 场景一个）：
    /// 1. 监听 GameManager.OnGameStateChanged，按全局状态显隐各面板（Playing/Resting 仅 HUD；Paused/LevelUp/Shopping/Treasure/GameOver 对应面板）；
    /// 2. 提供底部提示条（Toast）统一展示购买结果、宝箱领取结果与新波次提示；使用 unscaledTime，暂停期间仍能正常显示与消失；
    /// 3. 处理商店快捷键（休整期 B 打开商店、Shopping 时 B 关闭），只调用 GameManager.RequestState；
    /// 4. 不直接修改任何玩法数据（血量/金币/武器/波次都只读或交由面板订阅各自事件）。
    /// 各面板的数据刷新由面板自身订阅对应 Manager 事件完成，UIManager 不介入业务细节。
    /// </summary>
    [DisallowMultipleComponent]
    public class UIManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private HudView hud;
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private ModeProgressionManager modeProgression;

        [Header("Panels")]
        [SerializeField] private GameObject levelUpPanel;
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private GameObject treasurePanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject gameOverPanel;

        [Header("Toast")]
        [SerializeField] private Text toastText;
        [SerializeField] private Color toastInfoColor = Color.white;
        [SerializeField] private Color toastSuccessColor = new Color(0.78f, 1f, 0.82f, 1f);
        [SerializeField] private Color toastFailureColor = new Color(1f, 0.58f, 0.54f, 1f);
        [SerializeField, Min(0.2f)] private float toastDuration = 2.5f;

        [Header("Shortcuts")]
        [SerializeField] private KeyCode shopKey = KeyCode.B;

        private enum ToastKind
        {
            Info,
            Success,
            Failure
        }

        private float _toastUntil = -1f;

        /// <summary>HUD 视图（测试/查询用）。</summary>
        public HudView Hud => hud;

        /// <summary>升级面板根对象（测试/查询用）。</summary>
        public GameObject LevelUpPanelRoot => levelUpPanel;

        /// <summary>商店面板根对象（测试/查询用）。</summary>
        public GameObject ShopPanelRoot => shopPanel;

        /// <summary>宝箱奖励面板根对象（测试/查询用）。</summary>
        public GameObject TreasurePanelRoot => treasurePanel;

        /// <summary>暂停面板根对象（测试/查询用）。</summary>
        public GameObject PausePanelRoot => pausePanel;

        /// <summary>游戏结束面板根对象（测试/查询用）。</summary>
        public GameObject GameOverPanelRoot => gameOverPanel;

        /// <summary>底部提示条文本（测试/查询用）。</summary>
        public Text ToastText => toastText;

        private void OnEnable()
        {
            if (gameManager != null) gameManager.OnGameStateChanged += HandleGameStateChanged;
            if (shopManager != null) shopManager.OnPurchaseCompleted += HandlePurchaseCompleted;
            if (waveManager != null) waveManager.OnWaveStarted += HandleWaveStarted;
            if (modeProgression != null) modeProgression.OnWaveRecovered += HandleWaveRecovered;
        }

        private void OnDisable()
        {
            if (gameManager != null) gameManager.OnGameStateChanged -= HandleGameStateChanged;
            if (shopManager != null) shopManager.OnPurchaseCompleted -= HandlePurchaseCompleted;
            if (waveManager != null) waveManager.OnWaveStarted -= HandleWaveStarted;
            if (modeProgression != null) modeProgression.OnWaveRecovered -= HandleWaveRecovered;
        }

        private void Start()
        {
            ApplyState(gameManager != null ? gameManager.CurrentState : GameState.Playing);
            HideToast();
        }

        private void Update()
        {
            // 商店快捷键：只做状态切换意图，业务合法性由 GameManager 校验
            if (gameManager != null && Input.GetKeyDown(shopKey))
            {
                if (gameManager.CurrentState == GameState.Resting)
                {
                    AudioManager.PlaySfx(SfxId.UiClick);
                    gameManager.RequestState(GameState.Shopping);
                }
                else if (gameManager.CurrentState == GameState.Shopping)
                {
                    AudioManager.PlaySfx(SfxId.UiClick);
                    gameManager.RequestState(GameState.Resting);
                }
            }

            // 提示条按 unscaledTime 计时（暂停时也能消失）
            if (toastText != null && toastText.gameObject.activeSelf && Time.unscaledTime >= _toastUntil)
            {
                HideToast();
            }
        }

        /// <summary>按全局状态切换面板显隐（只在状态变化/初始化时调用）。</summary>
        public void ApplyState(GameState state)
        {
            SetPanelActive(levelUpPanel, state == GameState.LevelUp);
            SetPanelActive(shopPanel, state == GameState.Shopping);
            SetPanelActive(treasurePanel, state == GameState.Treasure);
            SetPanelActive(pausePanel, state == GameState.Paused);
            // 胜利与失败共用结算面板（GameOverPanel 根据当前 GameState 切换标题/文案）
            SetPanelActive(gameOverPanel, state == GameState.GameOver || state == GameState.Victory);

            if (hud != null)
            {
                hud.SetShopButtonVisible(state == GameState.Resting);
            }
        }

        private void HandleGameStateChanged(GameState previousState, GameState currentState)
        {
            ApplyState(currentState);
        }

        private void HandlePurchaseCompleted(ShopItemDefinition item, PurchaseResult result)
        {
            // 宝箱免费领取复用同一条广播（ClaimFree 内部触发 OnPurchaseCompleted）：
            // 通过当前是否处于 Treasure 状态区分，统一在这里提示，避免与 OnRewardClaimed 重复弹两次。
            string prefix = gameManager != null && gameManager.CurrentState == GameState.Treasure ? "宝箱奖励：" : string.Empty;
            ShowToast(prefix + result.Message, result.Success ? ToastKind.Success : ToastKind.Failure);
        }

        private void HandleWaveStarted(int wave)
        {
            ShowToast($"第 {wave} 波来袭！", ToastKind.Info);
        }

        private void HandleWaveRecovered(int wave, int healed, bool endlessGrowth)
        {
            string message = healed > 0
                ? $"第 {wave} 波清空！回复 {healed} 点生命"
                : $"第 {wave} 波清空！";
            if (endlessGrowth)
            {
                message += " · 无尽成长 +1 层";
            }

            ShowToast(message, ToastKind.Success);
        }

        private void ShowToast(string message, ToastKind kind)
        {
            if (toastText == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            toastText.text = message;
            switch (kind)
            {
                case ToastKind.Success:
                    toastText.color = toastSuccessColor;
                    break;
                case ToastKind.Failure:
                    toastText.color = toastFailureColor;
                    break;
                default:
                    toastText.color = toastInfoColor;
                    break;
            }

            toastText.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + toastDuration;
        }

        private void HideToast()
        {
            if (toastText != null && toastText.gameObject.activeSelf)
            {
                toastText.gameObject.SetActive(false);
            }
        }

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null && panel.activeSelf != active)
            {
                panel.SetActive(active);
            }
        }
    }
}
