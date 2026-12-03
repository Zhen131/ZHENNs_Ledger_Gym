// 这个文件是新观战画面的文字表：画面上每一条字都在这里。
// 中文和英文各一份，画面两种同时显示。
// 它不管字放在哪、多大（ArenaView），也不管数怎么写成字（ArenaFormat）。
// 一条决定：加一条字就是在表里加一行；没有 L 键切换语言，中英同时出现。
// 2026-12-03 定（W28 64A 第二节第 2 行、第三节第 8 条；67B「会变的东西」）。

using System;
using System.Collections.Generic;
using System.Globalization;
using Gym.Core.Arena;

namespace Gym.Runtime.Arena
{
    /// <summary>文字表里的一条：画面上的一个标签或一句话。</summary>
    public enum ArenaTextKey
    {
        AgentName, RivalName, Drawdown, MaxDrawdown, OutLine,
        RoundOf, DayOf, ModelBadge,
        StageSubtitle, LanesCaption, Future, Shift, Flag, Speed,
        KeyPause, KeySlower, KeyFaster, KeyRestart,
        LoopTitle, Observe, ObserveCount, SparkCaption, RawNote, Returns, Total,
        ReturnDay, ReturnWeek, Return30, Return90,
        GroupPosition, GroupUnrealized, GroupSinceTrade, GroupVolatility, GroupPriceDrawdown,
        GroupEpisodeDrawdown, GroupEpisodeMaxDrawdown, GroupMacd, GroupRsi, GroupNetFlow, GroupMvrv,
        Think, ThinkLine, ThinkShape,
        Act, ActNote, BandNote,
        Reward, RewardToday, RewardOwn, RewardVsRival, RewardRisk, RewardDrawdown, RewardUnknown, LoopFooter,
        RoundBear, RoundRecovery, RoundBull, Missions, MissionBear, MissionRecovery, MissionBull,
        RuleDrawdown, RuleReturn, RuleNone, RuleLater,
        GateHolding, GateOut, GateAbove, GateBelow, GateCleared, GateFailed, GateScoreOnly, GateLater,
        EquityRace, Ahead, Behind, Start, DayAxis,
        Log, LogShift, LogBuy, LogSell,
        NoModel, RoundOver,
    }

    /// <summary>一条字的中文和英文。</summary>
    public readonly struct ArenaWords
    {
        /// <summary>这个构造函数记下一条字的中文和英文。</summary>
        public ArenaWords(string zh, string en)
        {
            Zh = zh;
            En = en;
        }

        /// <summary>中文，画面上为主。</summary>
        public string Zh { get; }
        /// <summary>英文，画面上是小字。</summary>
        public string En { get; }

        /// <summary>这个函数把两种文字里的 {0}、{1}… 换成 <paramref name="values"/>，数字不分语言。</summary>
        public ArenaWords Format(params object[] values) =>
            new ArenaWords(string.Format(CultureInfo.InvariantCulture, Zh, values), string.Format(CultureInfo.InvariantCulture, En, values));
    }

    /// <summary>右栏「看」里观测的一组放在哪一块：涨跌那一行，还是下面的两列。</summary>
    public enum ArenaObservationRow
    {
        /// <summary>最近 32 根收盘价的小图。</summary>
        PriceWindow,
        /// <summary>四个涨跌那一行。</summary>
        Returns,
        /// <summary>下面两列的其余几个数。</summary>
        Others,
    }

