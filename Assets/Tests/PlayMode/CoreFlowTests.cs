using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Tests.PlayMode
{
    /// <summary>
    /// 阶段二核心流程 PlayMode 测试：GameManager 状态转移、CharacterHealth 伤害/死亡、CharacterStateController 状态机。
    /// 每个测试用代码创建最小对象，不依赖场景资源。
    /// </summary>
    public class CoreFlowTests
    {
        private GameObject _managerGo;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            if (_managerGo != null)
            {
                // 立即销毁以确保 GameManager.Instance 在本用例结束时清零，不污染后续用例
                Object.DestroyImmediate(_managerGo);
                _managerGo = null;
            }

            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------
        // GameManager
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator GameManager_RequestState_ValidTransition_UpdatesTimeScaleAndRaisesEvent()
        {
            _managerGo = new GameObject("TestGameManager");
            var gameManager = _managerGo.AddComponent<GameManager>();

            GameState previous = default;
            GameState current = default;
            int eventCount = 0;
            gameManager.OnGameStateChanged += (from, to) =>
            {
                previous = from;
                current = to;
                eventCount++;
            };

            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);

            Assert.IsTrue(gameManager.RequestState(GameState.Paused));
            Assert.AreEqual(GameState.Paused, gameManager.CurrentState);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(1, eventCount);
            Assert.AreEqual(GameState.Playing, previous);
            Assert.AreEqual(GameState.Paused, current);

            Assert.IsTrue(gameManager.RequestState(GameState.Playing));
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(2, eventCount);

            yield return null;
        }

        [UnityTest]
        public IEnumerator GameManager_RequestState_InvalidTransition_IsRejectedWithoutEvent()
        {
            _managerGo = new GameObject("TestGameManager");
            var gameManager = _managerGo.AddComponent<GameManager>();

            int eventCount = 0;
            gameManager.OnGameStateChanged += (_, _) => eventCount++;

            // Playing 不能直接进 Shopping（商店只在休整期从 Resting 进入）
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("非法状态转移"));
            Assert.IsFalse(gameManager.RequestState(GameState.Shopping));

            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.AreEqual(0, eventCount);
            Assert.AreEqual(1f, Time.timeScale);

            // 相同状态：视为成功但不广播
            Assert.IsTrue(gameManager.RequestState(GameState.Playing));
            Assert.AreEqual(0, eventCount);

            yield return null;
        }

        [UnityTest]
        public IEnumerator GameManager_TogglePause_OnlyTogglesBetweenPlayingAndPaused()
        {
            _managerGo = new GameObject("TestGameManager");
            var gameManager = _managerGo.AddComponent<GameManager>();

            gameManager.TogglePause();
            Assert.AreEqual(GameState.Paused, gameManager.CurrentState);
            Assert.AreEqual(0f, Time.timeScale);

            gameManager.TogglePause();
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);

            // Resting 下 TogglePause 不应改变状态
            Assert.IsTrue(gameManager.RequestState(GameState.Resting));
            gameManager.TogglePause();
            Assert.AreEqual(GameState.Resting, gameManager.CurrentState);

            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerDied_Event_EntersGameOverAndFreezesTime()
        {
            _managerGo = new GameObject("TestGameManager");
            var gameManager = _managerGo.AddComponent<GameManager>();

            GameEvents.RaisePlayerDied();

            Assert.AreEqual(GameState.GameOver, gameManager.CurrentState);
            Assert.AreEqual(0f, Time.timeScale);

            yield return null;
        }

        // ------------------------------------------------------------------
        // CharacterHealth
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator CharacterHealth_TakeDamage_Heal_Death_BehaveAsDesigned()
        {
            var go = new GameObject("TestHero");
            var health = go.AddComponent<CharacterHealth>();

            int lastCurrent = -1;
            int lastMax = -1;
            int damagedTotal = 0;
            int diedCount = 0;

            health.OnHealthChanged += (current, max) =>
            {
                lastCurrent = current;
                lastMax = max;
            };
            health.OnDamaged += amount => damagedTotal += amount;
            health.OnDied += () => diedCount++;

            Assert.AreEqual(100, health.CurrentHealth);
            Assert.AreEqual(100, health.MaxHealth);
            Assert.IsFalse(health.IsDead);

            // 普通伤害
            health.TakeDamage(30);
            Assert.AreEqual(70, health.CurrentHealth);
            Assert.AreEqual(70, lastCurrent);
            Assert.AreEqual(100, lastMax);
            Assert.AreEqual(30, damagedTotal);

            // 治疗不超过上限
            health.Heal(50);
            Assert.AreEqual(100, health.CurrentHealth);
            Assert.AreEqual(100, lastCurrent);

            // 0 / 负数伤害忽略
            health.TakeDamage(0);
            health.TakeDamage(-5);
            Assert.AreEqual(100, health.CurrentHealth);
            Assert.AreEqual(30, damagedTotal);

            // 通过 DamageInfo 走 IDamageable 接口
            health.TakeDamage(new DamageInfo(20f));
            Assert.AreEqual(80, health.CurrentHealth);

            // 致死伤害：只触发一次死亡，后续伤害/治疗无效
            health.TakeDamage(999);
            Assert.IsTrue(health.IsDead);
            Assert.AreEqual(0, health.CurrentHealth);
            Assert.AreEqual(1, diedCount);

            health.TakeDamage(10);
            health.Heal(10);
            Assert.AreEqual(0, health.CurrentHealth);
            Assert.AreEqual(1, diedCount);

            Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CharacterHealth_SetMaxHealth_AdjustsCurrentHealthByDelta()
        {
            var go = new GameObject("TestHero");
            var health = go.AddComponent<CharacterHealth>();

            // 上限提高：补差额
            health.SetMaxHealth(150);
            Assert.AreEqual(150, health.MaxHealth);
            Assert.AreEqual(150, health.CurrentHealth);

            // 上限降低：当前值压到新上限
            health.TakeDamage(60);
            Assert.AreEqual(90, health.CurrentHealth);
            health.SetMaxHealth(100);
            Assert.AreEqual(100, health.MaxHealth);
            Assert.AreEqual(90, health.CurrentHealth);

            health.SetMaxHealth(50);
            Assert.AreEqual(50, health.MaxHealth);
            Assert.AreEqual(50, health.CurrentHealth);

            // 提高时把增量加到当前值（不超过新上限）
            health.TakeDamage(30);
            Assert.AreEqual(20, health.CurrentHealth);
            health.SetMaxHealth(70);
            Assert.AreEqual(40, health.CurrentHealth);

            Object.Destroy(go);
            yield return null;
        }

        // ------------------------------------------------------------------
        // CharacterStateController
        // ------------------------------------------------------------------

        [UnityTest]
        public IEnumerator CharacterStateController_TransitionsAndDeath_WorkCorrectly()
        {
            var go = new GameObject("TestCharacter");
            var health = go.AddComponent<CharacterHealth>();
            var stateController = go.AddComponent<CharacterStateController>();

            CharacterState changedTo = default;
            int changeCount = 0;
            stateController.OnStateChanged += (_, to) =>
            {
                changedTo = to;
                changeCount++;
            };

            Assert.AreEqual(CharacterState.Idle, stateController.CurrentState);
            Assert.IsTrue(stateController.CanMove);

            // Idle -> Move
            Assert.IsTrue(stateController.TryChangeState(CharacterState.Move));
            Assert.AreEqual(CharacterState.Move, stateController.CurrentState);
            Assert.AreEqual(1, changeCount);
            Assert.AreEqual(CharacterState.Move, changedTo);

            // 相同状态不重复广播
            Assert.IsTrue(stateController.TryChangeState(CharacterState.Move));
            Assert.AreEqual(1, changeCount);

            // 未死亡不能进入 Dead
            Assert.IsFalse(stateController.TryChangeState(CharacterState.Dead));
            Assert.AreEqual(CharacterState.Move, stateController.CurrentState);

            // 非法转移：Move 不能直接进入未知路径（Reload 合法；这里用 Reload -> Attack 验证拒绝）
            Assert.IsTrue(stateController.TryChangeState(CharacterState.Reload));
            Assert.IsFalse(stateController.CanMove);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("非法状态转移"));
            Assert.IsFalse(stateController.TryChangeState(CharacterState.Attack));

            // 生命归零 -> 状态机自动进入 Dead 终态
            health.TakeDamage(999);
            Assert.AreEqual(CharacterState.Dead, stateController.CurrentState);

            int changesAfterDeath = changeCount;
            Assert.IsFalse(stateController.TryChangeState(CharacterState.Idle));
            Assert.AreEqual(CharacterState.Dead, stateController.CurrentState);
            Assert.AreEqual(changesAfterDeath, changeCount);

            Object.Destroy(go);
            yield return null;
        }
    }
}
