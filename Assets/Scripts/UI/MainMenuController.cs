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
        [SerializeField] private Button startButton;
        [SerializeField] private Button quitButton;

        private void Awake()
        {
            // 从暂停/结束状态返回主菜单时 timeScale 可能为 0，主菜单必须保证时间正常
            Time.timeScale = 1f;

            if (startButton != null)
            {
                startButton.onClick.AddListener(HandleStartClicked);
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

            if (quitButton != null)
            {
                quitButton.onClick.RemoveListener(HandleQuitClicked);
            }
        }

        private void HandleStartClicked()
        {
            AudioManager.PlaySfx(SfxId.UiClick);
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
