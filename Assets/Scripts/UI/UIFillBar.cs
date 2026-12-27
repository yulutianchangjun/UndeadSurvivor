using UnityEngine;
using UnityEngine.UI;

namespace UndeadSurvivor.UI
{
    /// <summary>
    /// 简易进度条：通过调整填充 Image 的 anchorMax.x 表现比例（无需 Filled 精灵，纯色矩形即可）。
    /// 仅负责显示，不持有任何业务数据。
    /// </summary>
    [DisallowMultipleComponent]
    public class UIFillBar : MonoBehaviour
    {
        [SerializeField] private RectTransform fill;

        /// <summary>设置进度。max &lt;= 0 时显示为 0。</summary>
        public void SetProgress(float current, float max)
        {
            if (fill == null)
            {
                return;
            }

            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            Vector2 anchorMax = fill.anchorMax;
            anchorMax.x = ratio;
            fill.anchorMax = anchorMax;

            // 同步 sibling anchors 尺寸（anchorMax 变化后 offset 保持 0 即可自适应）
            fill.offsetMax = Vector2.zero;
            fill.offsetMin = Vector2.zero;
        }
    }
}
