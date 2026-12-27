using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Pooling;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Treasure;
using UndeadSurvivor.UI;
using UndeadSurvivor.Upgrades;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Utilities
{
    /// <summary>
    /// Release 独立冒烟自检：仅当命令行带 -smokeTest 时由 RuntimeInitializeOnLoadMethod 创建，正常游玩零影响。
    /// 用途：在没有 Unity 编辑器的环境中运行构建产物（.exe），自动验证发布包是否可用：
    /// 主菜单启动、切换到 Game 场景、玩家/敌人资源与 Animator、SO 数据（武器/商店/敌人定义）、对象池与首波刷怪、
    /// 暂停/恢复、升级三选一、商店购买、宝箱免费领取与奖励面板、玩家死亡进入 GameOver、
    /// 音效系统（AudioLibrary 20 条映射、AudioManager 播放、GameSfxListener 事件驱动）与窗口/Canvas 自适应配置。
    /// 结果逐条写入 -smokeReport 指定的文件；全部通过退出码 0，否则 1（同时输出日志便于排查）。
    /// 用法：UndeadSurvivor.exe -smokeTest -smokeReport "Build/Release/smoke_report.txt" -logFile "Build/Release/player.log"
    /// 说明：本工程未实现存档，因此存档验证项不在自检范围内（报告头部会注明）。
    /// </summary>
    [DisallowMultipleComponent]
    public class ReleaseSmokeRunner : MonoBehaviour
    {
        private const string SmokeArg = "-smokeTest";
        private const string ReportArg = "-smokeReport";
        private const float TimeoutSeconds = 45f;

        private readonly List<string> _lines = new List<string>();
        private string _reportPath;
        private int _passed;
        private int _failed;
        private bool _finished;
        private float _deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, SmokeArg) < 0)
            {
                return;
            }

            var go = new GameObject("ReleaseSmokeRunner");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<ReleaseSmokeRunner>();
            runner._reportPath = ReadArg(args, ReportArg);
            if (string.IsNullOrEmpty(runner._reportPath))
            {
                runner._reportPath = Path.Combine(Application.persistentDataPath, "smoke_report.txt");
            }

            runner.Begin();
        }

        private static string ReadArg(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private void Begin()
        {
            _deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            StartCoroutine(RunChecks());
        }

        private void Update()
        {
            // 看门狗：即使检查协程因空引用等异常中断，也能写出报告并以失败退出，避免进程挂起
            if (!_finished && Time.realtimeSinceStartup > _deadline)
            {
                Check(false, $"自检超时（超过 {TimeoutSeconds:0} 秒，可能中途异常）");
                Finish(1);
            }
        }

        private IEnumerator RunChecks()
        {
            _lines.Add($"ReleaseSmoke  release={Application.version}  unity={Application.unityVersion}  os={SystemInfo.operatingSystem}");
            _lines.Add("说明：本工程未实现存档，存档验证项为 N/A；音频、窗口自适应与其余流程逐项自动校验。");

            Check(!Application.isEditor, "运行环境为独立构建（非 Unity 编辑器）");

            // ---- 1. 启动场景：MainMenu ----
            Check(SceneManager.GetActiveScene().name == SceneNames.MainMenu, "启动场景为 MainMenu");
            yield return null;
            yield return null;

            Check(UnityEngine.Object.FindObjectOfType<MainMenuController>() != null, "主菜单 MainMenuController 存在");
            Image titleImage = FindComponent<Image>("TitleUndead");
            Check(titleImage != null && titleImage.sprite != null, "主菜单标题 Sprite 资源已加载");
            Button startButton = FindComponent<Button>("StartButton");
            Button quitButton = FindComponent<Button>("QuitButton");
            Button endlessButton = FindComponent<Button>("EndlessButton");
            Check(startButton != null && quitButton != null, "主菜单开始/退出按钮存在");
            Check(endlessButton != null, "主菜单无尽模式按钮存在（普通/无尽双模式入口）");
            AudioManager menuAudio = FindComponent<AudioManager>("AudioManager");
            Check(menuAudio != null && menuAudio.Library != null, "主菜单 AudioManager / AudioLibrary 就绪");
            Check(FindObjectOfType<WindowModeController>() != null, "主菜单 WindowModeController 就绪（F11 全屏切换）");
            Check(HasExpandCanvasScaler(), "主菜单 Canvas 自适应缩放（ScaleWithScreenSize + Expand 1920×1080）");

            // ---- 2. 加载 Game 场景 ----
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneNames.Game, LoadSceneMode.Single);
            Check(load != null, "Game 场景已加入构建");
            while (load != null && !load.isDone)
            {
                yield return null;
            }

            yield return null;
            yield return null;
            Check(SceneManager.GetActiveScene().name == SceneNames.Game, "成功切换到 Game 场景");

            GameManager gameManager = GameManager.Instance;
            Check(gameManager != null && gameManager.CurrentState == GameState.Playing, "GameManager 已启动且状态为 Playing");
            if (gameManager == null)
            {
                Finish(1);
                yield break;
            }

            Check(PoolManager.Instance != null && TreasureManager.Instance != null, "PoolManager / TreasureManager 场景实例就绪");
            Check(gameManager.CurrentMode == GameMode.Normal && !gameManager.IsEndlessMode, "本局模式 = 普通模式（GameSession 跨场景传递）");
            Check(FindObjectOfType<ModeProgressionManager>() != null, "ModeProgressionManager 就绪（每波回血 / 无尽成长）");

            // ---- 3.5 音效与窗口自适应 ----
            AudioManager audio = AudioManager.Instance;
            int gameAudioChecksBefore = audio != null ? audio.PlayedCount : 0;
            int expectedSfxCount = Enum.GetValues(typeof(SfxId)).Length - 1;
            Check(audio != null && audio.Library != null && audio.Library.Entries.Count == expectedSfxCount, $"AudioManager 与 AudioLibrary（{expectedSfxCount} 条音效映射）就绪");
            Check(FindObjectOfType<GameSfxListener>() != null, "GameSfxListener 已挂载（玩法事件→音效）");
            Check(FindObjectOfType<WindowModeController>() != null, "Game 场景 WindowModeController 就绪");
            Check(HasExpandCanvasScaler(), "Game Canvas 自适应缩放（ScaleWithScreenSize + Expand 1920×1080）");
            int mappedSfx = 0;
            if (audio != null && audio.Library != null)
            {
                foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
                {
                    if (id != SfxId.None && audio.Library.TryGet(id, out AudioClip clip, out _) && clip != null)
                    {
                        mappedSfx++;
                    }
                }
            }

            bool playOk = audio != null && audio.Play(SfxId.UiClick);
            Check(
                mappedSfx == expectedSfxCount && playOk && audio != null && audio.PlayedCount == gameAudioChecksBefore + 1 && audio.LastPlayedSfx == SfxId.UiClick,
                $"{expectedSfxCount} 种音效片段全部可解析并成功播放（AudioClip 未在构建中丢失）");

            // ---- 3. 玩家组件、资源与 SO 数据 ----
            GameObject player = GameObject.Find("Player");
            Check(player != null, "Player 对象存在");
            if (player == null)
            {
                Finish(1);
                yield break;
            }

            CharacterHealth health = player.GetComponent<CharacterHealth>();
            Check(health != null && health.MaxHealth == 100 && health.CurrentHealth == 100, "玩家生命初始化 100/100");
            SpriteRenderer playerRenderer = player.GetComponent<SpriteRenderer>();
            Check(playerRenderer != null && playerRenderer.sprite != null && playerRenderer.sharedMaterial != null, "玩家精灵与 URP 材质已加载");
            Animator playerAnimator = player.GetComponent<Animator>();
            Check(playerAnimator != null && playerAnimator.runtimeAnimatorController != null && playerAnimator.runtimeAnimatorController.animationClips.Length > 0, "玩家 Animator 与动画片段已加载");

            WeaponInventory inventory = player.GetComponent<WeaponInventory>();
            Check(
                inventory != null && inventory.ActiveWeapon != null &&
                inventory.ActiveWeapon.Definition.Id == "pistol" &&
                inventory.ActiveWeapon.AmmoInMagazine == 10 && inventory.ActiveWeapon.ReserveAmmo == 80,
                "武器配置（WeaponDefinition SO）加载：Pistol 10 发 / 备弹 80");
            Check(
                player.GetComponent<PlayerDash>() != null &&
                player.GetComponent<MeleeController>() != null &&
                player.GetComponent<WeaponVisual>() != null,
                "玩家冲刺闪避 / 近战 / 手持武器贴图组件就绪");
            Wallet wallet = player.GetComponent<Wallet>();
            ExperienceManager experience = player.GetComponent<ExperienceManager>();
            UpgradeManager upgradeManager = player.GetComponent<UpgradeManager>();
            Check(wallet != null && experience != null && upgradeManager != null, "玩家经济/经验/增幅组件就绪");

            UIManager ui = FindComponent<UIManager>("UIManager");
            Check(ui != null && ui.Hud != null && ui.LevelUpPanelRoot != null && ui.ShopPanelRoot != null, "UIManager 与面板引用就绪");
            ShopManager shop = FindComponent<ShopManager>("ShopManager");
            Check(shop != null && shop.Items.Count == 6, "商店目录（ShopCatalog SO）加载 6 件商品");
            bool hasHealItem = false;
            if (shop != null)
            {
                for (int i = 0; i < shop.Items.Count; i++)
                {
                    if (shop.Items[i] != null && shop.Items[i].Category == ShopItemCategory.Heal)
                    {
                        hasHealItem = true;
                        break;
                    }
                }
            }

            Check(hasHealItem, "商店含治疗商品（回血手段）");
            if (wallet == null || experience == null || upgradeManager == null || ui == null || shop == null)
            {
                Finish(1);
                yield break;
            }

            // ---- 4. 波次与对象池：等待首波敌人生成 ----
            WaveManager wave = FindComponent<WaveManager>("WaveManager");
            var spawnedEnemies = new List<EnemyController>();
            float waitStart = Time.realtimeSinceStartup;
            while (spawnedEnemies.Count == 0 && Time.realtimeSinceStartup - waitStart < 6f)
            {
                spawnedEnemies.Clear();
                spawnedEnemies.AddRange(UnityEngine.Object.FindObjectsOfType<EnemyController>());
                yield return null;
            }

            Check(spawnedEnemies.Count > 0, "首波敌人生成（波次系统 + 对象池 + 刷怪）");
            Check(wave != null && wave.CurrentWave == 1, "波次推进到第 1 波");
            Check(wave != null && !wave.IsEndlessMode && wave.FinalWave == 10, "普通模式终局波次 = 10（无尽模式不设上限）");
            Check(audio != null && audio.PlayedCount > gameAudioChecksBefore + 1, "玩法事件已驱动音效播放（首波 WaveStart 等）");
            if (spawnedEnemies.Count > 0)
            {
                EnemyController enemy = spawnedEnemies[0];
                SpriteRenderer enemyRenderer = enemy.GetComponent<SpriteRenderer>();
                Animator enemyAnimator = enemy.GetComponent<Animator>();
                CharacterHealth enemyHealth = enemy.GetComponent<CharacterHealth>();
                EnemyStats enemyStats = enemy.GetComponent<EnemyStats>();
                Check(enemyRenderer != null && enemyRenderer.sprite != null, "敌人精灵资源已加载");
                Check(enemyAnimator != null && enemyAnimator.runtimeAnimatorController != null, "敌人 Animator 已加载");
                Check(
                    enemyHealth != null && enemyStats != null && enemyHealth.CurrentHealth == 30 && enemyStats.MaxHealth == 30,
                    "敌人属性来自 EnemyDefinition（HP 30）");
            }

            SpriteRenderer[] activeRenderers = UnityEngine.Object.FindObjectsOfType<SpriteRenderer>();
            int missingSprites = 0;
            for (int i = 0; i < activeRenderers.Length; i++)
            {
                if (activeRenderers[i].sprite == null)
                {
                    missingSprites++;
                }
            }

            Check(activeRenderers.Length > 0 && missingSprites == 0, $"场景内 {activeRenderers.Length} 个 SpriteRenderer 均无丢失 Sprite");

            // ---- 5. 暂停 / 恢复 ----
            Check(gameManager.RequestState(GameState.Paused), "请求进入 Paused 成功");
            yield return null;
            Check(gameManager.CurrentState == GameState.Paused && Mathf.Approximately(Time.timeScale, 0f), "暂停：Paused 且 timeScale = 0");
            Check(gameManager.RequestState(GameState.Playing) && Mathf.Approximately(Time.timeScale, 1f), "恢复：回到 Playing 且 timeScale = 1");
            yield return null;

            // ---- 6. 升级三选一 ----
            int need = Mathf.Max(1, experience.ExperienceToNextLevel - experience.CurrentExperience);
            experience.AddExperience(need);
            yield return null;
            Check(gameManager.CurrentState == GameState.LevelUp && Mathf.Approximately(Time.timeScale, 0f), "升级：进入 LevelUp 并暂停");
            Check(upgradeManager.CurrentOffers.Count == 3, "升级：提供 3 个候选增幅");
            Check(ui.LevelUpPanelRoot.activeSelf, "升级：LevelUpPanel 显示");
            Transform cardContainer = ui.LevelUpPanelRoot.transform.Find("Card/CardContainer");
            Check(cardContainer != null && cardContainer.childCount == 3, "升级：实例化 3 张增幅卡");
            bool selected = upgradeManager.SelectUpgrade(0);
            yield return null;
            Check(selected && gameManager.CurrentState == GameState.Playing && upgradeManager.CurrentOffers.Count == 0 && !ui.LevelUpPanelRoot.activeSelf, "升级：选择后应用增幅、关闭面板并恢复 Playing");

            // ---- 7. 商店购买 ----
            int coinsBeforePurchase = wallet.Coins;
            ShopItemDefinition ammoItem = null;
            for (int i = 0; i < shop.Items.Count; i++)
            {
                ShopItemDefinition item = shop.Items[i];
                if (item != null && item.Category == ShopItemCategory.Ammo)
                {
                    ammoItem = item;
                    break;
                }
            }

            Check(ammoItem != null, "商店目录包含弹药商品");
            Check(gameManager.RequestState(GameState.Resting) && gameManager.RequestState(GameState.Shopping), "休整期可进入 Shopping");
            yield return null;
            ShopPanel shopPanel = ui.ShopPanelRoot.GetComponent<ShopPanel>();
            Check(ui.ShopPanelRoot.activeSelf && shopPanel != null && shopPanel.RowCount == 6, "商店面板显示并生成 6 行商品");
            PurchaseResult purchase = shop.TryPurchase(ammoItem);
            yield return null;
            Check(
                ammoItem != null && purchase.Success && wallet.Coins == coinsBeforePurchase - ammoItem.Price,
                $"购买弹药成功并扣款（金币 {coinsBeforePurchase} → {wallet.Coins}）");
            Check(gameManager.RequestState(GameState.Resting), "关闭商店回到 Resting");

            // ---- 8. 宝箱：免费领取与奖励面板 ----
            int coinsBeforeClaim = wallet.Coins;
            PurchaseResult freeClaim = shop.ClaimFree(ammoItem);
            yield return null;
            Check(freeClaim.Success && wallet.Coins == coinsBeforeClaim, "宝箱免费领取（ClaimFree）成功且不扣金币");
            Check(gameManager.RequestState(GameState.Treasure), "进入 Treasure 状态");
            yield return null;
            Check(ui.TreasurePanelRoot.activeSelf, "TreasurePanel 显示");
            Check(gameManager.RequestState(GameState.Resting) && !ui.TreasurePanelRoot.activeSelf, "离开 Treasure 回到 Resting 并隐藏面板");
            Check(gameManager.RequestState(GameState.Playing), "回到 Playing");

            // ---- 9. 玩家死亡 → GameOver ----
            yield return null;
            if (health != null)
            {
                health.TakeDamage(99999);
            }

            yield return null;
            yield return null;
            Check(gameManager.CurrentState == GameState.GameOver && Mathf.Approximately(Time.timeScale, 0f), "玩家死亡：进入 GameOver 且 timeScale = 0");
            Check(ui.GameOverPanelRoot.activeSelf, "GameOverPanel 显示");

            Finish(_failed == 0 ? 0 : 1);
        }

        private void Check(bool condition, string description)
        {
            if (condition)
            {
                _passed++;
                _lines.Add("[PASS] " + description);
            }
            else
            {
                _failed++;
                _lines.Add("[FAIL] " + description);
            }
        }

        private static T FindComponent<T>(string objectName) where T : Component
        {
            GameObject go = GameObject.Find(objectName);
            return go != null ? go.GetComponent<T>() : null;
        }

        /// <summary>当前场景画布应使用 ScaleWithScreenSize(1920×1080) + Expand（任意窗口比例下内容不被裁切）。</summary>
        private static bool HasExpandCanvasScaler()
        {
            CanvasScaler scaler = FindObjectOfType<CanvasScaler>();
            return scaler != null
                && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                && scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand
                && Mathf.Approximately(scaler.referenceResolution.x, 1920f)
                && Mathf.Approximately(scaler.referenceResolution.y, 1080f);
        }

        private void Finish(int exitCode)
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            _lines.Insert(0, $"ReleaseSmoke: {(_failed == 0 ? "PASSED" : "FAILED")}  passed={_passed} failed={_failed}");

            try
            {
                string directory = Path.GetDirectoryName(_reportPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllLines(_reportPath, _lines);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[ReleaseSmokeRunner] 写入自检报告失败：{exception}");
                exitCode = 1;
            }

            Debug.Log($"[ReleaseSmokeRunner] 结束，passed={_passed}, failed={_failed}, exitCode={exitCode}, report={_reportPath}");
            Application.Quit(exitCode);
        }
    }
}
