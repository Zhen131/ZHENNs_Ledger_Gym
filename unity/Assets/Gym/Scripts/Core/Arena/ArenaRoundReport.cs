// 这个文件管一个回合走完以后结算页要的那张单子。
// 单子上有两边各七样数、谁多多少钱、离门槛还差多少。
// 它不管这些数怎么一天天走出来（ArenaRoundFeed.cs），门槛和得分怎么判在 ArenaScore.cs。
// 一条决定：画面上要两数相减的地方都在这里算好，画面层不自己算。
// 例如多出的钱、离线几个点。
// 2026-12-03 定（W28 68B「做什么」最后一段：底座缺画面要的数就在底座里加）。

using Gym.Core.Evaluation;

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类是一边（智能体或对手）走完一回合的结果，结算页那张对比表的一列。
    /// 举例：dd-0.5-s4-20261203 熊市 → 年底 $7,107、收益 −28.93%、回撤 30.46%、换档 4 次、买卖 11 笔、手续费 $19.50。
    /// </summary>
    public sealed class ArenaSideResult
    {
        /// <summary>这个构造函数记下一边的成绩：整段的指标、换档次数和回合得分。</summary>
        public ArenaSideResult(EpisodeMetrics metrics, int dialChanges, double roundScore)
        {
            FinalEquity = metrics.FinalEquity;
            Return = metrics.TotalReturn;
            MaxDrawdown = metrics.MaxDrawdown;
            Trades = metrics.Trades;
            FeesPaid = metrics.FeesPaid;
            DialChanges = dialChanges;
            RoundScore = roundScore;
        }

        /// <summary>年底资产：最后一根收盘时的总资产（USDT）。</summary>
        public double FinalEquity { get; }
        /// <summary>这一回合的收益，和评估流水的 total_return 同一个数。</summary>
        public double Return { get; }
        /// <summary>这一回合的最深回撤，和评估流水的 max_drawdown 同一个数。</summary>
        public double MaxDrawdown { get; }
        /// <summary>换档次数：前后两天选的档不一样就算一次。</summary>
        public int DialChanges { get; }
        /// <summary>调仓规则替它做的买卖笔数，和评估流水的 trades 同一个数。</summary>
        public int Trades { get; }
        /// <summary>一共付的手续费（USDT），和评估流水的 fees_paid 同一个数。</summary>
        public double FeesPaid { get; }
        /// <summary>回合得分：收益 ÷ max(最深回撤, 0.01)。</summary>
        public double RoundScore { get; }
    }

    /// <summary>
    /// 这个类是结算页的整张单子：成绩单、两边的结果，和几样两数相减的数。
    /// 举例：熊市，智能体年底 7,107、对手 6,175 → 多出的钱约 933（两边的精确值相减）；回撤线 41.32%、智能体 30.46% → 离线 10.86 个点。
    /// </summary>
    public sealed class ArenaRoundReport
    {
        /// <summary>这个构造函数把成绩单和两边的结果合在一起，再算出多出的钱和离线多远。</summary>
        public ArenaRoundReport(ArenaRoundScore score, ArenaSideResult agent, ArenaSideResult opponent)
        {
            Score = score ?? throw new System.ArgumentNullException(nameof(score));
            Agent = agent ?? throw new System.ArgumentNullException(nameof(agent));
            Opponent = opponent ?? throw new System.ArgumentNullException(nameof(opponent));
            EquityLead = agent.FinalEquity - opponent.FinalEquity;
            ThresholdMargin = Margin(score);
            OpponentScoredHigher = ArenaScore.Round4(score.OpponentScore) > ArenaScore.Round4(score.AgentScore);
        }

        /// <summary>这一回合的成绩单：门槛、过没过、两边得分。</summary>
        public ArenaRoundScore Score { get; }
        /// <summary>哪一个回合。</summary>
        public ArenaRound Round => Score.Round;
        /// <summary>智能体这一边。</summary>
        public ArenaSideResult Agent { get; }
        /// <summary>对手「永远 50%」这一边。</summary>
        public ArenaSideResult Opponent { get; }
        /// <summary>智能体年底比对手多多少钱，少的时候是负数。</summary>
        public double EquityLead { get; }

        /// <summary>
        /// 智能体离门槛还有多远（比例），站在好的一边是正数，回暖回合是 null。
        /// 回撤线：门槛 − 智能体的最深回撤；收益线：智能体的收益 − 门槛。
        /// 举例：回撤线 0.4132、智能体回撤 0.5007 → −0.0875，也就是比线深了 8.75 个点。
        /// </summary>
        public double? ThresholdMargin { get; }

        /// <summary>
        /// 对手的回合得分比智能体的高：两边先四舍五入到 4 位小数再比，和判门槛同一个舍法。
        /// 举例：智能体 −0.9498、对手 −0.9258 → true。
        /// </summary>
        public bool OpponentScoredHigher { get; }

        /// <summary>智能体在这一回合出局了：有门槛、而且判没过。</summary>
        public bool KnockedOut => Score.Verdict == ArenaVerdict.Fail;

        /// <summary>这个函数按门槛种类算离线多远，没有门槛时返回 null。</summary>
        static double? Margin(ArenaRoundScore score)
        {
            if (!score.ThresholdValue.HasValue) return null;
            double line = score.ThresholdValue.Value;
            return score.Round.Threshold == ArenaThresholdKind.Drawdown ? line - score.AgentMaxDrawdown : score.AgentReturn - line;
        }
    }
}
