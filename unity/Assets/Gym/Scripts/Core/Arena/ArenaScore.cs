// 这个文件管观战怎么打分：回合得分、三回合总分、门槛过没过、谁赢。
// 它不管收益和最深回撤怎么算（Metrics.cs），也不管每小时的奖励（TradingEnv.cs）。
// 一条决定：算法照抄 scripts/eval/score_round3.py，比数前两边都四舍五入到 4 位小数，正好一半往远离 0 进。
// 2026-12-03 定（W28 64A 第三节第 3 条；脚本的规矩是 W22 22A 第二节第 3 条及追加节）。

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Gym.Core.Arena
{
    /// <summary>一个门槛的判定：过、没过，或者这个回合没有门槛。</summary>
    public enum ArenaVerdict
    {
        /// <summary>过了（压线也算过）。</summary>
        Pass,
        /// <summary>没过。</summary>
        Fail,
        /// <summary>这个回合没有门槛，只计分。</summary>
        NotApplicable,
    }

    /// <summary>三回合比完谁赢：智能体、对手，或者四位小数后一样，算平。</summary>
    public enum ArenaWinner
    {
        /// <summary>智能体的总分高。</summary>
        Agent,
        /// <summary>对手的总分高。</summary>
        Opponent,
        /// <summary>四位小数后一样。</summary>
        Tie,
    }

    /// <summary>
    /// 这个类是观战打分的全部算法，每样只定义一次。
    /// Python 那份在 score_round3.py，两边靠 arena-score-cases.json 比对，算出来逐位相同。
    /// </summary>
    public static class ArenaScore
    {
        /// <summary>
        /// 回合得分的分母下限 0.01：最深回撤小于 1% 时按 1% 算，免得除以很小的数。
        /// 为什么是 0.01：照 score_round3.py 的 MIN_DRAWDOWN（W22 22A 第二节第 3 条）。
        /// </summary>
        public const double MinDrawdown = 0.01;

        /// <summary>比较和显示用几位小数：4 位，照 score_round3.py 的 DECIMALS。</summary>
        public const int Decimals = 4;

        /// <summary>
        /// 这个函数算一个回合的得分：收益 ÷ max(最深回撤, 0.01)。
        /// 举例：收益 0.5、最深回撤 0.25 → 答 2。
        /// 举例：收益 0.05、最深回撤 0.001 → 分母按 0.01 算，答 5。
        /// </summary>
        public static double RoundScore(double totalReturn, double maxDrawdown) =>
            totalReturn / Math.Max(maxDrawdown, MinDrawdown);

        /// <summary>
        /// 这个函数算三回合总分：三个回合得分按熊市、回暖、牛市的顺序从左往右相加，再除以 3。
        /// 举例：−1、2.5、3 → 答 1.5。
        /// 为什么从 0 开始从左往右加：Python 的 sum(...)/len(...) 就是这个顺序，换了顺序末位可能不同。
        /// 出错：不是正好三个时抛 ArgumentException。
        /// </summary>
        public static double TotalScore(IReadOnlyList<double> roundScoresInOrder)
        {
            if (roundScoresInOrder == null || roundScoresInOrder.Count != ArenaRounds.All.Count)
                throw new ArgumentException($"need {ArenaRounds.All.Count} round scores in the order {ArenaRounds.NamesText}",
                    nameof(roundScoresInOrder));
            double sum = 0;
            foreach (double score in roundScoresInOrder) sum += score;
            return sum / roundScoresInOrder.Count;
        }

        /// <summary>
        /// 这个函数把一个数四舍五入到 4 位小数，正好一半时往远离 0 的方向进。
        /// 它先把数写成能原样读回的最短文字（"R"），再转成 decimal 舍入，和 Python 的 Decimal(repr(x)) 一样。
        /// 举例：0.41325 → 答 0.4133；−0.00025 → 答 −0.0003；5E-05 → 答 0.0001。
        /// 为什么不用默认的舍法：C# 默认是银行家舍入，0.41325 会变成 0.4132，和脚本不一样。
        /// </summary>
        public static decimal Round4(double value)
        {
            string text = value.ToString("R", CultureInfo.InvariantCulture);
            decimal exact = decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            return Math.Round(exact, Decimals, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// 这个函数回答一个回合的门槛数值：回撤线是对手这一回合的最深回撤，收益线是对手的收益，没有门槛时是 null。
        /// 举例：熊市、对手最深回撤 0.4132 → 答 0.4132。
        /// 为什么取对手实跑的数：门槛不写死（W28 64A 第三节第 3 条）。
        /// </summary>
        public static double? ThresholdValue(ArenaThresholdKind kind, double opponentReturn, double opponentMaxDrawdown)
        {
            switch (kind)
            {
                case ArenaThresholdKind.Drawdown: return opponentMaxDrawdown;
                case ArenaThresholdKind.Return: return opponentReturn;
                default: return null;
            }
        }

        /// <summary>
        /// 这个函数判一个门槛过没过：两边先 <see cref="Round4"/>，相等算过。
        /// 回撤线：智能体最深回撤不超过对手的才过；收益线：智能体收益不低于对手的才过；没有门槛：不适用。
        /// 举例：回撤线，智能体 0.41324、对手 0.4132 → 舍完都是 0.4132，答过。
        /// 举例：回撤线，智能体 0.41325、对手 0.4132 → 0.4133 比 0.4132 大，答没过。
        /// 回合的判定和每天「到今天为止」的判定都用它。
        /// </summary>
        public static ArenaVerdict Judge(ArenaThresholdKind kind, double agentReturn, double agentMaxDrawdown,
            double opponentReturn, double opponentMaxDrawdown)
        {
            switch (kind)
            {
                case ArenaThresholdKind.Drawdown:
                    return Round4(agentMaxDrawdown) <= Round4(opponentMaxDrawdown) ? ArenaVerdict.Pass : ArenaVerdict.Fail;
                case ArenaThresholdKind.Return:
                    return Round4(agentReturn) >= Round4(opponentReturn) ? ArenaVerdict.Pass : ArenaVerdict.Fail;
                default:
                    return ArenaVerdict.NotApplicable;
            }
        }

        /// <summary>
        /// 这个函数回答「两道门槛都过」：每个有门槛的回合都判过，就是熊市过回撤线、牛市过收益线。
        /// 举例：熊市过、回暖不适用、牛市没过 → 答 false。
        /// 照 score_round3.py 的 Entry.passed（W22 22A 第二节第 3 条）。
        /// </summary>
        public static bool BothThresholdsPassed(IReadOnlyList<ArenaVerdict> verdictsInOrder)
        {
            if (verdictsInOrder == null || verdictsInOrder.Count != ArenaRounds.All.Count)
                throw new ArgumentException($"need {ArenaRounds.All.Count} verdicts in the order {ArenaRounds.NamesText}",
                    nameof(verdictsInOrder));
            for (int i = 0; i < verdictsInOrder.Count; i++)
            {
                bool hasLine = ArenaRounds.All[i].Threshold != ArenaThresholdKind.None;
                if (hasLine && verdictsInOrder[i] != ArenaVerdict.Pass) return false;
            }
            return true;
        }

        /// <summary>
        /// 这个函数回答三回合谁赢：两边总分各取 4 位小数，高的赢，相等算平。
        /// 举例：智能体 2.80734、对手 2.63505 → 2.8073 比 2.6351，答智能体赢。
        /// 为什么四位小数后比：照 score_round3.py 按 4 位小数排名，脚本写的出处是 18B 第 0.5 节。
        /// </summary>
        public static ArenaWinner Winner(double agentTotal, double opponentTotal)
        {
            int order = Round4(agentTotal).CompareTo(Round4(opponentTotal));
            return order > 0 ? ArenaWinner.Agent : order < 0 ? ArenaWinner.Opponent : ArenaWinner.Tie;
        }
    }
}
