using UnityEngine;
using UndeadSurvivor.Characters;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 玩家手持武器表现：在角色身侧显示当前装备武器的贴图，并随瞄准方向绕角色旋转/翻转。
    /// 为什么单独组件：玩家贴图由 CharacterAnimation/Animator 驱动，枪械只是挂在角色旁的装饰层，
    /// 监听 WeaponInventory.OnWeaponChanged 即可与切枪/购买自动同步，不需要改武器逻辑。
    /// 贴图直接复用 WeaponDefinition.Icon（素材包里的枪械图标），新增枪械无需额外配置。
    /// </summary>
    [DefaultExecutionOrder(30)]
    [DisallowMultipleComponent]
    public class WeaponVisual : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WeaponInventory inventory;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private CharacterHealth health;
        [Tooltip("挂在玩家下的子物体（SpriteRenderer），负责显示当前武器贴图。")]
        [SerializeField] private SpriteRenderer heldRenderer;

        [Header("Layout")]
        [Tooltip("武器相对角色中心的持握距离（单位）。")]
        [SerializeField, Min(0f)] private float holdOffset = 0.38f;

        [SerializeField, Min(0.1f)] private float heldScale = 0.75f;

        [SerializeField] private int sortingOrder = 11;

        /// <summary>当前显示的武器贴图（无武器时为 null；测试/调试用）。</summary>
        public Sprite CurrentSprite { get; private set; }

        /// <summary>手持武器渲染器（测试/调试用）。</summary>
        public SpriteRenderer Renderer => heldRenderer;

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<WeaponInventory>();
            if (input == null) input = GetComponent<PlayerInputReader>();
            if (health == null) health = GetComponent<CharacterHealth>();

            if (heldRenderer == null)
            {
                Transform child = transform.Find("HeldWeapon");
                if (child != null)
                {
                    heldRenderer = child.GetComponent<SpriteRenderer>();
                }
            }

            if (heldRenderer != null)
            {
                heldRenderer.sortingOrder = sortingOrder;
                if (heldRenderer.sharedMaterial == null)
                {
                    SpriteRenderer body = GetComponent<SpriteRenderer>();
                    if (body != null)
                    {
                        heldRenderer.sharedMaterial = body.sharedMaterial;
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.OnWeaponChanged += HandleWeaponChanged;
                HandleWeaponChanged(inventory.ActiveWeapon);
            }

            if (health != null)
            {
                health.OnDied += HandleDied;
            }
        }

        private void OnDisable()
        {
            if (inventory != null)
            {
                inventory.OnWeaponChanged -= HandleWeaponChanged;
            }

            if (health != null)
            {
                health.OnDied -= HandleDied;
            }
        }

        private void HandleWeaponChanged(WeaponInstance weapon)
        {
            ApplySprite(weapon != null ? weapon.Definition : null);
        }

        private void HandleDied()
        {
            if (heldRenderer != null)
            {
                heldRenderer.enabled = false;
            }
        }

        private void ApplySprite(WeaponDefinition definition)
        {
            if (heldRenderer == null)
            {
                return;
            }

            Sprite sprite = definition != null ? definition.Icon : null;
            CurrentSprite = sprite;
            heldRenderer.sprite = sprite;
            heldRenderer.enabled = sprite != null && (health == null || !health.IsDead);
        }

        private void LateUpdate()
        {
            if (heldRenderer == null)
            {
                return;
            }

            if (health != null && health.IsDead)
            {
                heldRenderer.enabled = false;
                return;
            }

            WeaponInstance active = inventory != null ? inventory.ActiveWeapon : null;
            if (active == null || active.Definition == null)
            {
                if (CurrentSprite != null)
                {
                    ApplySprite(null);
                }

                return;
            }

            if (heldRenderer.sprite != active.Definition.Icon)
            {
                ApplySprite(active.Definition);
            }

            if (heldRenderer.sprite == null)
            {
                return;
            }

            Vector2 aim = input != null ? input.AimDirection : Vector2.right;
            if (aim.sqrMagnitude <= 0.0001f)
            {
                aim = Vector2.right;
            }

            aim.Normalize();
            float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;

            // 子物体位于玩家局部空间：朝瞄准方向偏移、绕 Z 轴指向鼠标；朝左时垂直翻转避免枪身倒置
            heldRenderer.transform.localPosition = new Vector3(aim.x * holdOffset, aim.y * holdOffset, 0f);
            heldRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            heldRenderer.transform.localScale = new Vector3(heldScale, heldScale, 1f);
            heldRenderer.flipY = aim.x < -0.01f;
            heldRenderer.enabled = true;
            heldRenderer.sortingOrder = sortingOrder;
        }
    }
}
