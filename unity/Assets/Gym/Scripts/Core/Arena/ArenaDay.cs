// 这个文件管观战「每天一份数据」长什么样：一天的 K 线、两边的账、智能体的档位和得分、门槛判定、观测和事件。
// 它不管这些数怎么算出来（ArenaRoundFeed.cs），也不管画面怎么画（第 67 批）。
// 一条决定：一天就是智能体的一次旋钮决策，日期取这一步走过的第一根小时 K 线的开盘日期（UTC）。
// 2026-12-03 定（W28 64A 第三节第 4 条，口径见 W28 66B 第 2.5 节）。

using System;
using System.Collections.Generic;
using Gym.Core.Env;

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类是一边（智能体或对手）在某一天收盘时的账。
    /// 举例：开局 10,000、今天收盘 10,500、此前最高 11,000 → 收益 0.05，当前回撤约 0.0455。
    /// </summary>
    public sealed class ArenaSideDay
    {
        /// <summary>这个构造函数记下一边一天的账；只给 <see cref="ArenaRoundFeed"/> 用。</summary>
        internal ArenaSideDay(double equity, double totalReturn, double maxDrawdown, double drawdown, double position,
            IReadOnlyList<TradeRecord> trades)
        {
            Equity = equity;
            Return = totalReturn;
            MaxDrawdown = maxDrawdown;
            Drawdown = drawdown;
            Position = position;
            Trades = trades;
        }

        /// <summary>这一天最后一根收盘时的总资产（USDT）。</summary>
        public double Equity { get; }
        /// <summary>到这一天为止的收益：曲线[今天] ÷ 曲线[开局] − 1，和 Metrics.TotalReturn 同一个式子。</summary>
        public double Return { get; }
        /// <summary>到这一天为止的最深回撤，由 Metrics.MaxDrawdown 对这一段曲线算出。</summary>
        public double MaxDrawdown { get; }
        /// <summary>今天收盘离此前最高总资产跌了多少，由 EpisodeDrawdown.Of 算出。</summary>
        public double Drawdown { get; }
        /// <summary>仓位：今天收盘时币值 ÷ 总资产，和观测 32 号同一个算法（Account.PositionRatio）。</summary>
        public double Position { get; }
        /// <summary>这一天调仓规则替它做的每一笔买卖：方向、成交金额、手续费都在 TradeRecord 里。</summary>
        public IReadOnlyList<TradeRecord> Trades { get; }
    }

    /// <summary>
    /// 这个类是观战的一天：智能体做一次决定，环境连走一天的小时 K 线，两边各记一份账。
    /// 画面（第 67～69 批）只读它，不自己算。
    /// </summary>
    public sealed class ArenaDay
    {
        /// <summary>这一天是第几天，从 0 数。</summary>
        public int Number { get; internal set; }
        /// <summary>这一步走过的第一根小时 K 线开盘时刻的 UTC 日期。</summary>
        public DateTime Date { get; internal set; }
        /// <summary>这一步走过的第一根小时 K 线的下标（决策下标 t 的下一根）。</summary>
        public int FirstCandle { get; internal set; }
        /// <summary>这一步走过的最后一根小时 K 线的下标。</summary>
        public int LastCandle { get; internal set; }
        /// <summary>这一天走了几根小时 K 线：一般 24 根，段尾可能更少。</summary>
        public int Candles => LastCandle - FirstCandle + 1;
        /// <summary>第一根的开盘价。</summary>
        public double Open { get; internal set; }
        /// <summary>这几根里最高的最高价。</summary>
        public double High { get; internal set; }
        /// <summary>这几根里最低的最低价。</summary>
        public double Low { get; internal set; }
        /// <summary>最后一根的收盘价。</summary>
        public double Close { get; internal set; }

        /// <summary>智能体这一天收盘时的账。</summary>
        public ArenaSideDay Agent { get; internal set; }
        /// <summary>对手「永远 50%」这一天收盘时的账（取自 Baselines 跑对手的那个环境）。</summary>
        public ArenaSideDay Opponent { get; internal set; }

        /// <summary>智能体这一天选的档位下标，例如 0、1、2 对应 30%、50%、70%。</summary>
        public int Level { get; internal set; }
        /// <summary>智能体这一天的目标仓位，例如 0.7。</summary>
        public double Target { get; internal set; }
        /// <summary>智能体这一天换了档（和前一天不同；第一天不算）。</summary>
        public bool Changed { get; internal set; }
        /// <summary>前一天的档位下标；第一天是 −1。换档事件就是「从这一档换到 <see cref="Level"/>」。</summary>
        public int PreviousLevel { get; internal set; }

        /// <summary>智能体这一天的得分：这一步的 DialStepResult.Reward。读不到训练设置时是 null。</summary>
        public double? Reward { get; internal set; }
        /// <summary>这一天结束时环境的 RewardSum 原值（累计得分）。读不到训练设置时是 null。</summary>
        public double? RewardSum { get; internal set; }

        /// <summary>到今天为止的门槛判定：熊市看出局没有，牛市看收益在不在线上，回暖不适用。</summary>
        public ArenaVerdict VerdictSoFar { get; internal set; }

        /// <summary>
        /// 智能体今天收盘比对手多多少钱（USDT），落后时是负数。
        /// 举例：智能体 7,442、对手 6,809 → 633。
        /// </summary>
        public double AgentLead => Agent.Equity - Opponent.Equity;

        /// <summary>智能体今天不落后（多出的钱不小于 0），资产对比写「领先」。</summary>
        public bool AgentAhead => AgentLead >= 0;

        /// <summary>
        /// 今天谁领先和前一天不一样了（反超）；第一天是 false。
        /// 举例：昨天智能体落后 $20、今天领先 $5 → true。
        /// 画面拿它闪一下资产对比（2026-12-03 定，W28 64A 第三节第 6 条）。
        /// </summary>
        public bool Overtook { get; internal set; }

        /// <summary>模型这一天做决定时看到的那串数，原样拷贝。怎么分组见 <see cref="ObservationGroups"/>。</summary>
        public IReadOnlyList<float> Observation { get; internal set; }
    }
}
