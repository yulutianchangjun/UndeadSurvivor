using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 场景冒烟测试：验证 Game 场景能够加载，且核心对象与引用装配完整。
    /// 依赖 Build Settings 中已包含 Game 场景（Stage2Setup 已写入）。
    /// </summary>
    public class GameSceneSmokeTests
    {
        [UnityTest]
        public IEnumerator GameScene_Loads_WithCoreObjectsWired()
        {
            SceneManager.LoadScene(SceneNames.Game);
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
        }
    }
}
