using NUnit.Framework;
using UndeadSurvivor.Characters;

namespace UndeadSurvivor.Tests.EditMode
{
    /// <summary>
    /// 属性修饰器与最终值计算（纯逻辑，EditMode 直接测试）。
    /// 覆盖公式：(base + ΣFlat) × (1 + ΣPercentAdd) × Π(1 + PercentMultiply)、按属性过滤、范围约束、按来源移除。
    /// </summary>
    public class StatSystemTests
    {
        private static float Calc(float baseValue, ModifierContainer container, StatType stat)
        {
            return StatCalculator.Calculate(baseValue, container.Entries, stat);
        }

        [Test]
        public void Calculate_AppliesFlatThenPercentAddThenPercentMultiply()
        {
            var container = new ModifierContainer();
            container.Add(new StatModifier(StatType.Damage, ModifierOperation.Flat, 5f), "flat");
            container.Add(new StatModifier(StatType.Damage, ModifierOperation.PercentAdd, 0.15f), "add1");
            container.Add(new StatModifier(StatType.Damage, ModifierOperation.PercentAdd, 0.15f), "add2");
            container.Add(new StatModifier(StatType.Damage, ModifierOperation.PercentMultiply, 0.1f), "mul");

            // (100 + 5) * (1 + 0.3) * (1 + 0.1) = 150.15
            Assert.AreEqual(150.15f, Calc(100f, container, StatType.Damage), 0.001f);
        }

        [Test]
        public void Calculate_IgnoresModifiersOfOtherStats()
        {
            var container = new ModifierContainer();
            container.Add(new StatModifier(StatType.Damage, ModifierOperation.PercentAdd, 0.5f), "dmg");
            container.Add(new StatModifier(StatType.MoveSpeed, ModifierOperation.Flat, 1f), "move");

            // 各自只受自己的修饰器影响：移速 4.5 + 1 = 5.5（不吃伤害增幅）；伤害 1 × 1.5 = 1.5（不吃移速平加）
            Assert.AreEqual(5.5f, Calc(4.5f, container, StatType.MoveSpeed), 0.0001f);
            Assert.AreEqual(1.5f, Calc(1f, container, StatType.Damage), 0.0001f);
        }

        [Test]
        public void Calculate_CombinesMultiplePercentMultiplyMultiplicatively()
        {
            var container = new ModifierContainer();
            container.Add(new StatModifier(StatType.FireRate, ModifierOperation.PercentMultiply, 0.2f), "a");
            container.Add(new StatModifier(StatType.FireRate, ModifierOperation.PercentMultiply, 0.2f), "b");

            // 1 * 1.2 * 1.2 = 1.44
            Assert.AreEqual(1.44f, Calc(1f, container, StatType.FireRate), 0.0001f);
        }

        [Test]
        public void Calculate_EmptyContainer_ReturnsBaseAfterClamp()
        {
            var container = new ModifierContainer();
            Assert.AreEqual(100f, Calc(100f, container, StatType.MaxHealth), 0.0001f);
            Assert.AreEqual(4.5f, Calc(4.5f, container, StatType.MoveSpeed), 0.0001f);
        }

        [Test]
        public void Calculate_ClampsValuesByStatSemantics()
        {
            var container = new ModifierContainer();
            container.Add(new StatModifier(StatType.CritChance, ModifierOperation.Flat, 2f), "crit");
            container.Add(new StatModifier(StatType.CritDamage, ModifierOperation.Flat, -10f), "critdmg");
            container.Add(new StatModifier(StatType.MaxHealth, ModifierOperation.Flat, -999f), "hp");
            container.Add(new StatModifier(StatType.MagazineSize, ModifierOperation.Flat, -5f), "mag");
            container.Add(new StatModifier(StatType.Damage, ModifierOperation.PercentAdd, -5f), "dmg");
            container.Add(new StatModifier(StatType.MoveSpeed, ModifierOperation.Flat, -99f), "move");

            Assert.AreEqual(1f, Calc(0.05f, container, StatType.CritChance), 0.0001f, "暴击率上限 100%");
            Assert.AreEqual(1f, Calc(1.5f, container, StatType.CritDamage), 0.0001f, "暴击伤害倍率至少 1");
            Assert.AreEqual(1f, Calc(100f, container, StatType.MaxHealth), 0.0001f, "最大生命至少 1");
            Assert.AreEqual(0f, Calc(0f, container, StatType.MagazineSize), 0.0001f, "弹匣加成为负时压到 0");
            Assert.AreEqual(0.05f, Calc(1f, container, StatType.Damage), 0.0001f, "伤害倍率保底 0.05");
            Assert.AreEqual(0f, Calc(4.5f, container, StatType.MoveSpeed), 0.0001f, "移速不为负");
        }

        [Test]
        public void Calculate_FloorsMaxHealthAndMagazine()
        {
            var container = new ModifierContainer();
            container.Add(new StatModifier(StatType.MaxHealth, ModifierOperation.Flat, 10.9f), "hp");
            container.Add(new StatModifier(StatType.MagazineSize, ModifierOperation.Flat, 2.9f), "mag");

            Assert.AreEqual(110f, Calc(100f, container, StatType.MaxHealth), 0.0001f);
            Assert.AreEqual(2f, Calc(0f, container, StatType.MagazineSize), 0.0001f);
        }

        [Test]
        public void ModifierContainer_AddsAndRemovesBySource()
        {
            var container = new ModifierContainer();

            container.Add(new StatModifier(StatType.Damage, ModifierOperation.PercentAdd, 0.1f), "upgrade_damage");
            container.Add(new StatModifier(StatType.CritChance, ModifierOperation.Flat, 0.05f), "upgrade_damage");
            container.Add(new StatModifier(StatType.MoveSpeed, ModifierOperation.PercentAdd, 0.08f), "upgrade_move");
            container.Add(new StatModifier(StatType.MoveSpeed, ModifierOperation.Flat, 0.5f), null);

            Assert.AreEqual(4, container.Entries.Count);
            Assert.AreEqual(2, container.CountBySource("upgrade_damage"));
            Assert.AreEqual(1, container.CountBySource("upgrade_move"));

            // 按来源整体移除，其它来源不受影响
            Assert.AreEqual(2, container.RemoveBySource("upgrade_damage"));
            Assert.AreEqual(2, container.Entries.Count);
            Assert.AreEqual(0, container.CountBySource("upgrade_damage"));
            Assert.AreEqual(1f, Calc(1f, container, StatType.Damage), 0.0001f, "移除后属性回到基准");

            // 再次移除同一来源返回 0；空来源不能批量移除
            Assert.AreEqual(0, container.RemoveBySource("upgrade_damage"));
            Assert.AreEqual(0, container.RemoveBySource(null));
            Assert.AreEqual(0, container.RemoveBySource(string.Empty));
            Assert.AreEqual(2, container.Entries.Count);
        }
    }
}