    /// <summary>这个类是新观战画面唯一的文字表。</summary>
    public static class ArenaText
    {
        static readonly Dictionary<ArenaTextKey, ArenaWords> Table = new Dictionary<ArenaTextKey, ArenaWords>
        {
            [ArenaTextKey.AgentName] = W("智能体", "AGENT · PPO"),
            [ArenaTextKey.RivalName] = W("永远 {0}", "ALWAYS {0} · RULE"),
            [ArenaTextKey.Drawdown] = W("回撤", "DD"),
            [ArenaTextKey.MaxDrawdown] = W("最深", "MAX"),
            [ArenaTextKey.OutLine] = W("出局线", "OUT"),
            [ArenaTextKey.RoundOf] = W("第 {0} / {1} 回合", "ROUND {0} / {1}"),
            [ArenaTextKey.DayOf] = W("第 {0} / {1} 天", "DAY {0}"),
            [ArenaTextKey.ModelBadge] = W("真模型 {0}", "real model, real candles"),
            [ArenaTextKey.StageSubtitle] = W("一根柱子 = 一天 = 智能体做一次决定", "One pillar = one day = one decision by the agent"),
            [ArenaTextKey.LanesCaption] = W("地上三条道 = 它只能选的三档仓位。蓝色是它走过的道，橙线是对手，一直在中间。",
                "Three lanes = the only three positions it can pick. Blue: the agent's path. Orange: the rival, always in the middle."),
            [ArenaTextKey.Future] = W("未来 · 它看不见", "FUTURE · UNSEEN"),
            [ArenaTextKey.Shift] = W("换档", "SHIFT → {0}"),
            [ArenaTextKey.Flag] = W("→{0}", "→{0}"),
            [ArenaTextKey.Speed] = W("{0} 天 / 秒", "{0} days / s"),
            [ArenaTextKey.KeyPause] = W("暂停", "P"),
            [ArenaTextKey.KeySlower] = W("调慢", "["),
            [ArenaTextKey.KeyFaster] = W("调快", "]"),
            [ArenaTextKey.KeyRestart] = W("重来", "R"),
            [ArenaTextKey.LoopTitle] = W("智能体的一天", "ONE DAY · THE RL LOOP"),
            [ArenaTextKey.Observe] = W("看", "OBSERVE"),
            [ArenaTextKey.ObserveCount] = W("它只看得到 {0} 个数", "· sees {0} numbers"),
            [ArenaTextKey.SparkCaption] = W("最近 {0} 根小时收盘价（和现在比）", "last {0} hourly closes vs now"),
            [ArenaTextKey.RawNote] = W("下面是它看到的原数，多数压在 −1～1", "raw inputs"),
            [ArenaTextKey.Returns] = W("涨跌", "Returns"),
            [ArenaTextKey.Total] = W("一共", "Total"),
            [ArenaTextKey.ReturnDay] = W("1天", "1d"),
            [ArenaTextKey.ReturnWeek] = W("1周", "1w"),
            [ArenaTextKey.Return30] = W("30天", "30d"),
            [ArenaTextKey.Return90] = W("90天", "90d"),
            [ArenaTextKey.GroupPosition] = W("仓位", "Position"),
            [ArenaTextKey.GroupUnrealized] = W("浮盈", "Unrealized P&L"),
            [ArenaTextKey.GroupSinceTrade] = W("距上次买卖", "Since last trade"),
            [ArenaTextKey.GroupVolatility] = W("30 天波动", "30d volatility"),
            [ArenaTextKey.GroupPriceDrawdown] = W("离 90 天高点", "From 90d high"),
            [ArenaTextKey.GroupEpisodeDrawdown] = W("本局回撤", "Drawdown"),
            [ArenaTextKey.GroupEpisodeMaxDrawdown] = W("本局最深回撤", "Max drawdown"),
            [ArenaTextKey.GroupMacd] = W("MACD 指标", "MACD"),
            [ArenaTextKey.GroupRsi] = W("RSI 指标", "RSI"),
            [ArenaTextKey.GroupNetFlow] = W("交易所净流入", "Exchange net flow"),
            [ArenaTextKey.GroupMvrv] = W("持仓成本比", "MVRV"),
            [ArenaTextKey.Think] = W("想", "THINK"),
            [ArenaTextKey.ThinkLine] = W("PPO 训练出来的神经网络", "Neural net trained with PPO"),
            [ArenaTextKey.ThinkShape] = W("{0} 个数进去，{1} 个档位出来", "{0} numbers in, {1} choices out"),
            [ArenaTextKey.Act] = W("选", "ACT"),
            [ArenaTextKey.ActNote] = W("每天只拧一次旋钮", "· once a day"),
            [ArenaTextKey.BandNote] = W("实际仓位 {0} · 偏出蓝框，就由规则自动买卖调回去", "Actual position · outside the blue band, a rule trades it back"),
            [ArenaTextKey.Reward] = W("得分", "REWARD"),
            [ArenaTextKey.RewardToday] = W("今天 · 累计 {0}", "today · total"),
            [ArenaTextKey.RewardOwn] = W("我的涨跌", "my return"),
            [ArenaTextKey.RewardVsRival] = W("我的涨跌 − 对手的涨跌", "my return − the rival's return"),
            [ArenaTextKey.RewardRisk] = W(" − {0} × 亏损²", " − {0} × loss²"),
            [ArenaTextKey.RewardDrawdown] = W(" − {0} × 回撤加深", " − {0} × deeper drawdown"),
            [ArenaTextKey.RewardUnknown] = W("不知道训练时的设置", "training settings unknown"),
            [ArenaTextKey.LoopFooter] = W("第二天回到第 1 步，这一回合要转 {0} 圈。", "Next day, back to step 1 — {0} loops this round."),
            [ArenaTextKey.RoundBear] = W("{0} 熊市", "BEAR MARKET {0}"),
            [ArenaTextKey.RoundRecovery] = W("{0} 回暖", "RECOVERY {0}"),
            [ArenaTextKey.RoundBull] = W("{0} 牛市", "BULL MARKET {0}"),
            [ArenaTextKey.Missions] = W("任务", "MISSIONS"),
            [ArenaTextKey.MissionBear] = W("{0} 熊市 · 活下来", "Bear {0} · survive"),
            [ArenaTextKey.MissionRecovery] = W("{0} 回暖 · 只计分", "Recovery {0} · score only"),
            [ArenaTextKey.MissionBull] = W("{0} 牛市 · 赚过对手", "Bull {0} · beat the rival"),
            [ArenaTextKey.RuleDrawdown] = W("最深回撤不超过 {0}", "Max drawdown ≤ {0}"),
            [ArenaTextKey.RuleReturn] = W("收益不低于 {0}", "Return ≥ {0}"),
            [ArenaTextKey.RuleNone] = W("不设门槛", "no line"),
            [ArenaTextKey.RuleLater] = W("开局时定", "set at start"),
            [ArenaTextKey.GateHolding] = W("守住中", "HOLDING"),
            [ArenaTextKey.GateOut] = W("出局了", "OUT"),
            [ArenaTextKey.GateAbove] = W("在线上", "ABOVE"),
            [ArenaTextKey.GateBelow] = W("在线下", "BELOW"),
            [ArenaTextKey.GateCleared] = W("过关", "CLEARED"),
            [ArenaTextKey.GateFailed] = W("没过", "FAILED"),
            [ArenaTextKey.GateScoreOnly] = W("只计分", "SCORE ONLY"),
            [ArenaTextKey.GateLater] = W("未开始", "LATER"),
            [ArenaTextKey.EquityRace] = W("资产对比", "EQUITY RACE"),
            [ArenaTextKey.Ahead] = W("智能体领先", "Agent ahead"),
            [ArenaTextKey.Behind] = W("智能体落后", "Agent behind"),
            [ArenaTextKey.Start] = W("起点", "Start"),
            [ArenaTextKey.DayAxis] = W("第 {0} 天", "day {0}"),
            [ArenaTextKey.Log] = W("战况", "LOG"),
            [ArenaTextKey.LogShift] = W("换档 {0} → {1}", "Agent shifts the dial"),
            [ArenaTextKey.LogBuy] = W("规则买入 {0} · 费 {1}", "Rule buys · fee"),
            [ArenaTextKey.LogSell] = W("规则卖出 {0} · 费 {1}", "Rule sells · fee"),
            [ArenaTextKey.NoModel] = W("还没有选模型。点 Unity 菜单 {0}，选一个第三到五轮的模型（.onnx）。",
                "No model chosen yet. Use the Unity menu {0} and pick a round 3–5 model (.onnx)."),
            [ArenaTextKey.RoundOver] = W("这一回合走完了，按 R 重来", "Round over — press R to start again"),
        };

