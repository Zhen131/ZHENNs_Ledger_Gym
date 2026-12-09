// 这个文件管回合结算那一整页：印章、任务和血条、两边七行对比。
// 还有两句话、底下三个回合的进度。
// 它不算数：七行的数、判定、多出的钱、离线几个点、谁的得分高都取自底座的结算单（ArenaRoundReport）。
// 印章、任务和对比表的样子在 ArenaResultParts，试玩的结算页也用它们。
// 一条决定：印章有三种（过关、出局、只计分），结算一出来就盖下来；出局时血条是灰的。
// 2026-12-03 定（W28 68B「做什么」第 3、6 条和「画面上的话」；样子照设计稿 WarmResult、WarmResultOut）。

using System;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是结算一页：建一次，每个回合走完交一次结算单进来。</summary>
    public sealed class ArenaResultScreen
    {
        readonly Label roundTag, title, kind, model, keyCaption;
        readonly ArenaResultMission mission;
        readonly ArenaResultTable table;
        readonly (Label zh, Label en) agentSays, rivalSays;
        readonly ArenaRoundChips chips;

        /// <summary>这个构造函数把结算一页建在 <paramref name="root"/> 上，先藏着。</summary>
        public ArenaResultScreen(VisualElement root, ArenaUi ui, Texture2D agentPicture, Texture2D rivalPicture)
        {
            Page = NewPage(root, ui, "result");
            (roundTag, title, kind) = Header(Page, ui, "result");
            model = ArenaPages.ModelBadge(Page, ui, ArenaLayout.Result.HeaderTop + 32, "result-model");

            VisualElement left = ArenaPages.Column(Page, ArenaLayout.PageMargin, ArenaLayout.Result.BodyTop, ArenaLayout.Result.LeftWidth, "result-left");
            mission = new ArenaResultMission(left, ui, "result");
            table = new ArenaResultTable(Page, ui, "result", ArenaLayout.Result.TableLeft, ArenaLayout.Result.BodyTop, ArenaLayout.Result.TableWidth,
                new[]
                {
                    new ArenaResultColumn("agent", agentPicture, ArenaText.Get(ArenaTextKey.AgentName), ArenaPalette.AgentText),
                    new ArenaResultColumn("rival", rivalPicture, RivalTitle(), ArenaPalette.RivalText),
                });

            VisualElement quotes = ArenaPages.Column(Page, ArenaLayout.Result.QuotesLeft, ArenaLayout.Result.BodyTop, ArenaLayout.Result.QuotesWidth, "result-quotes");
            agentSays = ArenaPages.Quote(quotes, ui, ArenaText.Get(ArenaTextKey.AgentName), ArenaPalette.AgentText, ArenaPalette.AgentBadge,
                ArenaLayout.Result.QuoteSize, "result-agent-says");
            VisualElement gap = ArenaUi.Flow(quotes, FlexDirection.Column);
            gap.style.height = ArenaLayout.Result.QuoteGap;
            rivalSays = ArenaPages.Quote(quotes, ui, RivalTitle(), ArenaPalette.RivalText, ArenaPalette.RivalBadge, ArenaLayout.Result.QuoteSize,
                "result-rival-says");

            chips = new ArenaRoundChips(Page, ui, ArenaLayout.Result.ChipsTop, "result-chips");
            keyCaption = KeyBox(Page, ui, ArenaText.Get(ArenaTextKey.KeyNextRound), "result");
        }

        /// <summary>结算这一整页；藏着时不显示。</summary>
        public VisualElement Page { get; }
        /// <summary>印章盖下来的那个动效（测试读它的进度）。</summary>
        public ArenaTween StampPress => mission.StampPress;

        /// <summary>
        /// 这个函数建一张结算样子的整页：方格底和右上角的淡黄大圆，先藏着。试玩的结算页也用它。
        /// </summary>
        public static VisualElement NewPage(VisualElement root, ArenaUi ui, string name) =>
            ArenaPages.NewPage(root, ui, name, p =>
            {
                ArenaPages.Grid(p, 0.06f);
                ArenaPages.Disc(p, ArenaLayout.Result.SunCentre, ArenaLayout.Result.SunRadius, ArenaPalette.Fade(ArenaPalette.Sun, 0.55f));
            });

        /// <summary>这个函数放结算页顶上的回合牌、回合名和行情，交出三段字。试玩的结算页也用它。</summary>
        public static (Label tag, Label title, Label kind) Header(VisualElement page, ArenaUi ui, string prefix)
        {
            VisualElement header = ArenaPages.Column(page, ArenaLayout.PageMargin, ArenaLayout.Result.HeaderTop, 900, $"{prefix}-header");
            Label tag = ui.DarkTag(header, "", ArenaLayout.Result.TagSize, ArenaLayout.Result.TagSpacing, $"{prefix}-round");
            VisualElement name = ArenaUi.Flow(header, FlexDirection.Row);
            name.style.alignItems = Align.FlexEnd;
            name.style.marginTop = ArenaLayout.Result.LineGap;
            Label title = ui.Inline(name, "", ArenaLayout.Result.TitleSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            title.name = $"{prefix}-title";
            title.style.letterSpacing = ArenaLayout.Result.TitleSpacing;
            Label kind = ui.Inline(name, "", ArenaLayout.Result.KindSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
            kind.style.letterSpacing = ArenaLayout.Result.KindSpacing;
            kind.style.marginLeft = ArenaLayout.Result.KindGap;
            kind.style.marginBottom = ArenaLayout.Result.KindLift;
            return (tag, title, kind);
        }

        /// <summary>这个函数写结算页顶上那三段字：第几回合 · 结算、回合名、行情。</summary>
        public static void WriteHeader(ArenaSession session, ArenaRound round, Label tag, Label title, Label kind)
        {
            ArenaWords roundOf = ArenaText.Get(ArenaTextKey.RoundOf, round.Order + 1, ArenaRounds.All.Count);
            ArenaWords resultTag = ArenaText.Get(ArenaTextKey.ResultTag);
            ArenaWords name = ArenaText.RoundKind(round);
            tag.text = $"{roundOf.En} · {resultTag.Join(" ")}";
            title.text = $"{session.Period(round)} {name.Main}";
            ArenaUi.ShowSub(kind, name);
            kind.text = kind.text.ToUpperInvariant();
        }

        /// <summary>这个函数在页面右下角放空格的键帽和说明，交出说明那段字。试玩的结算页也用它。</summary>
        public static Label KeyBox(VisualElement page, ArenaUi ui, ArenaWords caption, string prefix)
        {
            ArenaWords space = ArenaText.Get(ArenaTextKey.KeySpace);
            VisualElement keyBox = ArenaPages.Column(page, ArenaLayout.ScreenWidth - ArenaLayout.PageMargin - ArenaLayout.Result.KeyWidth,
                ArenaLayout.Result.ChipsTop, ArenaLayout.Result.KeyWidth, $"{prefix}-key-box");
            keyBox.style.alignItems = Align.Center;
            Label line = ui.KeyCap(keyBox, space.Join(" "), caption, $"{prefix}-key");
            line.name = $"{prefix}-key-caption";
            return line;
        }

        /// <summary>对手的名字「永远 50%」。</summary>
        public static ArenaWords RivalTitle() => ArenaText.Get(ArenaTextKey.RivalTitle, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0));

        /// <summary>
        /// 这个函数按一张结算单写好这一页，并从头播盖章的动效。
        /// <paramref name="match"/> 给底下三个回合的进度；<paramref name="days"/> 是这一回合走了几天。
        /// </summary>
        public void Show(ArenaSession session, ArenaRoundReport report, ArenaMatch match, int days)
        {
            ArenaRound round = report.Round;
            WriteHeader(session, round, roundTag, title, kind);
            model.text = ArenaPages.ModelText(session.ModelName);
            mission.Show(report, ArenaPalette.Agent);
            table.Show(new[] { report.Agent, report.Opponent }, days);
            ShowQuotes(report);
            chips.Show(session, match);
            bool last = round.Order == ArenaRounds.All.Count - 1;
            ArenaWords next = ArenaText.Get(last ? ArenaTextKey.KeyFinalScore : ArenaTextKey.KeyNextRound);
            keyCaption.text = next.Join(" ");
            Page.style.display = DisplayStyle.Flex;
        }

        /// <summary>这个函数把盖章的动效往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds) => mission.Tick(seconds);

        /// <summary>这个函数让印章马上落定（截图用）。</summary>
        public void FinishMotion() => mission.FinishMotion();

        /// <summary>这个函数藏起这一页。</summary>
        public void Hide() => Page.style.display = DisplayStyle.None;

        /// <summary>这个函数读对比表某一行两边的字（测试用）：0 是年底资产，6 是回合得分。</summary>
        public (string agent, string rival) Row(int index) => (table.Cell(index, 0), table.Cell(index, 1));

        /// <summary>
        /// 这个函数写两句话。智能体：出局时说换了几次档还是掉过了线，否则说比对手多或少多少钱。
        /// 对手：得分比智能体高时说得分还比你高，否则说这一回合算你的。
        /// </summary>
        void ShowQuotes(ArenaRoundReport r)
        {
            ArenaWords agent = r.KnockedOut ? ArenaText.Get(ArenaTextKey.SayOut, ArenaFormat.Count(r.Agent.DialChanges))
                : ArenaText.Get(r.EquityLead >= 0 ? ArenaTextKey.SayAhead : ArenaTextKey.SayBehind, ArenaFormat.Money(Math.Abs(r.EquityLead)));
            ArenaWords rival = ArenaText.Get(r.OpponentScoredHigher ? ArenaTextKey.RivalSaysHigher : ArenaTextKey.RivalSaysYours);
            agentSays.zh.text = agent.Main;
            ArenaUi.ShowSub(agentSays.en, agent);
            rivalSays.zh.text = rival.Main;
            ArenaUi.ShowSub(rivalSays.en, rival);
        }
    }
}
