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
        [SerializeField] private GameManager gameManager;

        [Header("Muzzle")]
        [SerializeField] private Vector2 muzzleOffset = new Vector2(0f, 0.45f);

        private void Awake()
        {
            // 预制体无法保存场景对象引用，回退到场景内的 GameManager
            if (gameManager == null)
            {
                gameManager = GameManager.Instance;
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
                // 空仓扣扳机：自动换弹（换弹失败则什么都不做）
                if (weapon.AmmoInMagazine <= 0 && !weapon.IsReloading)
                {
                    TryReload();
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

            // 阶段五：此处伤害会叠加 CharacterStats 的伤害/暴击属性
            var context = new FireContext(
                definition,
                origin,
                aimDirection,
                definition.BaseDamage,
                gameObject,
                this);

            FireStrategyFactory.Get(definition.FirePattern).Fire(context);
            weapon.NotifyFired();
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

            // 阶段五：实际换弹时长 = ReloadTime / (1 + reloadSpeed 增幅)
            if (!weapon.TryStartReload())
            {
                return false;
            }

            inventory.NotifyAmmoChanged();
            return true;
        }
    }
}
