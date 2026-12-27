using System;
using UnityEngine;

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

        /// <summary>
        /// 任意敌人死亡。发布者：EnemyHealth（生命值归零后）；订阅者（阶段四接入）：WaveManager、DropManager 等。
        /// 参数为死亡敌人所在的 GameObject（Core 层不引用 Enemies 类型，订阅方按需 GetComponent）。
        /// </summary>
        public static event Action<GameObject> EnemyDied;

        /// <summary>发布敌人死亡事件。</summary>
        public static void RaiseEnemyDied(GameObject enemy)
        {
            EnemyDied?.Invoke(enemy);
        }

        /// <summary>新一波开始。发布者：WaveManager；订阅者：UI / 调试（阶段五＋可接波次提示）。参数为波次号。</summary>
        public static event Action<int> WaveStarted;

        /// <summary>发布新一波开始事件。</summary>
        public static void RaiseWaveStarted(int wave)
        {
            WaveStarted?.Invoke(wave);
        }

        /// <summary>一波清空进入休整。发布者：WaveManager；订阅者：UI / 调试等。参数为刚结束的波次号。</summary>
        public static event Action<int> WaveCompleted;

        /// <summary>发布一波结束事件。</summary>
        public static void RaiseWaveCompleted(int wave)
        {
            WaveCompleted?.Invoke(wave);
        }

        /// <summary>
        /// 特殊波次最后一个敌人死亡，请求掉落宝箱。发布者：WaveManager；
        /// 订阅者：TreasureManager（生成宝箱拾取物）。参数为掉落位置（死亡位置）。
        /// </summary>
        public static event Action<Vector3> TreasureRequested;

        /// <summary>发布宝箱掉落请求。</summary>
        public static void RaiseTreasureRequested(Vector3 position)
        {
            TreasureRequested?.Invoke(position);
        }
    }
}
