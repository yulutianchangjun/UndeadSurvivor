using System.Collections;
using UnityEngine;

namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 角色动画表现组件。
    /// 设计要点：只做「把状态/参数翻译成 Animator 参数、朝向、受击闪烁」，
    /// 不读取输入、不判断游戏状态。Animator 参数名集中为静态 Hash，避免每帧字符串比较。
    /// 玩家与敌人共用同一套参数约定（IsMove / Die），后续可扩展 Attack / Reload。
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterAnimation : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Hurt Flash")]
        [SerializeField] private Color hurtFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
        [SerializeField, Min(0.01f)] private float hurtFlashDuration = 0.12f;

        private static readonly int IsMoveHash = Animator.StringToHash("IsMove");
        private static readonly int DieHash = Animator.StringToHash("Die");

        private Color _baseColor = Color.white;
        private Coroutine _flashRoutine;

        private void Awake()
        {
            if (spriteRenderer != null)
            {
                _baseColor = spriteRenderer.color;
            }
        }

        private void OnDisable()
        {
            // 防止对象被禁用时停在闪烁色上
            RestoreColor();
        }

        /// <summary>按水平方向设置朝向（0 表示保持原朝向）。</summary>
        public void SetFacing(float horizontal)
        {
            if (spriteRenderer == null || Mathf.Approximately(horizontal, 0f))
            {
                return;
            }

            spriteRenderer.flipX = horizontal < 0f;
        }

        /// <summary>设置移动动画参数。</summary>
        public void SetMoving(bool isMoving)
        {
            if (animator != null)
            {
                animator.SetBool(IsMoveHash, isMoving);
            }
        }

        /// <summary>播放死亡动画（停止移动并触发 Die）。</summary>
        public void PlayDeath()
        {
            if (animator == null)
            {
                return;
            }

            animator.SetBool(IsMoveHash, false);
            animator.SetTrigger(DieHash);
        }

        /// <summary>受击闪烁反馈。使用缩放时间，游戏暂停时自然停住；重复受伤会重置计时。</summary>
        public void FlashHurt()
        {
            if (spriteRenderer == null || !isActiveAndEnabled)
            {
                return;
            }

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
            }

            _flashRoutine = StartCoroutine(FlashHurtRoutine());
        }

        private IEnumerator FlashHurtRoutine()
        {
            spriteRenderer.color = hurtFlashColor;
            yield return new WaitForSeconds(hurtFlashDuration);
            spriteRenderer.color = _baseColor;
            _flashRoutine = null;
        }

        /// <summary>
        /// 设置外观（占位差异化：用色偏 + 缩放区分同素材的不同怪物；也可用于重置为白色/原始大小）。
        /// 会同时更新内部 _baseColor，后续受击闪烁结束后恢复的是该色调而不是白色。
        /// </summary>
        /// <param name="tint">基础色调（alpha 固定为 1）。</param>
        /// <param name="uniformScale">统一缩放（&lt;= 0 按 1 处理）。</param>
        public void SetLook(Color tint, float uniformScale)
        {
            tint.a = 1f;
            _baseColor = tint;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = _baseColor;
            }

            float scale = uniformScale > 0.01f ? uniformScale : 1f;
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>
        /// 对象池复用/重新出生时把视觉状态恢复到初始：恢复颜色、朝向，重置 Animator 到默认状态。
        /// </summary>
        public void ResetVisual()
        {
            RestoreColor();

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = false;
            }

            if (animator != null)
            {
                animator.Rebind();
                animator.SetBool(IsMoveHash, false);
                animator.Update(0f);
            }
        }

        private void RestoreColor()
        {
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.color = _baseColor;
            }
        }
    }
}
