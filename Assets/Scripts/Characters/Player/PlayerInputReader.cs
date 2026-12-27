using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 玩家输入读取器（旧 Input Manager 封装）。
    /// 为什么单独一层：PlayerController / WeaponController 只消费「意图」，不关心按键如何采集；
    /// 后续切换到新 Input System 时只改本类。
    /// 执行顺序设为 -100，保证每帧先采集输入、再由其他组件消费，避免一帧延迟。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public class PlayerInputReader : MonoBehaviour
    {
        [Header("Axes")]
        [SerializeField] private string horizontalAxis = "Horizontal";
        [SerializeField] private string verticalAxis = "Vertical";

        [Header("Keys")]
        [SerializeField] private KeyCode pauseKey = KeyCode.Escape;
        [SerializeField] private KeyCode reloadKey = KeyCode.R;
        [SerializeField] private KeyCode nextWeaponKey = KeyCode.Q;

        [Header("Aim")]
        [Tooltip("用于鼠标瞄准的相机；留空时使用 Camera.main。")]
        [SerializeField] private Camera aimCamera;
        [SerializeField] private Vector2 aimOriginOffset = new Vector2(0f, 0.4f);

        /// <summary>本帧移动方向，长度限制在 [0,1] 内（斜向不加速）。</summary>
        public Vector2 MoveDirection { get; private set; }

        /// <summary>本帧是否按下暂停键。</summary>
        public bool PausePressed { get; private set; }

        /// <summary>鼠标左键是否按住（持续开火）。</summary>
        public bool FireHeld { get; private set; }

        /// <summary>本帧是否按下换弹键。</summary>
        public bool ReloadPressed { get; private set; }

        /// <summary>本帧是否请求切换到下一把武器。</summary>
        public bool NextWeaponPressed { get; private set; }

        /// <summary>本帧按下的数字武器槽（1..3）；未按为 0。</summary>
        public int SwitchSlotPressed { get; private set; }

        /// <summary>从角色瞄准起点指向鼠标世界坐标的单位方向；相机不可用时为向右。</summary>
        public Vector2 AimDirection { get; private set; } = Vector2.right;

        private void Update()
        {
            Vector2 raw = new Vector2(
                Input.GetAxisRaw(horizontalAxis),
                Input.GetAxisRaw(verticalAxis));

            MoveDirection = Vector2.ClampMagnitude(raw, 1f);
            PausePressed = Input.GetKeyDown(pauseKey);

            FireHeld = Input.GetMouseButton(0);
            ReloadPressed = Input.GetKeyDown(reloadKey);
            NextWeaponPressed = Input.GetKeyDown(nextWeaponKey);

            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                SwitchSlotPressed = 1;
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                SwitchSlotPressed = 2;
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                SwitchSlotPressed = 3;
            }
            else
            {
                SwitchSlotPressed = 0;
            }

            UpdateAimDirection();
        }

        private void UpdateAimDirection()
        {
            Camera cam = aimCamera != null ? aimCamera : Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 mouseWorld = cam.ScreenToWorldPoint(Input.mousePosition);
            Vector2 aimOrigin = (Vector2)transform.position + aimOriginOffset;
            Vector2 toMouse = (Vector2)mouseWorld - aimOrigin;

            if (toMouse.sqrMagnitude > 0.0001f)
            {
                AimDirection = toMouse.normalized;
            }
        }
    }
}
