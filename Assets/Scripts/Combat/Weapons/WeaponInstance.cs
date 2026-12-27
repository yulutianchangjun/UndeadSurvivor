using System;
using UnityEngine;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 一把枪的运行时状态（普通 C# 类，不是 MonoBehaviour，也不是 ScriptableObject）。
    /// 为什么独立于 WeaponDefinition：弹匣余量、备用弹药、冷却、换弹计时是每个持有者各自的运行时数据，
    /// 写进 SO 会导致所有同型号武器共享状态并污染配置资产。
    /// 所有时间推进通过 Tick(deltaTime) 显式驱动，便于 EditMode 单元测试。
    /// </summary>
    public class WeaponInstance
    {
        public WeaponInstance(WeaponDefinition definition)
        {
            Definition = definition != null ? definition : throw new ArgumentNullException(nameof(definition));
            AmmoInMagazine = definition.MagazineSize;
            ReserveAmmo = Mathf.Min(definition.StartingReserveAmmo, definition.MaxReserveAmmo);
        }

        /// <summary>枪械配置（只读）。</summary>
        public WeaponDefinition Definition { get; }

        /// <summary>当前弹匣内剩余子弹。</summary>
        public int AmmoInMagazine { get; private set; }

        /// <summary>备用弹药。</summary>
        public int ReserveAmmo { get; private set; }

        /// <summary>距离下次可开火还需等待的时间（秒）。</summary>
        public float CooldownRemaining { get; private set; }

        /// <summary>是否正在换弹。</summary>
        public bool IsReloading { get; private set; }

        /// <summary>本次换弹剩余时间（秒）。</summary>
        public float ReloadRemaining { get; private set; }

        /// <summary>本次换弹总时长（秒），用于进度显示。</summary>
        public float ReloadDuration { get; private set; }

        /// <summary>弹匣是否已满。</summary>
        public bool IsMagazineFull => AmmoInMagazine >= Definition.MagazineSize;

        /// <summary>当前是否满足开火条件（无冷却、非换弹中、弹匣有弹）。</summary>
        public bool CanFire => !IsReloading && CooldownRemaining <= 0f && AmmoInMagazine > 0;

        /// <summary>
        /// 推进计时器。
        /// </summary>
        /// <param name="deltaTime">本帧时间（秒）。暂停时传 0 不会产生变化。</param>
        /// <returns>本次推进是否完成了换弹（调用方据此刷新弹药显示）。</returns>
        public bool Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return false;
            }

            if (CooldownRemaining > 0f)
            {
                CooldownRemaining = Mathf.Max(0f, CooldownRemaining - deltaTime);
            }

            if (!IsReloading)
            {
                return false;
            }

            ReloadRemaining -= deltaTime;
            if (ReloadRemaining > 0f)
            {
                return false;
            }

            FinishReload();
            return true;
        }

        /// <summary>
        /// 尝试消耗 1 发子弹。仅在 CanFire 为 true 时成功。
        /// 注意：成功后调用方必须调用 NotifyFired() 启动冷却。
        /// </summary>
        public bool TryConsumeRound()
        {
            if (!CanFire)
            {
                return false;
            }

            AmmoInMagazine--;
            return true;
        }

        /// <summary>开火成功后启动冷却计时。</summary>
        public void NotifyFired()
        {
            CooldownRemaining = Definition.FireInterval;
        }

        /// <summary>
        /// 尝试开始换弹。弹匣已满、备用弹药为 0 或正在换弹时返回 false。
        /// </summary>
        /// <param name="reloadTimeOverride">可选的实际换弹时长（阶段五由属性系统按装弹速度计算）；负数表示使用配置值，0 表示立即完成。</param>
        public bool TryStartReload(float reloadTimeOverride = -1f)
        {
            if (IsReloading || ReserveAmmo <= 0 || IsMagazineFull)
            {
                return false;
            }

            ReloadDuration = reloadTimeOverride >= 0f ? reloadTimeOverride : Definition.ReloadTime;
            IsReloading = true;
            ReloadRemaining = ReloadDuration;

            // 配置为 0 秒时立即完成，避免永远停留在换弹中
            if (ReloadRemaining <= 0f)
            {
                FinishReload();
            }

            return true;
        }

        /// <summary>中断换弹（切换武器时调用），不返还已消耗时间，也不改变弹药。</summary>
        public void CancelReload()
        {
            IsReloading = false;
            ReloadRemaining = 0f;
        }

        /// <summary>补充备用弹药，不超过 MaxReserveAmmo。</summary>
        /// <returns>实际补充的数量（可能因达到上限而少于 amount）。</returns>
        public int AddReserveAmmo(int amount)
        {
            if (amount <= 0)
            {
                return 0;
            }

            int added = Mathf.Min(amount, Definition.MaxReserveAmmo - ReserveAmmo);
            if (added <= 0)
            {
                return 0;
            }

            ReserveAmmo += added;
            return added;
        }

        private void FinishReload()
        {
            int needed = Definition.MagazineSize - AmmoInMagazine;
            int loaded = Mathf.Min(needed, ReserveAmmo);
            AmmoInMagazine += loaded;
            ReserveAmmo -= loaded;
            IsReloading = false;
            ReloadRemaining = 0f;
        }
    }
}
