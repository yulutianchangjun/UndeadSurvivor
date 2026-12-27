using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UndeadSurvivor.Combat;

namespace UndeadSurvivor.Tests.EditMode
{
    /// <summary>
    /// WeaponInstance 纯逻辑测试：弹药消耗、射击冷却、换弹、备用弹药上限。
    /// 不依赖场景、对象池与物理，直接驱动 Tick 验证时间相关规则。
    /// </summary>
    public class WeaponInstanceTests
    {
        private WeaponDefinition _definition;

        [SetUp]
        public void SetUp()
        {
            _definition = ScriptableObject.CreateInstance<WeaponDefinition>();

            // 测试用武器：伤害 10、间隔 0.2s、弹匣 5、换弹 1s、备用 8、备用上限 10
            SetField(_definition, "baseDamage", 10f);
            SetField(_definition, "fireInterval", 0.2f);
            SetField(_definition, "magazineSize", 5);
            SetField(_definition, "reloadTime", 1f);
            SetField(_definition, "startingReserveAmmo", 8);
            SetField(_definition, "maxReserveAmmo", 10);
        }

        [TearDown]
        public void TearDown()
        {
            if (_definition != null)
            {
                UnityEngine.Object.DestroyImmediate(_definition);
            }
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"找不到字段 {fieldName}");
            field.SetValue(target, value);
        }

        [Test]
        public void Constructor_InitializesFullMagazineAndReserve()
        {
            var weapon = new WeaponInstance(_definition);

            Assert.AreEqual(5, weapon.AmmoInMagazine);
            Assert.AreEqual(8, weapon.ReserveAmmo);
            Assert.IsTrue(weapon.IsMagazineFull);
            Assert.IsTrue(weapon.CanFire);
            Assert.IsFalse(weapon.IsReloading);
        }

        [Test]
        public void Constructor_ClampsStartingReserveToMaxReserve()
        {
            SetField(_definition, "startingReserveAmmo", 999);
            var weapon = new WeaponInstance(_definition);
            Assert.AreEqual(10, weapon.ReserveAmmo);
        }

        [Test]
        public void TryConsumeRound_AndCooldown_BehaveAsDesigned()
        {
            var weapon = new WeaponInstance(_definition);

            Assert.IsTrue(weapon.TryConsumeRound());
            Assert.AreEqual(4, weapon.AmmoInMagazine);

            // 未启动冷却前仍可再次消耗（冷却由 NotifyFired 启动）
            weapon.NotifyFired();
            Assert.AreEqual(0.2f, weapon.CooldownRemaining, 0.0001f);
            Assert.IsFalse(weapon.CanFire);
            Assert.IsFalse(weapon.TryConsumeRound());
            Assert.AreEqual(4, weapon.AmmoInMagazine);

            // 冷却未结束
            Assert.IsFalse(weapon.Tick(0.1f));
            Assert.IsFalse(weapon.CanFire);

            // 冷却结束
            weapon.Tick(0.1f);
            Assert.AreEqual(0f, weapon.CooldownRemaining, 0.0001f);
            Assert.IsTrue(weapon.CanFire);
            Assert.IsTrue(weapon.TryConsumeRound());
            Assert.AreEqual(3, weapon.AmmoInMagazine);
        }

        [Test]
        public void Tick_WithZeroDeltaTime_DoesNotAdvanceTimers()
        {
            var weapon = new WeaponInstance(_definition);
            weapon.TryConsumeRound();
            weapon.NotifyFired();
            weapon.TryStartReload();

            Assert.IsFalse(weapon.Tick(0f));
            Assert.AreEqual(0.2f, weapon.CooldownRemaining, 0.0001f);
            Assert.IsTrue(weapon.IsReloading);
            Assert.AreEqual(1f, weapon.ReloadRemaining, 0.0001f);
        }

        [Test]
        public void Reload_MovesBulletsFromReserveAndBlocksFiring()
        {
            var weapon = new WeaponInstance(_definition);

            // 打空 3 发，弹匣剩 2
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(weapon.TryConsumeRound());
                weapon.NotifyFired();
                weapon.Tick(0.2f);
            }

