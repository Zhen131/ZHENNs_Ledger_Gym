// 这个文件管三回合都走完以后的总账：两边总分、两道门槛都过没有、谁赢。
// 它不管单个回合怎么打分（ArenaRoundScore.cs、ArenaScore.cs）。
// 一条决定：三个回合缺一个就不给总分，不拿两个回合凑。
// 2026-12-03 定（W28 66B 第 2.5 节「三回合」）。

using System;
using System.Collections.Generic;

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类是三回合的总账。
    /// 举例：dd-0.5-s4-20261203 对「永远 50%」→ 总分 2.8073 对 2.6351，两道门槛都过，智能体赢。
    /// </summary>
    public sealed class ArenaTrio
    {
        ArenaTrio(IReadOnlyList<ArenaRoundScore> rounds)
        {
            Rounds = rounds;
            var agent = new double[rounds.Count];
            var opponent = new double[rounds.Count];
            var verdicts = new ArenaVerdict[rounds.Count];
            for (int i = 0; i < rounds.Count; i++)
            {
                agent[i] = rounds[i].AgentScore;
                opponent[i] = rounds[i].OpponentScore;
                verdicts[i] = rounds[i].Verdict;
            }
            AgentTotal = ArenaScore.TotalScore(agent);
            OpponentTotal = ArenaScore.TotalScore(opponent);
            BothThresholdsPassed = ArenaScore.BothThresholdsPassed(verdicts);
            Winner = ArenaScore.Winner(AgentTotal, OpponentTotal);
        }

        /// <summary>三个回合的成绩单，按熊市、回暖、牛市排好。</summary>
        public IReadOnlyList<ArenaRoundScore> Rounds { get; }
        /// <summary>智能体的总分：三个回合得分的平均。</summary>
        public double AgentTotal { get; }
        /// <summary>对手的总分，算法同上。</summary>
        public double OpponentTotal { get; }
        /// <summary>智能体总分的 4 位小数（正好一半往远离 0 进）。</summary>
        public decimal AgentTotalRounded => ArenaScore.Round4(AgentTotal);
        /// <summary>对手总分的 4 位小数。</summary>
        public decimal OpponentTotalRounded => ArenaScore.Round4(OpponentTotal);
        /// <summary>
        /// 智能体的总分比对手多多少，少的时候是负数。
        /// 举例：2.8073 对 2.6351 → 约 0.1722。
        /// </summary>
        public double AgentLead => AgentTotal - OpponentTotal;
        /// <summary>智能体熊市过了回撤线、牛市过了收益线。</summary>
        public bool BothThresholdsPassed { get; }
        /// <summary>谁赢：总分各取 4 位小数后比。</summary>
        public ArenaWinner Winner { get; }

        /// <summary>
        /// 这个函数把三个回合的成绩单合成总账，给的顺序不要紧，会按名单排好。
        /// 出错：缺回合、多回合、同一回合给了两次时抛 ArgumentException，写明缺哪个。
        /// </summary>
        public static ArenaTrio From(IEnumerable<ArenaRoundScore> rounds)
        {
            if (rounds == null) throw new ArgumentNullException(nameof(rounds));
            var ordered = new ArenaRoundScore[ArenaRounds.All.Count];
            int given = 0;
            foreach (ArenaRoundScore round in rounds)
            {
                given++;
                int at = round.Round.Order;
                if (ordered[at] != null) throw new ArgumentException($"the round {round.Round} is given twice", nameof(rounds));
                ordered[at] = round;
            }
            var missing = new List<string>();
            for (int i = 0; i < ordered.Length; i++)
                if (ordered[i] == null) missing.Add(ArenaRounds.All[i].Name);
            if (missing.Count > 0 || given != ordered.Length)
                throw new ArgumentException($"the three rounds are not complete; missing {string.Join(", ", missing)}", nameof(rounds));
            return new ArenaTrio(Array.AsReadOnly(ordered));
        }
    }
}
