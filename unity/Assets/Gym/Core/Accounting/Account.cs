// 这个文件管一个交易者的账：现金、持币、平均成本，以及买和卖怎么记。
// 它不管该不该买卖（ActionCodec.cs 的遮罩、Rebalancer.cs 的规则）。
// 手续费和滑点的数也不在这里定，在 CostModel.cs；币的下单规则在 SymbolRules.cs。
// 一条决定：币数按这只币的最小单位向下取整，成交额不到最小单金额就拒单。
// 2026-10-01 定（RL 课程方案第 4 节 F-07；被拒的单怎么记见 F-02）。

using System;
using Gym.Core.Market;

namespace Gym.Core.Accounting
{
    /// <summary>
    /// 这个类是一个交易者的账户：现金（USDT）和持币。
    /// 币数存成整数个「最小单位」，除法和取整都用 decimal。
    /// 为什么用 decimal：double 算 0.3 ÷ 0.1 得 2.9999…，向下取整会少一个单位。
    /// decimal 算出来正好是 3。
    /// </summary>
    public sealed class Account
    {
        /// <summary>
        /// 买完以后现金允许差到负多少：1e-9 USDT，差这么点就当 0。
        /// 为什么要留：double 和 decimal 来回换算，会差几个 1e-9。
        /// 为什么是 1e-9：（这是猜的，日志里没写，要核。）远小于一分钱。
        /// </summary>
        const double NegativeCashTolerance = 1e-9;
        /// <summary>
        /// 取整让一次买入超出现金时，这次买入最多退回几个最小单位：3 个。
        /// 为什么是 3：（这是猜的，日志里没写，要核。）实际最多多出一个单位。
        /// </summary>
        const int MaxUnitStepBacks = 3;

        /// <summary>
        /// 这个构造函数开一个账户，可以一开始就带币。
        /// 出错：现金为负或不是有限数、币数为负时，抛 ArgumentOutOfRangeException。
        /// 带币却没给正的平均成本时也抛它。
        /// </summary>
        public Account(SymbolRules rules, CostModel cost, double cash, long coinUnits = 0, double avgCost = 0)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Cost = cost ?? throw new ArgumentNullException(nameof(cost));
            if (!(cash >= 0) || double.IsInfinity(cash))
                throw new ArgumentOutOfRangeException(nameof(cash), cash, "Must be a finite value >= 0.");
            if (coinUnits < 0) throw new ArgumentOutOfRangeException(nameof(coinUnits), coinUnits, "Must be >= 0.");
            // 有持仓就必须有成本；成本为 0 时，算未实现收益率会除以零。
            if (coinUnits > 0 && (!(avgCost > 0) || double.IsInfinity(avgCost)))
                throw new ArgumentOutOfRangeException(nameof(avgCost), avgCost, "Must be a finite value > 0 when holding coin.");
            Cash = cash;
            CoinUnits = coinUnits;
            AvgCost = coinUnits == 0 ? 0 : avgCost;
        }

        /// <summary>这只币的下单规则：最小单金额、币数最小单位。</summary>
        public SymbolRules Rules { get; }
        /// <summary>这个账户用的手续费和滑点。</summary>
        public CostModel Cost { get; }

        /// <summary>手里的现金（USDT）。</summary>
        public double Cash { get; private set; }
        /// <summary>手里的币，单位是这只币的最小单位。举例：BTC 最小单位 0.00001，15,000 个单位就是 0.15 个 BTC。</summary>
        public long CoinUnits { get; private set; }

        /// <summary>
        /// 持仓里每个币的平均成本，含买入时付的手续费；空仓时为 0。
        /// 举例：花 4,995 买 0.24975 个币、手续费 4.995 → 平均成本 20,020。
        /// 为什么把手续费算进成本：（这是猜的，日志里没写，要核。）这样浮盈就是扣过买入手续费的。
        /// </summary>
        public double AvgCost { get; private set; }

        /// <summary>成交了几笔（买和卖都算）。</summary>
        public int Trades { get; private set; }
        /// <summary>被拒了几笔：被遮罩挡住的，加上不够最小单的。</summary>
        public int Rejected { get; private set; }
        /// <summary>累计付的手续费（USDT），按比例的和每笔固定的都算。</summary>
        public double FeesPaid { get; private set; }
        /// <summary>累计成交金额（USDT），买和卖都算，不含手续费。</summary>
        public double TurnoverNotional { get; private set; }

