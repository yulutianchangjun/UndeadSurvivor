using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 【阶段四临时调试 HUD】用 OnGUI 直接绘制全局状态、生命、武器弹药、金币、等级经验与波次计数。
    /// 为什么临时存在：正式 UGUI HUD 在阶段七实现；本组件用于肉眼确认状态机、暂停、死亡、武器与波次流程。
    /// OnGUI 不受 Time.timeScale 影响，暂停时仍可显示；阶段七完成后应删除本组件。
    /// </summary>
    [DisallowMultipleComponent]
    public class DebugHud : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private CharacterHealth playerHealth;
        [SerializeField] private WeaponInventory weaponInventory;
        [SerializeField] private Wallet wallet;
        [SerializeField] private ExperienceManager experienceManager;
        [SerializeField] private WaveManager waveManager;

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
            const float boxWidth = 1180f;
            const int lineCount = 9;
            float boxHeight = lineHeight * lineCount + 20f;

            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(x - 10f, y - 8f, boxWidth, boxHeight), Texture2D.whiteTexture);
            GUI.color = previousColor;

            // 第 1 行：全局状态
            GUI.Label(new Rect(x, y, boxWidth, lineHeight), $"GameState: {gameManager.CurrentState}", _labelStyle);
            y += lineHeight;

            // 第 2 行：生命
            if (playerHealth != null)
            {
                GUI.Label(new Rect(x, y, boxWidth, lineHeight),
                    $"HP: {playerHealth.CurrentHealth}/{playerHealth.MaxHealth}", _labelStyle);
            }

            y += lineHeight;

            // 第 3 行：当前武器与弹药
            if (weaponInventory != null && weaponInventory.ActiveWeapon != null)
            {
                WeaponInstance active = weaponInventory.ActiveWeapon;
                string reloadState = active.IsReloading ? "  [换弹中]" : string.Empty;
                GUI.Label(new Rect(x, y, boxWidth, lineHeight),
                    $"Weapon ({weaponInventory.ActiveIndex + 1}/{weaponInventory.Weapons.Count}): {active.Definition.DisplayName}   Ammo: {active.AmmoInMagazine}/{active.Definition.MagazineSize}  Reserve: {active.ReserveAmmo}{reloadState}",
                    _labelStyle);
            }

            y += lineHeight;

            // 第 4 行：金币 + 等级/经验
            string coinText = wallet != null ? $"Coins: {wallet.Coins}" : "Coins: -";
            string expText = experienceManager != null
                ? $"Lv {experienceManager.Level}  Exp: {experienceManager.CurrentExperience}/{experienceManager.ExperienceToNextLevel}"
                : "Lv -";
            GUI.Label(new Rect(x, y, boxWidth, lineHeight), $"{coinText}    {expText}", _labelStyle);
            y += lineHeight;

            // 第 5 行：波次与三计数器
            if (waveManager != null)
            {
                string restText = waveManager.Phase == WavePhase.Resting
                    ? $"  Rest: {waveManager.RestTimeRemaining:F1}s"
                    : string.Empty;
                GUI.Label(new Rect(x, y, boxWidth, lineHeight),
                    $"Wave: {waveManager.CurrentWave}  Phase: {waveManager.Phase}  Remaining: {waveManager.RemainingEnemies}  (Alive {waveManager.AliveCount} + ToSpawn {waveManager.RemainingToSpawn} / Total {waveManager.TotalToSpawn}){restText}",
                    _labelStyle);
            }

            y += lineHeight;

            // 操作提示
            GUI.Label(new Rect(x, y, boxWidth * 2f, lineHeight),
                "WASD 移动 | 鼠标左键射击 | R 换弹 | Q/1-3 切枪 | Esc 暂停 | 靠近拾取金币/经验/弹药", _labelStyle);

            if (gameManager.CurrentState == GameState.Paused)
            {
                DrawBanner("已暂停 — 按 Esc 继续");
            }
            else if (gameManager.CurrentState == GameState.GameOver)
            {
                DrawBanner("游戏结束 — R 重新开始 / M 返回主菜单");

                // 阶段四临时入口：正式按钮在阶段七的 GameOverPanel 中实现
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
