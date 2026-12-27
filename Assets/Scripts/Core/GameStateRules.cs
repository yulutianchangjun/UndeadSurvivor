namespace UndeadSurvivor.Core
{
    /// <summary>
    /// 全局游戏状态的规则表。
    /// 为什么单独存在：
    /// 1. 把「哪些状态时间流动 / 哪些状态允许玩家输入 / 状态之间怎么转」集中成纯函数，
    ///    新增状态时只改这里，而不是去 PlayerController、Enemy 等各处加 if。
    /// 2. 纯静态规则不依赖场景对象，可以直接写 EditMode 单元测试。
    /// </summary>
    public static class GameStateRules
    {
        /// <summary>该状态下游戏时间是否流动（对应 Time.timeScale 是否为 1）。</summary>
        public static bool AllowsTimeFlow(GameState state)
        {
            return state == GameState.MainMenu
                || state == GameState.Playing
                || state == GameState.Resting;
        }

        /// <summary>该状态对应的 Time.timeScale。暂停类状态统一为 0。</summary>
        public static float TimeScaleFor(GameState state)
        {
            return AllowsTimeFlow(state) ? 1f : 0f;
        }

        /// <summary>该状态下是否接受玩家操作（移动、开火等）。</summary>
        public static bool AllowsPlayerInput(GameState state)
        {
            return state == GameState.Playing || state == GameState.Resting;
        }

        /// <summary>该状态下是否属于战斗阶段（波次与敌人生成只在此时推进）。</summary>
        public static bool IsCombatActive(GameState state)
        {
            return state == GameState.Playing;
        }

        /// <summary>
        /// 判断状态转移是否合法。
        /// 规则：相同状态视为合法（调用方通常会提前短路，不产生事件）；
        /// 不允许的转移会在 GameManager 中被拒绝并输出警告，防止非法流程。
        /// </summary>
        public static bool CanTransition(GameState from, GameState to)
        {
            if (from == to)
            {
                return true;
            }

            switch (from)
            {
                case GameState.MainMenu:
                    return to == GameState.Playing;

                case GameState.Playing:
                    return to == GameState.Paused
                        || to == GameState.LevelUp
                        || to == GameState.Resting
                        || to == GameState.GameOver
                        || to == GameState.Treasure
                        || to == GameState.Victory;

                case GameState.Paused:
                    return to == GameState.Playing
                        || to == GameState.MainMenu;

                case GameState.Resting:
                    return to == GameState.Playing
                        || to == GameState.Shopping
                        || to == GameState.LevelUp
                        || to == GameState.GameOver
                        || to == GameState.Treasure
                        || to == GameState.Victory;

                case GameState.LevelUp:
                    return to == GameState.Playing
                        || to == GameState.Resting;

                case GameState.Treasure:
                    return to == GameState.Playing
                        || to == GameState.Resting;

                case GameState.Shopping:
                    return to == GameState.Resting;

                case GameState.GameOver:
                    return to == GameState.Playing
                        || to == GameState.MainMenu;

                case GameState.Victory:
                    return to == GameState.Playing
                        || to == GameState.MainMenu;

                default:
                    return false;
            }
        }
    }
}