        /// <summary>
        /// 累计的已实现盈亏（USDT），开局为 0。
        /// 每笔卖出加上：卖出金额 − 这笔手续费 − 卖出数量 × 卖出前的 <see cref="AvgCost"/>。
        /// 举例：平均成本 20,020，按 21,000 卖 0.12487 个、手续费 0.1% → 加约 119.75。
        /// 只给试玩场景 Play 的画面看：观测、得分和一局的规则都不读它。
        /// </summary>
        public double RealizedPnl { get; private set; }

        /// <summary>手里有几个币（按最小单位换算成币数）。</summary>
        public double Quantity => Rules.Quantity(CoinUnits);

        /// <summary>这个函数记下一笔没到账户的订单，例如被遮罩 action mask 挡掉的买卖。</summary>
        public void RecordRejection() => Rejected++;

        /// <summary>
        /// 这个函数拿现金的 <paramref name="fraction"/> 买币，基准价是 <paramref name="price"/>。
        /// 成交价 = 基准价 × (1 + 滑点)；先扣每笔固定手续费，剩下的连按比例手续费一起够买多少就买多少。
        /// 币数按最小单位向下取整。
        /// 举例：现金 10,000、比例 0.5、价 20,000、手续费 0.1%、没有滑点。
        /// → 答买到 0.24975 个币，花 4,995，手续费 4.995，现金剩 5,000.005。
        /// 返回 false（记一笔被拒）的情况：钱不够付固定手续费、取整后 0 个、成交额不到最小单。
        /// 出错：比例不在 [0, 1] 或价格不是正数时抛 ArgumentOutOfRangeException。
        /// </summary>
        public bool TryBuy(double fraction, double price, out Fill fill)
        {
            CheckArguments(fraction, price);
            fill = default;
            double budget = Cash * fraction;
            double fillPrice = price * (1 + Cost.Slippage);
            double spendable = budget - Cost.FixedFee;
            if (spendable <= 0) return Reject();

            decimal unitsExact = (decimal)spendable / ((decimal)fillPrice * (1m + (decimal)Cost.FeeRate)) / Rules.StepSize;
            long units = (long)decimal.Floor(unitsExact);
            double notional = Notional(units, fillPrice);
            double fee = notional * Cost.FeeRate + Cost.FixedFee;
            // double 换成 decimal 只留 15 位有效数字，现金上百万时取整可能多出一个单位。
            // 那样会超支几个 1e-9，这里把单位退回去。
            // 只有超支多过 NegativeCashTolerance、本来会抛错的买入才会被改动。
            for (int i = 0; i < MaxUnitStepBacks && units > 0 && Cash - (notional + fee) < -NegativeCashTolerance; i++)
            {
                units--;
                notional = Notional(units, fillPrice);
                fee = notional * Cost.FeeRate + Cost.FixedFee;
            }
            if (units == 0 || notional < Rules.MinNotional) return Reject();

            double cash = Cash - (notional + fee);
            if (cash < 0)
            {
                if (cash < -NegativeCashTolerance)
                    throw new InvalidOperationException($"Buy would leave cash at {cash}.");
                cash = 0;
            }

            double oldQuantity = Quantity;
            long newUnits = CoinUnits + units;
            double newQuantity = Rules.Quantity(newUnits);
            AvgCost = (oldQuantity * AvgCost + notional + fee) / newQuantity;
            Cash = cash;
            CoinUnits = newUnits;
            Book(notional, fee);
            fill = new Fill(units, fillPrice, notional, fee);
            return true;
        }

        /// <summary>
        /// 这个函数卖掉手里币的 <paramref name="fraction"/>，基准价是 <paramref name="price"/>。
        /// 成交价 = 基准价 × (1 − 滑点)；比例为 1 时全卖，否则币数向下取整。
        /// 举例：有 0.24975 个币、比例 0.5、价 21,000、手续费 0.1%。
        /// → 答卖 0.12487 个，收进 2,622.27，手续费约 2.62，现金加约 2,619.65。
        /// 返回 false（记一笔被拒）的情况：取整后 0 个、成交额不到最小单、扣完手续费不剩钱。
        /// 出错：比例不在 [0, 1] 或价格不是正数时抛 ArgumentOutOfRangeException。
        /// </summary>
        public bool TrySell(double fraction, double price, out Fill fill)
        {
            CheckArguments(fraction, price);
            fill = default;
            long units = fraction >= 1 ? CoinUnits : (long)decimal.Floor(CoinUnits * (decimal)fraction);
            double fillPrice = price * (1 - Cost.Slippage);
            double notional = Notional(units, fillPrice);
            double fee = notional * Cost.FeeRate + Cost.FixedFee;
            if (units == 0 || notional < Rules.MinNotional || notional - fee <= 0) return Reject();

            // 移动平均成本：卖出时 AvgCost 不变，所以这部分持仓的成本就是卖出数量 × 现在的 AvgCost。
            RealizedPnl += notional - fee - Rules.Quantity(units) * AvgCost;
            Cash += notional - fee;
            CoinUnits -= units;
            if (CoinUnits == 0) AvgCost = 0;
            Book(notional, fee);
            fill = new Fill(units, fillPrice, notional, fee);
            return true;
        }

