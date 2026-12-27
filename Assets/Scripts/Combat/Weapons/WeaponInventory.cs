using System;
using System.Collections.Generic;
using UnityEngine;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 玩家武器背包：持有已拥有的 WeaponInstance 列表、当前激活武器、切换逻辑与武器相关事件。
    /// 为什么和 WeaponController 分离：
    /// - 本类管「有哪些枪、哪把在用」（阶段五商店购买新枪也只需调用这里）；
    /// - WeaponController 管「当前这把枪怎么开火/换弹/冷却」。
    /// 弹匣/备用弹药的运行时数据在 WeaponInstance 中，本类不直接改写。
    /// </summary>
    [DisallowMultipleComponent]
    public class WeaponInventory : MonoBehaviour
    {
        [Header("Starting Loadout")]
        [Tooltip("进入场景时玩家已拥有的武器（阶段五接入商店后改为仅初始手枪）。")]
        [SerializeField] private List<WeaponDefinition> startingWeapons = new List<WeaponDefinition>();

        private readonly List<WeaponInstance> _weapons = new List<WeaponInstance>();

        /// <summary>已拥有的武器实例（只读视图）。</summary>
        public IReadOnlyList<WeaponInstance> Weapons => _weapons;

        /// <summary>当前激活武器在列表中的索引。</summary>
        public int ActiveIndex { get; private set; }

        /// <summary>当前激活武器；没有武器时为 null。</summary>
        public WeaponInstance ActiveWeapon => _weapons.Count == 0 ? null : _weapons[Mathf.Clamp(ActiveIndex, 0, _weapons.Count - 1)];

        /// <summary>切换武器后触发（Start 时也会触发一次初始通知）。</summary>
        public event Action<WeaponInstance> OnWeaponChanged;

        /// <summary>当前武器弹药变化事件：(弹匣内子弹, 备用弹药)。</summary>
        public event Action<int, int> OnAmmoChanged;

        private void Awake()
        {
            startingWeapons.RemoveAll(definition => definition == null);
            foreach (WeaponDefinition definition in startingWeapons)
            {
                _weapons.Add(new WeaponInstance(definition));
            }

            ActiveIndex = 0;
        }

        private void Start()
        {
            if (ActiveWeapon != null)
            {
                OnWeaponChanged?.Invoke(ActiveWeapon);
                NotifyAmmoChanged();
            }
        }

        /// <summary>
        /// 装备指定索引的武器。索引越界、与当前相同或没有武器时返回 false。
        /// 切换武器会中断上一次装填（不会把已消耗的备用弹药算回去）。
        /// </summary>
        public bool Equip(int index)
        {
            if (index < 0 || index >= _weapons.Count || index == ActiveIndex)
            {
                return false;
            }

            ActiveWeapon?.CancelReload();
            ActiveIndex = index;

            OnWeaponChanged?.Invoke(ActiveWeapon);
            NotifyAmmoChanged();
            return true;
        }

        /// <summary>循环切换到下一把武器；只有一把或没有武器时返回 false。</summary>
        public bool NextWeapon()
        {
            if (_weapons.Count <= 1)
            {
                return false;
            }

            return Equip((ActiveIndex + 1) % _weapons.Count);
        }

        /// <summary>
        /// 为当前武器补充备用弹药（弹药掉落物拾取时调用）。
        /// </summary>
        /// <returns>实际补充的数量（可能因达到上限而少于 amount，甚至为 0）。</returns>
        public int AddReserveAmmoToActive(int amount)
        {
            WeaponInstance active = ActiveWeapon;
            if (active == null || amount <= 0)
            {
                return 0;
            }

            int added = active.AddReserveAmmo(amount);
            if (added > 0)
            {
                NotifyAmmoChanged();
            }

            return added;
        }

        /// <summary>是否已经拥有指定配置的武器（商店防重复购买用）。</summary>
        public bool HasWeapon(WeaponDefinition definition)
        {
            if (definition == null)
            {
                return false;
            }

            for (int i = 0; i < _weapons.Count; i++)
            {
                if (_weapons[i].Definition == definition)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 添加一把新武器（商店购买武器时调用），并自动切换到这把新武器。
        /// 同配置武器只会被添加一次（由调用方先用 HasWeapon 校验）。
        /// </summary>
        /// <returns>新创建的武器运行时实例；配置为空时返回 null。</returns>
        public WeaponInstance AddWeapon(WeaponDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            var instance = new WeaponInstance(definition);
            _weapons.Add(instance);
            int index = _weapons.Count - 1;

            if (index == 0)
            {
                ActiveIndex = 0;
                OnWeaponChanged?.Invoke(instance);
                NotifyAmmoChanged();
            }
            else
            {
                Equip(index);
            }

            return instance;
        }

        /// <summary>当前武器是否还能继续补充备用弹药（备用已满时购买弹药无意义）。</summary>
        public bool CanAddReserveAmmoToActive
        {
            get
            {
                WeaponInstance active = ActiveWeapon;
                return active != null && active.ReserveAmmo < active.Definition.MaxReserveAmmo;
            }
        }

        /// <summary>广播当前武器的弹药数量（开火/换弹完成后由 WeaponController 调用）。</summary>
        public void NotifyAmmoChanged()
        {
            WeaponInstance active = ActiveWeapon;
            if (active != null)
            {
                OnAmmoChanged?.Invoke(active.AmmoInMagazine, active.ReserveAmmo);
            }
        }
    }
}
