// 这个文件管把币对名拆成两半：基础资产和计价资产（BTCUSDT → BTC 和 USDT）。
// 它不管币的下单规则（SymbolRules.cs），也不管画面怎么写（试玩的 PlayText、观战的 ArenaFormat 都调它）。
// 一条决定：只认结尾的 USDT；不以 USDT 结尾的名字原样当基础资产，计价资产留空。
// 2026-12-03 从试玩的 PlayText.BaseAsset 搬来（W28 68B 第 8 条，左上角要写 BTC / USDT）。

using System;

namespace Gym.Core.Market
{
    /// <summary>这个类把币对名拆成基础资产和计价资产，只定义一次。</summary>
    public static class SymbolName
    {
        /// <summary>计价资产：配置里的币对都以它结尾。</summary>
        public const string Quote = "USDT";

        /// <summary>
        /// 这个函数回答币对名里的基础资产：去掉结尾的 USDT。
        /// 举例：BTCUSDT → 答 BTC；DOGEUSDT → 答 DOGE；没有名字 → 答空串。
        /// </summary>
        public static string BaseOf(string symbol)
        {
            if (string.IsNullOrEmpty(symbol)) return "";
            return HasQuote(symbol) ? symbol.Substring(0, symbol.Length - Quote.Length) : symbol;
        }

        /// <summary>
        /// 这个函数回答币对名里的计价资产：以 USDT 结尾就是 USDT，否则是空串。
        /// 举例：BTCUSDT → 答 USDT。
        /// </summary>
        public static string QuoteOf(string symbol) => !string.IsNullOrEmpty(symbol) && HasQuote(symbol) ? Quote : "";

        /// <summary>这个函数回答名字是不是以 USDT 结尾、而且前面还有别的字。</summary>
        static bool HasQuote(string symbol) =>
            symbol.Length > Quote.Length && symbol.EndsWith(Quote, StringComparison.Ordinal);
    }
}