        /// <summary>
        /// 观测分组名（ObservationGroups 里的英文名）对应哪条字、放在右栏哪一块。
        /// 五档观测的每一组都要在这里，有测试查。
        /// </summary>
        static readonly Dictionary<string, (ArenaTextKey key, ArenaObservationRow row)> Groups =
            new Dictionary<string, (ArenaTextKey, ArenaObservationRow)>
            {
                ["price-window"] = (ArenaTextKey.SparkCaption, ArenaObservationRow.PriceWindow),
                ["return-1-day"] = (ArenaTextKey.ReturnDay, ArenaObservationRow.Returns),
                ["return-1-week"] = (ArenaTextKey.ReturnWeek, ArenaObservationRow.Returns),
                ["return-30-days"] = (ArenaTextKey.Return30, ArenaObservationRow.Returns),
                ["return-90-days"] = (ArenaTextKey.Return90, ArenaObservationRow.Returns),
                ["position"] = (ArenaTextKey.GroupPosition, ArenaObservationRow.Others),
                ["unrealized-return"] = (ArenaTextKey.GroupUnrealized, ArenaObservationRow.Others),
                ["steps-since-trade"] = (ArenaTextKey.GroupSinceTrade, ArenaObservationRow.Others),
                ["volatility"] = (ArenaTextKey.GroupVolatility, ArenaObservationRow.Others),
                ["price-drawdown-90-days"] = (ArenaTextKey.GroupPriceDrawdown, ArenaObservationRow.Others),
                ["episode-drawdown"] = (ArenaTextKey.GroupEpisodeDrawdown, ArenaObservationRow.Others),
                ["episode-max-drawdown"] = (ArenaTextKey.GroupEpisodeMaxDrawdown, ArenaObservationRow.Others),
                ["macd"] = (ArenaTextKey.GroupMacd, ArenaObservationRow.Others),
                ["rsi"] = (ArenaTextKey.GroupRsi, ArenaObservationRow.Others),
                ["on-chain-net-flow"] = (ArenaTextKey.GroupNetFlow, ArenaObservationRow.Others),
                ["on-chain-mvrv"] = (ArenaTextKey.GroupMvrv, ArenaObservationRow.Others),
            };

