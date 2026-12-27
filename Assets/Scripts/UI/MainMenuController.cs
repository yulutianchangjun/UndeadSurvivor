using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 主菜单场景控制器：负责开始游戏与退出。
    /// 只做场景级流程，不涉及任何玩法；场景切换通过 SceneManager 加载 Game 场景。
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuController : MonoBehaviour
    {
        [Tooltip("普通模式入口按钮（有限波次，通关即胜利）。")]
        [SerializeField] private Button startButton;
        [Tooltip("无尽模式入口按钮（怪物与主角无限成长，增幅无叠加上限）。")]
        [SerializeField] private Button endlessButton;
        [SerializeField] private Button quitButton;

        private void Awake()
        {
            // 从暂停/结束状态返回主菜单时 timeScale 可能为 0，主菜单必须保证时间正常
            Time.timeScale = 1f;
            GameSession.SelectedMode = GameMode.Normal;

            if (startButton != null)
            {
                startButton.onClick.AddListener(HandleStartClicked);
            }

            if (endlessButton != null)
            {
                endlessButton.onClick.AddListener(HandleEndlessClicked);
            }

            if (quitButton != null)
            {
                quitButton.onClick.AddListener(HandleQuitClicked);
            }
        }

        private void OnDestroy()
        {
            if (startButton != null)
            {
                startButton.onClick.RemoveListener(HandleStartClicked);
            }

            if (endlessButton != null)
            {
                endlessButton.onClick.RemoveListener(HandleEndlessClicked);
            }

            if (quitButton != null)
            {
                quitButton.onClick.RemoveListener(HandleQuitClicked);
            }
        }

        /// <summary>普通模式：有限波次（由 WaveConfig.NormalModeFinalWave 决定）。</summary>
        private void HandleStartClicked()
        {
            AudioManager.PlaySfx(SfxId.UiClick);
            GameSession.SelectedMode = GameMode.Normal;
            SceneManager.LoadScene(SceneNames.Game);
        }

        /// <summary>无尽模式：怪物与主角无限成长，增幅无叠加上限。</summary>
        private void HandleEndlessClicked()
        {
            AudioManager.PlaySfx(SfxId.UiClick);
            GameSession.SelectedMode = GameMode.Endless;
            SceneManager.LoadScene(SceneNames.Game);
        }

        private void HandleQuitClicked()
        {
            AudioManager.PlaySfx(SfxId.UiClick);
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
