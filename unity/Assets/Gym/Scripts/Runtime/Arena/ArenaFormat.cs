// 这个文件管新观战画面上的数怎么写成字：钱、百分比、得分、模型看到的原数。
// 它不算任何数，数都取自观战底座（Gym.Core.Arena）；这里只管写法，画面和测试用同一套。
// 一条决定：负号用 −（U+2212），和设计稿一样；数字不分语言。
// 2026-12-03 定（W28 67B「怎样算做完」第 1 条：顶栏的数按同一套格式写出来）。

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是新观战画面的数字写法，每种写法只有一个函数。</summary>
    public static class ArenaFormat
    {
        /// <summary>负号：设计稿用的 −，比连字符长。</summary>
        public const string Minus = "−";

        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>
        /// 这个函数把钱写成整数美元，带千位逗号。
        /// 举例：7,664.6 → 答 "$7,665"；−301.2 → 答 "−$301"。
        /// </summary>
        public static string Money(double value) =>
            (value < 0 ? Minus : "") + "$" + Math.Round(Math.Abs(value), MidpointRounding.AwayFromZero).ToString("#,0", Invariant);

        /// <summary>
        /// 这个函数把比例写成带正负号的百分比，默认一位小数。
        /// 举例：−0.2335 → 答 "−23.4%"；0.0012 → 答 "+0.1%"。
        /// </summary>
        public static string SignedPercent(double ratio, int decimals = 1) => Sign(ratio) + Percent(Math.Abs(ratio), decimals);

        /// <summary>
        /// 这个函数把回撤写成负的百分比：回撤是跌了多少，画面上一律带 −。
        /// 举例：0.2335 → 答 "−23.4%"；0 → 答 "−0.0%"。
        /// </summary>
        public static string Drawdown(double ratio, int decimals = 1) => Minus + Percent(Math.Abs(ratio), decimals);

        /// <summary>
        /// 这个函数把比例写成不带符号的百分比。
        /// 举例：0.41320517 配两位小数 → 答 "41.32%"。
        /// </summary>
        public static string Percent(double ratio, int decimals = 1) =>
            (ratio * 100).ToString("F" + decimals, Invariant) + "%";

        /// <summary>
        /// 这个函数把得分写成带正负号的数。
        /// 举例：2.0137 配两位 → 答 "+2.01"；−0.11 配两位 → 答 "−0.11"。
        /// </summary>
        public static string Score(double value, int decimals) => Sign(value) + Math.Abs(value).ToString("F" + decimals, Invariant);

        /// <summary>
        /// 这个函数把模型看到的一个原数写成带正负号的两位小数。
        /// 举例：0.2817 → 答 "+0.28"；−0.996 → 答 "−1.00"。
        /// </summary>
        public static string Raw(float value) => Score(value, 2);

        /// <summary>
        /// 这个函数把一个系数写成能原样读回的最短样子。
        /// 举例：0.5 → 答 "0.5"；0.02 → 答 "0.02"。
        /// </summary>
        public static string Factor(double value) => value.ToString("R", Invariant);

        /// <summary>
        /// 这个函数把一笔手续费写成两位小数的美元。
        /// 举例：3.4781 → 答 "$3.48"；0.4 → 答 "$0.40"。
        /// </summary>
        public static string Fee(double value) => "$" + value.ToString("F2", Invariant);

        /// <summary>
        /// 这个函数把 K 线价格写成整数，带千位逗号。
        /// 举例：20,401.3 → 答 "20,401"。
        /// </summary>
        public static string Price(double value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString("#,0", Invariant);

        /// <summary>
        /// 这个函数把币对名写成「基础资产 / 计价资产」，舞台左上角用。
        /// 举例：BTCUSDT → 答 "BTC / USDT"；拆不开的名字原样写。
        /// </summary>
        public static string Pair(string symbol)
        {
            string quote = Gym.Core.Market.SymbolName.QuoteOf(symbol);
            return quote.Length == 0 ? symbol ?? "" : $"{Gym.Core.Market.SymbolName.BaseOf(symbol)} / {quote}";
        }

        /// <summary>
        /// 这个函数把整数写成带千位逗号的样子：训练步数、天数、笔数用。
        /// 举例：500000 → 答 "500,000"。
        /// </summary>
        public static string Count(long value) => value.ToString("#,0", Invariant);

        /// <summary>
        /// 这个函数把两个比例的差写成「几个点」，两位小数、不带符号。
        /// 举例：−0.0875 → 答 "8.75"（比出局线深了 8.75 个点）。
        /// </summary>
        public static string Points(double ratio) => (Math.Abs(ratio) * 100).ToString("F2", Invariant);

        /// <summary>
        /// 这个函数回答两边的得分一起写时用几位小数。
        /// 两位就能看出谁高时用两位，否则多给一位，最多四位。
        /// 举例：−0.9498 和 −0.9258 → 答 2；−0.9284 和 −0.9262 → 答 3（两位都是 −0.93）。
        /// 为什么：设计稿出局那一页就是这样写的（−0.928 对 −0.926）。
        /// </summary>
        public static int ScoreDecimals(double a, double b)
        {
            for (int d = 2; d < 4; d++)
                if (Math.Abs(a).ToString("F" + d, Invariant) != Math.Abs(b).ToString("F" + d, Invariant) || Math.Sign(a) != Math.Sign(b)) return d;
            return 4;
        }

        /// <summary>
        /// 这个函数回答几个得分一起写时用几位小数。
        /// 任意两个之间按上一条规则，取最多的那个。
        /// 举例：试玩三方 −0.95、−0.9284、−0.9262 → 答 3。
        /// </summary>
        public static int ScoreDecimals(IReadOnlyList<double> scores)
        {
            int decimals = 2;
            for (int i = 0; i < scores.Count; i++)
                for (int j = i + 1; j < scores.Count; j++)
                    decimals = Math.Max(decimals, ScoreDecimals(scores[i], scores[j]));
            return decimals;
        }

        /// <summary>
        /// 这个函数把名次写成英文序数。
        /// 举例：1 → 答 "1st"；3 → 答 "3rd"。
        /// </summary>
        public static string Ordinal(int place)
        {
            int tens = place % 100;
            string suffix = tens >= 11 && tens <= 13 ? "th" : (place % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return place.ToString(Invariant) + suffix;
        }

        /// <summary>
        /// 这个函数把得分写成不带加号的数，负数带 −，结算和总分的表里用。
        /// 举例：−0.9498 配两位 → 答 "−0.95"；6.9 配两位 → 答 "6.90"。
        /// </summary>
        public static string Plain(double value, int decimals) => (value < 0 ? Minus : "") + Math.Abs(value).ToString("F" + decimals, Invariant);

        /// <summary>这个函数回答一个月份的英文缩写，例如 1 → "Jan"。</summary>
        public static string MonthName(int month) => new DateTime(2000, month, 1).ToString("MMM", Invariant);

        /// <summary>这个函数把日期写成 yyyy-MM-dd，例如 "2022-06-16"。</summary>
        public static string Date(DateTime date) => date.ToString("yyyy-MM-dd", Invariant);

        /// <summary>这个函数把日期写成月-日，战况里用，例如 "06-16"。</summary>
        public static string MonthDay(DateTime date) => date.ToString("MM-dd", Invariant);

        /// <summary>这个函数回答一个数的正负号：负数是 −，零和正数是 +。</summary>
        static string Sign(double value) => value < 0 ? Minus : "+";
    }
}
