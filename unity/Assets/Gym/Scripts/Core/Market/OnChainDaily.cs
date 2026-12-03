using System;
using System.Collections.Generic;
using System.Globalization;

namespace Gym.Core.Market
{
    /// <summary>
    /// 这个文件管 BTC 的链上日数据：读 scripts/data/fetch_coinmetrics.py 写的 CSV，按决策日查两样数。
    /// 两样数是交易所 7 天净流入占流通量的比例、全市场平均持仓成本比（MVRV）。
    /// 它不管怎么压缩成观测（在 ObservationBuilder 里），也不管文件放在哪（在配置载入那一侧）。
    /// 一条不显然的决定：只许用决策日往前两天及更早的数，缺一天、空一格都报错，不填 0。
    /// 2026-11-26 定（W26 90A 第二节第 2 条、第三节第 7 条）。
    /// </summary>
    public sealed class OnChainDaily
    {
        /// <summary>CSV 的表头，和下载脚本写的一致。</summary>
        public const string Header = "date,CapMVRVCur,FlowInExNtv,FlowOutExNtv,SplyCur";

        /// <summary>四列的名字（Coin Metrics 的指标名），报错时用。</summary>
        public const string MvrvColumn = "CapMVRVCur";
        public const string FlowInColumn = "FlowInExNtv";
        public const string FlowOutColumn = "FlowOutExNtv";
        public const string SupplyColumn = "SplyCur";

        /// <summary>
        /// 链上数晚几天用：2。决策日 D 只许用 D−2 日及更早的数。
        /// 为什么是 2：2026-11-26 定（W26 90A 第二节第 2 条）；
        /// 改成晚一天，检验里净流入那条规则就不及格（90A 第六节）。
        /// </summary>
        public const int LagDays = 2;

        /// <summary>
        /// 净流入加几天：7。为什么是 7：90A 第二节第 2 条写的是「过去 7 天」，
        /// 检验脚本也是 7 天滚动求和（90A 第六节）。
        /// </summary>
        public const int NetFlowDays = 7;

        readonly Dictionary<DateTime, Row> rows;

        OnChainDaily(Dictionary<DateTime, Row> rows, string source)
        {
            this.rows = rows;
            Source = source;
        }

        /// <summary>数据从哪来（文件路径，或测试里的说明），写进报错。</summary>
        public string Source { get; }

        /// <summary>有几天的数据。</summary>
        public int Count => rows.Count;

        /// <summary>
        /// 这个函数把 CSV 文字读成按日期查的表。空格子、不是数字的格子先记成「没有」，等用到那天再报错。
        /// 表头不对、日期不是 yyyy-MM-dd、同一天出现两次、列数不是 5 时抛 FormatException。
        /// </summary>
        public static OnChainDaily Parse(string csvText, string source)
        {
            if (csvText == null) throw new ArgumentNullException(nameof(csvText));
            string[] lines = csvText.Split('\n');
            string header = lines[0].TrimEnd('\r').TrimStart('﻿');
            if (header != Header)
                throw new FormatException($"{source}: unexpected header '{header}', expected '{Header}'.");
            var rows = new Dictionary<DateTime, Row>();
            for (int lineNo = 1; lineNo < lines.Length; lineNo++)
            {
                string line = lines[lineNo].TrimEnd('\r');
                if (line.Length == 0) continue;
                string[] cells = line.Split(',');
                if (cells.Length != 5)
                    throw new FormatException($"{source}: line {lineNo + 1} has {cells.Length} columns, expected 5.");
                if (!DateTime.TryParseExact(cells[0], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime day))
                    throw new FormatException($"{source}: line {lineNo + 1}: '{cells[0]}' is not a yyyy-MM-dd date.");
                day = day.Date;
                if (rows.ContainsKey(day))
                    throw new FormatException($"{source}: {Text(day)} is listed twice.");
                rows.Add(day, new Row(Number(cells[1]), Number(cells[2]), Number(cells[3]), Number(cells[4])));
            }
            return new OnChainDaily(rows, source);
        }

        /// <summary>
        /// 这个函数回答第 t 根 K 线的决策日：它开盘时刻的 UTC 日期。
        /// 举例：2022-06-15 23:00 UTC 开盘（2022-06-16 00:00 收盘）→ 答 2022-06-15。
        /// 为什么按开盘时刻：和 90A 第六节检验脚本的取法一致。2026-11-26 定（W26 91B 第 1 节）。
        /// </summary>
        public static DateTime DecisionDay(CandleSeries series, int t)
        {
            if (series == null) throw new ArgumentNullException(nameof(series));
            return series.OpenTimeUtc(t).Date;
        }

        /// <summary>
        /// 这个函数算决策日 D 的交易所 7 天净流入占流通量。
        /// 算法：D−8 到 D−2 这 7 天，每天（转入 − 转出）÷ 当天流通量，再相加。
        /// 举例：7 天每天转入 1,100、转出 1,000、流通量 1,000,000 → 每天 0.0001，答 0.0007。
        /// 要用的哪天缺数据时抛 InvalidOperationException，消息写明缺的日期和列名。
        /// </summary>
        public double NetFlowShare(DateTime decisionDay)
        {
            ThrowIfMissing(decisionDay);
            double sum = 0;
            for (int back = LagDays + NetFlowDays - 1; back >= LagDays; back--)
            {
                Row row = rows[decisionDay.Date.AddDays(-back)];
                sum += (row.FlowIn - row.FlowOut) / row.Supply;
            }
            return sum;
        }

