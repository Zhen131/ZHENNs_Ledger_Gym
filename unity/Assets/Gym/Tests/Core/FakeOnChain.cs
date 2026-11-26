using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Gym.Core.Market;

namespace Gym.Tests.Core
{
    /// <summary>编出来的链上日数据（不读真文件）：每天一行，默认值随日子变，测试可以改某一天的某一格。</summary>
    static class FakeOnChain
    {
        public static readonly DateTime DefaultStart = new DateTime(2016, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static readonly DateTime DefaultEnd = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>第 k 天的四格（MVRV、转入、转出、流通量），都是普通的正数。</summary>
        public static string[] DefaultCells(int k) => new[]
        {
            (1.5 + 0.5 * Math.Sin(k * 0.1)).ToString("R", CultureInfo.InvariantCulture),
            (1000 + (k % 11) * 37).ToString(CultureInfo.InvariantCulture),
            (1000 + (k % 5) * 41).ToString(CultureInfo.InvariantCulture),
            (15_000_000 + k * 900).ToString(CultureInfo.InvariantCulture),
        };

        /// <summary>
        /// 从 <paramref name="start"/> 到 <paramref name="end"/> 每天一行的 CSV。<paramref name="edit"/> 可以改某天的四格，
        /// 返回 null 表示这一天整行不要。
        /// </summary>
        public static string Csv(DateTime? start = null, DateTime? end = null, Func<DateTime, string[], string[]> edit = null)
        {
            DateTime from = (start ?? DefaultStart).Date, to = (end ?? DefaultEnd).Date;
            var text = new StringBuilder(OnChainDaily.Header).Append('\n');
            int k = 0;
            for (DateTime day = from; day <= to; day = day.AddDays(1), k++)
            {
                string[] cells = DefaultCells(k);
                if (edit != null) cells = edit(day, cells);
                if (cells == null) continue;
                text.Append(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                    .Append(string.Join(",", cells)).Append('\n');
            }
            return text.ToString();
        }

        public static OnChainDaily Data(DateTime? start = null, DateTime? end = null, Func<DateTime, string[], string[]> edit = null) =>
            OnChainDaily.Parse(Csv(start, end, edit), "fake on-chain data");

        /// <summary>只改一天的一格（0 = MVRV、1 = 转入、2 = 转出、3 = 流通量）。</summary>
        public static Func<DateTime, string[], string[]> SetCell(DateTime day, int column, string value) =>
            (d, cells) =>
            {
                if (d != day.Date) return cells;
                var copy = (string[])cells.Clone();
                copy[column] = value;
                return copy;
            };

        /// <summary>把一天的四格都换掉。</summary>
        public static Func<DateTime, string[], string[]> SetDay(DateTime day, params string[] values) =>
            (d, cells) => d == day.Date ? values : cells;

        public static IEnumerable<DateTime> Days(DateTime from, DateTime to)
        {
            for (DateTime d = from.Date; d <= to.Date; d = d.AddDays(1)) yield return d;
        }
    }
}
