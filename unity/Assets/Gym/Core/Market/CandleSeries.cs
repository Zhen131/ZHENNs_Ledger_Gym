// 这个文件管一段连续的小时 K 线：从 CSV 读进来、查对不对、按下标或时间取价。
// 它不下载数据，下载和补缺口在 scripts/data/fetch_binance_klines.py。
// 日期分段怎么切也不在这里，在 SegmentSpec.cs；链上日数据在 OnChainDaily.cs。
// 一条决定：数据用 Binance Vision 的公开 1 小时线，解析数字一律用 InvariantCulture。
// 2026-10-01 定（RL 课程方案第 4 节 F-08）。

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Gym.Core.Market
{
    /// <summary>
    /// 这个类是一段连续的小时 K 线：每根都从整点开始，下一根正好晚一小时。
    /// 由 <see cref="Parse"/> 从 scripts/data/fetch_binance_klines.py 写出的 CSV 建出来。
    /// 缺的小时在下载脚本里已经按前一根收盘价补平，所以这里不许有缺口。
    /// </summary>
    public sealed class CandleSeries
    {
        /// <summary>一小时的毫秒数：3,600,000。K 线的开盘时间都用毫秒记。</summary>
        public const long HourMs = 3_600_000;
        /// <summary>CSV 第一行必须是的表头：开盘时间（毫秒）、开、高、低、收、成交量。</summary>
        public const string Header = "open_time_ms,open,high,low,close,volume";

        readonly Candle[] candles;
        readonly double[] open;
        readonly double[] close;

        CandleSeries(Candle[] candles)
        {
            this.candles = candles;
            open = new double[candles.Length];
            close = new double[candles.Length];
            for (int i = 0; i < candles.Length; i++)
            {
                open[i] = candles[i].Open;
                close[i] = candles[i].Close;
            }
        }

        /// <summary>一共有几根 K 线。</summary>
        public int Count => candles.Length;
        /// <summary>第 <paramref name="index"/> 根 K 线（下标从 0 开始）。</summary>
        public Candle this[int index] => candles[index];
        /// <summary>第一根的开盘时间（毫秒，UTC）。</summary>
        public long FirstOpenTimeMs => candles[0].OpenTimeMs;
        /// <summary>最后一根的开盘时间（毫秒，UTC）。</summary>
        public long LastOpenTimeMs => candles[candles.Length - 1].OpenTimeMs;

        /// <summary>这个函数取第 <paramref name="index"/> 根的开盘价；订单就按下一根的开盘价成交。</summary>
        public double OpenAt(int index) => open[index];
        /// <summary>这个函数取第 <paramref name="index"/> 根的收盘价；观测和总资产都按收盘价算。</summary>
        public double CloseAt(int index) => close[index];

        /// <summary>
        /// 这个函数把毫秒时间换成 UTC 时间。
        /// 举例：1,704,067,200,000 → 答 2024-01-01 00:00 UTC。
        /// </summary>
        public static DateTime ToUtc(long openTimeMs) =>
            DateTimeOffset.FromUnixTimeMilliseconds(openTimeMs).UtcDateTime;

        /// <summary>这个函数反过来，把 UTC 时间换成毫秒；传进来的时间一律当 UTC 看。</summary>
        public static long ToMs(DateTime utc) =>
            new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();

        /// <summary>这个函数取第 <paramref name="index"/> 根的开盘时间（UTC）。</summary>
        public DateTime OpenTimeUtc(int index) => ToUtc(candles[index].OpenTimeMs);

        /// <summary>
        /// 这个函数找从 <paramref name="openTimeMs"/> 开盘的那根 K 线的下标；没有时为 −1。
        /// 举例：第一根 2024-01-01 00:00 开盘，找 05:00 → 答 5；找 05:30 → 答 −1。
        /// </summary>
        public int IndexOfTime(long openTimeMs)
        {
            long offset = openTimeMs - FirstOpenTimeMs;
            if (offset < 0 || offset % HourMs != 0) return -1;
            long index = offset / HourMs;
            return index < Count ? (int)index : -1;
        }

        /// <summary>
        /// 这个函数找 <paramref name="utcDate"/> 当天 00:00 UTC 或之后的第一根 K 线；没有时为 −1。
        /// 举例：第一根 2024-01-01 00:00 开盘，找 2024-01-02 → 答 24。
        /// 日期早于第一根时答 0。
        /// </summary>
        public int FirstIndexOnOrAfter(DateTime utcDate)
        {
            long target = ToMs(utcDate.Date);
            if (target <= FirstOpenTimeMs) return 0;
            long index = (target - FirstOpenTimeMs + HourMs - 1) / HourMs;
            return index < Count ? (int)index : -1;
        }

        /// <summary>
        /// 这个函数找 <paramref name="utcDate"/> 当天 23:00 UTC 或之前的最后一根 K 线；没有时为 −1。
        /// 举例：第一根 2024-01-01 00:00 开盘，找 2024-01-02 → 答 47。
        /// 日期晚于最后一根时答最后一根。
        /// </summary>
        public int LastIndexOnOrBefore(DateTime utcDate)
        {
            long target = ToMs(utcDate.Date.AddHours(23));
            if (target < FirstOpenTimeMs) return -1;
            long index = (target - FirstOpenTimeMs) / HourMs;
            return index < Count ? (int)index : Count - 1;
        }

        /// <summary>
        /// 这个函数从一串现成的 K 线建一段，先复制一份再查对不对；测试常用它。
        /// 出错：为 null 时抛 ArgumentNullException；不连续或价格不对时抛 FormatException。
        /// </summary>
        public static CandleSeries FromCandles(IReadOnlyList<Candle> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var copy = new Candle[source.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
            Validate(copy);
            return new CandleSeries(copy);
        }

        /// <summary>
        /// 这个函数把 CSV 文字读成一段 K 线：先认表头，再逐行读 6 列，最后查连续不连续。
        /// 开头的 BOM 记号和行尾的回车会去掉，空行跳过。
        /// 出错：表头不对、某行不是 6 列、数字读不了、不连续时抛 FormatException，消息写明第几行。
        /// </summary>
        public static CandleSeries Parse(string csvText)
        {
            if (csvText == null) throw new ArgumentNullException(nameof(csvText));
            string[] lines = csvText.Split('\n');
            string header = lines[0].TrimEnd('\r').TrimStart('﻿');
            if (header != Header)
                throw new FormatException($"Unexpected CSV header '{header}', expected '{Header}'.");

            var rows = new List<Candle>(lines.Length);
            for (int lineNo = 1; lineNo < lines.Length; lineNo++)
            {
                string line = lines[lineNo].TrimEnd('\r');
                if (line.Length == 0) continue;
                string[] cells = line.Split(',');
                if (cells.Length != 6)
                    throw new FormatException($"Line {lineNo + 1}: expected 6 columns, got {cells.Length}.");
                try
                {
                    rows.Add(new Candle(
                        long.Parse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture),
                        ParseNumber(cells[1]),
                        ParseNumber(cells[2]),
                        ParseNumber(cells[3]),
                        ParseNumber(cells[4]),
                        ParseNumber(cells[5])));
                }
                catch (Exception e) when (e is FormatException || e is OverflowException)
                {
                    throw new FormatException($"Line {lineNo + 1}: {e.Message}", e);
                }
            }

            Candle[] candles = rows.ToArray();
            Validate(candles);
            return new CandleSeries(candles);
        }

        /// <summary>这个函数按 InvariantCulture 读一个数，小数点永远是「.」，不随电脑的语言设置变。</summary>
        static double ParseNumber(string text) =>
            double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>
        /// 这个函数查一段 K 线对不对：不能为空；每根从整点开始；价格都是有限正数，成交量不为负。
        /// 相邻两根正好差一小时，重复、倒退、跳过都不行。
        /// 为什么这么严：观测和成交都靠「下一根就是下一小时」，有缺口就会算错。
        /// 出错：任何一条不过都抛 FormatException。
        /// </summary>
        static void Validate(Candle[] candles)
        {
            if (candles.Length == 0) throw new FormatException("The series contains no candles.");
            for (int i = 0; i < candles.Length; i++)
            {
                Candle c = candles[i];
                if (c.OpenTimeMs % HourMs != 0)
                    throw new FormatException($"Candle {i} at {c.OpenTimeMs} does not start on the hour.");
                if (!(c.Open > 0 && c.High > 0 && c.Low > 0 && c.Close > 0) ||
                    double.IsInfinity(c.Open) || double.IsInfinity(c.High) ||
                    double.IsInfinity(c.Low) || double.IsInfinity(c.Close) ||
                    !(c.Volume >= 0) || double.IsInfinity(c.Volume))
                    throw new FormatException($"Candle {i} at {c.OpenTimeMs} has a non-positive or invalid price.");
                if (i == 0) continue;
                long step = c.OpenTimeMs - candles[i - 1].OpenTimeMs;
                if (step != HourMs)
                {
                    string what = step == 0 ? "duplicates" : step < 0 ? "goes back from" : "is not one hour after";
                    throw new FormatException(
                        $"Candle {i} at {c.OpenTimeMs} {what} the previous candle at {candles[i - 1].OpenTimeMs}.");
                }
            }
        }
    }
}
