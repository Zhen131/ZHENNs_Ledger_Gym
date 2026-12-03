// 这个文件管一场观战的流程：有哪几步、先后顺序、按空格和 R 往哪走。
// 它不管每一步画什么（ArenaView 和三个新画面），也不推 Agent（ArenaController）。
// 一条决定：每个回合都是开场 → 观战 → 结算，三个回合走完是总分；观战走到最后一天自己进结算。
// 2026-12-03 定（W28 68B「做什么」第 1 条；「会变的东西」流程放第 2 级、只在这里写一次）。

using Gym.Core.Arena;
using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>一场观战走到哪一步了。</summary>
    public enum ArenaPhase
    {
        /// <summary>回合开场：两边的资料和这一回合的任务，按空格开始。</summary>
        Intro,
        /// <summary>观战主画面：一天一天往前走。</summary>
        Watch,
        /// <summary>回合结算：印章、对比表、两句话，按空格下一回合。</summary>
        Result,
        /// <summary>三回合总分，按 R 回到第一回合开场。</summary>
        Final,
    }

    /// <summary>流程里的一站：哪一步、第几个回合（从 0 数，按 ArenaRounds.All 的顺序）。</summary>
    public readonly struct ArenaStop
    {
        /// <summary>这个构造函数记下一站。</summary>
        public ArenaStop(ArenaPhase phase, int round)
        {
            Phase = phase;
            Round = round;
        }

        /// <summary>哪一步。</summary>
        public ArenaPhase Phase { get; }
        /// <summary>第几个回合，从 0 数；总分那一站是最后一个回合。</summary>
        public int Round { get; }

        /// <summary>这个函数把一站写成「Intro 0」这样，测试和日志用。</summary>
        public override string ToString() => $"{Phase} {Round}";
    }

    /// <summary>这个类是流程的全部规矩，每一条只写在这里。</summary>
    public static class ArenaFlow
    {
        /// <summary>空格：开场时开始观战，结算时去下一回合（最后一个回合去总分）。</summary>
        public const KeyCode NextKey = KeyCode.Space;

        /// <summary>
        /// 这个函数回答一场从哪一站开始：选了哪个回合，就从那一回合的开场开始。
        /// 举例：从菜单选了第 2 回合 → 答「开场，回合 1」。
        /// </summary>
        public static ArenaStop Start(ArenaRound chosen) => new ArenaStop(ArenaPhase.Intro, chosen.Order);

        /// <summary>
        /// 这个函数回答按空格以后去哪一站。观战和总分时空格不管用，原地不动。
        /// 举例：第 3 回合的结算 → 答总分；第 1 回合的开场 → 答第 1 回合的观战。
        /// </summary>
        public static ArenaStop Next(ArenaStop at)
        {
            switch (at.Phase)
            {
                case ArenaPhase.Intro: return new ArenaStop(ArenaPhase.Watch, at.Round);
                case ArenaPhase.Result:
                    return at.Round + 1 < ArenaRounds.All.Count
                        ? new ArenaStop(ArenaPhase.Intro, at.Round + 1)
                        : new ArenaStop(ArenaPhase.Final, at.Round);
                default: return at;
            }
        }

        /// <summary>这个函数回答观战走到最后一天以后去哪：同一回合的结算。别的时候原地不动。</summary>
        public static ArenaStop RoundOver(ArenaStop at) =>
            at.Phase == ArenaPhase.Watch ? new ArenaStop(ArenaPhase.Result, at.Round) : at;

        /// <summary>
        /// 这个函数回答按 R 以后去哪一站。
        /// 观战和结算时回到这一回合的第一天；总分时回到第一回合的开场；开场时不动。
        /// 举例：总分 → 答「开场，回合 0」；第 2 回合结算 → 答「观战，回合 1」。
        /// </summary>
        public static ArenaStop Restart(ArenaStop at)
        {
            switch (at.Phase)
            {
                case ArenaPhase.Watch:
                case ArenaPhase.Result: return new ArenaStop(ArenaPhase.Watch, at.Round);
                case ArenaPhase.Final: return new ArenaStop(ArenaPhase.Intro, 0);
                default: return at;
            }
        }

        /// <summary>
        /// 这个函数回答开场时按暂停或走一天以后去哪。
        /// 答：直接进这一回合的观战，再照常暂停或走一天。
        /// 为什么：第 67 批的按键 P、N 在开场时也要管用，不用先按空格。
        /// </summary>
        public static ArenaStop PlayKey(ArenaStop at) =>
            at.Phase == ArenaPhase.Intro ? new ArenaStop(ArenaPhase.Watch, at.Round) : at;
    }
}