        /// <summary>
        /// 这个函数取决策日 D 的全市场平均持仓成本比（MVRV）：D−2 那天的数。
        /// 举例：D = 2022-06-15，2022-06-13 的 CapMVRVCur 是 0.9 → 答 0.9。
        /// 要用的哪天缺数据时抛 InvalidOperationException。
        /// </summary>
        public double Mvrv(DateTime decisionDay)
        {
            ThrowIfMissing(decisionDay);
            return rows[decisionDay.Date.AddDays(-LagDays)].Mvrv;
        }

        /// <summary>
        /// 这个函数列出决策日 D 用到的 7 天（D−8 到 D−2）里缺什么。
        /// 算缺的有：缺整行，某列空或不是正常数字，流通量或 MVRV 不大于 0，转入转出小于 0。
        /// 没有问题时返回空表。
        /// </summary>
        public List<string> Problems(DateTime decisionDay)
        {
            var problems = new List<string>();
            for (int back = LagDays + NetFlowDays - 1; back >= LagDays; back--)
            {
                DateTime day = decisionDay.Date.AddDays(-back);
                if (!rows.TryGetValue(day, out Row row))
                {
                    problems.Add($"{Source}: no row for {Text(day)}");
                    continue;
                }
                if (!(row.Mvrv > 0) || double.IsInfinity(row.Mvrv))
                    problems.Add($"{Source}: {MvrvColumn} on {Text(day)} is empty or not a number > 0");
                if (!(row.FlowIn >= 0) || double.IsInfinity(row.FlowIn))
                    problems.Add($"{Source}: {FlowInColumn} on {Text(day)} is empty or not a number >= 0");
                if (!(row.FlowOut >= 0) || double.IsInfinity(row.FlowOut))
                    problems.Add($"{Source}: {FlowOutColumn} on {Text(day)} is empty or not a number >= 0");
                if (!(row.Supply > 0) || double.IsInfinity(row.Supply))
                    problems.Add($"{Source}: {SupplyColumn} on {Text(day)} is empty or not a number > 0");
            }
            return problems;
        }

        /// <summary>
        /// 这个函数把决策下标 <paramref name="firstDecision"/> 到 <paramref name="lastDecision"/>（含两头）
        /// 用到的每一天都查一遍，返回缺什么。
        /// 同一条只报一次，最多 <paramref name="limit"/> 条，再多就写一共几条。
        /// 建环境时用它一次查完一段，第一次写观测之前就知道缺不缺。
        /// </summary>
        public List<string> ProblemsForRange(CandleSeries series, int firstDecision, int lastDecision, int limit = 10)
        {
            if (series == null) throw new ArgumentNullException(nameof(series));
            var all = new List<string>();
            var seen = new HashSet<string>();
            var checkedDays = new HashSet<DateTime>();
            for (int t = firstDecision; t <= lastDecision; t++)
            {
                DateTime day = DecisionDay(series, t);
                if (!checkedDays.Add(day)) continue;
                foreach (string problem in Problems(day))
                    if (seen.Add(problem)) all.Add(problem);
            }
            if (all.Count <= limit) return all;
            var shown = all.GetRange(0, limit);
            shown.Add($"... {all.Count} problems in all");
            return shown;
        }

        /// <summary>要用的 7 天都齐时什么都不做；不齐时抛 InvalidOperationException，消息列出缺什么。先查一遍不分配内存的。</summary>
        void ThrowIfMissing(DateTime decisionDay)
        {
            if (Complete(decisionDay)) return;
            List<string> problems = Problems(decisionDay);
            throw new InvalidOperationException(
                $"On-chain data for decision day {Text(decisionDay.Date)} is missing: {string.Join("; ", problems)}");
        }

        bool Complete(DateTime decisionDay)
        {
            for (int back = LagDays + NetFlowDays - 1; back >= LagDays; back--)
            {
                if (!rows.TryGetValue(decisionDay.Date.AddDays(-back), out Row row)) return false;
                if (!(row.Mvrv > 0) || double.IsInfinity(row.Mvrv) || !(row.FlowIn >= 0) || double.IsInfinity(row.FlowIn) ||
                    !(row.FlowOut >= 0) || double.IsInfinity(row.FlowOut) || !(row.Supply > 0) || double.IsInfinity(row.Supply))
                    return false;
            }
            return true;
        }

        static string Text(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>格子的数：空或读不成数字时是 NaN，表示「没有」，用到时报错。</summary>
        static double Number(string cell)
        {
            if (string.IsNullOrWhiteSpace(cell)) return double.NaN;
            return double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : double.NaN;
        }

        readonly struct Row
        {
            public readonly double Mvrv;
            public readonly double FlowIn;
            public readonly double FlowOut;
            public readonly double Supply;

            public Row(double mvrv, double flowIn, double flowOut, double supply)
            {
                Mvrv = mvrv;
                FlowIn = flowIn;
                FlowOut = flowOut;
                Supply = supply;
            }
        }
    }
}
