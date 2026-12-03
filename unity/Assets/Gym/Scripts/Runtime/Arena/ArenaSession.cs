// 这个文件管这一场观战里不变的那些事：看哪个模型、哪个币、哪个回合。
// 还有三个回合各是哪段日子，旋钮有哪几档。
// 它不管每天的数（观战底座的 ArenaRoundFeed），也不管画面（ArenaView）。
// 一条决定：回合的年月从 gym-config.json 的段日期写出来，画面不另写日期。
// 2026-12-03 定（W28 67B「做什么」第 1 条；同一样东西只定义一次，见开发规矩第二节）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Market;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是一场观战里不变的信息，画面开场时拿到一次。</summary>
    public sealed class ArenaSession
    {
        /// <summary>
        /// 这个构造函数记下这一场的信息。<paramref name="segments"/> 按回合名单的顺序给三段日子。
        /// 出错：段数不是三段时抛 ArgumentException。
        /// </summary>
        public ArenaSession(ArenaRound round, IReadOnlyList<SegmentSpec> segments, string modelName, string symbol,
            IReadOnlyList<double> levels, double band, ObservationSet observationSet)
        {
            Round = round ?? throw new ArgumentNullException(nameof(round));
            if (segments == null || segments.Count != ArenaRounds.All.Count)
                throw new ArgumentException($"need the dates of the {ArenaRounds.All.Count} rounds in the order {ArenaRounds.NamesText}", nameof(segments));
            Segments = segments;
            ModelName = modelName ?? "";
            Symbol = symbol ?? "";
            Levels = levels ?? throw new ArgumentNullException(nameof(levels));
            Band = band;
            ObservationSet = observationSet;
        }

        /// <summary>正在看的回合。</summary>
        public ArenaRound Round { get; }
        /// <summary>三个回合在 gym-config.json 里的段，按熊市、回暖、牛市排。</summary>
        public IReadOnlyList<SegmentSpec> Segments { get; }
        /// <summary>模型叫什么（导入后的文件名），画面上的小牌子用。</summary>
        public string ModelName { get; }
        /// <summary>哪个币，例如 BTCUSDT。</summary>
        public string Symbol { get; }
        /// <summary>旋钮的三档，例如 0.3、0.5、0.7。</summary>
        public IReadOnlyList<double> Levels { get; }
        /// <summary>允许偏离目标多少才由规则调回去，例如 0.05。</summary>
        public double Band { get; }
        /// <summary>模型用哪一档观测。</summary>
        public ObservationSet ObservationSet { get; }

        /// <summary>
        /// 这个函数把一个回合的日子写成年月：同一年写年份，跨年写起止年月。
        /// 举例：2022-01-01～2022-12-31 → 答 "2022"；2023-01-01～2024-08-31 → 答 "2023-01～2024-08"。
        /// </summary>
        public string Period(ArenaRound round)
        {
            SegmentSpec s = Segments[round.Order];
            return s.StartDate.Year == s.EndDate.Year && s.StartDate.Month == 1 && s.EndDate.Month == 12
                ? s.StartDate.Year.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : $"{s.StartDate:yyyy-MM}～{s.EndDate:yyyy-MM}";
        }
    }
}
