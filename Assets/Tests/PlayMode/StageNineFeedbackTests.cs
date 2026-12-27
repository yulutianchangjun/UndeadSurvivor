using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UndeadSurvivor.Audio;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;
using UndeadSurvivor.Shop;
using UndeadSurvivor.Upgrades;
using UndeadSurvivor.Utilities;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段九（体验优化）PlayMode 集成测试：加载真实场景（附加加载，TearDown 卸载）验证
    /// 1. AudioLibrary 覆盖全部 20 种 SfxId、AudioManager 可逐一播放并正确计数/尊重静音；
    /// 2. GameSfxListener 把真实玩法事件（受伤、开火、换弹、购买成功/失败、升级、敌人受击/死亡）映射为对应音效；
    /// 3. 两场景 Canvas 使用 ScaleWithScreenSize + Expand（窗口缩放/最大化自适应）、WindowModeController 就绪、
    ///    主相机带 AudioListener、主菜单与游戏场景各自挂有 AudioManager，主菜单底部提示为最终文案。
    /// </summary>
    public class StageNineFeedbackTests
    {
        private string _loadedScene;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            yield return UnloadCurrent();
            Time.timeScale = 1f;
        }

        private IEnumerator UnloadCurrent()
        {
            if (string.IsNullOrEmpty(_loadedScene))
            {
                yield break;
            }

            Scene scene = SceneManager.GetSceneByName(_loadedScene);
            if (scene.IsValid() && scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
                yield return null;
            }

            if (SceneManager.GetActiveScene().name == _loadedScene)
            {
                Scene fallback = SceneManager.CreateScene("FeedbackTestFallback");
                SceneManager.SetActiveScene(fallback);
            }

            _loadedScene = null;
        }

        private IEnumerator LoadScene(string sceneName)
        {
            yield return UnloadCurrent();

            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            Assert.IsNotNull(load, $"{sceneName} 场景应已加入 Build Settings");
            while (!load.isDone)
            {
                yield return null;
            }

            Scene scene = SceneManager.GetSceneByName(sceneName);
            SceneManager.SetActiveScene(scene);
            _loadedScene = sceneName;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator AudioManager_PlaysEveryConfiguredSfx_AndRespectsMute()
        {
            yield return LoadScene(SceneNames.Game);

            AudioManager audio = AudioManager.Instance;
            Assert.IsNotNull(audio, "Game 场景应存在 AudioManager 实例");
            Assert.IsNotNull(audio.Library, "AudioManager 应引用 AudioLibrary");
            int expectedSfx = Enum.GetValues(typeof(SfxId)).Length - 1;
            Assert.AreEqual(expectedSfx, audio.Library.Entries.Count, "音效库应包含全部 SfxId（除 None 外）的映射");

            int played = 0;
            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
            {
                if (id == SfxId.None)
                {
                    continue;
                }

                Assert.IsTrue(audio.Library.TryGet(id, out AudioClip clip, out float volume), $"音效 {id} 应已映射");
                Assert.IsNotNull(clip, $"音效 {id} 的 AudioClip 应已加载");
                Assert.Greater(volume, 0f, $"音效 {id} 的条目音量应大于 0");

                int before = audio.PlayedCount;
                Assert.IsTrue(audio.Play(id), $"音效 {id} 应可播放");
                Assert.AreEqual(before + 1, audio.PlayedCount, "每次成功播放应累计计数");
                Assert.AreEqual(id, audio.LastPlayedSfx);
                played++;
            }

            Assert.AreEqual(expectedSfx, played, "应覆盖全部音效");

            int countBeforeNone = audio.PlayedCount;
            Assert.IsFalse(audio.Play(SfxId.None), "None 不应触发播放");
            Assert.AreEqual(countBeforeNone, audio.PlayedCount);

            audio.IsMuted = true;
            Assert.IsFalse(audio.Play(SfxId.Coin), "静音时不应播放");
            Assert.AreEqual(countBeforeNone, audio.PlayedCount);
            audio.IsMuted = false;
            Assert.IsTrue(audio.Play(SfxId.Coin), "取消静音后应恢复播放");
            Assert.AreEqual(countBeforeNone + 1, audio.PlayedCount);
        }

        [UnityTest]
        public IEnumerator GameSfxListener_MapsRealGameplayEvents_ToExpectedSfx()
        {
            yield return LoadScene(SceneNames.Game);

            AudioManager audio = AudioManager.Instance;
            Assert.IsNotNull(audio);
            GameManager gameManager = GameManager.Instance;
            Assert.IsNotNull(gameManager);

            GameObject player = GameObject.Find("Player");
            Assert.IsNotNull(player);
            var health = player.GetComponent<CharacterHealth>();
            var experience = player.GetComponent<ExperienceManager>();
            var upgradeManager = player.GetComponent<UpgradeManager>();
            var weaponController = player.GetComponent<WeaponController>();
            var wallet = player.GetComponent<Wallet>();
            var shop = GameObject.Find("ShopManager").GetComponent<ShopManager>();

            // 1. 玩家受伤
            Assert.AreEqual(SfxId.None, audio.LastPlayedSfx);
            health.TakeDamage(1);
            Assert.AreEqual(SfxId.PlayerHurt, audio.LastPlayedSfx, "受伤应播放 PlayerHurt");
            health.Heal(1);

            // 2. 开火 / 开始换弹
            Assert.IsTrue(weaponController.TryFire(Vector2.right), "装备手枪时应可开火");
            Assert.AreEqual(SfxId.PistolShot, audio.LastPlayedSfx, "手枪开火应播放 PistolShot");
            Assert.IsTrue(weaponController.TryReload(), "弹匣未满且有备弹时应可换弹");
            Assert.AreEqual(SfxId.Reload, audio.LastPlayedSfx, "换弹应播放 Reload");

            // 3. 商店购买失败（金币不足）与成功
            ShopItemDefinition rifle = null;
            ShopItemDefinition ammo = null;
            foreach (ShopItemDefinition item in shop.Items)
            {
                if (item.Category == ShopItemCategory.Weapon && rifle == null)
                {
                    rifle = item;
                }
                else if (item.Category == ShopItemCategory.Ammo && ammo == null)
                {
                    ammo = item;
                }
            }

            Assert.IsNotNull(rifle, "商店应包含武器商品");
            Assert.IsNotNull(ammo, "商店应包含弹药商品");
            Assert.Greater(rifle.Price, wallet.Coins, "测试前提：初始金币不足以购买第一把武器");
            Assert.IsFalse(shop.TryPurchase(rifle).Success);
            Assert.AreEqual(SfxId.PurchaseFail, audio.LastPlayedSfx, "购买失败应播放 PurchaseFail");
            Assert.IsTrue(shop.TryPurchase(ammo).Success);
            Assert.AreEqual(SfxId.Purchase, audio.LastPlayedSfx, "购买成功应播放 Purchase");

            // 4. 升级（真实经验累积 → 进入 LevelUp）
            experience.AddExperience(Mathf.Max(1, experience.ExperienceToNextLevel - experience.CurrentExperience));
            Assert.AreEqual(GameState.LevelUp, gameManager.CurrentState);
            Assert.AreEqual(SfxId.LevelUp, audio.LastPlayedSfx, "升级应播放 LevelUp");
            Assert.IsTrue(upgradeManager.SelectUpgrade(0));
            yield return null;
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);

            // 5. 敌人受击 / 死亡：等首波第一只敌人生成（监听器通过 SpawnManager.OnEnemySpawned 订阅受击）
            EnemyHealth enemyHealth = null;
            float deadline = Time.realtimeSinceStartup + 4f;
            while (enemyHealth == null && Time.realtimeSinceStartup < deadline)
            {
                foreach (EnemyController enemy in UnityEngine.Object.FindObjectsOfType<EnemyController>())
                {
                    if (!enemy.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    enemyHealth = enemy.GetComponent<EnemyHealth>();
                    if (enemyHealth != null)
                    {
                        break;
                    }
                }

                if (enemyHealth == null)
                {
                    yield return null;
                }
            }

            Assert.IsNotNull(enemyHealth, "应等待到首波第一个敌人生成");
            enemyHealth.Health.TakeDamage(1);
            Assert.AreEqual(SfxId.HitEnemy, audio.LastPlayedSfx, "敌人受击应播放 HitEnemy");
            enemyHealth.Health.TakeDamage(9999);
            Assert.AreEqual(SfxId.EnemyDie, audio.LastPlayedSfx, "敌人死亡应播放 EnemyDie");
        }

        [UnityTest]
        public IEnumerator Scenes_UseExpandCanvas_WindowModeAndAudioWiring()
        {
            // ---- Game 场景 ----
            yield return LoadScene(SceneNames.Game);

            var gameScaler = GameObject.Find("GameCanvas").GetComponent<CanvasScaler>();
            Assert.IsNotNull(gameScaler);
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, gameScaler.uiScaleMode);
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, gameScaler.screenMatchMode, "窗口任意比例下虚拟画布不小于 1920×1080");
            Assert.AreEqual(new Vector2(1920f, 1080f), gameScaler.referenceResolution);

            var window = GameObject.Find("GameManager").GetComponent<WindowModeController>();
            Assert.IsNotNull(window, "Game 场景应挂有 WindowModeController");
            Assert.AreEqual(KeyCode.F11, window.ToggleKey);
            Assert.AreEqual(1600, window.WindowedWidth);
            Assert.AreEqual(900, window.WindowedHeight);

            Assert.IsNotNull(GameObject.Find("GameSfxListener"), "Game 场景应包含 GameSfxListener");
            Assert.IsNotNull(AudioManager.Instance, "Game 场景应包含 AudioManager");
            Assert.IsNotNull(AudioManager.Instance.Library);
            Assert.IsNotNull(Camera.main);
            Assert.IsNotNull(Camera.main.GetComponent<AudioListener>(), "Game 主相机应带 AudioListener");

            IconCheck.HudHintContainsF11(GameObject.Find("HintText"));

            // ---- MainMenu 场景 ----
            yield return LoadScene(SceneNames.MainMenu);

            var menuScaler = GameObject.Find("Canvas").GetComponent<CanvasScaler>();
            Assert.IsNotNull(menuScaler);
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, menuScaler.uiScaleMode);
            Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, menuScaler.screenMatchMode);
            Assert.AreEqual(new Vector2(1920f, 1080f), menuScaler.referenceResolution);

            Assert.IsNotNull(UnityEngine.Object.FindObjectOfType<WindowModeController>(), "主菜单应挂有 WindowModeController");
            var menuAudio = GameObject.Find("AudioManager").GetComponent<AudioManager>();
            Assert.IsNotNull(menuAudio, "主菜单应包含 AudioManager（按钮点击音效）");
            Assert.IsNotNull(menuAudio.Library);
            Assert.AreSame(menuAudio, AudioManager.Instance, "卸载 Game 后由主菜单 AudioManager 接管");
            Assert.IsTrue(menuAudio.Play(SfxId.UiClick));
            Assert.IsNotNull(Camera.main.GetComponent<AudioListener>(), "主菜单主相机应带 AudioListener");

            Text footer = GameObject.Find("Footer").GetComponent<Text>();
            Assert.IsNotNull(footer);
            Assert.IsTrue(footer.text.Contains("F11 全屏"), $"主菜单底部提示应包含 F11 操作说明：{footer.text}");
            Assert.IsFalse(footer.text.Contains("阶段二"), "不应残留阶段二旧文案");
        }

        /// <summary>小工具：HUD 提示文本检查（避免在测试里硬编码整段中文）。</summary>
        private static class IconCheck
        {
            public static void HudHintContainsF11(GameObject hintObject)
            {
                Assert.IsNotNull(hintObject, "HUD 应存在操作提示 HintText");
                Text hint = hintObject.GetComponent<Text>();
                Assert.IsNotNull(hint);
                Assert.IsTrue(hint.text.Contains("F11 全屏"), $"HUD 操作提示应包含 F11 全屏：{hint.text}");
            }
        }
    }
}
