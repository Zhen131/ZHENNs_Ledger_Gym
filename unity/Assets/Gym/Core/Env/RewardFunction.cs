using System;

namespace Gym.Core.Env
{
    /// <summary>
    /// 原得分 r = clamp(100 × ln(E₁ ÷ E₀), −1, 1)，E₁ ≤ 0 时 r = −1。fee 已经从 equity 里扣掉了，所以没有单独的 fee 惩罚。
    /// 风险系数 λ（≥ 0、有限）只罚亏损：罚款 = λ × min(r, 0)²，得分 = r − 罚款。λ = 0 时得分逐位等于 r。
    /// clipped 只看 r 有没有被截，和罚款无关。
    /// 第四轮另有一项回撤罚分（<see cref="DrawdownPenalty"/>），由 TradingEnv 在上面的得分之外再减，不截断。
    /// </summary>
    public static class RewardFunction
    {
        public const double Scale = 100;
        public const double Limit = 1;

        /// <summary>不加罚款的入口，等价于 λ = 0。</summary>
        public static double Compute(double equityBefore, double equityAfter, out bool clipped) =>
            Compute(equityBefore, equityAfter, 0, out clipped, out _);

        /// <summary>得分 = r − λ × min(r, 0)²。</summary>
        public static double Compute(double equityBefore, double equityAfter, double riskAversion, out bool clipped) =>
            Compute(equityBefore, equityAfter, riskAversion, out clipped, out _);

        /// <summary>得分 = r − λ × min(r, 0)²；<paramref name="penalty"/> 是这一步的罚款（≥ 0，赚的步为 0）。</summary>
        public static double Compute(double equityBefore, double equityAfter, double riskAversion, out bool clipped,
            out double penalty)
        {
            CheckRiskAversion(riskAversion);
            double r = Raw(equityBefore, equityAfter, out clipped);
            penalty = Penalty(r, riskAversion);
            return r - penalty;
        }

        /// <summary>罚款 λ × min(r, 0)²：r ≥ 0 时为 0。λ 不合法时抛 <see cref="ArgumentOutOfRangeException"/>。</summary>
        public static double Penalty(double r, double riskAversion)
        {
            CheckRiskAversion(riskAversion);
            double loss = Math.Min(r, 0);
            return riskAversion * (loss * loss);
        }

        /// <summary>λ 是不是一个能用的风险系数：有限、≥ 0（NaN 不算）。</summary>
        public static bool IsValidRiskAversion(double riskAversion) =>
            riskAversion >= 0 && !double.IsInfinity(riskAversion);

        /// <summary>λ 为负、NaN 或无穷大时抛 <see cref="ArgumentOutOfRangeException"/>。</summary>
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

        /// <summary>这个函数回答回撤系数能不能用：有限、在 [0, 5] 里（NaN 不算）。</summary>
        public static bool IsValidDrawdownPenalty(double drawdownPenalty) =>
            drawdownPenalty >= 0 && drawdownPenalty <= MaxDrawdownPenalty;

        /// <summary>这个函数在回撤系数为负、大于 5、NaN 或无穷大时抛 ArgumentOutOfRangeException，消息写明合法范围。</summary>
        public static void CheckDrawdownPenalty(double drawdownPenalty)
        {
            if (!IsValidDrawdownPenalty(drawdownPenalty))
                throw new ArgumentOutOfRangeException(nameof(drawdownPenalty), drawdownPenalty,
                    $"Must be a finite value in [0, {MaxDrawdownPenalty.ToString(System.Globalization.CultureInfo.InvariantCulture)}].");
        }

        /// <summary>原得分 r（改动前的 Compute，一字不差）。</summary>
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
