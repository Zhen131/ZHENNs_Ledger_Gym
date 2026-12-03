// 这个文件放观战按天切曲线时用的两个小工具：曲线的前一段、到某一小时为止的最高点。
// 它不算收益和回撤，那些交给 Metrics 和 EpisodeDrawdown；这里只负责把「到今天为止」交过去。
// 没有特别的决定。

using System;
using System.Collections;
using System.Collections.Generic;

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类是一条曲线的前 <see cref="Count"/> 个值，不拷贝。
    /// 举例：曲线有 8,760 个值、取前 25 个 → 交给 Metrics.MaxDrawdown 就是「到第一天收盘为止」的最深回撤。
    /// </summary>
    internal sealed class CurvePrefix : IReadOnlyList<double>
    {
        readonly IReadOnlyList<double> curve;

        /// <summary>这个构造函数取 <paramref name="curve"/> 的前 <paramref name="count"/> 个值；超出曲线长度时抛 ArgumentOutOfRangeException。</summary>
        public CurvePrefix(IReadOnlyList<double> curve, int count)
        {
            this.curve = curve ?? throw new ArgumentNullException(nameof(curve));
            if (count < 0 || count > curve.Count) throw new ArgumentOutOfRangeException(nameof(count), count, $"Must be in [0, {curve.Count}].");
            Count = count;
        }

        /// <summary>取了几个值。</summary>
        public int Count { get; }

        /// <summary>第 <paramref name="index"/> 个值；超出时抛 ArgumentOutOfRangeException。</summary>
        public double this[int index] =>
            index >= 0 && index < Count ? curve[index] : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>这个函数按顺序列出这些值。</summary>
        public IEnumerator<double> GetEnumerator()
        {
            for (int i = 0; i < Count; i++) yield return curve[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// 这个类记着一条曲线到某一小时为止的最高点，一天天往后走，不回头重算。
    /// 举例：曲线 10,000、11,000、10,450，走到第 2 小时 → 答 11,000。
    /// 和 EpisodeDrawdown 记最高点的写法一样：比此前最高还高才换。
    /// </summary>
    internal sealed class CurvePeak
    {
        double peak;
        int seen = -1;

        /// <summary>这个函数把最高点更新到第 <paramref name="index"/> 个值（含）并返回它；往回走时抛 ArgumentException。</summary>
        public double Through(IReadOnlyList<double> curve, int index)
        {
            if (index < seen) throw new ArgumentException($"the peak already went through {seen}; cannot go back to {index}", nameof(index));
            for (int i = seen + 1; i <= index; i++)
                if (i == 0 || curve[i] > peak) peak = curve[i];
            seen = index;
            return peak;
        }
    }
}
