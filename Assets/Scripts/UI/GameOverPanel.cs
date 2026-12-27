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
            summaryText.text = $"你坚持到了第 {wave} 波";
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
