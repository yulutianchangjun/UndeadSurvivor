using UnityEngine;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 暂停面板：继续游戏 / 返回主菜单。
    /// 显隐由 UIManager 按 GameState.Paused 控制；按钮只调用 GameManager 的流程方法。
    /// </summary>
    [DisallowMultipleComponent]
    public class PausePanel : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button mainMenuButton;

        private void Awake()
        {
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResumeClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
        }

        private void OnDestroy()
        {
            if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResumeClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
        }

        private void HandleResumeClicked()
        {
            if (gameManager != null && gameManager.CurrentState == GameState.Paused)
            {
                AudioManager.PlaySfx(SfxId.UiClick);
                gameManager.RequestState(GameState.Playing);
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
