// 这个文件管三回合总分那一整页：两张大牌、三回合明细、总分、两句话、R 再来一遍。
// 它不算数：总分、谁赢、总分差取自底座的 ArenaTrio，每回合的数取自结算单，门槛取自预跑。
// 一条决定：赢的一边贴「赢 WIN」，打平两边都不贴、另写「平 TIE」；有回合没走时写横线、不贴输赢，并写明还有回合没走。
// 2026-12-03 定（W28 68B「做什么」第 1、4 条和「画面上的话」；样子照设计稿 WarmFinal）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是总分一页：建一次，三个回合走完（或走到最后一个回合）时交一次账进来。</summary>
    public sealed class ArenaFinalScreen
    {
        readonly ArenaUi ui;
        readonly Label model, agentTotal, rivalTotal, agentWin, rivalWin, tie, missing;
        readonly Label agentTotalRow, rivalTotalRow;
        readonly List<RowLabels> rows = new List<RowLabels>();
        readonly VisualElement quotes;
        readonly (Label zh, Label en) agentSays, rivalSays;

        /// <summary>明细一行里要重写的字：回合名、门槛和判定、两边的收益、最深回撤、得分。</summary>
        sealed class RowLabels
        {
            public Label Name, Gate, Verdict;
            public Label[] Agent, Rival;
        }

        /// <summary>这个构造函数把总分一页建在 <paramref name="root"/> 上，先藏着。</summary>
        public ArenaFinalScreen(VisualElement root, ArenaUi ui, Texture2D agentPicture, Texture2D rivalPicture)
        {
            this.ui = ui;
            Page = ArenaPages.NewPage(root, ui, "final", p =>
            {
                ArenaPages.Grid(p, 0.06f);
                ArenaPages.Disc(p, ArenaLayout.Final.SunCentre, ArenaLayout.Final.SunRadius, ArenaPalette.Fade(ArenaPalette.Sun, 0.55f));
            });

            VisualElement header = ArenaPages.Column(Page, ArenaLayout.PageMargin, ArenaLayout.Final.HeaderTop, 900, "final-header");
            ArenaWords tag = ArenaText.Get(ArenaTextKey.FinalTag), title = ArenaText.Get(ArenaTextKey.FinalTitle);
            ui.DarkTag(header, $"{tag.Zh} · {tag.En}", ArenaLayout.Final.TagSize, ArenaLayout.Final.TagSpacing, "final-tag");
            VisualElement name = ArenaUi.Flow(header, FlexDirection.Row);
            name.style.alignItems = Align.FlexEnd;
            name.style.marginTop = 6;
            ui.Inline(name, title.Zh, ArenaLayout.Final.TitleSize, ArenaPalette.Ink, ArenaFontKind.Bold, true).style.letterSpacing = 3.4f;
            Label en = ui.Inline(name, title.En, ArenaLayout.Final.KindSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
            en.style.letterSpacing = 4;
            en.style.marginLeft = 18;
            en.style.marginBottom = 10;
            model = ArenaPages.ModelBadge(Page, ui, ArenaLayout.Final.HeaderTop + 26, "final-model");

            float cardWidth = (ArenaLayout.PageWidth - ArenaLayout.Final.VsWidth - 2 * ArenaLayout.Final.CardGap) / 2;
            agentTotal = BigCard(ArenaLayout.PageMargin, cardWidth, true, agentPicture, out agentWin);
            rivalTotal = BigCard(ArenaLayout.PageMargin + cardWidth + ArenaLayout.Final.VsWidth + 2 * ArenaLayout.Final.CardGap, cardWidth, false,
                rivalPicture, out rivalWin);
            var vs = new Rect(ArenaLayout.PageMargin + cardWidth + ArenaLayout.Final.CardGap,
                ArenaLayout.Final.CardsTop + (ArenaLayout.Final.CardHeight - ArenaLayout.Final.VsHeight) / 2, ArenaLayout.Final.VsWidth, ArenaLayout.Final.VsHeight);
            ArenaPages.Skewed(Page, ui, vs, ArenaLayout.Final.VsSkew, ArenaLayout.Final.VsShadow, ArenaLayout.Final.VsSize, "final-vs");
            ArenaWords tieWords = ArenaText.Get(ArenaTextKey.Tie);
            tie = ui.Text(Page, vs.x - 20, vs.y - 52, $"{tieWords.Zh} {tieWords.En}", ArenaLayout.Final.BadgeSize, ArenaPalette.Ink, ArenaFontKind.Bold, "final-tie",
                vs.width + 40, TextAnchor.MiddleCenter, true);
            tie.style.backgroundColor = ArenaPalette.Sun;
            ArenaUi.Border(tie, 3, ArenaPalette.Ink);

            BuildTable(out agentTotalRow, out rivalTotalRow);

            quotes = ArenaUi.Flow(Page, FlexDirection.Row, "final-quotes");
            quotes.style.position = Position.Absolute;
            quotes.style.left = ArenaLayout.PageMargin;
            quotes.style.top = ArenaLayout.Final.BottomTop;
            agentSays = Quote(ArenaText.Get(ArenaTextKey.AgentName), ArenaPalette.AgentText, ArenaPalette.AgentBadge, "final-agent-says");
            ArenaWords rivalName = ArenaText.Get(ArenaTextKey.RivalTitle, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0));
            rivalSays = Quote(rivalName, ArenaPalette.RivalText, ArenaPalette.RivalBadge, "final-rival-says");
            ArenaWords gone = ArenaText.Get(ArenaTextKey.RoundsMissing);
            missing = ui.Text(Page, ArenaLayout.PageMargin, ArenaLayout.Final.BottomTop + 18, $"{gone.Zh}\n{gone.En}", ArenaLayout.Final.TagSize, ArenaPalette.DownText,
                ArenaFontKind.Bold, "final-missing", 900);
            missing.style.whiteSpace = WhiteSpace.Normal;

            VisualElement keyBox = ArenaPages.Column(Page, ArenaLayout.ScreenWidth - ArenaLayout.PageMargin - ArenaLayout.Result.KeyWidth,
                ArenaLayout.Final.BottomTop + 10, ArenaLayout.Result.KeyWidth, "final-key-box");
            keyBox.style.alignItems = Align.Center;
            ui.KeyCap(keyBox, ArenaText.Get(ArenaTextKey.KeyRestart).En, ArenaText.Get(ArenaTextKey.KeyReplay), "final-key");
        }

        /// <summary>总分这一整页；藏着时不显示。</summary>
        public VisualElement Page { get; }

        /// <summary>
        /// 这个函数按这一场的账写好这一页。三个回合都走完时写总分和谁赢；有回合没走时那一行和总分写横线。
        /// </summary>
        public void Show(ArenaSession session, ArenaMatch match)
        {
            model.text = ArenaPages.ModelText(session.ModelName);
            ArenaTrio trio = match.Trio();
            for (int i = 0; i < rows.Count; i++) ShowRow(session, rows[i], ArenaRounds.All[i], match.Report(i), match.Threshold(i));

            bool done = trio != null;
            agentTotal.text = done ? Total(trio.AgentTotalRounded) : ArenaTopBar.Blank;
            rivalTotal.text = done ? Total(trio.OpponentTotalRounded) : ArenaTopBar.Blank;
            agentTotalRow.text = agentTotal.text;
            rivalTotalRow.text = rivalTotal.text;
            ArenaWinner? winner = trio?.Winner;
            agentWin.style.display = winner == ArenaWinner.Agent ? DisplayStyle.Flex : DisplayStyle.None;
            rivalWin.style.display = winner == ArenaWinner.Opponent ? DisplayStyle.Flex : DisplayStyle.None;
            tie.style.display = winner == ArenaWinner.Tie ? DisplayStyle.Flex : DisplayStyle.None;
            agentTotal.style.color = winner == ArenaWinner.Opponent ? ArenaPalette.Loser : ArenaPalette.Ink;
            rivalTotal.style.color = winner == ArenaWinner.Agent ? ArenaPalette.Loser : ArenaPalette.Ink;

            quotes.style.display = done ? DisplayStyle.Flex : DisplayStyle.None;
            missing.style.display = done ? DisplayStyle.None : DisplayStyle.Flex;
            if (done) ShowQuotes(trio);
            Page.style.display = DisplayStyle.Flex;
        }

        /// <summary>这个函数藏起这一页。</summary>
        public void Hide() => Page.style.display = DisplayStyle.None;

        /// <summary>这个函数把总分写成底座舍好的 4 位小数，例如 2.8073。</summary>
        static string Total(decimal rounded) => ArenaFormat.Plain((double)rounded, ArenaScore.Decimals);

        /// <summary>这个函数建一张大牌：头像、名字、大大的总分；智能体在左、对手在右。交出总分那段字和「赢」的标签。</summary>
        Label BigCard(float x, float width, bool agent, Texture2D picture, out Label win)
        {
            VisualElement card = ui.Card(Page, x, ArenaLayout.Final.CardsTop, width, ArenaLayout.Final.CardHeight,
                agent ? ArenaPalette.AgentBadge : ArenaPalette.RivalBadge, ArenaLayout.CardShadow, agent ? "final-agent" : "final-rival");
            ArenaUi.Border(card, 3, ArenaPalette.Ink);
            card.style.flexDirection = agent ? FlexDirection.Row : FlexDirection.RowReverse;
            card.style.alignItems = Align.Center;
            ArenaUi.Pad(card, ArenaLayout.Final.CardPadV, ArenaLayout.Final.CardPadH);
            if (picture != null)
            {
                var image = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.style.width = ArenaLayout.Final.Picture;
                image.style.height = ArenaLayout.Final.Picture;
                card.Add(image);
            }
            VisualElement words = ArenaUi.Flow(card, FlexDirection.Column);
            words.style.marginLeft = agent ? 22 : 0;
            words.style.marginRight = agent ? 0 : 22;
            words.style.alignItems = agent ? Align.FlexStart : Align.FlexEnd;
            words.style.marginRight = agent ? 16 : 22;
            words.style.marginLeft = agent ? 22 : 16;
            ArenaWords name = agent ? ArenaText.Get(ArenaTextKey.AgentName)
                : ArenaText.Get(ArenaTextKey.RivalTitle, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0));
            ui.Inline(words, name.Zh, ArenaLayout.Final.NameSize, agent ? ArenaPalette.AgentText : ArenaPalette.RivalText, ArenaFontKind.Bold, true);
            ui.Inline(words, name.En, ArenaLayout.Final.BodySize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true).style.letterSpacing = 3;
            Label total = ui.Inline(card, "", ArenaLayout.Final.TotalSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
            total.name = agent ? "final-agent-total" : "final-rival-total";
            if (agent) total.style.marginLeft = StyleKeyword.Auto;
            else total.style.marginRight = StyleKeyword.Auto;
            ArenaWords winWords = ArenaText.Get(ArenaTextKey.Win);
            win = ui.Text(Page, agent ? x + width - 150 : x + width - 150, ArenaLayout.Final.CardsTop - 22, $"{winWords.Zh} {winWords.En}", ArenaLayout.Final.BadgeSize,
                ArenaPalette.Ink, ArenaFontKind.Bold, agent ? "final-agent-win" : "final-rival-win", -1, TextAnchor.MiddleCenter, true);
            win.style.backgroundColor = ArenaPalette.Sun;
            ArenaUi.Border(win, 3, ArenaPalette.Ink);
            win.style.borderRightWidth = 3 + ArenaLayout.SmallShadow;
            win.style.borderBottomWidth = 3 + ArenaLayout.SmallShadow;
            ArenaUi.Pad(win, ArenaLayout.Final.BadgePadV, ArenaLayout.Final.BadgePadH);
            win.style.letterSpacing = 2.4f;
            win.style.rotate = new Rotate(4);
            return total;
        }

        /// <summary>这个函数建三回合明细：表头、三行、总分一行。</summary>
        void BuildTable(out Label agentTotalCell, out Label rivalTotalCell)
        {
            VisualElement table = ui.Card(Page, ArenaLayout.PageMargin, ArenaLayout.Final.TableTop, ArenaLayout.PageWidth, ArenaLayout.Final.TableHeight,
                ArenaPalette.Panel, ArenaLayout.CardShadow, "final-table");
            ArenaUi.Border(table, 3, ArenaPalette.Ink);
            table.style.flexDirection = FlexDirection.Column;
            table.style.paddingTop = ArenaLayout.Final.TablePadTop;
            table.style.paddingLeft = ArenaLayout.Final.CardPadH;
            table.style.paddingRight = ArenaLayout.Final.CardPadH;

            VisualElement head = Row(table, false);
            head.style.alignItems = Align.FlexEnd;
            head.style.height = StyleKeyword.Auto;
            head.style.paddingBottom = ArenaLayout.Final.TableHeadGap;
            Heading(Cell(head, ArenaLayout.Final.RoundColumn), ArenaText.Get(ArenaTextKey.ColumnRound));
            Heading(Cell(head, ArenaLayout.Final.GateColumn), ArenaText.Get(ArenaTextKey.ColumnGate));
            ArenaWords agentName = ArenaText.Get(ArenaTextKey.AgentName);
            SideHeading(Cell(head, -1), $"{agentName.Zh} {agentName.En}", ArenaPalette.AgentText);
            ArenaWords rival = ArenaText.Get(ArenaTextKey.RivalTitle, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0));
            SideHeading(Cell(head, -1), $"{rival.Zh} {rival.En}", ArenaPalette.RivalText);

            foreach (ArenaRound round in ArenaRounds.All)
            {
                VisualElement row = Row(table, false);
                var labels = new RowLabels();
                VisualElement name = Cell(row, ArenaLayout.Final.RoundColumn);
                labels.Name = ui.Inline(name, "", ArenaLayout.Final.RowSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
                ui.Inline(name, ArenaText.RoundKind(round).En, ArenaLayout.Pages.TinySize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
                VisualElement gate = Cell(row, ArenaLayout.Final.GateColumn);
                labels.Gate = ui.Inline(gate, "", ArenaLayout.Final.BodySize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, true);
                labels.Verdict = ui.Inline(gate, "", ArenaLayout.Final.BodySize, ArenaPalette.UpText, ArenaFontKind.Bold, true);
                labels.Verdict.name = $"final-verdict-{round.Order}";
                labels.Agent = Numbers(Cell(row, -1), $"final-agent-{round.Order}");
                labels.Rival = Numbers(Cell(row, -1), $"final-rival-{round.Order}");
                rows.Add(labels);
            }

            VisualElement total = Row(table, true);
            VisualElement totalName = Cell(total, ArenaLayout.Final.RoundColumn);
            ArenaWords totalWords = ArenaText.Get(ArenaTextKey.TotalRow), note = ArenaText.Get(ArenaTextKey.TotalNote);
            ui.Inline(totalName, totalWords.Zh, ArenaLayout.Final.RowSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            ui.Inline(totalName, totalWords.En, ArenaLayout.Pages.TinySize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            VisualElement noteCell = Cell(total, ArenaLayout.Final.GateColumn);
            ui.Inline(noteCell, note.Zh, ArenaLayout.Final.BodySize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false);
            ui.Inline(noteCell, note.En, ArenaLayout.Pages.TinySize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            agentTotalCell = Numbers(Cell(total, -1), "final-agent-total-row", true)[0];
            rivalTotalCell = Numbers(Cell(total, -1), "final-rival-total-row", true)[0];
        }

        /// <summary>这个函数放明细的一行；<paramref name="strong"/> 为 true 时上沿是粗线（总分那一行）。</summary>
        static VisualElement Row(VisualElement table, bool strong)
        {
            VisualElement row = ArenaUi.Flow(table, FlexDirection.Row);
            row.style.alignItems = Align.Center;
            row.style.height = ArenaLayout.Final.RowHeight;
            row.style.borderTopWidth = strong ? 3 : 1.5f;
            row.style.borderTopColor = strong ? ArenaPalette.Ink : ArenaPalette.TableRule;
            return row;
        }

        /// <summary>这个函数在一行里放一格：给了宽度就定宽，否则平分剩下的地方。</summary>
        static VisualElement Cell(VisualElement row, float width)
        {
            VisualElement cell = ArenaUi.Flow(row, FlexDirection.Column);
            if (width > 0) cell.style.width = width;
            else cell.style.flexGrow = 1;
            cell.style.flexBasis = width > 0 ? width : 0;
            return cell;
        }

        void Heading(VisualElement cell, ArenaWords words)
        {
            ui.Inline(cell, words.Zh, ArenaLayout.Final.BodySize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true).style.letterSpacing = 2;
            ui.Inline(cell, words.En, ArenaLayout.Pages.TinySize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false).style.letterSpacing = 0.6f;
        }

        /// <summary>这个函数放一边的表头：名字，下面三小格「收益、最深回撤、得分」。</summary>
        void SideHeading(VisualElement cell, string name, Color color)
        {
            Label title = ui.Inline(cell, name, ArenaLayout.Final.HeadSize, color, ArenaFontKind.Bold, true);
            title.style.alignSelf = Align.FlexEnd;
            title.style.paddingRight = ArenaLayout.Final.ScorePadRight;
            VisualElement sub = ArenaUi.Flow(cell, FlexDirection.Row);
            ArenaWords[] heads = { ArenaText.Get(ArenaTextKey.ColumnReturn), ArenaText.Get(ArenaTextKey.ColumnMaxDrawdown), ArenaText.Get(ArenaTextKey.ColumnScore) };
            for (int i = 0; i < heads.Length; i++)
            {
                Label h = ui.Inline(sub, $"{heads[i].Zh} {heads[i].En}", ArenaLayout.Pages.TinySize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false);
                SubCell(h, i);
            }
        }

        /// <summary>
        /// 这个函数放一边的三小格数（收益、最深回撤、得分）；<paramref name="scoreOnly"/> 为 true 时前两格空着（总分那一行）。
        /// 交出放数的那几段字。
        /// </summary>
        Label[] Numbers(VisualElement cell, string name, bool scoreOnly = false)
        {
            VisualElement sub = ArenaUi.Flow(cell, FlexDirection.Row);
            var labels = new List<Label>();
            for (int i = 0; i < 3; i++)
            {
                if (scoreOnly && i < 2)
                {
                    SubCell(ArenaUi.Flow(sub, FlexDirection.Row), i);
                    continue;
                }
                Label value = ui.Inline(sub, "", i == 2 ? ArenaLayout.Final.ScoreSize : ArenaLayout.Final.RowSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                value.name = $"{name}-{i}";
                SubCell(value, i);
                labels.Add(value);
            }
            return labels.ToArray();
        }

        /// <summary>这个函数定一小格的宽：前两格平分，得分那一格宽 104；字都靠右。</summary>
        static void SubCell(VisualElement element, int index)
        {
            if (index == 2)
            {
                element.style.width = ArenaLayout.Final.ScoreCell;
                element.style.flexShrink = 0;
                element.style.marginLeft = ArenaLayout.Final.ScoreGap;
            }
            else
            {
                element.style.flexGrow = 1;
                element.style.flexBasis = 0;
            }
            element.style.unityTextAlign = TextAnchor.MiddleRight;
            element.style.paddingRight = index == 2 ? ArenaLayout.Final.ScorePadRight : 0;
        }

        /// <summary>这个函数写明细的一行：走完的写数和判定，没走的写横线和「没走」。</summary>
        void ShowRow(ArenaSession session, RowLabels row, ArenaRound round, ArenaRoundReport report, double? threshold)
        {
            row.Name.text = $"R{round.Order + 1} · {session.Period(round)} {ArenaText.RoundKind(round).Zh}";
            ArenaWords gate = ArenaPages.GateShort(round.Threshold, threshold);
            row.Gate.text = gate.Zh;
            if (report == null)
            {
                ArenaWords not = ArenaText.Get(ArenaTextKey.NotPlayed);
                row.Verdict.text = $"{not.Zh} {not.En}";
                row.Verdict.style.color = ArenaPalette.InkFaint;
                foreach (Label l in row.Agent) l.text = ArenaTopBar.Blank;
                foreach (Label l in row.Rival) l.text = ArenaTopBar.Blank;
                return;
            }
            ArenaVerdict verdict = report.Score.Verdict;
            ArenaWords words = ArenaPages.VerdictWords(verdict);
            // 回暖回合门槛那一格已经写了「只计分」，判定这一行只写英文
            bool scoreOnly = verdict == ArenaVerdict.NotApplicable;
            row.Verdict.text = scoreOnly ? words.En.ToLowerInvariant() : $"{words.Zh} {words.En}";
            row.Verdict.style.color = scoreOnly ? ArenaPalette.InkFaint : ArenaPages.VerdictColor(verdict);
            int decimals = ArenaFormat.ScoreDecimals(report.Agent.RoundScore, report.Opponent.RoundScore);
            Fill(row.Agent, report.Agent, decimals, !report.OpponentScoredHigher);
            Fill(row.Rival, report.Opponent, decimals, report.OpponentScoredHigher);
        }

        static void Fill(Label[] cells, ArenaSideResult side, int decimals, bool scoreWon)
        {
            cells[0].text = ArenaFormat.SignedPercent(side.Return, 2);
            cells[1].text = ArenaFormat.Percent(side.MaxDrawdown, 2);
            cells[2].text = ArenaFormat.Plain(side.RoundScore, decimals);
            cells[2].style.color = scoreWon ? ArenaPalette.Ink : ArenaPalette.Loser;
        }

        (Label zh, Label en) Quote(ArenaWords who, Color whoColor, Color back, string name)
        {
            (Label zh, Label en) pair = ArenaPages.Quote(quotes, ui, who, whoColor, back, ArenaLayout.Final.QuoteSize, name);
            VisualElement card = pair.zh.parent;
            card.style.width = ArenaLayout.Final.QuoteWidth;
            card.style.marginRight = ArenaLayout.Final.BottomGap;
            return pair;
        }

        /// <summary>
        /// 这个函数写两句话：总分差取底座的 ArenaTrio.AgentLead，谁赢取 ArenaTrio.Winner。
        /// 举例：2.8073 对 2.6351 → 智能体说「平均下来，我多 0.17 分。」，对手说「我三个回合都在睡觉。」
        /// </summary>
        void ShowQuotes(ArenaTrio trio)
        {
            string lead = ArenaFormat.Plain(Math.Abs(trio.AgentLead), 2);
            ArenaWords agent, rival;
            switch (trio.Winner)
            {
                case ArenaWinner.Agent:
                    agent = ArenaText.Get(ArenaTextKey.FinalSayAhead, lead);
                    rival = ArenaText.Get(ArenaTextKey.RivalSlept);
                    break;
                case ArenaWinner.Opponent:
                    agent = ArenaText.Get(ArenaTextKey.FinalSayBehind, lead);
                    rival = ArenaText.Get(ArenaTextKey.RivalSleptWon);
                    break;
                default:
                    agent = ArenaText.Get(ArenaTextKey.FinalSayTie);
                    rival = ArenaText.Get(ArenaTextKey.RivalTie);
                    break;
            }
            agentSays.zh.text = agent.Zh;
            agentSays.en.text = agent.En;
            rivalSays.zh.text = rival.Zh;
            rivalSays.en.text = rival.En;
        }
    }
}
