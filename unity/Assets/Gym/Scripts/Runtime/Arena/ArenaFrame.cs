// 这个文件管画面每一帧要画的那一份东西。
// 里面有这一场、这一回合的数据、走到第几天、播放的状态。
// 它不算数（数都在观战底座的 ArenaRoundFeed 里），只把它们捆在一起交给画面的各块。
// 一条决定：还没走第一天时 Day 是 null，画面各块显示占位的「—」，不拿开局现金去凑。
// 2026-12-03 定（W28 67B「做什么」最后一句：画面上的数全部取自底座）。

using System.Collections.Generic;
using Gym.Core.Arena;

namespace Gym.Runtime.Arena
{
    /// <summary>这个结构是播放的状态：暂停没有、走完没有、每秒几天。</summary>
    public readonly struct ArenaStatus
    {
        /// <summary>这个构造函数记下播放的状态。</summary>
        public ArenaStatus(bool paused, bool finished, float daysPerSecond)
        {
            Paused = paused;
            Finished = finished;
            DaysPerSecond = daysPerSecond;
        }

        /// <summary>暂停着。</summary>
        public bool Paused { get; }
        /// <summary>这一回合走完了，画面停在最后一天。</summary>
        public bool Finished { get; }
        /// <summary>现在每秒走几天。</summary>
        public float DaysPerSecond { get; }
    }

    /// <summary>这个类是画面这一次要画的全部东西。</summary>
    public sealed class ArenaFrame
    {
        /// <summary>这个构造函数把这一场、这一回合的数据和走到哪一天捆在一起；<paramref name="dayIndex"/> 为 −1 表示还没走。</summary>
        public ArenaFrame(ArenaSession session, ArenaRoundFeed feed, int dayIndex, ArenaStatus status)
        {
            Session = session;
            Feed = feed;
            DayIndex = feed == null ? -1 : System.Math.Min(dayIndex, feed.Days.Count - 1);
            Status = status;
        }

        /// <summary>这一场不变的信息。</summary>
        public ArenaSession Session { get; }
        /// <summary>这一回合的每天一份数据（观战底座）。</summary>
        public ArenaRoundFeed Feed { get; }
        /// <summary>画到第几天（从 0 数）；还没走时是 −1。</summary>
        public int DayIndex { get; }
        /// <summary>播放的状态。</summary>
        public ArenaStatus Status { get; }

        /// <summary>画到的那一天；还没走时是 null。</summary>
        public ArenaDay Day => DayIndex >= 0 ? Feed.Days[DayIndex] : null;
        /// <summary>到画到的那一天为止走过的天。</summary>
        public IReadOnlyList<ArenaDay> Days => Feed?.Days;
        /// <summary>这一回合一共几天（对手整段走完的天数）。</summary>
        public int DayCount => Feed?.OpponentDayCount ?? 0;
    }
}
