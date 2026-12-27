using System;

namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 跨系统的事件广播中心。
    /// 使用约定（为什么这样限制）：
    /// 1. 这里只承载「一对多通知」，且事件必须能写清发布者与订阅者；
    /// 2. 有返回值、需要失败原因的同步业务（购买、抽增幅、查询剩余怪数）不走事件，
    ///    由对应 Manager 的方法返回结果对象；
    /// 3. 订阅者必须在 OnEnable/OnDisable 成对订阅/退订，防止对象销毁后仍被回调；
    /// 4. 事件按阶段逐步补充，每个事件都要在注释中写明发布者。
    /// </summary>
    public static class GameEvents
    {
        /// <summary>
        /// 玩家死亡。发布者：PlayerController（响应 CharacterHealth.OnDied 后发布）；订阅者：GameManager。
        /// </summary>
        public static event Action PlayerDied;

        /// <summary>发布玩家死亡事件。</summary>
        public static void RaisePlayerDied()
        {
            PlayerDied?.Invoke();
        }
    }
}
