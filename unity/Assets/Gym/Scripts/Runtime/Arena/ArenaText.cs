// 这个文件是新观战画面的文字表：画面上每一条字都在这里。
// 每条有中文、英文，有的另有一份只给英文画面用的写法。
// 它不管字放在哪、多大（ArenaView），也不管数怎么写成字（ArenaFormat）。
// 一条决定：加一条字就是在表里加一行（2026-12-03 定，W28 64A、67B）。
// 一条决定：默认只显示英文，菜单里可切回中英同时显示。
// 2026-12-09 产品负责人定：答辩老师不懂中文。现在用哪种语言问 ArenaLanguage。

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
        Think, ThinkLine,
        Act, ActNote, BandNote,
        Reward, RewardToday, RewardOwn, RewardVsRival, RewardRisk, RewardDrawdown, RewardUnknown, LoopFooter,
        RoundBear, RoundRecovery, RoundBull, Missions, MissionBear, MissionRecovery, MissionBull,
        RuleDrawdown, RuleReturn, RuleNone, RuleLater,
        GateHolding, GateOut, GateAbove, GateBelow, GateCleared, GateFailed, GateScoreOnly, GateLater,
        EquityRace, Ahead, Behind, Start, DayAxis,
        Log, LogShift, LogBuy, LogSell, MonthTick, Overtake,
        NoModel,
        RoundKindBear, RoundKindRecovery, RoundKindBull, PriceFell, PriceRose, RivalTitle,
        FactTraining, FactSteps, FactSees, FactNumbers, FactPicksOnce, FactPosition, FactPicks, FactNothing, FactAlwaysHalf,
        Mission, MissionSurvive, MissionKeepUp, MissionScoreOnly, MissionLineNote, MissionNoLineNote,
        KeySpace, KeyBegin, KeyNextRound, KeyFinalScore, KeyReplay,
        ResultTag, ModelTag, SourceNote, StampOut, MarginAbove, MarginBelow, ReturnAbove, ReturnBelow, ScoreOnlyNote,
        AfterDays, RowEquity, RowReturn, RowMaxDrawdown, RowShifts, RowTrades, RowFees, RowScore,
        SayAhead, SayBehind, SayOut, RivalSaysHigher, RivalSaysYours,
        ChipDrawdown, ChipReturn, NotPlayed,
        FinalTag, FinalTitle, Win, Tie, ColumnRound, ColumnGate, ColumnReturn, ColumnMaxDrawdown, ColumnScore, TotalRow, TotalNote,
        FinalSayAhead, FinalSayBehind, FinalSayTie, RivalSlept, RivalSleptWon, RivalTie, RoundsMissing,
        PlayerName, PlayerShort, AgentShort, PlayOutNote, PlayStageSubtitle, PlayLanesCaption, PlayLanesCaptionNoAgent, PlayerShift,
        PlayTwoSides, YourMove, LevelLight, LevelHalf, LevelHeavy, PlayBandNote, WhoHolds, SameInfo, SameInfoNoAgent, Standings, PlayPace, PlayPaceFast,
        PlayCountdown, PlayRank, PlayRankTied, LogPlayerShift, LogAgentShift, FinalStandings, RowFinalEquity, KeyPlayAgain, PlayNoModel,
    }

    /// <summary>一条字的中文、英文，和只给英文画面用的写法。</summary>
    public readonly struct ArenaWords
    {
        // 这个字段是英文画面专用的写法；null 表示直接用 En。
        readonly string solo;

        /// <summary>
        /// 这个构造函数记下一条字。<paramref name="solo"/> 只在英文画面用：
        /// 中英画面里的英文小字常是缩写（例如 DD），单独出现时要写全。
        /// </summary>
        public ArenaWords(string zh, string en, string solo = null)
        {
            Zh = zh;
            En = en;
            this.solo = solo;
        }

        /// <summary>中文，中英画面里是大字。</summary>
        public string Zh { get; }
        /// <summary>英文，中英画面里是小字。</summary>
        public string En { get; }
        /// <summary>英文画面里这一条整句的写法：有专用写法用它，没有就用 En。</summary>
        public string Solo => solo ?? En;

        /// <summary>主字：放在原来中文大字的位置；中英画面给 Zh，英文画面给 Solo。</summary>
        public string Main => ArenaLanguage.EnglishOnly ? Solo : Zh;
        /// <summary>副字：放在原来英文小字的位置；中英画面给 En，英文画面给空串。</summary>
        public string Sub => ArenaLanguage.EnglishOnly ? "" : En;

        /// <summary>
        /// 这个函数把主字和副字拼成一段，中间放 <paramref name="separator"/>。
        /// 举例：中英画面「回撤 DD」，英文画面只有「Drawdown」，不留多余的分隔。
        /// </summary>
        public string Join(string separator) => ArenaLanguage.EnglishOnly ? Solo : Zh + separator + En;

        /// <summary>这个函数同上，但中英画面里英文在前，例如「MISSION · 这一回合的任务」。</summary>
        public string JoinEnFirst(string separator) => ArenaLanguage.EnglishOnly ? Solo : En + separator + Zh;

        /// <summary>
        /// 这个函数把两条字接成一条，三种写法各自接，中间放 <paramref name="separator"/>。
        /// 举例：「回撤 ≤ 20%」接「没过」得「回撤 ≤ 20% · 没过」，英文画面得「Drawdown ≤ 20% · Failed」。
        /// </summary>
        public static ArenaWords Concat(ArenaWords first, string separator, ArenaWords second) =>
            new ArenaWords(first.Zh + separator + second.Zh, first.En + separator + second.En, first.Solo + separator + second.Solo);

        /// <summary>这个函数把三种写法里的 {0}、{1}… 换成 <paramref name="values"/>，数字不分语言。</summary>
        public ArenaWords Format(params object[] values) =>
            new ArenaWords(string.Format(CultureInfo.InvariantCulture, Zh, values), string.Format(CultureInfo.InvariantCulture, En, values),
                solo == null ? null : string.Format(CultureInfo.InvariantCulture, solo, values));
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
            [ArenaTextKey.AgentName] = W("智能体", "AGENT · PPO", "Agent (PPO)"),
            [ArenaTextKey.RivalName] = W("永远 {0}", "ALWAYS {0} · RULE", "Always {0}"),
            [ArenaTextKey.Drawdown] = W("回撤", "DD", "Drawdown"),
            [ArenaTextKey.MaxDrawdown] = W("最深", "MAX", "Max drawdown"),
            [ArenaTextKey.OutLine] = W("出局线", "OUT", "Knock-out line"),
            [ArenaTextKey.RoundOf] = W("第 {0} / {1} 回合", "ROUND {0} / {1}"),
            [ArenaTextKey.DayOf] = W("第 {0} / {1} 天", "DAY {0}", "Day {0} / {1}"),
            [ArenaTextKey.ModelBadge] = W("真模型 {0}", "real model, real candles", "Real model {0} · real candles"),
            [ArenaTextKey.StageSubtitle] = W("一根柱子 = 一天 = 智能体做一次决定", "One pillar = one day = one decision by the agent"),
            [ArenaTextKey.LanesCaption] = W("地上三条道 = 它只能选的三档仓位。蓝色是它走过的道，橙线是对手，一直在中间。",
                "Three lanes = the only three positions it can pick. Blue: the agent's path. Orange: the rival, always in the middle."),
            [ArenaTextKey.Future] = W("未来 · 它看不见", "FUTURE · UNSEEN"),
            [ArenaTextKey.Shift] = W("换档", "SHIFT → {0}"),
            [ArenaTextKey.Flag] = W("→{0}", "→{0}"),
            [ArenaTextKey.Speed] = W("{0} 天 / 秒", "{0} days / s"),
            [ArenaTextKey.KeyPause] = W("暂停", "P", "P Pause"),
            [ArenaTextKey.KeySlower] = W("调慢", "[", "[ Slower"),
            [ArenaTextKey.KeyFaster] = W("调快", "]", "] Faster"),
            [ArenaTextKey.KeyRestart] = W("重来", "R", "R Restart"),
            [ArenaTextKey.LoopTitle] = W("智能体的一天", "ONE DAY · THE RL LOOP", "The agent's day · RL loop"),
            [ArenaTextKey.Observe] = W("看", "OBSERVE"),
            [ArenaTextKey.ObserveCount] = W("它只看得到 {0} 个数", "· sees {0} numbers", "Sees {0} numbers"),
            [ArenaTextKey.SparkCaption] = W("最近 {0} 根小时收盘价（和现在比）", "last {0} hourly closes vs now", "Last {0} hourly closes (vs now)"),
            [ArenaTextKey.RawNote] = W("下面是它看到的原数，多数压在 −1～1", "raw inputs", "Raw inputs below, mostly between −1 and 1"),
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
            [ArenaTextKey.Act] = W("选", "ACT"),
            [ArenaTextKey.ActNote] = W("每天只拧一次旋钮", "· once a day", "Once a day"),
            [ArenaTextKey.BandNote] = W("实际仓位 {0} · 偏出蓝框，就由规则自动买卖调回去", "Actual position · outside the blue band, a rule trades it back", "Position {0} · a rule trades it back into the blue band"),
            [ArenaTextKey.Reward] = W("得分", "REWARD"),
            [ArenaTextKey.RewardToday] = W("今天 · 累计 {0}", "today · total", "Today · total {0}"),
            [ArenaTextKey.RewardOwn] = W("我的涨跌", "my return"),
            [ArenaTextKey.RewardVsRival] = W("我的涨跌 − 对手的涨跌", "my return − the rival's return"),
            [ArenaTextKey.RewardRisk] = W(" − {0} × 亏损²", " − {0} × loss²"),
            [ArenaTextKey.RewardDrawdown] = W(" − {0} × 回撤加深", " − {0} × deeper drawdown"),
            [ArenaTextKey.RewardUnknown] = W("不知道训练时的设置", "training settings unknown"),
            [ArenaTextKey.LoopFooter] = W("第二天回到第 1 步，这一回合要转 {0} 圈。", "Next day, back to step 1 — {0} loops this round."),
            [ArenaTextKey.RoundBear] = W("{0} 熊市", "BEAR MARKET {0}", "Bear market {0}"),
            [ArenaTextKey.RoundRecovery] = W("{0} 回暖", "RECOVERY {0}", "Recovery {0}"),
            [ArenaTextKey.RoundBull] = W("{0} 牛市", "BULL MARKET {0}", "Bull market {0}"),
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
            [ArenaTextKey.LogShift] = W("换档 {0} → {1}", "Agent shifts the dial", "Agent shifts {0} → {1}"),
            [ArenaTextKey.LogBuy] = W("规则买入 {0} · 费 {1}", "Rule buys · fee", "Rule buys {0} · fee {1}"),
            [ArenaTextKey.LogSell] = W("规则卖出 {0} · 费 {1}", "Rule sells · fee", "Rule sells {0} · fee {1}"),
            [ArenaTextKey.MonthTick] = W("{0}月", "{1}"),
            [ArenaTextKey.Overtake] = W("反超", "OVERTAKE"),
            [ArenaTextKey.NoModel] = W("还没有选模型。点 Unity 菜单 {0}，选一个第三到五轮的模型（.onnx）。",
                "No model chosen yet. Use the Unity menu {0} and pick a round 3–5 model (.onnx)."),

            // ---- 开场
            [ArenaTextKey.RoundKindBear] = W("熊市", "Bear market"),
            [ArenaTextKey.RoundKindRecovery] = W("回暖", "Recovery"),
            [ArenaTextKey.RoundKindBull] = W("牛市", "Bull market"),
            [ArenaTextKey.PriceFell] = W("{0} 天 · {1} 从 {2} 跌到 {3}", "{0} days · {1} falls from {2} to {3}"),
            [ArenaTextKey.PriceRose] = W("{0} 天 · {1} 从 {2} 涨到 {3}", "{0} days · {1} rises from {2} to {3}"),
            [ArenaTextKey.RivalTitle] = W("永远 {0}", "ALWAYS {0}", "Always {0}"),
            [ArenaTextKey.FactTraining] = W("训练", "Training"),
            [ArenaTextKey.FactSteps] = W("{0} 步", "steps", "{0} steps"),
            [ArenaTextKey.FactSees] = W("每天看", "Sees each day"),
            [ArenaTextKey.FactNumbers] = W("{0} 个数", "numbers", "{0} numbers"),
            [ArenaTextKey.FactPicksOnce] = W("每天选一次", "Picks once a day"),
            [ArenaTextKey.FactPosition] = W("{0}", "position", "{0}"),
            [ArenaTextKey.FactPicks] = W("每天选", "Picks"),
            [ArenaTextKey.FactNothing] = W("什么都不看", "nothing", "Nothing"),
            [ArenaTextKey.FactAlwaysHalf] = W("永远拿一半", "always half", "Always half"),
            [ArenaTextKey.Mission] = W("这一回合的任务", "MISSION"),
            [ArenaTextKey.MissionSurvive] = W("活下来：最深回撤不超过 {0}", "Survive: keep the max drawdown under {0}"),
            [ArenaTextKey.MissionKeepUp] = W("跟上：收益不低于 {0}", "Keep up: make a return of at least {0}"),
            [ArenaTextKey.MissionScoreOnly] = W("只计分：这一回合不设门槛", "Score only: no line this round"),
            [ArenaTextKey.MissionLineNote] = W("这条线是对手自己这一回合的成绩。", "The line is the rival's own result this round."),
            [ArenaTextKey.MissionNoLineNote] = W("这一回合两边只比回合得分。", "This round only the round scores are compared."),
            [ArenaTextKey.KeySpace] = W("空格", "SPACE"),
            [ArenaTextKey.KeyBegin] = W("开始", "Start"),
            [ArenaTextKey.KeyNextRound] = W("下一回合", "Next round"),
            [ArenaTextKey.KeyFinalScore] = W("看总分", "Final score"),
            [ArenaTextKey.KeyReplay] = W("再来一遍", "Replay"),

            // ---- 回合结算
            [ArenaTextKey.ResultTag] = W("结算", "RESULT"),
            [ArenaTextKey.ModelTag] = W("模型", "MODEL", "Model"),
            [ArenaTextKey.SourceNote] = W("这一页的数由观战底座算出，和评估用同一段代码", "Computed with the same code as the evaluation"),
            [ArenaTextKey.StampOut] = W("出局", "KNOCKED OUT"),
            [ArenaTextKey.MarginAbove] = W("最深只掉到 {0}，离出局线还有 {1} 个点。", "Worst point {0}, {1} points above the knock-out line."),
            [ArenaTextKey.MarginBelow] = W("最深掉到 {0}，比出局线深了 {1} 个点。", "Worst point {0}, {1} points below the knock-out line."),
            [ArenaTextKey.ReturnAbove] = W("收益 {0}，比收益线高 {1} 个点。", "Return {0}, {1} points above the line."),
            [ArenaTextKey.ReturnBelow] = W("收益 {0}，比收益线低 {1} 个点。", "Return {0}, {1} points below the line."),
            [ArenaTextKey.ScoreOnlyNote] = W("最深回撤 {0}，这一回合只计分。", "Max drawdown {0}; this round is score only."),
            [ArenaTextKey.AfterDays] = W("{0} 天下来", "AFTER {0} DAYS"),
            [ArenaTextKey.RowEquity] = W("年底资产", "Final equity"),
            [ArenaTextKey.RowReturn] = W("收益", "Return"),
            [ArenaTextKey.RowMaxDrawdown] = W("最深回撤", "Max drawdown"),
            [ArenaTextKey.RowShifts] = W("换档次数", "Dial changes"),
            [ArenaTextKey.RowTrades] = W("规则替它买卖的笔数", "Trades made by the rule"),
            [ArenaTextKey.RowFees] = W("手续费", "Fees paid"),
            [ArenaTextKey.RowScore] = W("这一回合得分 = 收益 ÷ 回撤", "Round score = return ÷ drawdown"),
            [ArenaTextKey.SayAhead] = W("「这一回合我比你多 {0}。」", "\"I finished {0} ahead this round.\""),
            [ArenaTextKey.SayBehind] = W("「这一回合我比你少 {0}。」", "\"I finished {0} behind this round.\""),
            [ArenaTextKey.SayOut] = W("「我换了 {0} 次档，还是掉过了线。」", "\"I shifted {0} times and still fell past the line.\""),
            [ArenaTextKey.RivalSaysHigher] = W("「我一次档都没换，得分还比你高。」", "\"Never touched the dial. Still scored higher.\""),
            [ArenaTextKey.RivalSaysYours] = W("「我一次档都没换。这一回合算你的。」", "\"Never touched the dial. This round is yours.\""),
            [ArenaTextKey.ChipDrawdown] = W("回撤 ≤ {0}", "drawdown", "Drawdown ≤ {0}"),
            [ArenaTextKey.ChipReturn] = W("收益 ≥ {0}", "return", "Return ≥ {0}"),
            [ArenaTextKey.NotPlayed] = W("没走", "not played", "Not played"),

            // ---- 三回合总分
            [ArenaTextKey.FinalTag] = W("三回合打完", "FINAL SCORE", "ALL THREE ROUNDS DONE"),
            [ArenaTextKey.FinalTitle] = W("总分", "TOTAL · MEAN OF THREE ROUNDS", "Total score"),
            [ArenaTextKey.Win] = W("赢", "WIN"),
            [ArenaTextKey.Tie] = W("平", "TIE"),
            [ArenaTextKey.ColumnRound] = W("回合", "ROUND"),
            [ArenaTextKey.ColumnGate] = W("门槛", "GATE"),
            [ArenaTextKey.ColumnReturn] = W("收益", "Return"),
            [ArenaTextKey.ColumnMaxDrawdown] = W("最深回撤", "Max DD", "Max drawdown"),
            [ArenaTextKey.ColumnScore] = W("得分", "Score"),
            [ArenaTextKey.TotalRow] = W("总分", "Total"),
            [ArenaTextKey.TotalNote] = W("三回合得分的平均", "mean of the three scores", "Mean of the three round scores"),
            [ArenaTextKey.FinalSayAhead] = W("「平均下来，我多 {0} 分。」", "\"On average, I'm {0} ahead.\""),
            [ArenaTextKey.FinalSayBehind] = W("「平均下来，我少 {0} 分。」", "\"On average, I'm {0} behind.\""),
            [ArenaTextKey.FinalSayTie] = W("「打平了。」", "\"It's a tie.\""),
            [ArenaTextKey.RivalSlept] = W("「我三个回合都在睡觉。」", "\"I slept through all three rounds.\""),
            [ArenaTextKey.RivalSleptWon] = W("「我三个回合都在睡觉，还是赢了。」", "\"I slept through all three rounds. Still won.\""),
            [ArenaTextKey.RivalTie] = W("「打平也行。」", "\"A tie works for me.\""),
            [ArenaTextKey.RoundsMissing] = W("还有回合没走：总分要三个回合都走完才算。", "Some rounds were not played; the total needs all three."),

            // ---- 试玩（取自设计稿 WarmPlay；设计稿没写到的几句照同一套补）
            [ArenaTextKey.PlayerName] = W("你", "YOU · KEYS 1 2 3", "You (keys 1 2 3)"),
            [ArenaTextKey.PlayerShort] = W("你", "YOU"),
            [ArenaTextKey.AgentShort] = W("智能体", "AGENT"),
            [ArenaTextKey.PlayOutNote] = W("红虚线 = 出局线", "OUT", "Red dashes = knock-out line"),
            [ArenaTextKey.PlayStageSubtitle] = W("一根柱子 = 一天，时间自己往前走，你随时可以换档", "One pillar = one day. Time keeps moving; shift whenever you like"),
            [ArenaTextKey.PlayLanesCaption] = W("粉色是你走过的道，蓝色细条是智能体，橙线是对手，一直在中间。",
                "Pink: your path. Blue strip: the agent. Orange line: the rival, always in the middle."),
            [ArenaTextKey.PlayLanesCaptionNoAgent] = W("粉色是你走过的道，橙线是对手，一直在中间。",
                "Pink: your path. Orange line: the rival, always in the middle."),
            [ArenaTextKey.PlayerShift] = W("你", "YOU → {0}"),
            [ArenaTextKey.PlayTwoSides] = W("没选模型 · 只有你和对手", "no model · just you and the rival", "No model · just you and the rival"),
            [ArenaTextKey.YourMove] = W("轮到你了", "YOUR MOVE"),
            [ArenaTextKey.LevelLight] = W("少拿", "light", "Light"),
            [ArenaTextKey.LevelHalf] = W("一半", "half", "Half"),
            [ArenaTextKey.LevelHeavy] = W("多拿", "heavy", "Heavy"),
            [ArenaTextKey.PlayBandNote] = W("按 1 2 3 选仓位，实际仓位 {0}，偏出粉框由规则买卖。",
                "Press 1, 2, 3 to pick a position. Outside the pink band, a rule trades it back.", "Keys 1 2 3 pick a position. Now {0}. Outside the pink band, a rule trades it back."),
            [ArenaTextKey.WhoHolds] = W("这一刻谁拿多少", "WHO HOLDS WHAT"),
            [ArenaTextKey.SameInfo] = W("你看到的和智能体一样", "SAME INFO AS THE AGENT", "Same info as the agent"),
            [ArenaTextKey.SameInfoNoAgent] = W("你看到的行情数", "THE MARKET NUMBERS YOU SEE", "The market numbers you see"),
            [ArenaTextKey.Standings] = W("现在的名次", "STANDINGS"),
            [ArenaTextKey.PlayPace] = W("一个回合 {0} 天，按现在的速度大约 {1} 分钟走完。", "One round is {0} days — about {1} minutes at this speed."),
            [ArenaTextKey.PlayPaceFast] = W("一个回合 {0} 天，按现在的速度不到 1 分钟走完。", "One round is {0} days — under a minute at this speed."),
            [ArenaTextKey.PlayCountdown] = W("先按 1 2 3 选好开局的档", "Pick your opening position with 1 2 3"),
            [ArenaTextKey.PlayRank] = W("你现在排第 {0}", "You are {1}"),
            [ArenaTextKey.PlayRankTied] = W("你现在并列第 {0}", "You are tied {1}"),
            [ArenaTextKey.LogPlayerShift] = W("你换档 {0} → {1}", "You shift the dial", "You shift {0} → {1}"),
            [ArenaTextKey.LogAgentShift] = W("智能体换档 {0} → {1}", "The agent shifts the dial", "Agent shifts {0} → {1}"),
            [ArenaTextKey.FinalStandings] = W("名次", "STANDINGS"),
            [ArenaTextKey.RowFinalEquity] = W("年底资产", "final equity", "Final equity"),
            [ArenaTextKey.KeyPlayAgain] = W("再玩一次", "Play again"),
            [ArenaTextKey.PlayNoModel] = W("这一局没有选模型", "no model this time", "No model this time"),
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

        /// <summary>三个回合是什么行情（熊市、回暖、牛市），开场、结算、总分用，顺序同上。</summary>
        static readonly ArenaTextKey[] RoundKinds = { ArenaTextKey.RoundKindBear, ArenaTextKey.RoundKindRecovery, ArenaTextKey.RoundKindBull };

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

        /// <summary>这个函数回答一个回合是什么行情，例如熊市 Bear market；出错同上。</summary>
        public static ArenaWords RoundKind(ArenaRound round) => Get(RoundKinds[IndexOf(round)]);

        /// <summary>这个函数回答文字表给几个回合写了名字，测试拿它和回合名单比。
        /// 几张表一样长才算。</summary>
        public static int RoundTitleCount => Math.Min(RoundKinds.Length, Math.Min(RoundTitles.Length, MissionTitles.Length));

        /// <summary>这个函数回答回合在名单里排第几；不在名单里抛 ArgumentException。</summary>
        static int IndexOf(ArenaRound round)
        {
            for (int i = 0; i < ArenaRounds.All.Count; i++)
                if (ReferenceEquals(ArenaRounds.All[i], round)) return i;
            throw new ArgumentException($"{round} is not an arena round", nameof(round));
        }

        /// <summary>这个函数造一条字；<paramref name="solo"/> 是英文画面专用的写法，没有就不填。</summary>
        static ArenaWords W(string zh, string en, string solo = null) => new ArenaWords(zh, en, solo);
    }
}
