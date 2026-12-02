// 这个文件管一笔交易的成本设定：按比例的手续费、每笔固定手续费、滑点。
// 它只存这三个数，不算钱；按它们扣钱在 Account.cs 里。
// 每局用哪组数由 TradingAgent.cs 从训练器、命令行或默认值读来。
// 一条决定：手续费做成两个旋钮，默认按 Binance 普通用户吃单 0.1%、固定费 0。
// 2026-10-01 定（RL 课程方案第 3 节 D-16）。

using System;

namespace Gym.Core.Accounting
{
    /// <summary>
    /// 这个类是一笔交易的成本：按比例收的手续费、每笔订单的固定手续费，以及滑点。
    /// 举例：成交 1,000 USDT，费率 0.001，固定费 0.5 → 手续费 1.5。
    /// </summary>
    public sealed class CostModel
    {
        /// <summary>
        /// 默认费率 0.001，也就是 0.1%。
        /// 为什么是这个数：Binance 普通用户现货吃单就是 0.1%，我们按开盘价立刻成交，算吃单。
        /// 2026-10-01 定（RL 课程方案第 3 节 D-16、第 11 节）。
        /// </summary>
        public const double DefaultFeeRate = 0.001;

        /// <summary>
        /// 这个构造函数定一组成本，固定费和滑点默认 0。
        /// 固定费填成 gas 的数值，就是「链上模式」（RL 课程方案第 4 节 F-07）。
        /// 出错：费率不在 [0, 1)、固定费为负或不是有限数、滑点不在 [0, 0.1) 时，
        /// 抛 ArgumentOutOfRangeException。
        /// 为什么滑点上限 0.1：（这是猜的，日志里没写，要核。）10% 的滑点已经不像真实成交。
        /// </summary>
        public CostModel(double feeRate = DefaultFeeRate, double fixedFee = 0, double slippage = 0)
        {
            if (!(feeRate >= 0 && feeRate < 1))
                throw new ArgumentOutOfRangeException(nameof(feeRate), feeRate, "Must be in [0, 1).");
            if (!(fixedFee >= 0) || double.IsInfinity(fixedFee))
                throw new ArgumentOutOfRangeException(nameof(fixedFee), fixedFee, "Must be a finite value >= 0.");
            if (!(slippage >= 0 && slippage < 0.1))
                throw new ArgumentOutOfRangeException(nameof(slippage), slippage, "Must be in [0, 0.1).");
            FeeRate = feeRate;
            FixedFee = fixedFee;
            Slippage = slippage;
        }

        /// <summary>
        /// 成交金额里收作手续费的比例（0.001 = 0.1%）。
        /// 举例：成交 4,995 USDT、费率 0.001 → 手续费 4.995。
        /// </summary>
        public double FeeRate { get; }

        /// <summary>
        /// 每笔成交的订单另收的固定手续费（USDT），默认 0。
        /// 为什么要它：按比例收时拆成小单不吃亏，固定费让小单变贵，可以做对照。
        /// 2026-10-01 定（RL 课程方案第 8 节 R-05）。
        /// </summary>
        public double FixedFee { get; }

        /// <summary>
        /// 滑点：成交价朝不利于交易者的方向偏的比例（0.0005 = 5 个基点）。
        /// 举例：开盘价 20,000、滑点 0.0005 → 买在 20,010，卖在 19,990。
        /// 默认 0，压力测试时设成 5 个基点：2026-10-01 定（RL 课程方案第 4 节 F-07）。
        /// </summary>
        public double Slippage { get; }

        /// <summary>这个函数把三个数写成一行英文，日志里用。</summary>
        public override string ToString() => $"fee={FeeRate}, fixed={FixedFee}, slippage={Slippage}";
    }
}
