using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 玩家输入读取器（旧 Input Manager 封装）。
    /// 为什么单独一层：PlayerController 只消费「意图」，不关心按键如何采集；
    /// 后续切换到新 Input System 时只改本类。
    /// 执行顺序设为 -100，保证每帧先采集输入、再由 PlayerController 消费，避免一帧延迟。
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

        /// <summary>本帧的移动方向，长度已限制在 [0,1] 内（斜向不加速）。</summary>
        public Vector2 MoveDirection { get; private set; }

        /// <summary>本帧是否按下暂停键。</summary>
        public bool PausePressed { get; private set; }

        private void Update()
        {
            Vector2 raw = new Vector2(
                Input.GetAxisRaw(horizontalAxis),
                Input.GetAxisRaw(verticalAxis));

            MoveDirection = Vector2.ClampMagnitude(raw, 1f);
            PausePressed = Input.GetKeyDown(pauseKey);
        }
    }
}
