using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;
using UndeadSurvivor.Economy;
using UndeadSurvivor.Experience;
using UndeadSurvivor.UI;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段七 PlayMode UI 集成测试：加载真实 Game 场景（附加加载，TearDown 卸载），验证
    /// 1. UIManager 按 GameState 切换面板显隐；暂停/继续、休整商店按钮→商店面板（商品行动态生成）→关闭、升级三张卡片→点击选择恢复、宝箱/结束面板；
    /// 2. HUD 从真实数据源刷新（金币变化、受伤、武器弹药、波次文本）。
    /// </summary>
    public class StageSevenUiTests
    {
        private bool _loaded;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_loaded)
            {
                Scene scene = SceneManager.GetSceneByName(SceneNames.Game);
                if (scene.IsValid() && scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }

                _loaded = false;
                yield return null;
            }

            if (SceneManager.GetActiveScene().name == SceneNames.Game)
            {
                Scene fallback = SceneManager.CreateScene("UiTestFallback");
                SceneManager.SetActiveScene(fallback);
            }

            Time.timeScale = 1f;
        }

        private IEnumerator LoadGameScene()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(SceneNames.Game, LoadSceneMode.Additive);
            Assert.IsNotNull(load, "Game 场景应已加入 Build Settings");
            while (!load.isDone)
            {
                yield return null;
            }

            Scene gameScene = SceneManager.GetSceneByName(SceneNames.Game);
            SceneManager.SetActiveScene(gameScene);
            _loaded = true;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Panels_FollowGameState_AndButtonsDriveFlow()
        {
            yield return LoadGameScene();

            GameManager gameManager = GameManager.Instance;
            Assert.IsNotNull(gameManager);
            var uiManager = GameObject.Find("UIManager").GetComponent<UIManager>();
            Assert.IsNotNull(uiManager);

            // 初始 Playing：只有 HUD 可见，所有弹窗隐藏
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.IsTrue(uiManager.Hud.gameObject.activeInHierarchy);
            Assert.IsFalse(uiManager.PausePanelRoot.activeSelf);
            Assert.IsFalse(uiManager.ShopPanelRoot.activeSelf);
            Assert.IsFalse(uiManager.LevelUpPanelRoot.activeSelf);
            Assert.IsFalse(uiManager.TreasurePanelRoot.activeSelf);
            Assert.IsFalse(uiManager.GameOverPanelRoot.activeSelf);

            // 暂停：面板显示、时间静止；点击「继续游戏」恢复
            Assert.IsTrue(gameManager.RequestState(GameState.Paused));
            Assert.IsTrue(uiManager.PausePanelRoot.activeSelf);
            Assert.AreEqual(0f, Time.timeScale);

            Button resumeButton = uiManager.PausePanelRoot.transform.Find("Card/ResumeButton").GetComponent<Button>();
            Assert.IsNotNull(resumeButton);
            resumeButton.onClick.Invoke();
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.IsFalse(uiManager.PausePanelRoot.activeSelf);
            Assert.AreEqual(1f, Time.timeScale);

            // 休整：HUD 商店按钮显现；点击打开商店 → 面板显示并按目录生成 6 行商品（含治疗药箱）
            Assert.IsTrue(gameManager.RequestState(GameState.Resting));
            Transform shopButtonTransform = uiManager.Hud.transform.Find("ShopButton");
            Assert.IsNotNull(shopButtonTransform);
            Assert.IsTrue(shopButtonTransform.gameObject.activeSelf, "休整期应显示商店按钮");

            shopButtonTransform.GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(GameState.Shopping, gameManager.CurrentState);
            Assert.IsTrue(uiManager.ShopPanelRoot.activeSelf);

            var shopPanel = uiManager.ShopPanelRoot.GetComponent<ShopPanel>();
            Assert.AreEqual(6, shopPanel.RowCount, "商店面板应按 ShopCatalog 生成 6 行商品");

            // 关闭商店 → 回到休整、商店按钮仍显示
            Button closeButton = uiManager.ShopPanelRoot.transform.Find("Card/CloseButton").GetComponent<Button>();
            Assert.IsNotNull(closeButton);
            closeButton.onClick.Invoke();
            Assert.AreEqual(GameState.Resting, gameManager.CurrentState);
            Assert.IsFalse(uiManager.ShopPanelRoot.activeSelf);
            Assert.IsTrue(shopButtonTransform.gameObject.activeSelf, "回到休整仍应显示商店按钮");

            Assert.IsTrue(gameManager.RequestState(GameState.Playing));
            Assert.IsFalse(shopButtonTransform.gameObject.activeSelf, "非休整期商店按钮应隐藏");

            // 升级：真实经验升级触发 UpgradeManager → 暂停 + 3 张卡片；点击卡片后应用并恢复
            var experience = GameObject.Find("Player").GetComponent<ExperienceManager>();
            experience.AddExperience(ExperienceThreshold(experience));
            Assert.AreEqual(GameState.LevelUp, gameManager.CurrentState);
            Assert.IsTrue(uiManager.LevelUpPanelRoot.activeSelf);
            Assert.AreEqual(0f, Time.timeScale);

            Transform cardContainer = uiManager.LevelUpPanelRoot.transform.Find("Card/CardContainer");
            Assert.IsNotNull(cardContainer);
            Assert.AreEqual(3, cardContainer.childCount, "升级面板应显示 3 张增幅卡");

            Button firstCard = cardContainer.GetChild(0).GetComponent<Button>();
            Assert.IsNotNull(firstCard);
            firstCard.onClick.Invoke();
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.IsFalse(uiManager.LevelUpPanelRoot.activeSelf, "选择增幅后应关闭升级面板");
            Assert.AreEqual(1f, Time.timeScale);

            // 宝箱界面状态切换（只验证显隐，奖励逻辑已由阶段六测试覆盖）
            Assert.IsTrue(gameManager.RequestState(GameState.Treasure));
            Assert.IsTrue(uiManager.TreasurePanelRoot.activeSelf);
            Assert.IsTrue(gameManager.RequestState(GameState.Playing));
            Assert.IsFalse(uiManager.TreasurePanelRoot.activeSelf);

            // 游戏结束：面板显示、结算文本含当前波次、重开/主菜单按钮存在
            Assert.IsTrue(gameManager.RequestState(GameState.GameOver));
            Assert.IsTrue(uiManager.GameOverPanelRoot.activeSelf);
            Assert.AreEqual(0f, Time.timeScale);
            Text summaryText = uiManager.GameOverPanelRoot.transform.Find("Card/SummaryText").GetComponent<Text>();
            Assert.IsNotNull(summaryText);
            Assert.IsTrue(summaryText.text.Contains("第"), $"结算文本应包含波次：{summaryText.text}");
            Assert.IsNotNull(uiManager.GameOverPanelRoot.transform.Find("Card/RestartButton"));
            Assert.IsNotNull(uiManager.GameOverPanelRoot.transform.Find("Card/MainMenuButton"));

            yield return null;
        }

        private static int ExperienceThreshold(ExperienceManager experience)
        {
            return Mathf.Max(1, experience.ExperienceToNextLevel - experience.CurrentExperience);
        }

        [UnityTest]
        public IEnumerator Hud_RefreshesFromRealDataSources()
        {
            yield return LoadGameScene();

            GameObject player = GameObject.Find("Player");
            Assert.IsNotNull(player);

            Text coinsText = GameObject.Find("CoinsText").GetComponent<Text>();
            Text hpText = GameObject.Find("HpText").GetComponent<Text>();
            Text weaponText = GameObject.Find("WeaponText").GetComponent<Text>();
            Text waveText = GameObject.Find("WaveText").GetComponent<Text>();

            Assert.IsTrue(coinsText.text.Contains("40"), $"初始金币应显示 40：{coinsText.text}");
            Assert.IsTrue(hpText.text.Contains("100/100"), $"初始生命应显示 100/100：{hpText.text}");
            Assert.IsTrue(weaponText.text.Contains("Pistol"), $"初始武器应显示 Pistol：{weaponText.text}");
            Assert.IsTrue(weaponText.text.Contains("10/10"), $"初始弹匣应显示 10/10：{weaponText.text}");
            Assert.IsTrue(weaponText.text.Contains("80"), $"初始备弹应显示 80：{weaponText.text}");

            // 金币事件驱动
            var wallet = player.GetComponent<Wallet>();
            wallet.Add(25);
            yield return null;
            Assert.IsTrue(coinsText.text.Contains("65"), $"金币增加后 HUD 应刷新：{coinsText.text}");

            // 生命事件驱动
            var health = player.GetComponent<CharacterHealth>();
            health.TakeDamage(30);
            yield return null;
            Assert.IsTrue(hpText.text.Contains("70/100"), $"受伤后生命文本应刷新：{hpText.text}");

            // 波次文本轮询：等待首波延迟结束出现第 1 波与剩余敌人
            yield return new WaitForSeconds(1.3f);
            Assert.IsTrue(waveText.text.Contains("第 1 波"), $"首波开始后 HUD 应显示波次：{waveText.text}");
            Assert.IsTrue(waveText.text.Contains("剩余敌人"), $"战斗中 HUD 应显示剩余敌人数：{waveText.text}");
            Assert.IsFalse(waveText.text.Contains("准备迎战"), "波次已开始，不应停留在准备文本");
        }
    }
}