        /// <summary>三个回合在任务栏里的标题，按 ArenaRounds.All 的顺序（熊市、回暖、牛市）。</summary>
        static readonly ArenaTextKey[] MissionTitles = { ArenaTextKey.MissionBear, ArenaTextKey.MissionRecovery, ArenaTextKey.MissionBull };

        /// <summary>三个回合在顶栏回合牌上的名字，顺序同上。</summary>
        static readonly ArenaTextKey[] RoundTitles = { ArenaTextKey.RoundBear, ArenaTextKey.RoundRecovery, ArenaTextKey.RoundBull };

        /// <summary>表里所有的键，测试用来查每一条都有中英两份。</summary>
        public static IEnumerable<ArenaTextKey> Keys => Table.Keys;

        /// <summary>
        /// 这个函数取一条字。
        /// 出错：表里没有这一条时抛 KeyNotFoundException（加了键忘了加字，测试会先抓到）。
        /// </summary>
        public static ArenaWords Get(ArenaTextKey key) => Table[key];

        /// <summary>这个函数取一条带 {0}、{1}… 的字，填好数。</summary>
        public static ArenaWords Get(ArenaTextKey key, params object[] values) => Table[key].Format(values);

        /// <summary>
        /// 这个函数回答一个观测分组用哪条字、放在右栏哪一块。
        /// 出错：分组名不在表里时抛 KeyNotFoundException，写明名字。
        /// </summary>
        public static (ArenaTextKey key, ArenaObservationRow row) Group(string groupName)
        {
            if (Groups.TryGetValue(groupName, out var entry)) return entry;
            throw new KeyNotFoundException($"the observation group '{groupName}' has no label in ArenaText");
        }

        /// <summary>
        /// 这个函数回答一个回合在顶栏回合牌上的名字，<paramref name="period"/> 是这一段的年月（例如 2022）。
        /// 出错：回合不在名单里时抛 ArgumentException。
        /// </summary>
        public static ArenaWords RoundTitle(ArenaRound round, string period) => Get(RoundTitles[IndexOf(round)], period);

        /// <summary>这个函数回答一个回合在任务栏里的那一行标题；出错同上。</summary>
        public static ArenaWords MissionTitle(ArenaRound round, string period) => Get(MissionTitles[IndexOf(round)], period);

        /// <summary>这个函数回答文字表给几个回合写了名字，测试拿它和回合名单比。
        /// 两张表一样长才算。</summary>
        public static int RoundTitleCount => Math.Min(RoundTitles.Length, MissionTitles.Length);

        /// <summary>这个函数回答回合在名单里排第几；不在名单里抛 ArgumentException。</summary>
        static int IndexOf(ArenaRound round)
        {
            for (int i = 0; i < ArenaRounds.All.Count; i++)
                if (ReferenceEquals(ArenaRounds.All[i], round)) return i;
            throw new ArgumentException($"{round} is not an arena round", nameof(round));
        }

        /// <summary>这个函数造一条字。</summary>
        static ArenaWords W(string zh, string en) => new ArenaWords(zh, en);
    }
}
