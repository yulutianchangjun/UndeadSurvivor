using System;
using UnityEngine;
using UndeadSurvivor.Characters;
using UndeadSurvivor.Core;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 玩家武器控制器：驱动当前武器的冷却/换弹计时，把输入翻译为「开火 / 换弹 / 切换武器」。
    /// 只服务当前激活武器（通过 WeaponInventory 获取）；不直接修改弹药数值（交给 WeaponInstance），
    /// 不关心弹丸如何生成（交给 IFireStrategy）。
    /// 执行顺序 +10：晚于 PlayerInputReader(-100) 与 PlayerController，保证使用本帧最新输入与瞄准方向。
    /// </summary>
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent]
    public class WeaponController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WeaponInventory inventory;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private CharacterAnimation characterAnimation;
        [SerializeField] private CharacterStats stats;
        [SerializeField] private GameManager gameManager;

        [Header("Muzzle")]
        [SerializeField] private Vector2 muzzleOffset = new Vector2(0f, 0.45f);

        /// <summary>成功开火后触发（每次扣动扳机一次，点射后续弹丸不重复触发）；参数为该武器配置。发布者：本组件；订阅者：音效等表现层。</summary>
        public event Action<WeaponDefinition> OnFired;

        /// <summary>成功开始换弹后触发。</summary>
        public event Action OnReloadStarted;

        /// <summary>空仓扣扳机且无法换弹（备用弹药为 0）时触发，用于空仓咔哒声。</summary>
        public event Action OnDryFire;

        private void Awake()
        {
            // 预制体无法保存场景对象引用，回退到场景内的 GameManager
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }

            // 玩家属性组件（未在 Inspector 连接时取同物体组件）
            if (stats == null)
            {
                stats = GetComponent<CharacterStats>();
            }
        }

        private void Update()
        {
            if (inventory == null)
            {
                return;
            }

            WeaponInstance active = inventory.ActiveWeapon;
            if (active == null)
            {
                return;
            }

            // 弹匣容量增幅随时可能变化（升级/商店），每帧廉价同步一次到当前武器实例
            if (stats != null)
            {
                active.SetMagazineBonus(Mathf.FloorToInt(stats.Get(StatType.MagazineSize)));
            }

            // 计时器在本帧先推进（暂停时 Time.deltaTime = 0，不会推进）
            if (active.Tick(Time.deltaTime))
            {
                // 换弹完成：弹匣已补充，通知 UI
                inventory.NotifyAmmoChanged();
            }

            if (input == null)
            {
                return;
            }

            // 延迟解析：场景加载时本组件 Awake 可能早于 GameManager.Awake
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
            }

            bool canAct = gameManager == null || GameStateRules.AllowsPlayerInput(gameManager.CurrentState);
            if (!canAct)
            {
                return;
            }

            // 角色朝向跟随瞄准方向（鼠标在世界空间中的位置）
            Vector2 aim = input.AimDirection;
            if (characterAnimation != null && Mathf.Abs(aim.x) > 0.01f)
            {
                characterAnimation.SetFacing(aim.x);
            }

            if (input.NextWeaponPressed)
            {
                inventory.NextWeapon();
            }

            if (input.SwitchSlotPressed > 0)
            {
                inventory.Equip(input.SwitchSlotPressed - 1);
            }

            if (input.ReloadPressed)
            {
                TryReload();
            }

            if (input.FireHeld)
            {
                TryFire(aim);
            }
        }

        /// <summary>
        /// 尝试用当前武器开火。
        /// 规则：冷却中/换弹中/没有武器时返回 false；弹匣为空时自动尝试换弹并返回 false。
        /// 成功后扣除 1 发弹药、执行对应开火策略并进入射击冷却。
        /// </summary>
        /// <param name="direction">开火方向（零向量时回退为向右）。</param>
        public bool TryFire(Vector2 direction)
        {
            if (inventory == null)
            {
                return false;
            }

            WeaponInstance weapon = inventory.ActiveWeapon;
            if (weapon == null)
            {
                return false;
            }

            if (!weapon.CanFire)
            {
                // 空仓扣扳机：优先自动换弹；若备用弹药也为 0（换弹失败）则触发空仓反馈
                if (weapon.AmmoInMagazine <= 0 && !weapon.IsReloading)
                {
                    if (!TryReload())
                    {
                        OnDryFire?.Invoke();
                    }
                }

                return false;
            }

            WeaponDefinition definition = weapon.Definition;

            if (!weapon.TryConsumeRound())
            {
                return false;
            }

            Vector2 aimDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Vector2 origin = (Vector2)transform.position + muzzleOffset;

            // 伤害 = 武器基础伤害 × 伤害倍率；再按暴击率判定是否暴击并乘暴击伤害倍率
            float damageMultiplier = stats != null ? stats.Get(StatType.Damage) : 1f;
            float damage = definition.BaseDamage * damageMultiplier;
            bool isCritical = false;
            if (stats != null)
            {
                float critChance = stats.Get(StatType.CritChance);
                if (critChance > 0f && UnityEngine.Random.value < critChance)
                {
                    isCritical = true;
                    damage *= stats.Get(StatType.CritDamage);
                }
            }

            var context = new FireContext(
                definition,
                origin,
                aimDirection,
                damage,
                gameObject,
                this,
                isCritical);

            FireStrategyFactory.Get(definition.FirePattern).Fire(context);
            OnFired?.Invoke(definition);

            // 实际射击间隔 = 配置间隔 ÷ 射速倍率（保底 0.05 秒防止除零）
            float fireRate = stats != null ? stats.Get(StatType.FireRate) : 1f;
            weapon.NotifyFired(definition.FireInterval / Mathf.Max(0.05f, fireRate));
            inventory.NotifyAmmoChanged();
            return true;
        }

        /// <summary>
        /// 尝试为当前武器换弹。弹匣已满、备用弹药为 0 或正在换弹时返回 false。
        /// </summary>
        public bool TryReload()
        {
            if (inventory == null)
            {
                return false;
            }

            WeaponInstance weapon = inventory.ActiveWeapon;
            if (weapon == null)
            {
                return false;
            }

            // 实际换弹时长 = 配置换弹时间 ÷ 装弹速度倍率（保底 0.05 秒）
            float reloadSpeed = stats != null ? stats.Get(StatType.ReloadSpeed) : 1f;
            float reloadTime = weapon.Definition.ReloadTime / Mathf.Max(0.05f, reloadSpeed);

            if (!weapon.TryStartReload(reloadTime))
            {
                return false;
            }

            OnReloadStarted?.Invoke();
            inventory.NotifyAmmoChanged();
            return true;
        }
    }
}
