// 这个文件管每小时的得分（奖励 reward）怎么算。
// 得分分三块：原得分、风险系数的罚款、第四轮的回撤罚分。
// 第五轮的开关开着时，原得分换成相对得分：比对手「永远 50%」多赚了多少。
// 它不管一小时怎么走、按什么价成交，那些在 TradingEnv.cs 里。
// 本局回撤怎么跟踪也不在这里，在 EpisodeDrawdown.cs 里。
// 一条决定：手续费已经从总资产里扣掉，所以不另罚交易次数。
// 2026-10-01 定（RL 课程方案第 4 节 F-06）。

using System;

namespace Gym.Core.Env
{
    /// <summary>
    /// 这个类算每小时的得分。原得分 r = clamp(100 × ln(E₁ ÷ E₀), −1, 1)。
    /// E₀、E₁ 是这一小时前后的总资产；E₁ ≤ 0 时 r = −1。
    /// 风险系数 λ 只罚亏钱的小时：罚款 = λ × min(r, 0)²，得分 = r − 罚款。
    /// λ = 0 时得分逐位等于 r。
    /// 「被截」只看 r 有没有被截在 ±1，和罚款无关。
    /// 第四轮的回撤罚分（<see cref="DrawdownPenalty"/>）由 TradingEnv 另外再减，不截。
    /// 第五轮开关开着时，r 换成 <see cref="Relative"/> 算的相对得分，λ 必须是 0。
    /// </summary>
    public static class RewardFunction
    {
        /// <summary>
        /// 原得分的放大倍数 100：总资产涨 1%，约得 1 分。
        /// 举例：总资产 10,000 → 10,050，100 × ln(1.005) → 答约 0.499 分。
        /// 为什么是 100：方案只写了这个数，没写理由。
        /// 2026-10-01 定（RL 课程方案第 4 节 F-06）。
        /// （这是猜的，日志里没写，要核。）放大后一小时的得分才落在 ±1 附近。
        /// </summary>
        public const double Scale = 100;
        /// <summary>
        /// 原得分的上下限 1：一小时最多得 1 分、最多扣 1 分。
        /// 举例：总资产 10,000 → 10,200，100 × ln(1.02) ≈ 1.98 → 答截成 1。
        /// 为什么截在 ±1：2026-10-01 定（RL 课程方案第 4 节 F-06）。
        /// （这是猜的，日志里没写，要核。）免得一根大 K 线盖过别的小时。
        /// </summary>
        public const double Limit = 1;

        /// <summary>
        /// 这个函数算不加罚款的得分，等于风险系数 λ = 0。
        /// 举例：总资产 10,000 → 9,950 → 答约 −0.501 分。
        /// 出错：这一小时前的总资产不是有限正数时，抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double Compute(double equityBefore, double equityAfter, out bool clipped) =>
            Compute(equityBefore, equityAfter, 0, out clipped, out _);

        /// <summary>
        /// 这个函数算带风险系数的得分：r − λ × min(r, 0)²。
        /// 举例：总资产 10,000 → 9,950，λ = 0.02。
        /// r ≈ −0.501，罚款 ≈ 0.005 → 答约 −0.506 分。
        /// 出错：λ 不合规矩或这一小时前的总资产不是有限正数时，抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double Compute(double equityBefore, double equityAfter, double riskAversion, out bool clipped) =>
            Compute(equityBefore, equityAfter, riskAversion, out clipped, out _);

        /// <summary>
        /// 这个函数和上一个一样算得分，另外交出这一小时的罚款 <paramref name="penalty"/>。
        /// 罚款 ≥ 0，赚钱的小时罚款是 0。
        /// 举例：总资产 10,000 → 9,950，λ = 0.02 → 答得分约 −0.506，罚款约 0.005。
        /// 出错：同上，抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double Compute(double equityBefore, double equityAfter, double riskAversion, out bool clipped,
            out double penalty)
        {
            CheckRiskAversion(riskAversion);
            double r = Raw(equityBefore, equityAfter, out clipped);
            penalty = Penalty(r, riskAversion);
            return r - penalty;
        }

        /// <summary>
        /// 这个函数算风险系数的罚款 λ × min(r, 0)²：r ≥ 0 时为 0。
        /// 举例：r = −0.5，λ = 0.02 → 答 0.005；r = 0.3 → 答 0。
        /// 为什么只罚亏损：第一轮只看收益，模型学成了买入持有。
        /// 数据又说波动只预示回撤、不预示收益，所以只罚亏的那一边。
        /// 2026-10-20 定（RL 课程方案第 3 节 D-27）。
        /// 出错：λ 不合规矩时抛 <see cref="ArgumentOutOfRangeException"/>。
        /// </summary>
        public static double Penalty(double r, double riskAversion)
        {
            CheckRiskAversion(riskAversion);
            double loss = Math.Min(r, 0);
            return riskAversion * (loss * loss);
        }

        /// <summary>
        /// 这个函数回答风险系数 λ 能不能用：有限、≥ 0，NaN 不算。
        /// 举例：0.01 → 答能用；−0.1 → 答不能用。
        /// </summary>
        public static bool IsValidRiskAversion(double riskAversion) =>
            riskAversion >= 0 && !double.IsInfinity(riskAversion);

        /// <summary>这个函数在 λ 为负、NaN 或无穷大时抛 <see cref="ArgumentOutOfRangeException"/>，能用时什么都不做。</summary>
        public static void CheckRiskAversion(double riskAversion)
        {
            if (!IsValidRiskAversion(riskAversion))
                throw new ArgumentOutOfRangeException(nameof(riskAversion), riskAversion, "Must be a finite value >= 0.");
        }

