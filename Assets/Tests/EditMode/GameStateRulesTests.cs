using NUnit.Framework;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Tests.EditMode
{
    /// <summary>
    /// GameStateRules 纯规则测试：不依赖场景与 MonoBehaviour，EditMode 即可验证。
    /// </summary>
    public class GameStateRulesTests
    {
        [TestCase(GameState.MainMenu, 1f)]
        [TestCase(GameState.Playing, 1f)]
        [TestCase(GameState.Resting, 1f)]
        [TestCase(GameState.Paused, 0f)]
        [TestCase(GameState.LevelUp, 0f)]
        [TestCase(GameState.Shopping, 0f)]
        [TestCase(GameState.GameOver, 0f)]
        [TestCase(GameState.Treasure, 0f)]
        public void TimeScaleFor_MatchesDesign(GameState state, float expected)
        {
            Assert.AreEqual(expected, GameStateRules.TimeScaleFor(state));
            Assert.AreEqual(expected > 0f, GameStateRules.AllowsTimeFlow(state));
        }

        [TestCase(GameState.MainMenu, false)]
        [TestCase(GameState.Playing, true)]
        [TestCase(GameState.Resting, true)]
        [TestCase(GameState.Paused, false)]
        [TestCase(GameState.LevelUp, false)]
        [TestCase(GameState.Shopping, false)]
        [TestCase(GameState.GameOver, false)]
        [TestCase(GameState.Treasure, false)]
        public void AllowsPlayerInput_MatchesDesign(GameState state, bool expected)
        {
            Assert.AreEqual(expected, GameStateRules.AllowsPlayerInput(state));
        }

        [TestCase(GameState.Playing, GameState.Paused, true)]
        [TestCase(GameState.Paused, GameState.Playing, true)]
        [TestCase(GameState.Playing, GameState.Resting, true)]
        [TestCase(GameState.Resting, GameState.Playing, true)]
        [TestCase(GameState.Resting, GameState.Shopping, true)]
        [TestCase(GameState.Shopping, GameState.Resting, true)]
        // 阶段五：休整期捡到经验升级可进入 LevelUp，选择完回到 Resting
        [TestCase(GameState.Resting, GameState.LevelUp, true)]
        [TestCase(GameState.LevelUp, GameState.Resting, true)]
        [TestCase(GameState.LevelUp, GameState.Shopping, false)]
        [TestCase(GameState.Playing, GameState.LevelUp, true)]
        // 阶段六：宝箱奖励界面可自 Playing/Resting 进入，并回到进入前的状态
        [TestCase(GameState.Playing, GameState.Treasure, true)]
        [TestCase(GameState.Resting, GameState.Treasure, true)]
        [TestCase(GameState.Treasure, GameState.Playing, true)]
        [TestCase(GameState.Treasure, GameState.Resting, true)]
        [TestCase(GameState.Treasure, GameState.Shopping, false)]
        [TestCase(GameState.Treasure, GameState.LevelUp, false)]
        [TestCase(GameState.Paused, GameState.Treasure, false)]
        [TestCase(GameState.LevelUp, GameState.Playing, true)]
        [TestCase(GameState.Playing, GameState.GameOver, true)]
        [TestCase(GameState.GameOver, GameState.Playing, true)]
        [TestCase(GameState.Paused, GameState.MainMenu, true)]
        [TestCase(GameState.MainMenu, GameState.Playing, true)]
        [TestCase(GameState.Playing, GameState.Playing, true)]
        // 非法转移
        [TestCase(GameState.MainMenu, GameState.GameOver, false)]
        [TestCase(GameState.Playing, GameState.Shopping, false)]
        [TestCase(GameState.Shopping, GameState.Playing, false)]
        [TestCase(GameState.Paused, GameState.Resting, false)]
        [TestCase(GameState.Resting, GameState.Paused, false)]
        [TestCase(GameState.LevelUp, GameState.GameOver, false)]
        [TestCase(GameState.GameOver, GameState.Paused, false)]
        public void CanTransition_MatchesDesign(GameState from, GameState to, bool expected)
        {
            Assert.AreEqual(expected, GameStateRules.CanTransition(from, to));
        }
    }
}
