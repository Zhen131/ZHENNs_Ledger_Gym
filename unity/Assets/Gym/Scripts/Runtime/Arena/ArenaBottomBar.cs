// 这个文件管新观战画面的底栏，分三块。
// 任务：三个回合和门槛、现在的状态。资产对比：两条曲线到今天。
// 战况：最近几条换档和买卖。
// 它不算数：门槛、到今天的判定、两边资产、换档和成交都取自观战底座。
// 这里只写成字、画成线。
// 一条决定：没在走的那两个回合也写门槛的数，取自开场前先跑好的对手；走完的回合写判定。
// 领先和落后互换的那天，资产对比闪一下、冒出「反超」。
// 2026-12-03 定（W28 67C 派活会话裁决第 2 条；动效是 68B 第 6 条）。

using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Arena;
using Gym.Core.Env;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是底栏：建一次，每天按底座的数重写。</summary>
    public sealed class ArenaBottomBar
    {
        readonly ArenaUi ui;
        readonly VisualElement missions, race, log;
        readonly Label lead, start;
        readonly VisualElement chart;
        readonly List<Label> logDates = new List<Label>(), logZh = new List<Label>(), logEn = new List<Label>();
        readonly List<ArenaWords> logShown = new List<ArenaWords>();
        readonly List<(List<Vector2> points, Color color, float width)> raceLines = new List<(List<Vector2>, Color, float)>();
        readonly List<Label> months = new List<Label>();
        readonly VisualElement flash;
        readonly Label overtake;
        readonly ArenaTween overtaking = new ArenaTween(ArenaMotion.OvertakeSeconds);
        Label gateNow, gateState;
        float nowX, startY;

        /// <summary>这个构造函数把底栏建在 <paramref name="root"/> 上。</summary>
        public ArenaBottomBar(VisualElement root, ArenaUi ui)
        {
            this.ui = ui;
            Rect r = ArenaLayout.BottomBar;
            VisualElement bar = ui.Box(root, r.x, r.y, r.width, r.height, ArenaPalette.Background, "bottom-bar");
            ui.Box(bar, 0, 0, r.width, 2, ArenaPalette.Ink);
            float top = ArenaLayout.BottomCardTop, height = r.height - top - ArenaLayout.BottomCardGapBelow;
            Vector2 m = ArenaLayout.MissionsCard, q = ArenaLayout.RaceCard, l = ArenaLayout.LogCard;
            missions = ui.Card(bar, m.x, top, m.y, height, ArenaPalette.Panel, ArenaLayout.SmallShadow, "missions");
            race = ui.Card(bar, q.x, top, q.y, height, ArenaPalette.Panel, ArenaLayout.SmallShadow, "race");
            log = ui.Card(bar, l.x, top, l.y, height, ArenaPalette.Panel, ArenaLayout.SmallShadow, "log");
            Legend(missions, ArenaText.Get(ArenaTextKey.Missions));
            Legend(race, ArenaText.Get(ArenaTextKey.EquityRace));
            Legend(log, ArenaText.Get(ArenaTextKey.Log));

            lead = ui.Text(race, 12, 14, "", 14, ArenaPalette.AgentText, ArenaFontKind.SemiBold, "lead", -1, TextAnchor.UpperLeft, true);
            start = ui.Text(race, 12, 16, "", 12, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "start", 392, TextAnchor.UpperRight);
            chart = ui.Box(race, 12, 36, ArenaLayout.RaceChart.x, ArenaLayout.RaceChart.y, null, "race-chart");
            chart.generateVisualContent += DrawRace;
            for (int i = 0; i < ArenaLayout.MonthTicks; i++)
                months.Add(ui.Text(race, 0, 36 + ArenaLayout.RaceChart.y + 4, "", 11, ArenaPalette.InkSoft, ArenaFontKind.Mono, $"race-month-{i}", 60,
                    TextAnchor.UpperCenter));
            flash = ui.Box(race, 0, 0, q.y, height, ArenaPalette.Sun, "race-flash");
            flash.style.opacity = 0;
            overtake = ui.Text(race, 0, 0, "", 22, ArenaPalette.AgentText, ArenaFontKind.Bold, "race-overtake", q.y, TextAnchor.MiddleCenter, true);
            overtake.style.height = height;
            overtake.style.opacity = 0;

            for (int i = 0; i < ArenaLayout.LogEntries; i++)
            {
                float y = 14 + i * 35;
                logDates.Add(ui.Text(log, 12, y, "", 12, ArenaPalette.InkFaint, ArenaFontKind.Mono, $"log-date-{i}"));
                logZh.Add(ui.Text(log, 56, y, "", 13, ArenaPalette.Ink, ArenaFontKind.SemiBold, $"log-{i}", -1, TextAnchor.UpperLeft, true));
                logEn.Add(ui.Text(log, 56, y + 17, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, $"log-en-{i}"));
            }
        }

        /// <summary>战况里正在列的那几条（从旧到新）。测试用。</summary>
        public IReadOnlyList<ArenaWords> LogShown => logShown;

        /// <summary>「反超」那个动效（测试读它的进度）。</summary>
        public ArenaTween Overtaking => overtaking;

        /// <summary>这个函数按这一场重建任务栏的三行；没有预跑时另两个回合只写门槛种类。</summary>
        public void ShowSession(ArenaSession session) => ShowSession(session, null);

        /// <summary>
        /// 这个函数按这一场重建任务栏的三行。
        /// 另两个回合的门槛取自 <paramref name="match"/> 里预跑的对手，走完的回合写判定。
        /// </summary>
        public void ShowSession(ArenaSession session, ArenaMatch match)
        {
            missions.Clear();
            Legend(missions, ArenaText.Get(ArenaTextKey.Missions));
            float y = 14;
            foreach (ArenaRound round in ArenaRounds.All)
            {
                bool now = round == session.Round;
                float h = now ? 74 : 38;
                VisualElement row = ui.Box(missions, 8, y, 380, h, now ? ArenaPalette.MissionNow : (Color?)null, $"mission-{round.Order}");
                if (now) ArenaUi.Border(row, 1.5f, ArenaPalette.Ink);
                VisualElement tag = ui.Box(row, 6, now ? 24 : 9, 26, 18, now ? ArenaPalette.Ink : (Color?)null);
                if (!now) ArenaUi.Border(tag, 1.5f, ArenaPalette.Ink);
                ui.Text(tag, 0, 1, $"R{round.Order + 1}", 12, now ? ArenaPalette.Background : ArenaPalette.Ink, ArenaFontKind.Mono, null, 26 - (now ? 0 : 3),
                    TextAnchor.UpperCenter, true);
                ArenaWords title = ArenaText.MissionTitle(round, session.Period(round));
                ui.Text(row, 40, 3, title.Main, now ? 15 : 12, now ? ArenaPalette.Ink : ArenaPalette.InkSoft, ArenaFontKind.Bold, null, -1, TextAnchor.UpperLeft, now);
                ui.Text(row, 40, now ? 22 : 20, title.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
                if (now)
                {
                    RuleZh = ui.Text(row, 40, 37, "", 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "mission-rule");
                    RuleEn = ui.Text(row, 40, 55, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, "mission-rule-en");
                    gateNow = ui.Text(row, 200, 18, "", 18, ArenaPalette.UpText, ArenaFontKind.Mono, "gate-now", 170, TextAnchor.UpperRight, true);
                    gateState = ui.Text(row, 200, 42, "", 12, ArenaPalette.UpText, ArenaFontKind.SemiBold, "gate-state", 170, TextAnchor.UpperRight, true);
                }
                else
                {
                    ArenaRoundReport done = match?.Report(round.Order);
                    ArenaWords rule = match == null || !match.Previewed ? RuleOf(round.Threshold, null)
                        : ArenaPages.GateShort(round.Threshold, match.Threshold(round.Order));
                    ArenaWords state = done != null ? ArenaPages.VerdictWords(done.Score.Verdict) : ArenaText.Get(ArenaTextKey.GateLater);
                    Color color = done != null ? ArenaPages.VerdictColor(done.Score.Verdict) : ArenaPalette.InkSoft;
                    ArenaWords ruleState = ArenaWords.Concat(rule, " · ", state);
                    ui.Text(row, 230, 3, ruleState.Main, 11, color, ArenaFontKind.SemiBold, $"mission-{round.Order}-state", 144, TextAnchor.UpperRight);
                    ui.Text(row, 230, 20, ruleState.Sub, 10, ArenaPalette.InkFaint, ArenaFontKind.Medium, null, 144, TextAnchor.UpperRight);
                }
                y += h + 4;
            }
        }

        Label RuleZh { get; set; }
        Label RuleEn { get; set; }

        /// <summary>这个函数按这一帧重写底栏，不播动效。</summary>
        public void Show(ArenaFrame frame) => Show(frame, false);

        /// <summary>这个函数按这一帧重写底栏；<paramref name="jump"/> 为 true 且这一天反超了时，资产对比闪一下。</summary>
        public void Show(ArenaFrame frame, bool jump)
        {
            ShowMission(frame);
            ShowRace(frame, new[]
            {
                new RaceLine(frame.Days, d => d.Opponent, ArenaPalette.Rival, ArenaLayout.RaceLineWidth),
                new RaceLine(frame.Days, d => d.Agent, ArenaPalette.Agent, ArenaLayout.RaceLineWidth),
            });
            ShowLead(frame);
            ShowLog(frame);
            ArenaDay day = frame.Day;
            if (jump && day != null && day.Overtook)
            {
                ArenaWords words = ArenaText.Get(ArenaTextKey.Overtake);
                overtake.text = words.Join(" ");
                overtake.style.color = day.AgentAhead ? ArenaPalette.AgentText : ArenaPalette.RivalText;
                overtaking.Start();
            }
            else if (!jump) overtaking.Finish();
            PaintOvertake();
        }

        /// <summary>这个函数把「反超」往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds)
        {
            overtaking.Tick(seconds);
            PaintOvertake();
        }

        /// <summary>这个函数让「反超」马上播完。</summary>
        public void FinishMotion() => Tick(float.MaxValue);

        /// <summary>这个函数按进度画闪光和那几个字：黄底一闪就淡掉，字往上飘着淡掉。</summary>
        void PaintOvertake()
        {
            float t = overtaking.Progress;
            bool on = overtaking.Running;
            flash.style.opacity = on ? 0.45f * (1 - t) : 0;
            overtake.style.opacity = on ? Mathf.Clamp01(2 * (1 - t)) : 0;
            overtake.style.translate = new Translate(0, -ArenaMotion.OvertakeRise * t);
        }

        void ShowMission(ArenaFrame frame)
        {
            ArenaRound round = frame.Session.Round;
            ArenaWords rule = RuleOf(round.Threshold, frame.Feed?.ThresholdValue);
            RuleZh.text = rule.Main;
            RuleEn.text = rule.Sub;
            ArenaDay day = frame.Day;
            if (day == null)
            {
                gateNow.text = ArenaTopBar.Blank;
                gateState.text = "";
                return;
            }
            gateNow.text = round.Threshold == ArenaThresholdKind.Return ? ArenaFormat.SignedPercent(day.Agent.Return, 2)
                : ArenaFormat.Drawdown(day.Agent.MaxDrawdown, 2);
            ArenaWords state = GateState(round.Threshold, day.VerdictSoFar, frame.Status.Finished);
            gateState.text = state.Join(" ");
            Color color = day.VerdictSoFar == ArenaVerdict.Fail ? ArenaPalette.DownText : ArenaPalette.UpText;
            gateNow.style.color = color;
            gateState.style.color = color;
        }

        /// <summary>
        /// 这个函数回答任务栏里「现在的状态」那几个字。
        /// 它只看底座给的到今天为止的判定，不自己比。
        /// 举例：熊市、判没过 → 答「出局了 OUT」；牛市、判过、走完了 → 答「过关 CLEARED」。
        /// </summary>
        public static ArenaWords GateState(ArenaThresholdKind kind, ArenaVerdict verdict, bool finished)
        {
            if (verdict == ArenaVerdict.NotApplicable) return ArenaText.Get(ArenaTextKey.GateScoreOnly);
            bool pass = verdict == ArenaVerdict.Pass;
            if (finished) return ArenaText.Get(pass ? ArenaTextKey.GateCleared : ArenaTextKey.GateFailed);
            if (kind == ArenaThresholdKind.Drawdown) return ArenaText.Get(pass ? ArenaTextKey.GateHolding : ArenaTextKey.GateOut);
            return ArenaText.Get(pass ? ArenaTextKey.GateAbove : ArenaTextKey.GateBelow);
        }

        /// <summary>这个函数回答一种门槛怎么写：有数写数，没数写「等开局时定」。</summary>
        static ArenaWords RuleOf(ArenaThresholdKind kind, double? value)
        {
            if (kind == ArenaThresholdKind.None) return ArenaText.Get(ArenaTextKey.RuleNone);
            if (!value.HasValue) return ArenaText.Get(ArenaTextKey.RuleLater);
            return kind == ArenaThresholdKind.Drawdown
                ? ArenaText.Get(ArenaTextKey.RuleDrawdown, ArenaFormat.Percent(value.Value, 2))
                : ArenaText.Get(ArenaTextKey.RuleReturn, ArenaFormat.SignedPercent(value.Value, 2));
        }

        /// <summary>
        /// 这个函数按试玩这一天重写底栏。
        /// 任务看人的门槛，资产对比画三条线，战况列人和智能体的换档。
        /// <paramref name="frame"/> 是人的那一份（Agent 那一边是人）；<paramref name="agentDays"/> 为 null 时没有智能体。
        /// <paramref name="rank"/> 是人现在排第几（从 1 数），<paramref name="tied"/> 为 true 时和别人并列。
        /// </summary>
        public void ShowPlay(ArenaFrame frame, IReadOnlyList<ArenaDay> agentDays, int rank, bool tied)
        {
            ShowMission(frame);
            var lines = new List<RaceLine> { new RaceLine(frame.Days, d => d.Opponent, ArenaPalette.Rival, ArenaLayout.RaceLineWidth) };
            if (agentDays != null) lines.Add(new RaceLine(agentDays, d => d.Agent, ArenaPalette.Agent, ArenaLayout.RaceLineWidth));
            lines.Add(new RaceLine(frame.Days, d => d.Agent, ArenaPalette.Player, ArenaLayout.PlayerRaceLineWidth));
            ShowRace(frame, lines);
            ArenaWords place = ArenaText.Get(tied ? ArenaTextKey.PlayRankTied : ArenaTextKey.PlayRank, rank, ArenaFormat.Ordinal(rank));
            lead.text = frame.Day == null ? "" : place.Join(" · ");
            lead.style.color = ArenaPalette.PlayerText;
            ShowPlayLog(frame, agentDays);
            overtaking.Finish();
            PaintOvertake();
        }

        /// <summary>资产对比里的一条线：谁的天、取哪一边、颜色和粗细。</summary>
        readonly struct RaceLine
        {
            public RaceLine(IReadOnlyList<ArenaDay> days, Func<ArenaDay, ArenaSideDay> side, Color color, float width)
            {
                Days = days;
                Side = side;
                Color = color;
                Width = width;
            }

            public IReadOnlyList<ArenaDay> Days { get; }
            public Func<ArenaDay, ArenaSideDay> Side { get; }
            public Color Color { get; }
            public float Width { get; }
        }

        /// <summary>这个函数写观战资产对比左上那一行：智能体领先或落后多少钱。</summary>
        void ShowLead(ArenaFrame frame)
        {
            ArenaDay day = frame.Day;
            if (day == null)
            {
                lead.text = "";
                return;
            }
            double gap = day.Agent.Equity - day.Opponent.Equity;
            ArenaWords words = ArenaText.Get(gap >= 0 ? ArenaTextKey.Ahead : ArenaTextKey.Behind);
            lead.text = $"{words.Join(" · ")} {ArenaFormat.Money(Math.Abs(gap))}";
            lead.style.color = gap >= 0 ? ArenaPalette.AgentText : ArenaPalette.RivalText;
        }

        /// <summary>这个函数画资产对比的几条线到今天，后给的线画在上面；纵轴按这几条线到今天的最低、最高定。</summary>
        void ShowRace(ArenaFrame frame, IReadOnlyList<RaceLine> lines)
        {
            raceLines.Clear();
            ArenaDay day = frame.Day;
            ArenaWords startWords = ArenaText.Get(ArenaTextKey.Start);
            double initial = frame.Feed != null && frame.Feed.OpponentCurve.Count > 0 ? frame.Feed.OpponentCurve[0] : 0;
            start.text = $"{startWords.Join(" ")} {(frame.Feed == null ? ArenaTopBar.Blank : ArenaFormat.Money(initial))}";
            if (day == null)
            {
                foreach (Label month in months) month.style.display = DisplayStyle.None;
                chart.MarkDirtyRepaint();
                return;
            }

            double low = initial, high = initial;
            foreach (RaceLine line in lines)
                for (int i = 0; i <= frame.DayIndex; i++)
                {
                    double e = line.Side(line.Days[i]).Equity;
                    low = Math.Min(low, e);
                    high = Math.Max(high, e);
                }
            double pad = Math.Max(1, (high - low) * 0.08);
            low -= pad;
            high += pad;
            Vector2 size = ArenaLayout.RaceChart;
            float X(int i) => frame.DayCount <= 1 ? 0 : i * size.x / (frame.DayCount - 1);
            float Y(double e) => (float)(size.y - (e - low) / (high - low) * size.y);
            foreach (RaceLine line in lines)
            {
                var points = new List<Vector2>();
                for (int i = 0; i <= frame.DayIndex; i++) points.Add(new Vector2(X(i), Y(line.Side(line.Days[i]).Equity)));
                raceLines.Add((points, line.Color, line.Width));
            }
            nowX = X(frame.DayIndex);
            startY = Y(initial);
            ShowMonths(frame, X);
            chart.MarkDirtyRepaint();
        }

        /// <summary>
        /// 这个函数在资产对比的横轴下写月份（中英）。
        /// 整条横轴平均放几个刻度，和曲线用同一个横坐标。
        /// 刻度那天的日期 = 第一天的日期往后数几天（一天一根柱子）。
        /// 还没走到的那几天也照这样写。
        /// 举例：2022 熊市 365 天、5 个刻度 → 1 月、4 月、7 月、10 月、12 月。
        /// </summary>
        void ShowMonths(ArenaFrame frame, Func<int, float> x)
        {
            bool on = frame.Days != null && frame.Days.Count > 0 && frame.DayCount > 1;
            for (int k = 0; k < months.Count; k++)
            {
                months[k].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                int index = (int)Math.Round((double)k * (frame.DayCount - 1) / (months.Count - 1));
                DateTime date = frame.Days[0].Date.AddDays(index);
                ArenaWords words = ArenaText.Get(ArenaTextKey.MonthTick, date.Month, ArenaFormat.MonthName(date.Month));
                months[k].text = words.Join(" ");
                // 两头的刻度不越出曲线框：第一个靠左对齐，最后一个靠右对齐
                months[k].style.left = 12 + x(index) - (k == 0 ? 0 : k == months.Count - 1 ? 60 : 30);
                months[k].style.unityTextAlign = k == 0 ? TextAnchor.UpperLeft : k == months.Count - 1 ? TextAnchor.UpperRight : TextAnchor.UpperCenter;
            }
        }

        void DrawRace(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            Vector2 size = ArenaLayout.RaceChart;
            if (raceLines.Count == 0) return;
            p.fillColor = ArenaPalette.Background;
            p.BeginPath();
            p.MoveTo(new Vector2(nowX, 0));
            p.LineTo(new Vector2(size.x, 0));
            p.LineTo(new Vector2(size.x, size.y));
            p.LineTo(new Vector2(nowX, size.y));
            p.ClosePath();
            p.Fill();
            p.lineWidth = 1;
            p.strokeColor = ArenaPalette.InkFaint;
            for (float x = 0; x < size.x; x += 8)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(x, startY));
                p.LineTo(new Vector2(Math.Min(size.x, x + 4), startY));
                p.Stroke();
            }
            foreach ((List<Vector2> points, Color color, float width) in raceLines) Line(p, points, color, width);
            p.lineWidth = 1.5f;
            p.strokeColor = ArenaPalette.Ink;
            p.BeginPath();
            p.MoveTo(new Vector2(nowX, 0));
            p.LineTo(new Vector2(nowX, size.y));
            p.Stroke();
            foreach ((List<Vector2> points, Color color, float _) in raceLines) Dot(p, points[points.Count - 1], color);
        }

        static void Line(Painter2D p, List<Vector2> points, Color color, float width)
        {
            p.lineWidth = width;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = color;
            p.BeginPath();
            p.MoveTo(points[0]);
            for (int i = 1; i < points.Count; i++) p.LineTo(points[i]);
            p.Stroke();
        }

        static void Dot(Painter2D p, Vector2 at, Color color)
        {
            p.fillColor = color;
            p.strokeColor = ArenaPalette.Ink;
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.Arc(at, 4.5f, 0, 360);
            p.Fill();
            p.Stroke();
        }

        void ShowLog(ArenaFrame frame)
        {
            logShown.Clear();
            var dates = new List<DateTime>();
            var colors = new List<Color>();
            if (frame.Day != null)
            {
                // 从今天往回找，凑够几条就停：换档、调仓规则替智能体做的买卖
                for (int i = frame.DayIndex; i >= 0 && logShown.Count < ArenaLayout.LogEntries; i--)
                {
                    ArenaDay d = frame.Days[i];
                    IReadOnlyList<TradeRecord> trades = d.Agent.Trades;
                    for (int t = trades.Count - 1; t >= 0 && logShown.Count < ArenaLayout.LogEntries; t--)
                    {
                        bool buy = trades[t].Side == TradeAction.Buy;
                        logShown.Add(ArenaText.Get(buy ? ArenaTextKey.LogBuy : ArenaTextKey.LogSell,
                            ArenaFormat.Money(trades[t].Notional), ArenaFormat.Fee(trades[t].Fee)));
                        dates.Add(d.Date);
                        colors.Add(ArenaPalette.Ink);
                    }
                    if (d.Changed && logShown.Count < ArenaLayout.LogEntries)
                    {
                        logShown.Add(ArenaText.Get(ArenaTextKey.LogShift, ArenaFormat.Percent(frame.Session.Levels[d.PreviousLevel], 0),
                            ArenaFormat.Percent(d.Target, 0)));
                        dates.Add(d.Date);
                        colors.Add(ArenaPalette.AgentText);
                    }
                }
            }
            WriteLog(dates, colors);
        }

        /// <summary>
        /// 这个函数列试玩的战况：从今天往回找人和智能体的换档，凑够几条就停。
        /// 同一天两边都换了，人的那条排在后面（更显眼）。
        /// </summary>
        void ShowPlayLog(ArenaFrame frame, IReadOnlyList<ArenaDay> agentDays)
        {
            logShown.Clear();
            var dates = new List<DateTime>();
            var colors = new List<Color>();
            IReadOnlyList<double> levels = frame.Session.Levels;
            for (int i = frame.DayIndex; i >= 0 && logShown.Count < ArenaLayout.LogEntries; i--)
            {
                ArenaDay mine = frame.Days[i];
                if (mine.Changed)
                {
                    logShown.Add(ArenaText.Get(ArenaTextKey.LogPlayerShift, ArenaFormat.Percent(levels[mine.PreviousLevel], 0),
                        ArenaFormat.Percent(mine.Target, 0)));
                    dates.Add(mine.Date);
                    colors.Add(ArenaPalette.PlayerText);
                }
                ArenaDay agent = agentDays != null && i < agentDays.Count ? agentDays[i] : null;
                if (agent != null && agent.Changed && logShown.Count < ArenaLayout.LogEntries)
                {
                    logShown.Add(ArenaText.Get(ArenaTextKey.LogAgentShift, ArenaFormat.Percent(levels[agent.PreviousLevel], 0),
                        ArenaFormat.Percent(agent.Target, 0)));
                    dates.Add(agent.Date);
                    colors.Add(ArenaPalette.AgentText);
                }
            }
            WriteLog(dates, colors);
        }

        /// <summary>这个函数把从新到旧收好的几条倒成从旧到新，写进战况的几行。</summary>
        void WriteLog(List<DateTime> dates, List<Color> colors)
        {
            logShown.Reverse();
            dates.Reverse();
            colors.Reverse();
            for (int i = 0; i < ArenaLayout.LogEntries; i++)
            {
                bool on = i < logShown.Count;
                logDates[i].text = on ? ArenaFormat.MonthDay(dates[i]) : "";
                logZh[i].text = on ? logShown[i].Main : "";
                logZh[i].style.color = on ? colors[i] : ArenaPalette.Ink;
                logEn[i].text = on ? logShown[i].Sub : "";
            }
        }

        /// <summary>这个函数在卡片上沿放中英两种字的小标题，底色和底栏一样，压住卡片的边。</summary>
        void Legend(VisualElement card, ArenaWords words)
        {
            (Label zh, Label en) pair = ui.Pair(card, 10, -14, words, 14, ArenaPalette.Ink, 12);
            VisualElement row = pair.zh.parent;
            row.style.backgroundColor = ArenaPalette.Background;
            row.style.paddingLeft = 8;
            row.style.paddingRight = 8;
        }
    }
}
