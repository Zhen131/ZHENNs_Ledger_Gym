// 这个文件管试玩走完后的结算页：印章按人的结果盖，中间三列对比表，右边是名次。
// 版式照回合结算（ArenaResultScreen），印章、任务和表用同一份零件。
// 它不算数：判定、七行的数都取自底座的结算单，名次按年底资产排。
// 一条决定：三列表头不放小头像，三列才放得下；没选模型时只有人和对手两列。
// 2026-12-03 定（W28 69B「做什么」第 6 条）。

using System.Collections.Generic;
using Gym.Core.Arena;
using UnityEngine;
using UnityEngine.UIElements;
using P = Gym.Runtime.Arena.ArenaLayout.Play;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是试玩的结算页：建一次，开局时定几列，走完交结算单进来。</summary>
    public sealed class ArenaPlayResultScreen
    {
        readonly ArenaUi ui;
        readonly VisualElement page, left, standings;
        readonly Label roundTag, title, kind, model;
        readonly ArenaResultMission mission;
        readonly List<(Label place, Label name, Label equity)> rows = new List<(Label, Label, Label)>();
        ArenaResultTable table;
        bool tableHasAgent;

        /// <summary>这个构造函数把结算页建在 <paramref name="root"/> 上，先藏着。</summary>
        public ArenaPlayResultScreen(VisualElement root, ArenaUi ui)
        {
            this.ui = ui;
            page = ArenaResultScreen.NewPage(root, ui, "play-result");
            (roundTag, title, kind) = ArenaResultScreen.Header(page, ui, "play-result");
            model = ArenaPages.ModelBadge(page, ui, ArenaLayout.Result.HeaderTop + 32, "play-result-model");
            left = ArenaPages.Column(page, ArenaLayout.PageMargin, ArenaLayout.Result.BodyTop, ArenaLayout.Result.LeftWidth, "play-result-left");
            mission = new ArenaResultMission(left, ui, "play-result");
            standings = ArenaPages.Column(page, P.ResultStandingsLeft, ArenaLayout.Result.BodyTop, P.ResultStandingsWidth, "play-result-standings");
            ArenaResultScreen.KeyBox(page, ui, ArenaText.Get(ArenaTextKey.KeyPlayAgain), "play-result");
        }

        /// <summary>结算这一整页；藏着时不显示。</summary>
        public VisualElement Page => page;
        /// <summary>印章盖下来的那个动效。</summary>
        public ArenaTween StampPress => mission.StampPress;
        /// <summary>这一页正开着。</summary>
        public bool Shown => page.style.display == DisplayStyle.Flex;

        /// <summary>
        /// 这个函数按走完的一局写好这一页，并从头播盖章的动效。
        /// <paramref name="player"/> 是人的结算单（Agent 那一边是人）；<paramref name="agent"/> 是智能体的，没选模型时是 null。
        /// </summary>
        public void Show(ArenaSession session, ArenaRoundReport player, ArenaRoundReport agent, int days)
        {
            ArenaResultScreen.WriteHeader(session, player.Round, roundTag, title, kind);
            model.text = agent == null ? ArenaText.Get(ArenaTextKey.PlayNoModel).Zh + " · " + ArenaText.Get(ArenaTextKey.PlayNoModel).En
                : ArenaPages.ModelText(session.ModelName);
            mission.Show(player, ArenaPalette.Player);
            UseTable(agent != null);
            var sides = new List<ArenaSideResult> { player.Agent };
            if (agent != null) sides.Add(agent.Agent);
            sides.Add(player.Opponent);
            table.Show(sides, days);
            ShowStandings(player, agent);
            page.style.display = DisplayStyle.Flex;
        }

        /// <summary>这个函数藏起这一页。</summary>
        public void Hide() => page.style.display = DisplayStyle.None;

        /// <summary>这个函数把盖章的动效往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds) => mission.Tick(seconds);

        /// <summary>这个函数让印章马上落定（截图用）。</summary>
        public void FinishMotion() => mission.FinishMotion();

        /// <summary>这个函数读对比表某一行某一列的字（测试用）：列 0 是人，最后一列是对手。</summary>
        public string Cell(int row, int column) => table.Cell(row, column);

        /// <summary>这个函数读名次第 <paramref name="index"/> 行的名字和资产（测试用）。</summary>
        public (string name, string equity) Standing(int index) => (rows[index].name.text, rows[index].equity.text);

        /// <summary>这个函数读名次第 <paramref name="index"/> 行写的名次数字（测试用）。</summary>
        public string Place(int index) => rows[index].place.text;

        /// <summary>这个函数按有没有智能体建对比表：三列或两列；列数没变就不重建。</summary>
        void UseTable(bool hasAgent)
        {
            if (table != null && tableHasAgent == hasAgent) return;
            page.Q<VisualElement>("play-result-table")?.RemoveFromHierarchy();
            var heads = new List<ArenaResultColumn>
            {
                new ArenaResultColumn("player", null, ArenaText.Get(ArenaTextKey.PlayerShort), ArenaPalette.PlayerText),
            };
            if (hasAgent) heads.Add(new ArenaResultColumn("agent", null, ArenaText.Get(ArenaTextKey.AgentShort), ArenaPalette.AgentText));
            heads.Add(new ArenaResultColumn("rival", null, ArenaResultScreen.RivalTitle(), ArenaPalette.RivalText));
            table = new ArenaResultTable(page, ui, "play-result", P.ResultTableLeft, ArenaLayout.Result.BodyTop, P.ResultTableWidth, heads);
            tableHasAgent = hasAgent;
        }

        /// <summary>这个函数写右边的名次：按年底资产从高到低，并列的数字相同，第一名的方块是黄的。</summary>
        void ShowStandings(ArenaRoundReport player, ArenaRoundReport agent)
        {
            standings.Clear();
            rows.Clear();
            ArenaWords head = ArenaText.Get(ArenaTextKey.FinalStandings);
            ui.Inline(standings, $"{head.Zh} {head.En}", ArenaLayout.Pages.BadgeSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true).style.letterSpacing = 2;
            ArenaWords note = ArenaText.Get(ArenaTextKey.RowFinalEquity);
            ui.Inline(standings, $"{note.Zh} · {note.En}", ArenaLayout.Pages.TinySize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false).style.marginBottom = 10;
            var sides = new List<(ArenaSide side, double equity)> { (ArenaSide.Player, player.Agent.FinalEquity) };
            if (agent != null) sides.Add((ArenaSide.Agent, agent.Agent.FinalEquity));
            sides.Add((ArenaSide.Rival, player.Opponent.FinalEquity));
            List<ArenaStanding> ranking = ArenaPlayRules.Standings(sides);
            for (int i = 0; i < ranking.Count; i++)
            {
                VisualElement row = ArenaUi.Flow(standings, FlexDirection.Row, $"play-result-standing-{i}");
                row.style.alignItems = Align.Center;
                row.style.height = P.ResultStandingRow;
                row.style.borderBottomWidth = 1.5f;
                row.style.borderBottomColor = ArenaPalette.TableRule;
                Label place = ui.Inline(row, ranking[i].Place.ToString(System.Globalization.CultureInfo.InvariantCulture), ArenaLayout.Play.ResultStandingSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                place.style.backgroundColor = ranking[i].Place == 1 ? ArenaPalette.Sun : ArenaPalette.Panel;
                ArenaUi.Border(place, 2, ArenaPalette.Ink);
                place.style.width = 38;
                place.style.unityTextAlign = TextAnchor.MiddleCenter;
                place.style.marginRight = 12;
                (ArenaWords name, Color color, Color _) = ArenaPlayView.Look(ranking[i].Side);
                VisualElement words = ArenaUi.Flow(row, FlexDirection.Column);
                words.style.flexGrow = 1;
                Label zh = ui.Inline(words, name.Zh, ArenaLayout.Play.ResultNameSize, color, ArenaFontKind.Bold, true);
                ui.Inline(words, name.En, ArenaLayout.Play.ResultNameEnSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
                Label equity = ui.Inline(row, ArenaFormat.Money(ranking[i].Equity), ArenaLayout.Play.ResultStandingSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                equity.name = $"play-result-standing-equity-{i}";
                zh.name = $"play-result-standing-name-{i}";
                rows.Add((place, zh, equity));
            }
        }
    }
}
