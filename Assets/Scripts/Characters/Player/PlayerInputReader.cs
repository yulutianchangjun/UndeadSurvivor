using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 玩家输入读取器（旧 Input Manager 封装）。
    /// 为什么单独一层：PlayerController / WeaponController / MeleeController / PlayerDash 只消费「意图」，
    /// 不关心按键如何采集；后续切换到新 Input System 时只改本类。
    /// 执行顺序设为 -100，保证每帧先采集输入、再由其他组件消费，避免一帧延迟。
    /// 双击方向键（WASD / 方向键）在同一方向窗口内连续按两次 → 输出 DashPressed + DashDirection。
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
        [Tooltip("近战键（鼠标右键也可触发近战）。")]
        [SerializeField] private KeyCode meleeKey = KeyCode.F;

        [Header("Dash (Double Tap Move Key)")]
        [Tooltip("同一方向键连续按下两次的最大间隔（秒，真实时间）。")]
        [SerializeField, Range(0.1f, 0.5f)] private float dashDoubleTapWindow = 0.28f;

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

        /// <summary>本帧是否请求近战挥击（鼠标右键或 F）。</summary>
        public bool MeleePressed { get; private set; }

        /// <summary>本帧是否通过双击方向键触发冲刺。</summary>
        public bool DashPressed { get; private set; }

        /// <summary>本帧触发冲刺的方向（单位向量；未触发时为零向量）。</summary>
        public Vector2 DashDirection { get; private set; }

        /// <summary>从角色瞄准起点指向鼠标世界坐标的单位方向；相机不可用时为向右。</summary>
        public Vector2 AimDirection { get; private set; } = Vector2.right;

        private DoubleTapDetector _doubleTap;
        private KeyCode _effectiveMeleeKey;

        private void Awake()
        {
            _effectiveMeleeKey = meleeKey == KeyCode.None ? KeyCode.F : meleeKey;
            float window = dashDoubleTapWindow > 0.01f ? dashDoubleTapWindow : 0.28f;
            _doubleTap = new DoubleTapDetector(window);
        }

        private void Update()
        {
            Vector2 raw = new Vector2(
                Input.GetAxisRaw(horizontalAxis),
                Input.GetAxisRaw(verticalAxis));

            MoveDirection = Vector2.ClampMagnitude(raw, 1f);
            PausePressed = Input.GetKeyDown(pauseKey);

            FireHeld = Input.GetMouseButton(0);
            MeleePressed = Input.GetMouseButtonDown(1) || Input.GetKeyDown(_effectiveMeleeKey);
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

            UpdateDashInput();
            UpdateAimDirection();
        }

        /// <summary>
        /// 双击方向键检测：四个方向各自独立计时；双击命中时输出该方向作为冲刺方向。
        /// 使用 unscaledTime，避免暂停时计时异常（暂停期间冲刺本身会被 GameState 拦截）。
        /// </summary>
        private void UpdateDashInput()
        {
            DashPressed = false;
            DashDirection = Vector2.zero;

            if (_doubleTap == null)
            {
                return;
            }

            float now = Time.unscaledTime;

            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            {
                RegisterDashTap(0, Vector2.up, now);
            }

            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            {
                RegisterDashTap(1, Vector2.left, now);
            }

            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            {
                RegisterDashTap(2, Vector2.down, now);
            }

            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                RegisterDashTap(3, Vector2.right, now);
            }
        }

        private void RegisterDashTap(int directionIndex, Vector2 direction, float time)
        {
            if (_doubleTap.RegisterTap(directionIndex, time))
            {
                DashPressed = true;
                DashDirection = direction;
            }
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