            Assert.AreEqual(2, weapon.AmmoInMagazine);
            Assert.IsTrue(weapon.TryStartReload());
            Assert.IsTrue(weapon.IsReloading);
            Assert.IsFalse(weapon.CanFire);
            Assert.IsFalse(weapon.TryConsumeRound());

            // 换弹中不能重复开始换弹
            Assert.IsFalse(weapon.TryStartReload());

            // 未到时间不完成
            Assert.IsFalse(weapon.Tick(0.5f));
            Assert.IsTrue(weapon.IsReloading);
            Assert.AreEqual(2, weapon.AmmoInMagazine);

            // 到时间完成：补 3 发，备用 8 → 5
            Assert.IsTrue(weapon.Tick(0.5f));
            Assert.IsFalse(weapon.IsReloading);
            Assert.AreEqual(5, weapon.AmmoInMagazine);
            Assert.AreEqual(5, weapon.ReserveAmmo);
            Assert.IsTrue(weapon.CanFire);
        }

        [Test]
        public void Reload_WithPartialReserve_OnlyLoadsAvailableAmmo()
        {
            // 备用只有 3 发
            SetField(_definition, "startingReserveAmmo", 3);
            var weapon = new WeaponInstance(_definition);

            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(weapon.TryConsumeRound());
                weapon.NotifyFired();
                weapon.Tick(0.2f);
            }

            Assert.AreEqual(0, weapon.AmmoInMagazine);
            Assert.IsTrue(weapon.TryStartReload());
            Assert.IsTrue(weapon.Tick(1f));
            Assert.AreEqual(3, weapon.AmmoInMagazine);
            Assert.AreEqual(0, weapon.ReserveAmmo);

            // 备用为 0 时无法再次换弹
            weapon.TryConsumeRound();
            Assert.IsFalse(weapon.TryStartReload());
        }

        [Test]
        public void Reload_RejectedWhenMagazineFull()
        {
            var weapon = new WeaponInstance(_definition);
            Assert.IsFalse(weapon.TryStartReload());
            Assert.IsFalse(weapon.IsReloading);
        }

        [Test]
        public void Reload_UsesOverrideDuration_AndImmediateWhenZero()
        {
            var weapon = new WeaponInstance(_definition);
            weapon.TryConsumeRound();

            // 覆盖换弹时长（阶段五装弹速度增幅会用到）
            Assert.IsTrue(weapon.TryStartReload(0.4f));
            Assert.AreEqual(0.4f, weapon.ReloadDuration, 0.0001f);
            Assert.IsFalse(weapon.Tick(0.39f));
            Assert.IsTrue(weapon.Tick(0.02f));
            Assert.AreEqual(5, weapon.AmmoInMagazine);

            // 0 秒换弹立即完成
            weapon.TryConsumeRound();
            Assert.IsTrue(weapon.TryStartReload(0f));
            Assert.IsFalse(weapon.IsReloading);
            Assert.AreEqual(5, weapon.AmmoInMagazine);
        }

        [Test]
        public void CancelReload_StopsReloadWithoutChangingAmmo()
        {
            var weapon = new WeaponInstance(_definition);
            weapon.TryConsumeRound();
            weapon.TryStartReload();
            weapon.CancelReload();

            Assert.IsFalse(weapon.IsReloading);
            Assert.AreEqual(4, weapon.AmmoInMagazine);
            Assert.AreEqual(8, weapon.ReserveAmmo);
        }

        [Test]
        public void AddReserveAmmo_RespectsMaxReserveAndReturnsAddedAmount()
        {
            var weapon = new WeaponInstance(_definition);

            Assert.AreEqual(2, weapon.AddReserveAmmo(5));   // 8 → 10（上限）
            Assert.AreEqual(10, weapon.ReserveAmmo);
            Assert.AreEqual(0, weapon.AddReserveAmmo(5));   // 已满
            Assert.AreEqual(0, weapon.AddReserveAmmo(-3));  // 负数忽略
        }

        [Test]
        public void Constructor_NullDefinition_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new WeaponInstance(null));
        }
    }
}
