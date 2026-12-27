using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 【阶段三临时调试 HUD】用 OnGUI 直接绘制当前状态、生命值、当前武器与按键提示。
    /// 为什么临时存在：正式 UGUI HUD 在阶段七实现；本组件用于肉眼确认状态机、暂停、死亡与武器弹药变化。
    /// OnGUI 不受 Time.timeScale 影响，暂停时仍可显示；阶段七完成后应删除本组件。
    /// </summary>
    [DisallowMultipleComponent]
    public class DebugHud : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private CharacterHealth playerHealth;
        [SerializeField] private WeaponInventory weaponInventory;

        private GUIStyle _labelStyle;
        private GUIStyle _bannerStyle;

        private void OnGUI()
        {
            if (gameManager == null)
            {
                return;
            }

            EnsureStyles();

            const float x = 20f;
            float y = 16f;
            float lineHeight = _labelStyle.fontSize + 10f;
            const float boxWidth = 980f;
            const int lineCount = 6;
            float boxHeight = lineHeight * lineCount + 20f;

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

            if (weaponInventory != null && weaponInventory.ActiveWeapon != null)
            {
                WeaponInstance active = weaponInventory.ActiveWeapon;
                string reloadState = active.IsReloading ? "  [换弹中]" : string.Empty;
                GUI.Label(new Rect(x, y, boxWidth, lineHeight),
                    $"Weapon ({weaponInventory.ActiveIndex + 1}/{weaponInventory.Weapons.Count}): {active.Definition.DisplayName}   Ammo: {active.AmmoInMagazine}/{active.Definition.MagazineSize}  Reserve: {active.ReserveAmmo}{reloadState}",
                    _labelStyle);
            }

            y += lineHeight;
            GUI.Label(new Rect(x, y, boxWidth * 2f, lineHeight),
                "WASD 移动 | 鼠标瞄准 左键射击 | R 换弹 | Q/1-3 切枪 | E 生成敌人 | Esc 暂停", _labelStyle);

            if (gameManager.CurrentState == GameState.Paused)
            {
                DrawBanner("已暂停 — 按 Esc 继续");
            }
            else if (gameManager.CurrentState == GameState.GameOver)
            {
                DrawBanner("游戏结束 — R 重新开始 / M 返回主菜单");

                // 阶段三临时入口：正式按钮在阶段七的 GameOverPanel 中实现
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
            const float width = 780f;
            const float height = 90f;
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

            int baseSize = Mathf.Max(16, Screen.height / 46);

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
