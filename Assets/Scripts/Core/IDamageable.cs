namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 可受伤对象的统一契约。
    /// 为什么需要接口：子弹只关心「打中了能扣血的东西」，不应该知道对方是玩家还是敌人；
    /// 敌人攻击与子弹命中因此可以复用同一套伤害逻辑。
    /// </summary>
    public interface IDamageable
    {
        /// <summary>是否已死亡（用于跳过无效伤害与重复死亡触发）。</summary>
        bool IsDead { get; }

        /// <summary>受到一次伤害。</summary>
        /// <param name="damage">伤害描述，Amount 小于等于 0 时忽略。</param>
        void TakeDamage(DamageInfo damage);
    }
}