        /// <summary>
        /// 回撤系数的上限 5。为什么是 5：第四轮的决定写明系数在 0～5 之间。
        /// 2026-11-26 定（W26 90A 第二节第 1 条）。
        /// </summary>
        public const double MaxDrawdownPenalty = 5;

        /// <summary>
        /// 这个函数算一小时的回撤罚分：回撤系数 × 100 × 本局最深回撤这一小时加深了多少。
        /// 举例：系数 1，此前最深 10%，这小时跌到离最高点 12% → 答 2 分。
        /// 举例：系数 0.5，最深没变 → 答 0 分。
        /// 为什么不截在 ±1：一局罚的总分要正好是系数 × 100 × 本局最深回撤。
        /// 2026-11-26 定（W26 90A 第二节第 1 条；91B 第 1 节）。
        /// 系数不合法时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double DrawdownPenalty(double maxDrawdownBefore, double maxDrawdownAfter, double drawdownPenalty)
        {
            CheckDrawdownPenalty(drawdownPenalty);
            return drawdownPenalty * Scale * Math.Max(0, maxDrawdownAfter - maxDrawdownBefore);
        }

        /// <summary>
        /// 这个函数回答回撤系数能不能用：有限、在 [0, 5] 里，NaN 不算。
        /// 举例：2 → 答能用；5.5 → 答不能用。
        /// </summary>
        public static bool IsValidDrawdownPenalty(double drawdownPenalty) =>
            drawdownPenalty >= 0 && drawdownPenalty <= MaxDrawdownPenalty;

        /// <summary>这个函数在回撤系数为负、大于 5、NaN 或无穷大时抛 ArgumentOutOfRangeException，消息写明合法范围。</summary>
        public static void CheckDrawdownPenalty(double drawdownPenalty)
        {
            if (!IsValidDrawdownPenalty(drawdownPenalty))
                throw new ArgumentOutOfRangeException(nameof(drawdownPenalty), drawdownPenalty,
                    $"Must be a finite value in [0, {MaxDrawdownPenalty.ToString(System.Globalization.CultureInfo.InvariantCulture)}].");
        }

        /// <summary>
        /// 这个函数算第五轮的相对得分：模型这一小时比对手多赚了多少。
        /// 公式：clamp(100 ×（ln(E₁ ÷ E₀) − ln(O₁ ÷ O₀)）, −1, 1)。
        /// E 是模型的总资产，O 是对手「永远 50%」的，都取同两根收盘。
        /// 举例：模型 10,000 → 10,140，对手 10,000 → 10,100 → 答约 0.3953。
        /// 举例：模型 +3%、对手 +2% → 答约 0.9756，没被截。
        /// 为什么先相减再截：两边各自先截，涨跌超过 1% 时都截成 1，差就成了 0。
        /// 2026-12-02 定（W28 75A 第二节第 1 条、第四节第 2 条）。
        /// 模型 E₁ ≤ 0 时得 −1；否则对手 O₁ ≤ 0 时得 +1，都算被截。
        /// 出错：E₀ 或 O₀ 不是有限正数时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double Relative(double equityBefore, double equityAfter, double opponentBefore, double opponentAfter,
            out bool clipped)
        {
            if (!(equityBefore > 0) || double.IsInfinity(equityBefore))
                throw new ArgumentOutOfRangeException(nameof(equityBefore), equityBefore, "Must be a finite value > 0.");
            if (!(opponentBefore > 0) || double.IsInfinity(opponentBefore))
                throw new ArgumentOutOfRangeException(nameof(opponentBefore), opponentBefore, "Must be a finite value > 0.");
            clipped = true;
            if (!(equityAfter > 0)) return -Limit;
            if (!(opponentAfter > 0)) return Limit;

            double raw = Scale * (Math.Log(equityAfter / equityBefore) - Math.Log(opponentAfter / opponentBefore));
            clipped = raw > Limit || raw < -Limit;
            return Math.Max(-Limit, Math.Min(Limit, raw));
        }

        /// <summary>
        /// 这个函数回答第五轮开关的值能不能用：只有 0（关）和 1（开）。
        /// 举例：1 → 答能用；0.5、2、−1、NaN → 答不能用。
        /// 为什么只有开和关：2026-12-02 定（W28 75A 第四节第 5 条）。
        /// </summary>
        public static bool IsValidOpponentRewardSwitch(double value) => value == 0 || value == 1;

        /// <summary>
        /// 这个函数算原得分 r，并告诉调用方 r 有没有被截在 ±1。
        /// 举例：总资产 10,000 → 10,200，约 1.98 → 答 1，被截。
        /// 举例：这一小时后总资产 ≤ 0 → 答 −1，被截。
        /// 出错：这一小时前的总资产不是有限正数时，抛 ArgumentOutOfRangeException。
        /// </summary>
        static double Raw(double equityBefore, double equityAfter, out bool clipped)
        {
            if (!(equityBefore > 0) || double.IsInfinity(equityBefore))
                throw new ArgumentOutOfRangeException(nameof(equityBefore), equityBefore, "Must be a finite value > 0.");
            if (!(equityAfter > 0))
            {
                clipped = true;
                return -Limit;
            }

            double raw = Scale * Math.Log(equityAfter / equityBefore);
            clipped = raw > Limit || raw < -Limit;
            return Math.Max(-Limit, Math.Min(Limit, raw));
        }
    }
}
