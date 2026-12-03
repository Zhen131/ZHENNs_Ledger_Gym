// 这个文件管观测向量怎么分组给画面看：价格窗口一组，其余每个号码按 ObservationBuilder 的常量各成一组。
// 它不管每个数怎么算（ObservationBuilder.cs），也不管选哪一档（ObservationSet.cs）。
// 一条决定：号码全从 ObservationBuilder 的常量取，这里不另写数字，那边改了这里跟着变。
// 2026-12-03 定（W28 66B 第 2.5 节「观测分组」）。

using System.Collections.Generic;
using Gym.Core.Env;

namespace Gym.Core.Arena
{
    /// <summary>观测向量里的一组：名字、从第几号开始、有几个数。</summary>
    public readonly struct ObservationGroup
    {
        /// <summary>这个构造函数记下一组的名字、起始号码和个数。</summary>
        public ObservationGroup(string name, int first, int count)
        {
            Name = name;
            First = first;
            Count = count;
        }

        /// <summary>组名（英文小写，带连字符），例如 price-window、position。</summary>
        public string Name { get; }
        /// <summary>这一组第一个数的号码。</summary>
        public int First { get; }
        /// <summary>这一组有几个数：价格窗口 32 个，其余都是 1 个。</summary>
        public int Count { get; }
    }

    /// <summary>这个类按观测档给出分组表，五档都有；每个号码恰好在一个组里。</summary>
    public static class ObservationGroups
    {
        /// <summary>
        /// 这个函数回答一档观测的分组表，按号码从小到大排。
        /// 举例：base → 价格窗口（0～31）、仓位 32、浮盈 33、距上次成交 34，一共四组。
        /// 出错：不是五档之一时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static IReadOnlyList<ObservationGroup> For(ObservationSet set)
        {
            set.Size(); // 不是五档之一时在这里抛错
            var groups = new List<ObservationGroup>
            {
                new ObservationGroup("price-window", 0, ObservationBuilder.PriceWindow),
                One("position", ObservationBuilder.PositionRatioIndex),
                One("unrealized-return", ObservationBuilder.UnrealizedReturnIndex),
                One("steps-since-trade", ObservationBuilder.StepsSinceTradeIndex),
            };
            if (set == ObservationSet.Base) return groups;
            groups.Add(One("return-1-day", ObservationBuilder.Return1DayIndex));
            groups.Add(One("return-1-week", ObservationBuilder.Return1WeekIndex));
            groups.Add(One("return-30-days", ObservationBuilder.Return30DayIndex));
            groups.Add(One("return-90-days", ObservationBuilder.Return90DayIndex));
            groups.Add(One("volatility", ObservationBuilder.VolatilityIndex));
            groups.Add(One("price-drawdown-90-days", ObservationBuilder.DrawdownIndex));
            if (set == ObservationSet.Long) return groups;
            if (set == ObservationSet.LongTa)
            {
                groups.Add(One("macd", ObservationBuilder.MacdIndex));
                groups.Add(One("rsi", ObservationBuilder.RsiIndex));
                return groups;
            }
            groups.Add(One("episode-drawdown", ObservationBuilder.EpisodeDrawdownIndex));
            groups.Add(One("episode-max-drawdown", ObservationBuilder.EpisodeMaxDrawdownIndex));
            if (set == ObservationSet.LongDd) return groups;
            groups.Add(One("on-chain-net-flow", ObservationBuilder.NetFlowIndex));
            groups.Add(One("on-chain-mvrv", ObservationBuilder.MvrvIndex));
            return groups;
        }

        /// <summary>这个函数造一个只有一个号码的组。</summary>
        static ObservationGroup One(string name, int index) => new ObservationGroup(name, index, 1);
    }
}
