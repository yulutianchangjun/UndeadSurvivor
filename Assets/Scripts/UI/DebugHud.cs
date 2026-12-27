using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 【阶段二临时调试 HUD】用 OnGUI 直接绘制当前状态、生命值与按键提示。
    /// 为什么临时存在：阶段二还没有正式 HUD（阶段七实现 UGUI 面板），但需要肉眼确认状态机与暂停/死亡流程。
    /// OnGUI 不受 Time.timeScale 影响，暂停时仍可显示；阶段七接入正式 UI 后应删除本组件。
    /// </summary>
    [DisallowMultipleComponent]
    public class DebugHud : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private CharacterHealth playerHealth;

        private GUIStyle _labelStyle;
        private GUIStyle _bannerStyle;

        private void OnGUI()
        {
            if (gameManager == null)
            {
                return;
            }

            EnsureStyles();

            float lineHeight = _labelStyle.fontSize + 10f;
            float x = 20f;
            float y = 16f;
            float boxWidth = 560f;
            float boxHeight = lineHeight * 4f + 20f;

            // 半透明底，避免白字看不清
            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(x - 10f, y - 8f, boxWidth, boxHeight), Texture2D.whiteTexture);
            GUI.color = previousColor;

            GUI.Label(new Rect(x, y, boxWidth, lineHeight), $"GameState: {gameManager.CurrentState}", _labelStyle);
            y += lineHeight;

            if (playerHealth != null)
            {
                GUI.Label(new Rect(x, y, boxWidth, lineHeight),
                    $"HP: {playerHealth.CurrentHealth}/{playerHealth.MaxHealth}", _labelStyle);
            }

            y += lineHeight;
            GUI.Label(new Rect(x, y, boxWidth * 2f, lineHeight),
                "WASD/方向键 移动 | Esc 暂停/继续 | H 受伤 -10 | K 致死", _labelStyle);

            if (gameManager.CurrentState == GameState.Paused)
            {
                DrawBanner("已暂停 — 按 Esc 继续");
            }
            else if (gameManager.CurrentState == GameState.GameOver)
            {
                DrawBanner("游戏结束 — R 重新开始 / M 返回主菜单");

                // 阶段二临时入口：正式按钮在阶段七的 GameOverPanel 中实现
                if (Input.GetKeyDown(KeyCode.R))
                {
                    gameManager.RestartGame();
                }
                else if (Input.GetKeyDown(KeyCode.M))
                {
                    gameManager.ReturnToMainMenu();
                }
            }
        }

        private void DrawBanner(string message)
        {
            float width = 760f;
            float height = 90f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previousColor;

            GUI.Label(rect, message, _bannerStyle);
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null)
            {
                return;
            }

            int baseSize = Mathf.Max(16, Screen.height / 42);

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize,
                alignment = TextAnchor.MiddleLeft
            };
            _labelStyle.normal.textColor = Color.white;

            _bannerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = baseSize + 12,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            _bannerStyle.normal.textColor = Color.white;
        }
    }
}
