using System;

namespace Gym.Core.Env
{
    /// <summary>
    /// 这个文件管「本局总资产回撤」，一共三样。
    /// 本局到目前为止的最高总资产，现在离它跌了多少，本局最深跌过多少。
    /// 它不管价格的回撤（long 档 40 号，离 90 天最高收盘价多远，在 ObservationBuilder 里），也不管罚分。
    /// 罚分怎么从它算出来在 RewardFunction.DrawdownPenalty 里。
    /// 一条不显然的决定：最深回撤只升不降，总资产创新高时当前回撤回到 0。
    /// 2026-11-26 定（W26 91B 第 1 节，照 90A 第二节第 1 条）。
    /// </summary>
    public sealed class EpisodeDrawdown
    {
        /// <summary>本局到目前为止的最高总资产（局首那个值也算）。</summary>
        public double Peak { get; private set; }

        /// <summary>现在离本局最高点跌了多少，[0, 1]；总资产 ≤ 0 时是 1。</summary>
        public double Current { get; private set; }

        /// <summary>本局最深跌过多少，[0, 1]；局首是 0，只升不降。</summary>
        public double Max { get; private set; }

        /// <summary>
        /// 这个函数在局首把三样清零重来：最高点是局首总资产，两个回撤都是 0。
        /// 局首总资产不是有限的正数时抛 ArgumentOutOfRangeException。
        /// </summary>
        public void Reset(double startEquity)
        {
            if (!(startEquity > 0) || double.IsInfinity(startEquity))
                throw new ArgumentOutOfRangeException(nameof(startEquity), startEquity, "Must be a finite value > 0.");
            Peak = startEquity;
            Current = 0;
            Max = 0;
        }

        /// <summary>
        /// 这个函数走完一小时后记下新的总资产，返回本局最深回撤这一小时加深了多少（≥ 0）。
        /// 举例：最高 10,000、此前最深 10%，这小时总资产 8,800 → 当前 12%，返回 0.02。
        /// 举例：再涨到 11,000 → 新高，当前回到 0，最深仍是 12%，返回 0。
        /// </summary>
        public double Update(double equity)
        {
            double before = Max;
            if (equity > Peak) Peak = equity;
            Current = Of(Peak, equity);
            if (Current > Max) Max = Current;
            return Max - before;
        }

        /// <summary>
        /// 这个函数算一个总资产离最高点跌了多少：(最高 − 现在) ÷ 最高。
        /// 举例：最高 10,000、现在 9,000 → 答 0.1。现在 ≤ 0 → 答 1。
        /// 为什么写法是 (peak − equity) ÷ peak：和评估指标 Metrics.MaxDrawdown 一模一样，
        /// 两边算出的本局最深回撤才能逐位相同。2026-11-26 定（W26 91B 第 6 步）。
        /// </summary>
        public static double Of(double peak, double equity)
        {
            if (!(equity > 0)) return 1;
            if (equity >= peak) return 0;
            return (peak - equity) / peak;
        }
    }
}
