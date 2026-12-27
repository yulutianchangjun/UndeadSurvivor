using UnityEngine;

namespace UndeadSurvivor.Utilities
{
    /// <summary>
    /// 简单相机跟随：平滑跟随目标，并把视野限制在地图边界内。
    /// 使用缩放时间，游戏暂停时相机自然静止。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = Vector2.zero;

        [Header("Smoothing")]
        [SerializeField, Min(0f)] private float smoothTime = 0.15f;

        [Header("Bounds")]
        [Tooltip("开启后相机视野不会超出 bounds 矩形。")]
        [SerializeField] private bool clampToBounds = true;
        [SerializeField] private Rect bounds = new Rect(-16f, -9f, 32f, 18f);

        private Camera _camera;
        private Vector3 _velocity;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            Vector3 desired = new Vector3(
                target.position.x + offset.x,
                target.position.y + offset.y,
                transform.position.z);

            if (clampToBounds && _camera != null && _camera.orthographic)
            {
                float halfHeight = _camera.orthographicSize;
                float halfWidth = halfHeight * _camera.aspect;

                // 当地图比视野更小时，直接居中，避免边界抖动
                float minX = bounds.xMin + halfWidth;
                float maxX = bounds.xMax - halfWidth;
                float minY = bounds.yMin + halfHeight;
                float maxY = bounds.yMax - halfHeight;

                desired.x = minX > maxX ? bounds.center.x : Mathf.Clamp(desired.x, minX, maxX);
                desired.y = minY > maxY ? bounds.center.y : Mathf.Clamp(desired.y, minY, maxY);
            }

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity, smoothTime);
        }
    }
}
