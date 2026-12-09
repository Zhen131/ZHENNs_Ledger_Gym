// 这个文件管试玩画面右边那一栏「轮到你了」。
// 从上往下：三张带键帽的档位卡、实际仓位和允许的偏离、这一刻三方各拿多少。
// 再往下：和智能体一样的行情数、现在的名次、按现在的速度多久走完一回合。
// 它不算数：仓位、目标、行情数都取自底座每天那一份，名次按资产排。
// 行情数是模型看到的原数。
// 一条决定：行情数和观战右栏「看」一样写原数，不换算成百分比。
// 2026-12-03 定（W28 69B「做什么」第 5 条；67C 派活会话裁决第 1 条：显示模型看到的原数）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;
using P = Gym.Runtime.Arena.ArenaLayout.Play;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是「轮到你了」那一栏：建一次，开局时定几方，每天重写。</summary>
    public sealed class ArenaMovePanel
    {
        /// <summary>行情数那一行的四个涨跌（观测分组名），按 1 天、1 周、30 天、90 天排。</summary>
        static readonly string[] ReturnGroups = { "return-1-day", "return-1-week", "return-30-days", "return-90-days" };
        /// <summary>行情数下面两格（观测分组名）：30 天波动、离 90 天高点。</summary>
        static readonly string[] OtherGroups = { "volatility", "price-drawdown-90-days" };
        /// <summary>三张档位卡下面的字：少拿、一半、多拿。</summary>
        static readonly ArenaTextKey[] LevelWords = { ArenaTextKey.LevelLight, ArenaTextKey.LevelHalf, ArenaTextKey.LevelHeavy };

        readonly ArenaUi ui;
        readonly VisualElement column, holds, standings;
        readonly List<(VisualElement card, Label value, Label words)> dials = new List<(VisualElement, Label, Label)>();
        readonly VisualElement band, marker;
        readonly Label bandNote, bandNoteEn, paceZh, paceEn, sameZh, sameEn;
        readonly Dictionary<string, Label> market = new Dictionary<string, Label>();
        readonly List<(ArenaSide side, VisualElement fill, Label value)> holdRows = new List<(ArenaSide, VisualElement, Label)>();
        readonly List<(Label place, Label name, Label en, Label equity)> standingRows = new List<(Label, Label, Label, Label)>();
        float width;

        /// <summary>这个构造函数把这一栏建在 <paramref name="root"/> 上。</summary>
        public ArenaMovePanel(VisualElement root, ArenaUi ui)
        {
            this.ui = ui;
            Rect r = ArenaLayout.RightColumn;
            column = ui.Box(root, r.x, r.y, r.width, r.height, ArenaPalette.PanelWarm, "move-panel");
            ui.Box(column, 0, 0, 2, r.height, ArenaPalette.Ink);
            width = r.width - 2 * P.PanelSide;
            float x = P.PanelSide, y = P.PanelTop;

            ArenaWords title = ArenaText.Get(ArenaTextKey.YourMove);
            ui.Text(column, x, y, title.Main, 24, ArenaPalette.PlayerText, ArenaFontKind.Bold, "move-title", -1, TextAnchor.UpperLeft, true);
            Label en = ui.Text(column, x, y + 9, title.Sub, 13, ArenaPalette.InkSoft, ArenaFontKind.Bold, null, width, TextAnchor.UpperRight, true);
            en.style.letterSpacing = 2.4f;
            y += 32 + P.PanelGap;

            float cardWidth = (width - 4 - 2 * P.DialGap) / 3;
            for (int i = 0; i < LevelWords.Length; i++)
            {
                float cx = x + i * (cardWidth + P.DialGap);
                VisualElement card = ui.Box(column, cx, y, cardWidth, P.DialHeight, ArenaPalette.Panel, $"dial-{i}");
                ArenaUi.Border(card, 2, ArenaPalette.Ink);
                VisualElement cap = ui.Box(card, 6, 6, P.KeyCap, P.KeyCap, ArenaPalette.Sun);
                ArenaUi.Border(cap, 2, ArenaPalette.Ink);
                ui.Text(cap, 0, 2, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 16, ArenaPalette.Ink, ArenaFontKind.Mono,
                    $"dial-key-{i}", P.KeyCap - 4, TextAnchor.UpperCenter, true);
                Label value = ui.Text(card, 0, 42, "", 34, ArenaPalette.InkSoft, ArenaFontKind.Mono, $"dial-value-{i}", cardWidth - 4, TextAnchor.UpperCenter, true);
                ArenaWords w = ArenaText.Get(LevelWords[i]);
                Label words = ui.Text(card, 0, 80, w.Join(" · "), 12, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, $"dial-words-{i}",
                    cardWidth - 4, TextAnchor.UpperCenter, true);
                dials.Add((card, value, words));
            }
            y += P.DialHeight + P.DialGap;

            VisualElement slider = ui.Box(column, x, y, width, P.BandHeight, null, "move-band");
            VisualElement track = ui.Box(slider, 0, 9, width, 6, ArenaPalette.Track);
            ArenaUi.Border(track, 1, ArenaPalette.Ink);
            band = ui.Box(slider, 0, 3, 0, 18, ArenaPalette.Fade(ArenaPalette.Player, 0.25f), "move-band-box");
            band.style.borderLeftWidth = 2;
            band.style.borderRightWidth = 2;
            band.style.borderLeftColor = ArenaPalette.PlayerText;
            band.style.borderRightColor = ArenaPalette.PlayerText;
            marker = ui.Box(slider, 0, 0, 4, P.BandHeight, ArenaPalette.Ink, "move-band-marker");
            y += P.BandHeight + 6;
            bandNote = ui.Text(column, x, y, "", 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "move-note", width);
            bandNote.style.whiteSpace = WhiteSpace.Normal;
            bandNoteEn = ui.Text(column, x, y + 19, ArenaText.Get(ArenaTextKey.PlayBandNote).Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium,
                "move-note-en", width);
            bandNoteEn.style.whiteSpace = WhiteSpace.Normal;
            y += 48 + P.PanelGap;

            holds = Card(x, y, 3 * P.HoldRow + 24, ArenaText.Get(ArenaTextKey.WhoHolds), "holds");
            y += 3 * P.HoldRow + 24 + P.PanelGap + 6;

            sameZh = ui.Text(column, x, y, "", 15, ArenaPalette.Ink, ArenaFontKind.Bold, "same-info", -1, TextAnchor.UpperLeft, true);
            sameEn = ui.Text(column, x, y + 3, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, "same-info-en", width, TextAnchor.UpperRight);
            y += 24;
            BuildMarket(x, y);
            y += P.MarketRow + 6 + 32 + P.PanelGap;

            standings = Card(x, y, 3 * P.StandingRow + 22, ArenaText.Get(ArenaTextKey.Standings), "standings");

            float footer = r.height - 14 - 34;
            paceZh = ui.Text(column, x, footer, "", 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "move-pace", width);
            paceZh.style.whiteSpace = WhiteSpace.Normal;
            paceEn = ui.Text(column, x, footer + 18, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, "move-pace-en", width);
        }

        /// <summary>这个函数按这一局有几方，重建「这一刻谁拿多少」和名次的几行。</summary>
        public void UseCast(bool hasAgent)
        {
            // 没有智能体时不说「和智能体一样」（2026-12-03 第 69 批验收建议第 2 条）
            ArenaWords same = ArenaText.Get(hasAgent ? ArenaTextKey.SameInfo : ArenaTextKey.SameInfoNoAgent);
            sameZh.text = same.Main;
            sameEn.text = same.Sub;
            holdRows.Clear();
            ClearRows(holds);
            var sides = new List<ArenaSide> { ArenaSide.Player };
            if (hasAgent) sides.Add(ArenaSide.Agent);
            sides.Add(ArenaSide.Rival);
            float inner = width - 24;
            for (int i = 0; i < sides.Count; i++)
            {
                float y = 18 + i * P.HoldRow;
                (ArenaWords name, Color text, Color fill) = ArenaPlayView.Look(sides[i]);
                ui.Text(holds, 10, y, name.Main, 14, text, ArenaFontKind.Bold, null, -1, TextAnchor.UpperLeft, true);
                ui.Text(holds, 10, y + 15, name.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
                VisualElement track = ui.Box(holds, 10 + P.HoldName, y + 8, inner - P.HoldName - P.HoldValue - 8, 12, ArenaPalette.Track);
                ArenaUi.Border(track, 1.5f, ArenaPalette.Ink);
                VisualElement bar = ui.Box(track, 0, 0, 0, 9, fill, $"hold-{sides[i]}");
                Label value = ui.Text(holds, inner - P.HoldValue + 10, y + 4, "", 16, ArenaPalette.Ink, ArenaFontKind.Mono, $"hold-{sides[i]}-value",
                    P.HoldValue, TextAnchor.UpperRight, true);
                holdRows.Add((sides[i], bar, value));
            }

            standingRows.Clear();
            ClearRows(standings);
            for (int i = 0; i < sides.Count; i++)
            {
                float y = 16 + i * P.StandingRow;
                VisualElement box = ui.Box(standings, 10, y + 6, P.StandingBox, P.StandingBox, ArenaPalette.Panel, $"standing-box-{i}");
                ArenaUi.Border(box, 2, ArenaPalette.Ink);
                Label place = ui.Text(box, 0, 2, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 16, ArenaPalette.Ink,
                    ArenaFontKind.Mono, $"standing-place-{i}", P.StandingBox - 4, TextAnchor.UpperCenter, true);
                Label name = ui.Text(standings, 52, y + 3, "", 16, ArenaPalette.Ink, ArenaFontKind.Bold, $"standing-name-{i}", -1, TextAnchor.UpperLeft, true);
                Label en = ui.Text(standings, 52, y + 22, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Medium, $"standing-en-{i}");
                Label equity = ui.Text(standings, 0, y + 8, "", 20, ArenaPalette.Ink, ArenaFontKind.Mono, $"standing-equity-{i}", inner + 10,
                    TextAnchor.UpperRight, true);
                if (i + 1 < sides.Count) ui.Box(standings, 10, y + P.StandingRow - 1, inner, 1, ArenaPalette.Rule);
                standingRows.Add((place, name, en, equity));
            }
        }

        /// <summary>
        /// 这个函数按这一天重写这一栏。<paramref name="frame"/> 是人的那一份（Agent 那一边是人）；
        /// <paramref name="agentDay"/> 是智能体同一天的数（没有时是 null）；<paramref name="ranking"/> 是按资产排好的名次；
        /// <paramref name="level"/> 是人下一天要用的档（刚按的键马上亮）。
        /// </summary>
        public void Show(ArenaFrame frame, ArenaDay agentDay, IReadOnlyList<ArenaStanding> ranking, int level)
        {
            ArenaDay day = frame.Day;
            IReadOnlyList<double> levels = frame.Session.Levels;
            for (int i = 0; i < dials.Count; i++)
            {
                bool on = i == level;
                dials[i].value.text = ArenaFormat.Percent(levels[i], 0);
                dials[i].card.style.backgroundColor = on ? ArenaPalette.Player : ArenaPalette.Panel;
                dials[i].value.style.color = on ? ArenaPalette.Panel : ArenaPalette.InkSoft;
                dials[i].words.style.color = on ? ArenaPalette.Panel : ArenaPalette.InkSoft;
                dials[i].card.style.borderRightWidth = on ? 6 : 2;
                dials[i].card.style.borderBottomWidth = on ? 6 : 2;
            }

            double target = levels[level];
            band.style.left = Length.Percent(100 * (float)(target - Baselines.OpponentBand));
            band.style.width = Length.Percent(100 * (float)(2 * Baselines.OpponentBand));
            marker.style.display = day == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (day != null) marker.style.left = Length.Percent(100 * (float)day.Agent.Position);
            marker.style.translate = new Translate(-2, 0);
            string position = day == null ? ArenaTopBar.Blank : ArenaFormat.Percent(day.Agent.Position, 1);
            bandNote.text = ArenaText.Get(ArenaTextKey.PlayBandNote, position).Main;

            foreach ((ArenaSide side, VisualElement fill, Label value) in holdRows)
            {
                ArenaDay source = side == ArenaSide.Agent ? agentDay : day;
                ArenaSideDay account = source == null ? null : side == ArenaSide.Rival ? source.Opponent : source.Agent;
                fill.style.width = Length.Percent(account == null ? 0 : 100 * (float)account.Position);
                double? goal = source == null ? (double?)null : side == ArenaSide.Rival ? Baselines.OpponentMiddleLevel : source.Target;
                value.text = goal.HasValue ? ArenaFormat.Percent(goal.Value, 0) : ArenaTopBar.Blank;
            }

            ShowMarket(frame);
            for (int i = 0; i < standingRows.Count && i < ranking.Count; i++)
            {
                (ArenaWords name, Color text, Color _) = ArenaPlayView.Look(ranking[i].Side);
                standingRows[i].place.text = ranking[i].Place.ToString(System.Globalization.CultureInfo.InvariantCulture);
                standingRows[i].place.parent.style.backgroundColor = ranking[i].Place == 1 ? ArenaPalette.Sun : ArenaPalette.Panel;
                standingRows[i].name.text = name.Main;
                standingRows[i].name.style.color = text;
                standingRows[i].en.text = name.Sub;
                standingRows[i].equity.text = ArenaFormat.Money(ranking[i].Equity);
            }

            float speed = frame.Status.DaysPerSecond;
            double seconds = frame.DayCount / Math.Max(speed, 1e-6);
            ArenaWords pace = seconds < 60 ? ArenaText.Get(ArenaTextKey.PlayPaceFast, frame.DayCount)
                : ArenaText.Get(ArenaTextKey.PlayPace, frame.DayCount, Math.Round(seconds / 60, MidpointRounding.AwayFromZero));
            paceZh.text = pace.Main;
            paceEn.text = pace.Sub;
        }

        /// <summary>这个函数建行情数：一行四个涨跌，下面两格波动和离 90 天高点。</summary>
        void BuildMarket(float x, float y)
        {
            VisualElement row = ui.Box(column, x, y, width, P.MarketRow, ArenaPalette.Panel, "market");
            ArenaUi.Border(row, 1.5f, ArenaPalette.Ink);
            ArenaWords returns = ArenaText.Get(ArenaTextKey.Returns);
            ui.Text(row, 8, 3, returns.Main, 14, ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
            ui.Text(row, 8, 20, returns.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
            ArenaTextKey[] heads = { ArenaTextKey.ReturnDay, ArenaTextKey.ReturnWeek, ArenaTextKey.Return30, ArenaTextKey.Return90 };
            float cell = (width - 3 - P.MarketLabel) / heads.Length;
            for (int i = 0; i < heads.Length; i++)
            {
                float cx = P.MarketLabel + i * cell;
                ArenaWords h = ArenaText.Get(heads[i]);
                ui.Text(row, cx, 3, h.Join("·"), 11, ArenaPalette.InkFaint, ArenaFontKind.Mono, null, cell, TextAnchor.UpperCenter);
                market[ReturnGroups[i]] = ui.Text(row, cx, 18, "", 13, ArenaPalette.Ink, ArenaFontKind.Mono, $"market-{ReturnGroups[i]}", cell,
                    TextAnchor.UpperCenter, true);
            }
            float half = (width - 14) / 2;
            for (int i = 0; i < OtherGroups.Length; i++)
            {
                float cx = x + i * (half + 14);
                ArenaWords w = ArenaText.Get(ArenaText.Group(OtherGroups[i]).key);
                ui.Text(column, cx, y + P.MarketRow + 6, w.Main, ArenaLayout.ByLanguage(14, 12), ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
                ui.Text(column, cx, y + P.MarketRow + 22, w.Sub, 11, ArenaPalette.InkFaint, ArenaFontKind.Medium);
                market[OtherGroups[i]] = ui.Text(column, cx, y + P.MarketRow + 10, "", 15, ArenaPalette.Ink, ArenaFontKind.Mono,
                    $"market-{OtherGroups[i]}", half, TextAnchor.UpperRight, true);
                ui.Box(column, cx, y + P.MarketRow + 38, half, 1, ArenaPalette.Rule);
            }
        }

        /// <summary>这个函数写行情数：从人这一天的观测里按分组取原数；这一档观测没有的组写横线。</summary>
        void ShowMarket(ArenaFrame frame)
        {
            ArenaDay day = frame.Day;
            var at = new Dictionary<string, int>();
            foreach (ObservationGroup g in ObservationGroups.For(frame.Session.ObservationSet)) at[g.Name] = g.First;
            foreach (KeyValuePair<string, Label> pair in market)
            {
                bool has = day != null && at.TryGetValue(pair.Key, out int index) && index < day.Observation.Count;
                float v = has ? day.Observation[at[pair.Key]] : 0;
                pair.Value.text = has ? ArenaFormat.Raw(v) : ArenaTopBar.Blank;
                bool returnRow = Array.IndexOf(ReturnGroups, pair.Key) >= 0;
                pair.Value.style.color = !has || !returnRow ? ArenaPalette.Ink : v >= 0 ? ArenaPalette.UpText : ArenaPalette.DownText;
            }
        }

        /// <summary>这个函数放一张带小标题的白卡片，交出卡片本身。</summary>
        VisualElement Card(float x, float y, float height, ArenaWords title, string name)
        {
            VisualElement card = ui.Card(column, x, y, width - 4, height, ArenaPalette.Panel, ArenaLayout.SmallShadow, name);
            (Label zh, Label en) pair = ui.Pair(column, x + 12, y - 12, title, 14, ArenaPalette.Ink, 12);
            VisualElement row = pair.zh.parent;
            row.style.backgroundColor = ArenaPalette.PanelWarm;
            row.style.paddingLeft = 8;
            row.style.paddingRight = 8;
            return card;
        }

        /// <summary>这个函数清掉卡片里的行，留下卡片本身。</summary>
        static void ClearRows(VisualElement card) => card.Clear();
    }
}
