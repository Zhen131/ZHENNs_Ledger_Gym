// 这个文件管新观战画面的底栏：任务（三个回合和门槛、现在的状态）、资产对比（两条曲线到今天）、战况（最近几条换档和买卖）。
// 它不算数：门槛数值、到今天为止的判定、两边资产、换档和成交都取自观战底座，这里只写成字、画成线。
// 一条决定：没在走的那两个回合，门槛要等那一回合开局、对手跑完才知道，所以只写门槛的种类，不写数。
// 2026-12-03 执行时定（W28 67C 裁决账；依据 64A 第三节第 3 条：门槛取对手这一回合实跑的成绩）。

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
        readonly List<Vector2> agentLine = new List<Vector2>(), rivalLine = new List<Vector2>();
        Label gateNow, gateState;
        float nowX, startY;

        /// <summary>这个构造函数把底栏建在 <paramref name="root"/> 上。</summary>
        public ArenaBottomBar(VisualElement root, ArenaUi ui)
        {
            this.ui = ui;
            Rect r = ArenaLayout.BottomBar;
            VisualElement bar = ui.Box(root, r.x, r.y, r.width, r.height, ArenaPalette.Background, "bottom-bar");
            ui.Box(bar, 0, 0, r.width, 2, ArenaPalette.Ink);
            float top = 24, height = r.height - 24 - 18;
            missions = ui.Card(bar, 24, top, 400, height, ArenaPalette.Panel, 4, "missions");
            race = ui.Card(bar, 442, top, 422, height, ArenaPalette.Panel, 4, "race");
            log = ui.Card(bar, 882, top, 276, height, ArenaPalette.Panel, 4, "log");
            Legend(missions, ArenaText.Get(ArenaTextKey.Missions));
            Legend(race, ArenaText.Get(ArenaTextKey.EquityRace));
            Legend(log, ArenaText.Get(ArenaTextKey.Log));

            lead = ui.Text(race, 12, 14, "", 14, ArenaPalette.AgentText, ArenaFontKind.SemiBold, "lead", -1, TextAnchor.UpperLeft, true);
            start = ui.Text(race, 12, 16, "", 12, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "start", 392, TextAnchor.UpperRight);
            chart = ui.Box(race, 12, 36, ArenaLayout.RaceChart.x, ArenaLayout.RaceChart.y, null, "race-chart");
            chart.generateVisualContent += DrawRace;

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

        /// <summary>这个函数按这一场重建任务栏的三行（回合名单和门槛种类不会中途变）。</summary>
        public void ShowSession(ArenaSession session)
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
                ui.Text(row, 40, 3, title.Zh, now ? 15 : 13, now ? ArenaPalette.Ink : ArenaPalette.InkSoft, ArenaFontKind.Bold, null, -1, TextAnchor.UpperLeft, now);
                ui.Text(row, 40, now ? 22 : 20, title.En, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
                if (now)
                {
                    RuleZh = ui.Text(row, 40, 37, "", 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "mission-rule");
                    RuleEn = ui.Text(row, 40, 55, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, "mission-rule-en");
                    gateNow = ui.Text(row, 200, 18, "", 18, ArenaPalette.UpText, ArenaFontKind.Mono, "gate-now", 170, TextAnchor.UpperRight, true);
                    gateState = ui.Text(row, 200, 42, "", 12, ArenaPalette.UpText, ArenaFontKind.SemiBold, "gate-state", 170, TextAnchor.UpperRight, true);
                }
                else
                {
                    ArenaWords rule = RuleOf(round.Threshold, null);
                    ArenaWords later = ArenaText.Get(ArenaTextKey.GateLater);
                    ui.Text(row, 270, 3, $"{rule.Zh} {later.Zh}", 11, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, null, 104, TextAnchor.UpperRight);
                    ui.Text(row, 270, 20, $"{rule.En} · {later.En}", 10, ArenaPalette.InkFaint, ArenaFontKind.Medium, null, 104, TextAnchor.UpperRight);
                }
                y += h + 4;
            }
        }

        Label RuleZh { get; set; }
        Label RuleEn { get; set; }

        /// <summary>这个函数按这一帧重写底栏。</summary>
        public void Show(ArenaFrame frame)
        {
            ShowMission(frame);
            ShowRace(frame);
            ShowLog(frame);
        }

        void ShowMission(ArenaFrame frame)
        {
            ArenaRound round = frame.Session.Round;
            ArenaWords rule = RuleOf(round.Threshold, frame.Feed?.ThresholdValue);
            RuleZh.text = rule.Zh;
            RuleEn.text = rule.En;
            ArenaDay day = frame.Day;
            if (day == null)
            {
                gateNow.text = ArenaTopBar.Blank;
                gateState.text = "";
                return;
            }
            gateNow.text = round.Threshold == ArenaThresholdKind.Return ? ArenaFormat.SignedPercent(day.Agent.Return, 2)
                : ArenaFormat.Percent(day.Agent.MaxDrawdown, 2);
            ArenaWords state = GateState(round.Threshold, day.VerdictSoFar, frame.Status.Finished);
            gateState.text = $"{state.Zh} {state.En}";
            Color color = day.VerdictSoFar == ArenaVerdict.Fail ? ArenaPalette.DownText : ArenaPalette.UpText;
            gateNow.style.color = color;
            gateState.style.color = color;
        }

        /// <summary>
        /// 这个函数回答任务栏里「现在的状态」那几个字：只看底座给的到今天为止的判定，不自己比。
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

        void ShowRace(ArenaFrame frame)
        {
            agentLine.Clear();
            rivalLine.Clear();
            ArenaDay day = frame.Day;
            ArenaWords startWords = ArenaText.Get(ArenaTextKey.Start);
            double initial = frame.Feed != null && frame.Feed.OpponentCurve.Count > 0 ? frame.Feed.OpponentCurve[0] : 0;
            start.text = $"{startWords.Zh} {startWords.En} {(frame.Feed == null ? ArenaTopBar.Blank : ArenaFormat.Money(initial))}";
            if (day == null)
            {
                lead.text = "";
                chart.MarkDirtyRepaint();
                return;
            }
            double gap = day.Agent.Equity - day.Opponent.Equity;
            ArenaWords words = ArenaText.Get(gap >= 0 ? ArenaTextKey.Ahead : ArenaTextKey.Behind);
            lead.text = $"{words.Zh} · {words.En} {ArenaFormat.Money(Math.Abs(gap))}";
            lead.style.color = gap >= 0 ? ArenaPalette.AgentText : ArenaPalette.RivalText;

            double low = initial, high = initial;
            for (int i = 0; i <= frame.DayIndex; i++)
            {
                ArenaDay d = frame.Days[i];
                low = Math.Min(low, Math.Min(d.Agent.Equity, d.Opponent.Equity));
                high = Math.Max(high, Math.Max(d.Agent.Equity, d.Opponent.Equity));
            }
            double pad = Math.Max(1, (high - low) * 0.08);
            low -= pad;
            high += pad;
            Vector2 size = ArenaLayout.RaceChart;
            float X(int i) => frame.DayCount <= 1 ? 0 : i * size.x / (frame.DayCount - 1);
            float Y(double e) => (float)(size.y - (e - low) / (high - low) * size.y);
            for (int i = 0; i <= frame.DayIndex; i++)
            {
                agentLine.Add(new Vector2(X(i), Y(frame.Days[i].Agent.Equity)));
                rivalLine.Add(new Vector2(X(i), Y(frame.Days[i].Opponent.Equity)));
            }
            nowX = X(frame.DayIndex);
            startY = Y(initial);
            chart.MarkDirtyRepaint();
        }

        void DrawRace(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            Vector2 size = ArenaLayout.RaceChart;
            if (agentLine.Count == 0) return;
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
            Line(p, rivalLine, ArenaPalette.Rival);
            Line(p, agentLine, ArenaPalette.Agent);
            p.lineWidth = 1.5f;
            p.strokeColor = ArenaPalette.Ink;
            p.BeginPath();
            p.MoveTo(new Vector2(nowX, 0));
            p.LineTo(new Vector2(nowX, size.y));
            p.Stroke();
            Dot(p, rivalLine[rivalLine.Count - 1], ArenaPalette.Rival);
            Dot(p, agentLine[agentLine.Count - 1], ArenaPalette.Agent);
        }

        static void Line(Painter2D p, List<Vector2> points, Color color)
        {
            p.lineWidth = 2.5f;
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
                            ArenaFormat.Money(trades[t].Notional), "$" + trades[t].Fee.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)));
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
            logShown.Reverse();
            dates.Reverse();
            colors.Reverse();
            for (int i = 0; i < ArenaLayout.LogEntries; i++)
            {
                bool on = i < logShown.Count;
                logDates[i].text = on ? ArenaFormat.MonthDay(dates[i]) : "";
                logZh[i].text = on ? logShown[i].Zh : "";
                logZh[i].style.color = on ? colors[i] : ArenaPalette.Ink;
                logEn[i].text = on ? logShown[i].En : "";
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
