// 这个文件管一个回合的成绩单：两边的收益、最深回撤、回合得分，门槛数值和过没过。
// 它不管这些数怎么一天天走出来（ArenaRoundFeed.cs），三回合怎么合起来在 ArenaTrio.cs。
// 一条决定：门槛数值取对手这一回合实跑的成绩，不写死。
// 2026-12-03 定（W28 64A 第三节第 3 条）。

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类是一个回合的成绩单。四个原始数（两边的收益和最深回撤）一给，别的都按 <see cref="ArenaScore"/> 算出来。
    /// 举例：熊市，智能体收益 −0.2893、回撤 0.3046，对手回撤 0.4132 → 回撤线 0.4132，判过。
    /// </summary>
    public sealed class ArenaRoundScore
    {
        /// <summary>这个构造函数记下一个回合两边的收益和最深回撤，再算出得分和门槛。</summary>
        public ArenaRoundScore(ArenaRound round, double agentReturn, double agentMaxDrawdown, double opponentReturn,
            double opponentMaxDrawdown)
        {
            Round = round ?? throw new System.ArgumentNullException(nameof(round));
            AgentReturn = agentReturn;
            AgentMaxDrawdown = agentMaxDrawdown;
            OpponentReturn = opponentReturn;
            OpponentMaxDrawdown = opponentMaxDrawdown;
            AgentScore = ArenaScore.RoundScore(agentReturn, agentMaxDrawdown);
            OpponentScore = ArenaScore.RoundScore(opponentReturn, opponentMaxDrawdown);
            ThresholdValue = ArenaScore.ThresholdValue(round.Threshold, opponentReturn, opponentMaxDrawdown);
            Verdict = ArenaScore.Judge(round.Threshold, agentReturn, agentMaxDrawdown, opponentReturn, opponentMaxDrawdown);
        }

        /// <summary>哪一个回合。</summary>
        public ArenaRound Round { get; }
        /// <summary>智能体这一回合的收益，和评估流水的 total_return 同一个数。</summary>
        public double AgentReturn { get; }
        /// <summary>智能体这一回合的最深回撤，和评估流水的 max_drawdown 同一个数。</summary>
        public double AgentMaxDrawdown { get; }
        /// <summary>对手「永远 50%」这一回合的收益。</summary>
        public double OpponentReturn { get; }
        /// <summary>对手这一回合的最深回撤，画面也要显示它。</summary>
        public double OpponentMaxDrawdown { get; }
        /// <summary>智能体的回合得分：收益 ÷ max(最深回撤, 0.01)。</summary>
        public double AgentScore { get; }
        /// <summary>对手的回合得分，算法同上。</summary>
        public double OpponentScore { get; }
        /// <summary>门槛数值：回撤线是对手的最深回撤，收益线是对手的收益，回暖回合是 null。</summary>
        public double? ThresholdValue { get; }
        /// <summary>智能体过没过这一回合的门槛；回暖回合是「不适用」。</summary>
        public ArenaVerdict Verdict { get; }
    }
}
