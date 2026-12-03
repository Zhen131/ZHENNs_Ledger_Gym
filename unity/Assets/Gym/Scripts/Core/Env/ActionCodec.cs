// 这个文件管模型的动作 action 长什么样、怎么换算，以及遮罩 action mask 挡哪些选项。
// 它不执行买卖：成交在 TradingEnv.cs 和 Account.cs，旋钮模式的调仓规则在 Rebalancer.cs。
// 两种模式长什么样的说明另见 ActionMode.cs。
// 一条决定：下单模式是一道选择题（不动／买／卖）加一道填数题（比例 0～1）。
// 2026-09-30 定（RL 课程方案第 3 节 D-12）。

using System;
using System.Collections.Generic;
using Gym.Core.Accounting;

namespace Gym.Core.Env
{
    /// <summary>
    /// 这个类管两种动作模式的形状、换算和遮罩。
    /// 下单模式：一个离散选择（不动、买、卖），加一个定比例的连续数 a，在 −1～1 之间。
    /// 旋钮模式：0 个连续数，加一个「档位个数」那么多档的离散分支，遮罩全开，见 <see cref="DialTarget"/>。
    /// </summary>
    public static class ActionCodec
    {
        /// <summary>下单模式离散分支的档数：3（不动、买、卖）。</summary>
        public const int BranchSize = 3;
        /// <summary>下单模式连续数的个数：1，就是买卖比例。</summary>
        public const int ContinuousSize = 1;
        /// <summary>旋钮模式连续数的个数：0，模型只选档。</summary>
        public const int DialContinuousSize = 0;

        /// <summary>
        /// 这个函数回答这种模式有几个连续数：下单 1、旋钮 0。
        /// 出错：不是已知模式时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static int ContinuousSizeFor(ActionMode mode) =>
            mode == ActionMode.Orders ? ContinuousSize
            : mode == ActionMode.Dial ? DialContinuousSize
            : throw new ArgumentOutOfRangeException(nameof(mode), (int)mode, "Not an action mode.");

        /// <summary>
        /// 这个函数回答这种模式的离散分支：下单是一个 3 档分支；旋钮是一个 <paramref name="levelCount"/> 档分支。
        /// 举例：旋钮模式、3 个档位 → 答一个 3 档分支。
        /// 出错：不是已知模式，或旋钮档位少于 2 个时，抛 ArgumentOutOfRangeException。
        /// </summary>
        public static int[] BranchSizesFor(ActionMode mode, int levelCount)
        {
            if (mode == ActionMode.Orders) return new[] { BranchSize };
            if (mode != ActionMode.Dial) throw new ArgumentOutOfRangeException(nameof(mode), (int)mode, "Not an action mode.");
            if (levelCount < 2) throw new ArgumentOutOfRangeException(nameof(levelCount), levelCount, "A dial needs at least two levels.");
            return new[] { levelCount };
        }

        /// <summary>
        /// 这个函数回答第 <paramref name="level"/> 档的目标仓位。
        /// 举例：档位 0.3、0.5、0.7，选第 2 档 → 答 0.7。
        /// 出错：档位表为 null 时抛 ArgumentNullException；档号越界时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double DialTarget(IReadOnlyList<double> levels, int level)
        {
            if (levels == null) throw new ArgumentNullException(nameof(levels));
            if (level < 0 || level >= levels.Count)
                throw new ArgumentOutOfRangeException(nameof(level), level, $"Must be in [0, {levels.Count - 1}].");
            return levels[level];
        }

        /// <summary>
        /// 这个函数找目标仓位正好是 <paramref name="target"/> 的那一档；没有时返回 −1。
        /// 举例：档位 0.3、0.5、0.7，找 0.5 → 答 1；找 0.6 → 答 −1。
        /// </summary>
        public static int DialLevelOf(IReadOnlyList<double> levels, double target)
        {
            if (levels == null) throw new ArgumentNullException(nameof(levels));
            for (int i = 0; i < levels.Count; i++)
                if (levels[i] == target) return i;
            return -1;
        }

        /// <summary>
        /// 这个函数把连续数 a 换成买卖比例：clamp((a + 1) ÷ 2, 0, 1)，NaN 按 0 算。
        /// 举例：a = 0 → 答 0.5；a = −1 → 答 0；a = 1.5 → 答 1。
        /// 为什么这样换算：训练器给的 a 固定在 −1～1，比例要 0～1。
        /// 2026-10-01 定（RL 课程方案第 4 节 F-01）。
        /// </summary>
        public static double Fraction(float continuousAction)
        {
            double f = ((double)continuousAction + 1) / 2;
            if (double.IsNaN(f)) return 0;
            return Math.Max(0, Math.Min(1, f));
        }

        /// <summary>
        /// 这个函数反过来，从比例算回连续数 a = 比例 × 2 − 1（比例先夹在 0～1）。
        /// 举例：比例 0.4 → 答 −0.2。规则线和旋钮模式用它把比例交给 Step。
        /// </summary>
        public static float FromFraction(double fraction) => (float)(Math.Max(0, Math.Min(1, fraction)) * 2 - 1);

        /// <summary>
        /// 「不动」永远能选，遮罩从不挡它。
        /// 2026-10-01 定（RL 课程方案第 4 节 F-02）。
        /// </summary>
        public static bool HoldEnabled => true;

        /// <summary>
        /// 这个函数回答此刻能不能买：现金 ≥ 最小单 × (1 + 费率) × (1 + 滑点) + 固定费。
        /// 举例：最小单 5、费率 0.001、没有滑点和固定费 → 现金至少 5.005 才能买。
        /// 为什么：钱不够一笔最小单就把「买」遮住。
        /// 2026-10-01 定（RL 课程方案第 4 节 F-02）。
        /// </summary>
        public static bool BuyEnabled(Account account, double price)
        {
            CostModel cost = account.Cost;
            return account.Cash >= account.Rules.MinNotional * (1 + cost.FeeRate) * (1 + cost.Slippage) + cost.FixedFee;
        }

        /// <summary>
        /// 这个函数回答此刻能不能卖：手里有币，并且币数 × 价 × (1 − 滑点) ≥ 最小单。
        /// 举例：有 0.0002 个币、价 20,000、最小单 5 → 只值 4，答不能卖。
        /// 为什么：空仓或不够一笔最小单就把「卖」遮住。
        /// 2026-10-01 定（RL 课程方案第 4 节 F-02）。
        /// </summary>
        public static bool SellEnabled(Account account, double price) =>
            account.CoinUnits > 0 &&
            account.Quantity * price * (1 - account.Cost.Slippage) >= account.Rules.MinNotional;

        /// <summary>
        /// 这个函数回答某个选择此刻能不能选，按上面三条规矩。
        /// 出错：选择不是 0～2 时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static bool IsEnabled(TradeAction action, Account account, double price)
        {
            switch (action)
            {
                case TradeAction.Hold: return HoldEnabled;
                case TradeAction.Buy: return BuyEnabled(account, price);
                case TradeAction.Sell: return SellEnabled(account, price);
                default: throw new ArgumentOutOfRangeException(nameof(action), (int)action, "Must be 0, 1 or 2.");
            }
        }
    }
}
