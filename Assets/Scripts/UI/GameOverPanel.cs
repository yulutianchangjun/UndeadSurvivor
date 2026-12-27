using UnityEngine;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Core;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 游戏结束面板：展示坚持到的波次，提供「重新开始」与「返回主菜单」。
    /// 显隐由 UIManager 按 GameState.GameOver 控制；不直接改任何数据，仅调用 GameManager 流程方法。
    /// </summary>
    [DisallowMultipleComponent]
    public class GameOverPanel : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private WaveManager waveManager;
        [SerializeField] private Text titleText;
        [SerializeField] private Text summaryText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button mainMenuButton;

        private void Awake()
        {
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestartClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
        }

        private void OnDestroy()
        {
            if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestartClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
        }

        private void OnEnable()
        {
            Refresh();
        }

        /// <summary>按当前波次刷新结算文本。</summary>
        public void Refresh()
        {
            if (summaryText == null)
            {
                return;
            }

            int wave = waveManager != null ? Mathf.Max(1, waveManager.CurrentWave) : 1;
            bool victory = gameManager != null && gameManager.CurrentState == GameState.Victory;
            if (titleText != null)
            {
                titleText.text = victory ? "胜利！" : "游戏结束";
                titleText.color = victory
                    ? new Color(0.72f, 1f, 0.72f, 1f)
                    : new Color(1f, 0.75f, 0.7f, 1f);
            }

            summaryText.text = victory
                ? $"你成功守住了全部 {wave} 波！"
                : $"你坚持到了第 {wave} 波";
        }

        private void HandleRestartClicked()
        {
            if (gameManager != null)
            {
                AudioManager.PlaySfx(SfxId.UiClick);
                gameManager.RestartGame();
            }
        }

        private void HandleMainMenuClicked()
        {
            if (gameManager != null)
            {
                AudioManager.PlaySfx(SfxId.UiClick);
                gameManager.ReturnToMainMenu();
            }
        }
    }
}
