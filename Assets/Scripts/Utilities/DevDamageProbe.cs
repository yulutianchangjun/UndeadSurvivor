using UnityEngine;
using UndeadSurvivor.Characters;

namespace UndeadSurvivor.Utilities
{
    /// <summary>
    /// 【临时调试工具】阶段二用于手动验证玩家「受伤 / 死亡」流程的按键探针。
    /// H：造成一次普通伤害；K：造成致死伤害。
    /// 阶段三接入敌人攻击后应删除本组件（或取消勾选 enable）。
    /// </summary>
    [DisallowMultipleComponent]
    public class DevDamageProbe : MonoBehaviour
    {
        [SerializeField] private bool enable = true;
        [SerializeField] private CharacterHealth target;
        [SerializeField] private KeyCode damageKey = KeyCode.H;
        [SerializeField] private KeyCode lethalKey = KeyCode.K;
        [SerializeField, Min(1)] private int damageAmount = 10;

        private void Update()
        {
            if (!enable || target == null || target.IsDead)
            {
                return;
            }

            if (Input.GetKeyDown(damageKey))
            {
                target.TakeDamage(damageAmount);
            }

            if (Input.GetKeyDown(lethalKey))
            {
                target.TakeDamage(target.MaxHealth * 100);
            }
        }
    }
}
