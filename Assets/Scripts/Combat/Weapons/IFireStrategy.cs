using UnityEngine;

namespace UndeadSurvivor.Combat
{
    /// <summary>
    /// 一次开火行为需要的全部输入（不可变数据包）。
    /// 为什么用只读结构体：策略实现只读取开火瞬间的快照（方向、伤害、位置），
    /// 不应反向访问 PlayerController 或武器内部状态，避免策略与调用方耦合；同时避免每次开火产生 GC。
    /// </summary>
    public readonly struct FireContext
    {
        public FireContext(
            WeaponDefinition definition,
            Vector2 origin,
            Vector2 direction,
            float damage,
            GameObject owner,
            MonoBehaviour coroutineHost,
            bool isCritical = false)
        {
            Definition = definition;
            Origin = origin;
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Damage = damage;
            Owner = owner;
            CoroutineHost = coroutineHost;
            IsCritical = isCritical;
        }

        /// <summary>开火使用的武器配置。</summary>
        public WeaponDefinition Definition { get; }

        /// <summary>枪口世界坐标。</summary>
        public Vector2 Origin { get; }

        /// <summary>单位开火方向。</summary>
        public Vector2 Direction { get; }

        /// <summary>本次开火计算后的单发伤害（阶段五会叠加玩家属性）。</summary>
        public float Damage { get; }

        /// <summary>开火者（用于子弹忽略自身）。</summary>
        public GameObject Owner { get; }

        /// <summary>需要延时/协程行为时（Burst）可用的宿主 MonoBehaviour。</summary>
        public MonoBehaviour CoroutineHost { get; }

        /// <summary>本次开火是否判定为暴击（数值 Damage 已包含暴击倍率；此标记供飘字/音效等反馈使用）。</summary>
        public bool IsCritical { get; }
    }

    /// <summary>
    /// 开火策略：把「如何从一个开火意图生成弹丸」抽象出来。
    /// 为什么用策略模式：不同枪械只是弹丸生成方式不同，新增「蓄力/环形弹幕」只需新增实现，
    /// 不需要在 WeaponController 里堆 if/else，也不影响弹药、冷却、换弹逻辑。
    /// </summary>
    public interface IFireStrategy
    {
        /// <summary>执行一次开火，按需从对象池生成弹丸。</summary>
        void Fire(in FireContext context);
    }
}
