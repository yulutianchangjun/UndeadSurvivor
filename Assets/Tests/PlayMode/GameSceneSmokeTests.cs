using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Combat;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 场景冒烟测试：以附加方式加载 Game 场景，验证核心对象与引用装配完整。
    /// 为什么用 Additive 并在 TearDown 卸载：避免场景里的 GameManager / DropManager / PoolManager 等
    /// 单例与事件订阅残留到后续 PlayMode 测试中造成互相污染。
    /// </summary>
    public class GameSceneSmokeTests
    {
        [UnityTearDown]
        public IEnumerator UnloadGameScene()
        {
            Scene scene = SceneManager.GetSceneByName(SceneNames.Game);
            if (scene.IsValid() && scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
                yield return null;
            }

            if (SceneManager.GetActiveScene().name == SceneNames.Game)
            {
                Scene fallback = SceneManager.CreateScene("SmokeFallback");
                SceneManager.SetActiveScene(fallback);
            }

            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator GameScene_Loads_WithCoreObjectsWired()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneNames.Game, LoadSceneMode.Additive);
            Assert.IsNotNull(load, "Game 场景应已加入 Build Settings");
            while (!load.isDone)
            {
                yield return null;
            }

            Scene gameScene = SceneManager.GetSceneByName(SceneNames.Game);
            SceneManager.SetActiveScene(gameScene);
            yield return null;
            yield return null;

            Assert.IsNotNull(GameManager.Instance, "Game 场景应包含 GameManager");
            Assert.AreEqual(GameState.Playing, GameManager.Instance.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);

            GameObject player = GameObject.Find("Player");
            Assert.IsNotNull(player, "Game 场景应包含 Player");

            var health = player.GetComponent<CharacterHealth>();
            Assert.IsNotNull(health);
            Assert.AreEqual(100, health.CurrentHealth);

            var stateController = player.GetComponent<CharacterStateController>();
            Assert.IsNotNull(stateController);
            Assert.AreEqual(CharacterState.Idle, stateController.CurrentState);

            Assert.IsNotNull(player.GetComponent<PlayerInputReader>());
            Assert.IsNotNull(player.GetComponent<PlayerController>());
            Assert.IsNotNull(player.GetComponent<CharacterAnimation>());
            Assert.IsNotNull(player.GetComponent<Rigidbody2D>());
            Assert.IsNotNull(player.GetComponent<Animator>().runtimeAnimatorController);

            var renderer = player.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(renderer);
            Assert.IsNotNull(renderer.sprite, "玩家 Sprite 不能为空");
            Assert.IsNotNull(renderer.sharedMaterial, "玩家应使用 URP 2D 光照材质");

            // 地图与 2D 全局光
            Assert.IsNotNull(GameObject.Find("Ground"), "应存在 Tilemap 地面");
            Assert.IsNotNull(GameObject.Find("Global Light 2D"), "应存在 Global Light 2D");

            // 阶段三：武器组件、对象池与调试生成器
            var inventory = player.GetComponent<WeaponInventory>();
            Assert.IsNotNull(inventory, "玩家应挂有 WeaponInventory");
            Assert.AreEqual(1, inventory.Weapons.Count, "阶段五起玩家初始只带 1 把手枪，其余武器通过商店购买");
            Assert.IsNotNull(inventory.ActiveWeapon);
            Assert.AreEqual("pistol", inventory.ActiveWeapon.Definition.Id);
            Assert.IsNotNull(player.GetComponent<WeaponController>(), "玩家应挂有 WeaponController");
            Assert.IsNotNull(GameObject.Find("PoolManager"), "场景应包含 PoolManager");
            Assert.IsNotNull(UndeadSurvivor.Pooling.PoolManager.Instance, "PoolManager 应在 Awake 后可用");

            // 阶段七：正式 UGUI 就位，GameManager 不残留 Missing Script
            foreach (Component component in GameObject.Find("GameManager").GetComponents<Component>())
            {
                Assert.IsNotNull(component, "GameManager 上不应残留 Missing Script（旧调试 UI 应已移除）");
            }

            Assert.IsNotNull(GameObject.Find("UIManager"), "场景应包含 UIManager");
            Assert.IsNotNull(GameObject.Find("GameCanvas"), "场景应包含 GameCanvas");
            var uiManager = GameObject.Find("UIManager").GetComponent<UndeadSurvivor.UI.UIManager>();
            Assert.IsNotNull(uiManager.Hud, "UIManager 应绑定 HudView");
            Assert.IsNotNull(uiManager.LevelUpPanelRoot, "应存在升级面板");
            Assert.IsNotNull(uiManager.ShopPanelRoot, "应存在商店面板");
            Assert.IsNotNull(uiManager.TreasurePanelRoot, "应存在宝箱奖励面板");
            Assert.IsNotNull(uiManager.PausePanelRoot, "应存在暂停面板");
            Assert.IsNotNull(uiManager.GameOverPanelRoot, "应存在游戏结束面板");
            Assert.IsNotNull(uiManager.ToastText, "应存在提示条");

            // 阶段四：拾取组件与波次/生成/掉落管理器；临时刷怪器已移除
            Assert.IsNull(GameObject.Find("DevEnemySpawner"), "阶段四应移除临时刷怪器");
            Assert.IsNotNull(player.GetComponent<UndeadSurvivor.Economy.Wallet>(), "玩家应挂有 Wallet");
            Assert.IsNotNull(player.GetComponent<UndeadSurvivor.Experience.ExperienceManager>(), "玩家应挂有 ExperienceManager");
            Assert.IsNotNull(player.GetComponent<UndeadSurvivor.Drops.PlayerPickupCollector>(), "玩家应挂有 PlayerPickupCollector");
            Assert.IsNotNull(GameObject.Find("WaveManager"), "场景应包含 WaveManager");
            Assert.IsNotNull(GameObject.Find("SpawnManager"), "场景应包含 SpawnManager");
            Assert.IsNotNull(GameObject.Find("DropManager"), "场景应包含 DropManager");

            // 阶段五：属性/增幅/商店系统与临时交互层
            Assert.IsNotNull(player.GetComponent<UndeadSurvivor.Characters.CharacterStats>(), "玩家应挂有 CharacterStats");
            Assert.IsNotNull(player.GetComponent<UndeadSurvivor.Upgrades.UpgradeManager>(), "玩家应挂有 UpgradeManager");
            Assert.IsNotNull(GameObject.Find("ShopManager"), "场景应包含 ShopManager");
            // 阶段六：宝箱系统（正式界面由阶段七 UGUI 承载）
            Assert.IsNotNull(GameObject.Find("TreasureManager"), "场景应包含 TreasureManager");
            Assert.IsNull(GameObject.Find("DebugHud"), "旧调试 HUD 对象不应存在");

            // 阶段九：窗口自适应与音效系统
            var gameScaler = GameObject.Find("GameCanvas").GetComponent<UnityEngine.UI.CanvasScaler>();
            Assert.IsNotNull(gameScaler);
            Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize, gameScaler.uiScaleMode);
            Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand, gameScaler.screenMatchMode, "Canvas 应使用 Expand 模式自适应窗口比例");
            var audioManager = GameObject.Find("AudioManager").GetComponent<UndeadSurvivor.Audio.AudioManager>();
            Assert.IsNotNull(audioManager, "场景应包含 AudioManager");
            Assert.AreSame(audioManager, UndeadSurvivor.Audio.AudioManager.Instance);
            Assert.IsNotNull(audioManager.Library, "AudioManager 应引用 AudioLibrary");
            Assert.IsNotNull(GameObject.Find("GameSfxListener").GetComponent<UndeadSurvivor.Audio.GameSfxListener>(), "场景应包含 GameSfxListener");
            Assert.IsNotNull(GameObject.Find("GameManager").GetComponent<UndeadSurvivor.Utilities.WindowModeController>(), "GameManager 应挂有 WindowModeController");

            // 阶段二修复：预制体无法保存场景引用，PlayerController 应在运行时回退拿到 GameManager
            var playerController = player.GetComponent<PlayerController>();
            var gameManagerField = typeof(PlayerController).GetField("gameManager", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(gameManagerField);
            Assert.AreSame(GameManager.Instance, gameManagerField.GetValue(playerController), "PlayerController 应在运行时绑定场景 GameManager");

            // 武器控制器引用完整
            var weaponField = typeof(UndeadSurvivor.Combat.WeaponController).GetField("inventory", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(weaponField);
            Assert.AreSame(inventory, weaponField.GetValue(player.GetComponent<WeaponController>()));
        }
    }
}
