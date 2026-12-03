// 这个文件管观战的三个回合：叫什么、按什么顺序、各用哪一种门槛。
// 它不管门槛怎么比、得分怎么算（ArenaScore.cs），也不管回合的日期（gym-config.json）。
// 一条决定：熊市只有回撤线、牛市只有收益线、回暖没有门槛只计分；测试段不在名单里。
// 2026-12-03 定（W28 64A 追加节第二条、第三节第 5 条）。

using System;
using System.Collections.Generic;

namespace Gym.Core.Arena
{
    /// <summary>一个回合用哪一种门槛：回撤线、收益线，或者没有门槛。</summary>
    public enum ArenaThresholdKind
    {
        /// <summary>回撤线：智能体的最深回撤不超过对手这一回合的最深回撤才算过。</summary>
        Drawdown,
        /// <summary>没有门槛：只计分，判定写「不适用」。</summary>
        None,
        /// <summary>收益线：智能体的收益不低于对手这一回合的收益才算过。</summary>
        Return,
    }

    /// <summary>一个回合：段名（就是 gym-config.json 里评估段的名字）和它的门槛种类。</summary>
    public sealed class ArenaRound
    {
        /// <summary>这个构造函数只给 <see cref="ArenaRounds"/> 用，名单只在那里定义一次。</summary>
        internal ArenaRound(string name, ArenaThresholdKind threshold, int order)
        {
            Name = name;
            Threshold = threshold;
            Order = order;
        }

        /// <summary>段名，例如 validation-bear。</summary>
        public string Name { get; }
        /// <summary>这个回合的门槛种类。</summary>
        public ArenaThresholdKind Threshold { get; }
        /// <summary>在三回合里排第几（从 0 数）：熊市 0、回暖 1、牛市 2，总分按这个顺序相加。</summary>
        public int Order { get; }

        /// <summary>这个函数把回合写成段名，日志和报错里用。</summary>
        public override string ToString() => Name;
    }

    /// <summary>
    /// 这个类是观战的回合名单，只定义一次。
    /// Python 那份在 scripts/eval/score_round3.py 的 SEGMENTS 和两个门槛函数里，
    /// 两边靠 scripts/eval/arena-score-cases.json 比对。
    /// </summary>
    public static class ArenaRounds
    {
        /// <summary>2022 年熊市：只有回撤线。</summary>
        public static readonly ArenaRound Bear = new ArenaRound("validation-bear", ArenaThresholdKind.Drawdown, 0);
        /// <summary>2023-01～2024-08 回暖：没有门槛，只计分。</summary>
        public static readonly ArenaRound Recovery = new ArenaRound("validation-recovery", ArenaThresholdKind.None, 1);
        /// <summary>2024-09～2025-08 牛市：只有收益线。</summary>
        public static readonly ArenaRound Bull = new ArenaRound("validation", ArenaThresholdKind.Return, 2);

        /// <summary>三个回合，按熊市、回暖、牛市的顺序；测试段不在里面。</summary>
        public static IReadOnlyList<ArenaRound> All { get; } = Array.AsReadOnly(new[] { Bear, Recovery, Bull });

        /// <summary>报错时列出能用的段名，例如「validation-bear, validation-recovery, validation」。</summary>
        public static string NamesText => string.Join(", ", NameList());

        /// <summary>这个函数按段名找回合，大小写要完全一样；不在名单里（例如 test）时返回 false。</summary>
        public static bool TryGet(string name, out ArenaRound round)
        {
            foreach (ArenaRound candidate in All)
            {
                if (candidate.Name != name) continue;
                round = candidate;
                return true;
            }
            round = null;
            return false;
        }

        /// <summary>
        /// 这个函数按段名找回合，找不到就抛错。
        /// 出错：名字不在名单里时抛 ArgumentException，写明收到的名字和能用的名字。
        /// </summary>
        public static ArenaRound Get(string name)
        {
            if (TryGet(name, out ArenaRound round)) return round;
            throw new ArgumentException($"'{name}' is not an arena round; use {NamesText}", nameof(name));
        }

        /// <summary>这个函数按顺序列出三个段名。</summary>
        static List<string> NameList()
        {
            var names = new List<string>();
            foreach (ArenaRound round in All) names.Add(round.Name);
            return names;
        }
    }
}
