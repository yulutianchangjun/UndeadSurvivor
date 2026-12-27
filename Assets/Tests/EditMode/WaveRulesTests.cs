using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UndeadSurvivor.Enemies;
using UndeadSurvivor.Waves;

namespace UndeadSurvivor.Tests.EditMode
{
    /// <summary>
    /// 波次规则纯逻辑测试：每波数量、特殊波次判定、按权重选敌人、波次成长公式。
    /// 全部不依赖场景，EditMode 直接运行。
    /// </summary>
    public class WaveRulesTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object obj in _created)
            {
                if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }

            _created.Clear();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _created.Add(obj);
            return obj;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"在 {target.GetType().Name} 上找不到字段 {fieldName}");
            field.SetValue(target, value);
        }

        private WaveConfig CreateWaveConfig()
        {
            WaveConfig config = Track(ScriptableObject.CreateInstance<WaveConfig>());
            return config;
        }

        private EnemyDefinition CreateEnemy(string id)
        {
            EnemyDefinition definition = Track(ScriptableObject.CreateInstance<EnemyDefinition>());
            SetField(definition, "id", id);
            return definition;
        }

        private static WaveEnemyGroup CreateGroup(EnemyDefinition enemy, int minWave, float weight)
        {
            var group = new WaveEnemyGroup();
            SetField(group, "enemy", enemy);
            SetField(group, "minWave", minWave);
            SetField(group, "weight", weight);
            return group;
        }

        // ------------------------------------------------------------------
        // 每波怪物数量
        // ------------------------------------------------------------------

        [TestCase(1, 10)]
        [TestCase(2, 15)]
        [TestCase(3, 20)]
        [TestCase(4, 25)]
        [TestCase(5, 30)]
        [TestCase(6, 35)]
        [TestCase(10, 55)]
        public void GetWaveEnemyCount_ExplicitListThenLinearGrowth(int wave, int expected)
        {
            WaveConfig config = CreateWaveConfig();
            Assert.AreEqual(expected, config.GetWaveEnemyCount(wave));
        }

        [Test]
        public void GetWaveEnemyCount_WaveBelowOne_ClampsToFirstWave()
        {
            WaveConfig config = CreateWaveConfig();
            Assert.AreEqual(10, config.GetWaveEnemyCount(0));
            Assert.AreEqual(10, config.GetWaveEnemyCount(-5));
        }

        [Test]
        public void GetWaveEnemyCount_WithoutExplicitList_UsesFallbackFormula()
        {
            WaveConfig config = CreateWaveConfig();
            SetField(config, "explicitWaveCounts", new List<int>());
            SetField(config, "enemiesAddedPerWave", 7);

            Assert.AreEqual(10, config.GetWaveEnemyCount(1));
            Assert.AreEqual(17, config.GetWaveEnemyCount(2));
            Assert.AreEqual(24, config.GetWaveEnemyCount(3));
        }

        // ------------------------------------------------------------------
        // 特殊波次
        // ------------------------------------------------------------------

        [TestCase(5, true)]
        [TestCase(10, true)]
        [TestCase(15, true)]
        [TestCase(1, false)]
        [TestCase(4, false)]
        [TestCase(6, false)]
        [TestCase(0, false)]
        public void IsSpecialWave_EveryFiveWavesByDefault(int wave, bool expected)
        {
            WaveConfig config = CreateWaveConfig();
            Assert.AreEqual(expected, config.IsSpecialWave(wave));
        }

        [Test]
        public void IsSpecialWave_RespectsIntervalAndToggle()
        {
            WaveConfig config = CreateWaveConfig();

            SetField(config, "specialWaveInterval", 3);
            Assert.IsTrue(config.IsSpecialWave(3));
            Assert.IsTrue(config.IsSpecialWave(9));
            Assert.IsFalse(config.IsSpecialWave(5));

            SetField(config, "enableSpecialWaves", false);
            Assert.IsFalse(config.IsSpecialWave(3));
        }

        // ------------------------------------------------------------------
        // 敌人选择（权重 + 解锁波次）
        // ------------------------------------------------------------------

        [Test]
        public void PickEnemy_UsesWeightsAndUnlockWaves()
        {
            WaveConfig config = CreateWaveConfig();
            EnemyDefinition common = CreateEnemy("common");
            EnemyDefinition fast = CreateEnemy("fast");

            SetField(config, "enemyPool", new List<WaveEnemyGroup>
            {
                CreateGroup(common, minWave: 1, weight: 3f),
                CreateGroup(fast, minWave: 3, weight: 1f)
            });

            // 第 1 波：只有 common 解锁，任何 roll 都选它
            Assert.AreSame(common, config.PickEnemy(1, 0.0));
            Assert.AreSame(common, config.PickEnemy(1, 0.99));

            // 第 3 波：总权重 4；roll * 4 < 3 选 common，否则选 fast
            Assert.AreSame(common, config.PickEnemy(3, 0.0));
            Assert.AreSame(common, config.PickEnemy(3, 0.74));
            Assert.AreSame(fast, config.PickEnemy(3, 0.76));
            Assert.AreSame(fast, config.PickEnemy(3, 0.999));

            // 权重为 0 的条目永远不被选中
            SetField(config, "enemyPool", new List<WaveEnemyGroup>
            {
                CreateGroup(common, minWave: 1, weight: 0f),
                CreateGroup(fast, minWave: 1, weight: 1f)
            });
            Assert.AreSame(fast, config.PickEnemy(1, 0.0));
        }

        [Test]
        public void PickEnemy_NoAvailableEnemy_ReturnsNull()
        {
            WaveConfig config = CreateWaveConfig();
            Assert.IsNull(config.PickEnemy(1, 0.5), "空敌人池应返回 null");

            EnemyDefinition locked = CreateEnemy("locked");
            SetField(config, "enemyPool", new List<WaveEnemyGroup> { CreateGroup(locked, minWave: 5, weight: 1f) });
            Assert.IsNull(config.PickEnemy(2, 0.5), "全部未解锁时应返回 null");
            Assert.AreSame(locked, config.PickEnemy(5, 0.5));
        }

        // ------------------------------------------------------------------
        // 波次成长
        // ------------------------------------------------------------------

        [Test]
        public void WaveScalingConfig_ScalesHealthDamageAndSpeedByWave()
        {
            WaveScalingConfig scaling = Track(ScriptableObject.CreateInstance<WaveScalingConfig>());

            // 默认：生命 +12%/波、伤害 +8%/波、移速 +3%/波（上限 +50%）
            Assert.AreEqual(30, scaling.ScaleHealth(30, 1));
            Assert.AreEqual(37, scaling.ScaleHealth(30, 3));     // 30 * 1.24 = 37.2 → 37
            Assert.AreEqual(66, scaling.ScaleHealth(30, 11));    // 30 * 2.2 = 66

            Assert.AreEqual(10f, scaling.ScaleDamage(10f, 1), 0.0001f);
            Assert.AreEqual(10.8f, scaling.ScaleDamage(10f, 2), 0.0001f);

            Assert.AreEqual(2f, scaling.ScaleMoveSpeed(2f, 1), 0.0001f);
            Assert.AreEqual(2.6f, scaling.ScaleMoveSpeed(2f, 11), 0.0001f); // +30%
            Assert.AreEqual(3f, scaling.ScaleMoveSpeed(2f, 50), 0.0001f);   // 封顶 +50%
            Assert.AreEqual(3f, scaling.ScaleMoveSpeed(2f, 100), 0.0001f);
        }

        [Test]
        public void WaveScalingConfig_CustomGrowth_IsRespected()
        {
            WaveScalingConfig scaling = Track(ScriptableObject.CreateInstance<WaveScalingConfig>());
            SetField(scaling, "healthGrowthPerWave", 0.5f);
            SetField(scaling, "damageGrowthPerWave", 0.25f);
            SetField(scaling, "moveSpeedGrowthPerWave", 0.1f);
            SetField(scaling, "moveSpeedGrowthCap", 0.5f);

            // 第 3 波：health ×2、damage ×1.5、speed +20%
            Assert.AreEqual(60, scaling.ScaleHealth(30, 3));
            Assert.AreEqual(15f, scaling.ScaleDamage(10f, 3), 0.0001f);
            Assert.AreEqual(2.4f, scaling.ScaleMoveSpeed(2f, 3), 0.0001f);
        }
    }
}
