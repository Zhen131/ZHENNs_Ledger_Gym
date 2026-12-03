// 这个文件管第五轮奖励里的对手：环境里另开的一个账户，永远拧在 50%。
// 它只在开关开着时才有，模型的得分要减去它这一小时的收益。
// 它不管得分怎么算（RewardFunction.cs），也不管评估时的对手（Baselines.cs）。
// 一条决定：开局和模型一模一样，之后按「目标 50%、带宽 5 个点」自己调仓。
// 2026-12-02 定（W28 75A 第二节第 1 条、第四节第 4 条）。

using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Evaluation;
using Gym.Core.Market;

namespace Gym.Core.Env
{
    /// <summary>
    /// 这个类是第五轮的对手「永远 50%」在一局里的账户。
    /// 每走一小时，它和模型在同一根 K 线上各走各的，不看模型选了哪一档。
    /// 定单、过遮罩、成交用的是 TradingEnv 里模型也用的那两段代码。
    /// 它的成交和被拒单只记在自己的账户里，不算进模型的任何计数。
    /// </summary>
    public sealed class OpponentAccount
    {
        readonly List<double> equityCurve = new List<double>();

        /// <summary>
        /// 这个构造函数用开好的账户和开局那根收盘价，记下对手开局的总资产。
        /// 账户由 TradingEnv 开，现金、持币、均价、成本和模型这一局开局完全相同。
        /// </summary>
        internal OpponentAccount(Account account, double startClose)
        {
            Account = account;
            equityCurve.Add(account.Equity(startClose));
        }

        /// <summary>对手的账户：现金和持币。只给测试和统计读，环境之外不要改它。</summary>
        public Account Account { get; }
        /// <summary>对手的总资产曲线：开局那根收盘时一个值，然后每走一小时一个值。</summary>
        public IReadOnlyList<double> EquityCurve => equityCurve;
        /// <summary>对手此刻的总资产，也就是曲线的最后一个值。</summary>
        public double Equity => equityCurve[equityCurve.Count - 1];

        /// <summary>
        /// 这个函数回答对手这一局到现在赚了多少：期末总资产 ÷ 开局总资产 − 1。
        /// 举例：开局 10,000、现在 10,300 → 答 0.03。
        /// </summary>
        public double Return => Equity / equityCurve[0] - 1;

        /// <summary>
        /// 这个函数让对手走一小时：看第 t 根收盘定单，按第 t + 1 根开盘成交。
        /// 目标是 Baselines 里对手的中档 50%，带宽是对手的 5 个点。
        /// 交回这一小时前后的总资产（第 t 根、第 t + 1 根收盘）。
        /// 举例：全现金 10,000 → 第一小时买入一半，之后偏离不超过 5 个点就不动。
        /// </summary>
        internal (double before, double after) StepHour(CandleSeries series, int t)
        {
            double before = Equity;
            double close = series.CloseAt(t);
            (TradeAction action, float continuous) = TradingEnv.RebalanceOrder(
                Account, Baselines.OpponentMiddleLevel, Baselines.OpponentBand, close);
            TradingEnv.PlaceOrder(Account, action, ActionCodec.Fraction(continuous), close, series.OpenAt(t + 1), out _, out _);
            double after = Account.Equity(series.CloseAt(t + 1));
            equityCurve.Add(after);
            return (before, after);
        }
    }
}
