// 这个文件管回合结算那一整页：印章、任务和血条、两边七行对比。
// 还有两句话、底下三个回合的进度。
// 它不算数：七行的数、判定、多出的钱、离线几个点、谁的得分高都取自底座的结算单（ArenaRoundReport）。
// 这里只写成字；每行哪边的数深、哪边的数淡，是拿底座的两个数比一下大小。
// 一条决定：印章有三种（过关、出局、只计分），结算一出来就盖下来；出局时血条是灰的。
// 2026-12-03 定（W28 68B「做什么」第 3、6 条和「画面上的话」；样子照设计稿 WarmResult、WarmResultOut）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是结算一页：建一次，每个回合走完交一次结算单进来。</summary>
    public sealed class ArenaResultScreen
    {
        readonly ArenaUi ui;
        readonly Label roundTag, title, kind, model, stampZh, stampEn, gateZh, gateEn, marginZh, marginEn, after, keyCaption;
        readonly VisualElement stamp, bar, fill, line;
        readonly List<(Label agent, Label rival)> rows = new List<(Label, Label)>();
        readonly (Label zh, Label en) agentSays, rivalSays;
        readonly ArenaRoundChips chips;
        readonly ArenaTween press = new ArenaTween(ArenaMotion.StampSeconds);

        /// <summary>
        /// 七行的名目，按设计稿从上到下排。
        /// 依次是年底资产、收益、最深回撤、换档次数、买卖笔数、手续费、回合得分。
        /// </summary>
        static readonly ArenaTextKey[] RowKeys =
        {
            ArenaTextKey.RowEquity, ArenaTextKey.RowReturn, ArenaTextKey.RowMaxDrawdown, ArenaTextKey.RowShifts,
            ArenaTextKey.RowTrades, ArenaTextKey.RowFees, ArenaTextKey.RowScore,
        };

        /// <summary>这个构造函数把结算一页建在 <paramref name="root"/> 上，先藏着。</summary>
        public ArenaResultScreen(VisualElement root, ArenaUi ui, Texture2D agentPicture, Texture2D rivalPicture)
        {
            this.ui = ui;
            Page = ArenaPages.NewPage(root, ui, "result", p =>
            {
                ArenaPages.Grid(p, 0.06f);
                ArenaPages.Disc(p, ArenaLayout.Result.SunCentre, ArenaLayout.Result.SunRadius, ArenaPalette.Fade(ArenaPalette.Sun, 0.55f));
            });

            VisualElement header = ArenaPages.Column(Page, ArenaLayout.PageMargin, ArenaLayout.Result.HeaderTop, 900, "result-header");
            roundTag = ui.DarkTag(header, "", 18, 5.4f, "result-round");
            VisualElement name = ArenaUi.Flow(header, FlexDirection.Row);
            name.style.alignItems = Align.FlexEnd;
            name.style.marginTop = 8;
            title = ui.Inline(name, "", 60, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            title.name = "result-title";
            title.style.letterSpacing = 3.6f;
            kind = ui.Inline(name, "", 20, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
            kind.style.letterSpacing = 4;
            kind.style.marginLeft = 18;
            kind.style.marginBottom = 12;
            model = ArenaPages.ModelBadge(Page, ui, ArenaLayout.Result.HeaderTop + 32, "result-model");

            VisualElement left = ArenaPages.Column(Page, ArenaLayout.PageMargin, ArenaLayout.Result.BodyTop, ArenaLayout.Result.LeftWidth, "result-left");
            stamp = ArenaUi.Flow(left, FlexDirection.Column, "result-stamp");
            stamp.style.alignSelf = Align.FlexStart;
            stamp.style.alignItems = Align.Center;
            ArenaUi.Border(stamp, 7, ArenaPalette.Ink);
            stamp.style.paddingTop = 4;
            stamp.style.paddingBottom = 10;
            stamp.style.paddingLeft = 30;
            stamp.style.paddingRight = 30;
            stamp.style.marginTop = 14;
            stamp.style.marginLeft = 10;
            stamp.style.rotate = new Rotate(ArenaLayout.Result.StampTilt);
            stampZh = ui.Inline(stamp, "", 108, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            stampZh.name = "result-stamp-zh";
            stampZh.style.letterSpacing = 8;
            stampEn = ui.Inline(stamp, "", 20, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            stampEn.name = "result-stamp-en";
            stampEn.style.letterSpacing = 8;

            VisualElement mission = ArenaUi.Flow(left, FlexDirection.Column, "result-mission");
            mission.style.marginTop = 34;
            ArenaWords head = ArenaText.Get(ArenaTextKey.Mission);
            ui.Inline(mission, $"{head.En} · {head.Zh}", 14, ArenaPalette.InkSoft, ArenaFontKind.Bold, true).style.letterSpacing = 2.8f;
            gateZh = ui.Inline(mission, "", 24, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            gateZh.name = "result-gate";
            gateZh.style.marginTop = 8;
            gateEn = ui.Inline(mission, "", 15, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            bar = ArenaUi.Flow(mission, FlexDirection.Row, "result-bar");
            bar.style.height = ArenaLayout.Result.BarHeight;
            bar.style.marginTop = 8;
            bar.style.backgroundColor = ArenaPalette.Track;
            ArenaUi.Border(bar, 2, ArenaPalette.Ink);
            fill = ui.Box(bar, 0, 0, 0, ArenaLayout.Result.BarHeight - 4, ArenaPalette.Agent, "result-bar-fill");
            line = ui.Box(bar, 0, -8, 3, ArenaLayout.Result.BarHeight + 12, null, "result-bar-line");
            for (int i = 0; i < 4; i++) ui.Box(line, 0, i * 9, 3, 5, ArenaPalette.DownText);
            marginZh = ui.Inline(mission, "", 17, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, true);
            marginZh.name = "result-margin";
            marginZh.style.marginTop = 8;
            marginZh.style.whiteSpace = WhiteSpace.Normal;
            marginEn = ui.Inline(mission, "", 13, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            marginEn.style.whiteSpace = WhiteSpace.Normal;

            BuildTable(agentPicture, rivalPicture, out after);

            VisualElement quotes = ArenaPages.Column(Page, ArenaLayout.Result.QuotesLeft, ArenaLayout.Result.BodyTop, ArenaLayout.Result.QuotesWidth, "result-quotes");
            agentSays = ArenaPages.Quote(quotes, ui, ArenaText.Get(ArenaTextKey.AgentName), ArenaPalette.AgentText, ArenaPalette.AgentBadge, 23, "result-agent-says");
            VisualElement gap = ArenaUi.Flow(quotes, FlexDirection.Column);
            gap.style.height = 18;
            ArenaWords rivalName = ArenaText.Get(ArenaTextKey.RivalTitle, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0));
            rivalSays = ArenaPages.Quote(quotes, ui, rivalName, ArenaPalette.RivalText, ArenaPalette.RivalBadge, 23, "result-rival-says");

            chips = new ArenaRoundChips(Page, ui, ArenaLayout.Result.ChipsTop, "result-chips");
            ArenaWords space = ArenaText.Get(ArenaTextKey.KeySpace);
            VisualElement keyBox = ArenaPages.Column(Page, ArenaLayout.ScreenWidth - ArenaLayout.PageMargin - ArenaLayout.Result.KeyWidth,
                ArenaLayout.Result.ChipsTop, ArenaLayout.Result.KeyWidth, "result-key-box");
            keyBox.style.alignItems = Align.Center;
            keyCaption = ui.KeyCap(keyBox, $"{space.Zh} {space.En}", ArenaText.Get(ArenaTextKey.KeyNextRound), "result-key");
            keyCaption.name = "result-key-caption";
        }

        /// <summary>结算这一整页；藏着时不显示。</summary>
        public VisualElement Page { get; }
        /// <summary>印章盖下来的那个动效（测试读它的进度）。</summary>
        public ArenaTween StampPress => press;

        /// <summary>
        /// 这个函数按一张结算单写好这一页，并从头播盖章的动效。
        /// <paramref name="match"/> 给底下三个回合的进度；<paramref name="days"/> 是这一回合走了几天。
        /// </summary>
        public void Show(ArenaSession session, ArenaRoundReport report, ArenaMatch match, int days)
        {
            ArenaRound round = report.Round;
            ArenaWords roundOf = ArenaText.Get(ArenaTextKey.RoundOf, round.Order + 1, ArenaRounds.All.Count);
            ArenaWords tag = ArenaText.Get(ArenaTextKey.ResultTag);
            ArenaWords name = ArenaText.RoundKind(round);
            roundTag.text = $"{roundOf.En} · {tag.Zh} {tag.En}";
            title.text = $"{session.Period(round)} {name.Zh}";
            kind.text = name.En.ToUpperInvariant();
            model.text = ArenaPages.ModelText(session.ModelName);

            ArenaVerdict verdict = report.Score.Verdict;
            ArenaWords stampWords = ArenaPages.VerdictWords(verdict);
            Color color = ArenaPages.VerdictColor(verdict);
            stampZh.text = stampWords.Zh;
            stampEn.text = stampWords.En;
            stampZh.style.color = color;
            stampEn.style.color = color;
            ArenaUi.Border(stamp, 7, color);
            stamp.style.backgroundColor = ArenaPages.VerdictBack(verdict);

            ShowMission(report);
            ShowTable(report, days);
            ShowQuotes(report);
            chips.Show(session, match);
            bool last = round.Order == ArenaRounds.All.Count - 1;
            ArenaWords next = ArenaText.Get(last ? ArenaTextKey.KeyFinalScore : ArenaTextKey.KeyNextRound);
            keyCaption.text = $"{next.Zh} {next.En}";

            Page.style.display = DisplayStyle.Flex;
            press.Start();
            Place();
        }

        /// <summary>这个函数把盖章的动效往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds)
        {
            press.Tick(seconds);
            Place();
        }

        /// <summary>这个函数让印章马上落定（截图用）。</summary>
        public void FinishMotion()
        {
            press.Finish();
            Place();
        }

        /// <summary>这个函数藏起这一页。</summary>
        public void Hide() => Page.style.display = DisplayStyle.None;

        /// <summary>这个函数读对比表某一行两边的字（测试用）：0 是年底资产，6 是回合得分。</summary>
        public (string agent, string rival) Row(int index) => (rows[index].agent.text, rows[index].rival.text);

        /// <summary>这个函数按动效的进度放印章：从放大、透明缩回原样、不透明，像盖下来。</summary>
        void Place()
        {
            float k = press.EaseOut;
            float scale = Mathf.Lerp(ArenaMotion.StampFromScale, 1, k);
            stamp.style.scale = new Scale(new Vector3(scale, scale, 1));
            stamp.style.opacity = Mathf.Clamp01(press.Progress * 2);
        }

        /// <summary>这个函数写左边的任务、血条和离线几个点；出局时血条是灰的。</summary>
        void ShowMission(ArenaRoundReport report)
        {
            ArenaThresholdKind kind = report.Round.Threshold;
            double? lineValue = report.Score.ThresholdValue;
            string value = ArenaPages.Tint(lineValue.HasValue ? ArenaFormat.Percent(lineValue.Value, 2) : ArenaTopBar.Blank, ArenaPalette.DownText);
            ArenaWords gate = kind == ArenaThresholdKind.Drawdown ? ArenaText.Get(ArenaTextKey.RuleDrawdown, value)
                : kind == ArenaThresholdKind.Return ? ArenaText.Get(ArenaTextKey.RuleReturn, value)
                : ArenaText.Get(ArenaTextKey.MissionScoreOnly);
            gateZh.text = gate.Zh;
            gateEn.text = gate.En;

            double worst = report.Agent.MaxDrawdown;
            (double fillShare, double? lineShare) = ArenaPages.MissionBar(kind, report.Agent.Return, worst, lineValue);
            bar.style.display = kind == ArenaThresholdKind.None ? DisplayStyle.None : DisplayStyle.Flex;
            fill.style.width = Length.Percent(100 * (float)fillShare);
            fill.style.backgroundColor = report.KnockedOut ? ArenaPalette.KnockedOut : ArenaPalette.Agent;
            line.style.display = lineShare.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (lineShare.HasValue) line.style.left = Length.Percent(100 * (float)lineShare.Value);

            ArenaWords margin;
            double gap = report.ThresholdMargin ?? 0;
            string points = ArenaPages.Tint(ArenaFormat.Points(gap), report.KnockedOut ? ArenaPalette.DownText : ArenaPalette.UpText);
            if (kind == ArenaThresholdKind.Drawdown)
                margin = ArenaText.Get(report.KnockedOut ? ArenaTextKey.MarginBelow : ArenaTextKey.MarginAbove,
                    ArenaFormat.Drawdown(worst, 2), points);
            else if (kind == ArenaThresholdKind.Return)
                margin = ArenaText.Get(report.KnockedOut ? ArenaTextKey.ReturnBelow : ArenaTextKey.ReturnAbove,
                    ArenaFormat.SignedPercent(report.Agent.Return, 2), points);
            else margin = ArenaText.Get(ArenaTextKey.ScoreOnlyNote, ArenaFormat.Drawdown(worst, 2));
            marginZh.text = margin.Zh;
            marginEn.text = margin.En;
        }

        /// <summary>这个函数建中间的对比表：表头一行、七行名目；两边的数等 <see cref="ShowTable"/> 再写。</summary>
        void BuildTable(Texture2D agentPicture, Texture2D rivalPicture, out Label afterDays)
        {
            VisualElement table = ArenaPages.Column(Page, ArenaLayout.Result.TableLeft, ArenaLayout.Result.BodyTop, ArenaLayout.Result.TableWidth, "result-table");
            table.style.backgroundColor = ArenaPalette.Panel;
            ArenaUi.Border(table, 3, ArenaPalette.Ink);
            table.style.borderRightWidth = 3 + ArenaLayout.CardShadow;
            table.style.borderBottomWidth = 3 + ArenaLayout.CardShadow;
            table.style.paddingTop = 16;
            table.style.paddingBottom = 6;
            table.style.paddingLeft = 24;
            table.style.paddingRight = 24;

            VisualElement head = ArenaUi.Flow(table, FlexDirection.Row);
            head.style.alignItems = Align.Center;
            head.style.paddingBottom = 12;
            VisualElement label = Cell(head, ArenaLayout.Result.LabelColumn, false);
            afterDays = ui.Inline(label, "", 15, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
            afterDays.name = "result-after";
            afterDays.style.letterSpacing = 2;
            Heading(Cell(head, -1, true), agentPicture, ArenaText.Get(ArenaTextKey.AgentName), ArenaPalette.AgentText);
            Heading(Cell(head, -1, true), rivalPicture, ArenaText.Get(ArenaTextKey.RivalTitle, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0)), ArenaPalette.RivalText);

            for (int i = 0; i < RowKeys.Length; i++)
            {
                VisualElement row = ArenaUi.Flow(table, FlexDirection.Row, $"result-row-{i}");
                row.style.alignItems = Align.Center;
                row.style.height = ArenaLayout.Result.RowHeight;
                row.style.borderTopWidth = 1.5f;
                row.style.borderTopColor = ArenaPalette.TableRule;
                VisualElement name = Cell(row, ArenaLayout.Result.LabelColumn, false);
                ArenaWords words = ArenaText.Get(RowKeys[i]);
                ui.Inline(name, words.Zh, 19, ArenaPalette.Ink, ArenaFontKind.SemiBold, true);
                ui.Inline(name, words.En, 13, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false).style.letterSpacing = 0.6f;
                Label agent = Value(Cell(row, -1, true), $"result-agent-{i}");
                Label rival = Value(Cell(row, -1, true), $"result-rival-{i}");
                rows.Add((agent, rival));
            }
        }

        /// <summary>这个函数在表里放一格：给了宽度就定宽，否则平分剩下的地方。</summary>
        static VisualElement Cell(VisualElement row, float width, bool right)
        {
            VisualElement cell = ArenaUi.Flow(row, right ? FlexDirection.Row : FlexDirection.Column);
            if (width > 0) cell.style.width = width;
            else cell.style.flexGrow = 1;
            cell.style.flexBasis = width > 0 ? width : 0;
            if (!right) cell.style.alignItems = Align.FlexStart;
            if (right)
            {
                cell.style.justifyContent = Justify.FlexEnd;
                cell.style.alignItems = Align.Center;
                cell.style.paddingRight = 20;
            }
            return cell;
        }

        /// <summary>这个函数放表头一边：小头像、名字（中文在上、英文在下）。</summary>
        void Heading(VisualElement cell, Texture2D picture, ArenaWords name, Color color)
        {
            if (picture != null)
            {
                var image = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.style.width = 42;
                image.style.height = 42;
                image.style.marginRight = 10;
                cell.Add(image);
            }
            VisualElement words = ArenaUi.Flow(cell, FlexDirection.Column);
            words.style.alignItems = Align.FlexEnd;
            ui.Inline(words, name.Zh, 24, color, ArenaFontKind.Bold, true);
            ui.Inline(words, name.En, 13, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false).style.letterSpacing = 0.6f;
        }

        Label Value(VisualElement cell, string name)
        {
            Label value = ui.Inline(cell, "", 26, ArenaPalette.Ink, ArenaFontKind.Mono, true);
            value.name = name;
            return value;
        }

        /// <summary>
        /// 这个函数写对比表两边的数。哪边好就深色、差的淡色：资产、收益、得分高的好；回撤、换档、笔数、手续费少的好。
        /// 得分哪边高取底座的判断（四位小数后比），不自己比。
        /// </summary>
        void ShowTable(ArenaRoundReport r, int days)
        {
            ArenaWords afterWords = ArenaText.Get(ArenaTextKey.AfterDays, days);
            after.text = $"{afterWords.Zh}\n{afterWords.En}";
            ArenaSideResult a = r.Agent, o = r.Opponent;
            int decimals = ArenaFormat.ScoreDecimals(a.RoundScore, o.RoundScore);
            Write(0, ArenaFormat.Money(a.FinalEquity), ArenaFormat.Money(o.FinalEquity), Better(a.FinalEquity, o.FinalEquity, true));
            Write(1, ArenaFormat.SignedPercent(a.Return, 2), ArenaFormat.SignedPercent(o.Return, 2), Better(a.Return, o.Return, true));
            Write(2, ArenaFormat.Percent(a.MaxDrawdown, 2), ArenaFormat.Percent(o.MaxDrawdown, 2), Better(a.MaxDrawdown, o.MaxDrawdown, false));
            Write(3, ArenaFormat.Count(a.DialChanges), ArenaFormat.Count(o.DialChanges), Better(a.DialChanges, o.DialChanges, false));
            Write(4, ArenaFormat.Count(a.Trades), ArenaFormat.Count(o.Trades), Better(a.Trades, o.Trades, false));
            Write(5, ArenaFormat.Fee(a.FeesPaid), ArenaFormat.Fee(o.FeesPaid), Better(a.FeesPaid, o.FeesPaid, false));
            int score = r.OpponentScoredHigher ? -1 : ArenaScore.Round4(a.RoundScore) == ArenaScore.Round4(o.RoundScore) ? 0 : 1;
            Write(6, ArenaFormat.Plain(a.RoundScore, decimals), ArenaFormat.Plain(o.RoundScore, decimals), score);
        }

        /// <summary>这个函数回答哪边好：1 智能体好，−1 对手好，0 一样。<paramref name="higherIsBetter"/> 为 false 时少的好。</summary>
        static int Better(double agent, double rival, bool higherIsBetter)
        {
            int order = agent.CompareTo(rival);
            return higherIsBetter ? order : -order;
        }

        void Write(int row, string agent, string rival, int better)
        {
            rows[row].agent.text = agent;
            rows[row].rival.text = rival;
            rows[row].agent.style.color = better < 0 ? ArenaPalette.Loser : ArenaPalette.Ink;
            rows[row].rival.style.color = better > 0 ? ArenaPalette.Loser : ArenaPalette.Ink;
        }

        /// <summary>
        /// 这个函数写两句话。智能体：出局时说换了几次档还是掉过了线，否则说比对手多或少多少钱。
        /// 对手：得分比智能体高时说得分还比你高，否则说这一回合算你的。
        /// </summary>
        void ShowQuotes(ArenaRoundReport r)
        {
            ArenaWords agent = r.KnockedOut ? ArenaText.Get(ArenaTextKey.SayOut, ArenaFormat.Count(r.Agent.DialChanges))
                : ArenaText.Get(r.EquityLead >= 0 ? ArenaTextKey.SayAhead : ArenaTextKey.SayBehind, ArenaFormat.Money(Math.Abs(r.EquityLead)));
            ArenaWords rival = ArenaText.Get(r.OpponentScoredHigher ? ArenaTextKey.RivalSaysHigher : ArenaTextKey.RivalSaysYours);
            agentSays.zh.text = agent.Zh;
            agentSays.en.text = agent.En;
            rivalSays.zh.text = rival.Zh;
            rivalSays.en.text = rival.En;
        }
    }
}
