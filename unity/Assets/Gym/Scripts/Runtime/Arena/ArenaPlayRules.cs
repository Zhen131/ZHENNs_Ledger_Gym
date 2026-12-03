// 这个文件管试玩的几条规矩：哪个键选哪一档、开始前倒数几秒、默认多快。
// 还有没选模型时看哪一档行情数。
// 还有三方怎么排名次。
// 它不管人怎么走（Gym.Core.Arena 的 ArenaPlayer），也不管画面（ArenaPlayView）。
// 一条决定：名次只按资产从高到低排，一样多时按人、智能体、对手的顺序。
// 2026-12-03 定（W28 69B「做什么」第 2、6 条和「会变的东西」；「不做什么」第 3 条）。

using System;
using System.Collections.Generic;
using Gym.Core.Env;
using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>试玩画面上的一方：人、智能体、对手。</summary>
    public enum ArenaSide
    {
        /// <summary>上台试玩的人。</summary>
        Player,
        /// <summary>选好的模型。</summary>
        Agent,
        /// <summary>对手「永远 50%」。</summary>
        Rival,
    }

    /// <summary>这个类是试玩的规矩，每一条只写在这里。</summary>
    public static class ArenaPlayRules
    {
        /// <summary>选试玩的菜单。</summary>
        public const string MenuPath = "Gym/Arena/Play";

        /// <summary>键和档位下标的对照：1 是 30%，2 是 50%，3 是 70%；主键盘和小键盘都管用。</summary>
        public static readonly IReadOnlyList<(KeyCode key, int level)> LevelKeys = new[]
        {
            (KeyCode.Alpha1, 0), (KeyCode.Alpha2, 1), (KeyCode.Alpha3, 2),
            (KeyCode.Keypad1, 0), (KeyCode.Keypad2, 1), (KeyCode.Keypad3, 2),
        };

        /// <summary>开始前倒数 3 秒，画面中间写 3、2、1。</summary>
        public const float CountdownSeconds = 3;

        /// <summary>开局的速度：速度表里第二档，每秒 2 天，和观战一样。</summary>
        public const int StartSpeedIndex = ArenaLayout.StartSpeedIndex;

        /// <summary>
        /// 没选模型时人看哪一档行情数：long（41 个数），里面有四个涨跌、波动和离 90 天高点。
        /// 为什么不用配置里的 base：base 只有价格窗口和仓位，右栏「你看到的」那一格就空了。
        /// 观测档只改人看到的数，不改人怎么买卖。
        /// </summary>
        public const ObservationSet NoModelObservations = ObservationSet.Long;

        /// <summary>
        /// 这个函数按资产从高到低排三方（或两方），一样多时照给的顺序。
        /// 举例：人 9,136、智能体 9,148、对手 9,284 → 对手、智能体、人。
        /// </summary>
        public static List<(ArenaSide side, double equity)> Standings(IReadOnlyList<(ArenaSide side, double equity)> sides)
        {
            var order = new List<(ArenaSide side, double equity, int at)>();
            for (int i = 0; i < sides.Count; i++) order.Add((sides[i].side, sides[i].equity, i));
            order.Sort((a, b) => a.equity != b.equity ? b.equity.CompareTo(a.equity) : a.at.CompareTo(b.at));
            return order.ConvertAll(o => (o.side, o.equity));
        }

        /// <summary>这个函数回答一方排第几（从 1 数）；不在表里时抛 ArgumentException。</summary>
        public static int PlaceOf(IReadOnlyList<(ArenaSide side, double equity)> standings, ArenaSide who)
        {
            for (int i = 0; i < standings.Count; i++)
                if (standings[i].side == who) return i + 1;
            throw new ArgumentException($"{who} is not in the standings");
        }
    }
}