        /// <summary>这个函数和 <see cref="TryBuy"/> 一样买币，只是不交出成交明细。</summary>
        public bool Buy(double fraction, double price) => TryBuy(fraction, price, out _);
        /// <summary>这个函数和 <see cref="TrySell"/> 一样卖币，只是不交出成交明细。</summary>
        public bool Sell(double fraction, double price) => TrySell(fraction, price, out _);

        /// <summary>
        /// 这个函数算按 <paramref name="price"/> 估的总资产：现金 + 币数 × 价。
        /// 举例：现金 5,000、0.25 个币、价 20,000 → 答 10,000。
        /// </summary>
        public double Equity(double price) => Cash + Quantity * price;

        /// <summary>
        /// 这个函数算仓位：币值 ÷ 总资产；总资产不为正时为 0。
        /// 举例：现金 5,000、0.25 个币、价 20,000 → 答 0.5。
        /// </summary>
        public double PositionRatio(double price)
        {
            double equity = Equity(price);
            return equity > 0 ? Quantity * price / equity : 0;
        }

        /// <summary>
        /// 这个函数算假如整个持仓按 <paramref name="price"/> 卖掉，收益率是多少。
        /// 扣卖出的手续费，不算滑点；空仓时为 0。
        /// 举例：0.24975 个币、平均成本 20,020、价 21,000、手续费 0.1% → 答约 0.0479。
        /// </summary>
        public double UnrealizedReturn(double price)
        {
            if (CoinUnits == 0) return 0;
            double quantity = Quantity;
            double cost = quantity * AvgCost;
            return (quantity * price * (1 - Cost.FeeRate) - Cost.FixedFee - cost) / cost;
        }

        /// <summary>
        /// 这个函数算按 <paramref name="price"/> 估的未实现盈亏金额（USDT）：币数 ×（价 − <see cref="AvgCost"/>）。
        /// 空仓时为 0。举例：0.24975 个币、平均成本 20,020、价 21,000 → 答约 244.76。
        /// 它和 <see cref="UnrealizedReturn"/> 不一样：这里不预扣将来卖出的手续费。
        /// 所以 <see cref="RealizedPnl"/> 加上它，正好等于总资产减开局总资产。
        /// 开局带的币按开局价记成本。
        /// 只给试玩场景 Play 的画面看：观测、得分和一局的规则都不读它。
        /// </summary>
        public double UnrealizedPnl(double price) => CoinUnits == 0 ? 0 : Quantity * (price - AvgCost);

        /// <summary>这个函数算若干最小单位按成交价的成交金额，用 decimal 乘，免得多出小数尾巴。</summary>
        double Notional(long units, double fillPrice) => (double)(units * Rules.StepSize * (decimal)fillPrice);

        /// <summary>这个函数记一笔被拒，并返回 false。</summary>
        bool Reject()
        {
            Rejected++;
            return false;
        }

        /// <summary>这个函数把一笔成交记进笔数、手续费和成交金额。</summary>
        void Book(double notional, double fee)
        {
            Trades++;
            FeesPaid += fee;
            TurnoverNotional += notional;
        }

        /// <summary>这个函数查比例在 [0, 1]、价格是有限正数；不是就抛 ArgumentOutOfRangeException。</summary>
        static void CheckArguments(double fraction, double price)
        {
            if (!(fraction >= 0 && fraction <= 1))
                throw new ArgumentOutOfRangeException(nameof(fraction), fraction, "Must be in [0, 1].");
            if (!(price > 0) || double.IsInfinity(price))
                throw new ArgumentOutOfRangeException(nameof(price), price, "Must be a finite value > 0.");
        }
    }
}
