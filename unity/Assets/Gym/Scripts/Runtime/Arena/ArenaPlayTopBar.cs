// 这个文件管试玩画面最上面一条：人、智能体、对手三块，右边回合牌。
// 每块有头像、名字、收益、资产、血条和两个回撤读数；没选模型时只有人和对手两块。
// 它不算数：资产、收益、回撤、门槛都取自底座，这里只写成字、按比例画条。
// 一条决定：人那一块是粉底卡片，排在最左；出局线只在熊市回合画。
// 2026-12-03 定（W28 69B「做什么」第 5 条；样子照设计稿 WarmPlay）。

using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;
using P = Gym.Runtime.Arena.ArenaLayout.Play;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是试玩的顶栏：建一次，开局时定几块，每天按底座的数重写。</summary>
    public sealed class ArenaPlayTopBar
    {
        readonly Block player, agent, rival;
        readonly Label roundLine, title, day, outNote;
        readonly VisualElement progress;

        /// <summary>这个构造函数把顶栏建在 <paramref name="root"/> 上，三块都建好，开局时再定显示几块。</summary>
        public ArenaPlayTopBar(VisualElement root, ArenaUi ui, Texture2D playerPicture, Texture2D agentPicture, Texture2D rivalPicture)
        {
            Rect r = ArenaLayout.TopBar;
            VisualElement bar = ui.Box(root, r.x, r.y, r.width, r.height, ArenaPalette.PanelWarm, "top-bar");
            ui.Box(bar, 0, r.height - 2, r.width, 2, ArenaPalette.Ink);
            player = new Block(bar, ui, "player", playerPicture, ArenaText.Get(ArenaTextKey.PlayerName), ArenaPalette.PlayerText,
                ArenaPalette.Player, ArenaPalette.PlayerBack, true);
            agent = new Block(bar, ui, "agent", agentPicture, ArenaText.Get(ArenaTextKey.AgentName), ArenaPalette.AgentText,
                ArenaPalette.Agent, ArenaPalette.AgentBadge, false);
            rival = new Block(bar, ui, "rival", rivalPicture,
                ArenaText.Get(ArenaTextKey.RivalName, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0)), ArenaPalette.RivalText,
                ArenaPalette.Rival, ArenaPalette.RivalBadge, false);

            float cx = r.width - P.TopInset - P.RoundCard, w = P.RoundCard;
            roundLine = ui.Text(bar, cx, 13, "", 11, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "round-line", w, TextAnchor.UpperCenter);
            roundLine.style.letterSpacing = 2;
            title = ui.Text(bar, cx, 29, "", 26, ArenaPalette.Ink, ArenaFontKind.Bold, "round-title", w, TextAnchor.UpperCenter, true);
            day = ui.Text(bar, cx - 20, 62, "", 12, ArenaPalette.InkSoft, ArenaFontKind.Mono, "round-day", w + 40, TextAnchor.UpperCenter);
            VisualElement track = ui.Box(bar, cx + (w - 220) / 2, 80, 220, 5, ArenaPalette.Track);
            ArenaUi.Border(track, 1, ArenaPalette.Ink);
            progress = ui.Box(track, 0, 0, 0, 3, ArenaPalette.Ink, "round-progress");
            outNote = ui.Text(bar, cx - 20, 90, "", 11, ArenaPalette.DownText, ArenaFontKind.SemiBold, "round-out", w + 40, TextAnchor.UpperCenter, true);
        }

        /// <summary>这个函数定这一局有几块：有智能体时三块，没有时人和对手两块，对手那块变宽。</summary>
        public void UseCast(bool hasAgent)
        {
            float left = P.TopInset;
            float rest = ArenaLayout.ScreenWidth - 2 * P.TopInset - P.PlayerBlock - P.RoundCard - (hasAgent ? 3 : 2) * P.TopGap;
            player.Place(left, P.PlayerBlock);
            left += P.PlayerBlock + P.TopGap;
            agent.Root.style.display = hasAgent ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasAgent)
            {
                agent.Place(left, rest / 2);
                left += rest / 2 + P.TopGap;
            }
            rival.Place(left, hasAgent ? rest / 2 : rest);
        }

        /// <summary>
        /// 这个函数按这一天重写顶栏。<paramref name="frame"/> 是人的那一份（Agent 那一边是人），
        /// <paramref name="agentDay"/> 是智能体同一天的数，没有智能体或还没走时是 null。
        /// </summary>
        public void Show(ArenaFrame frame, ArenaDay agentDay, bool jump)
        {
            ArenaSession session = frame.Session;
            ArenaRound round = session.Round;
            ArenaWords roundOf = ArenaText.Get(ArenaTextKey.RoundOf, round.Order + 1, ArenaRounds.All.Count);
            ArenaWords name = ArenaText.RoundTitle(round, session.Period(round));
            roundLine.text = $"{roundOf.En} · {name.En}";
            title.text = name.Zh;
            title.style.fontSize = name.Zh.Length > ArenaLayout.RoundTitleLongAfter ? P.RoundTitleSmall : P.RoundTitle;
            ArenaDay d = frame.Day;
            int number = d == null ? 0 : d.Number + 1;
            ArenaWords dayOf = ArenaText.Get(ArenaTextKey.DayOf, number, frame.DayCount);
            day.text = d == null ? $"{dayOf.Zh} · {dayOf.En}" : $"{ArenaFormat.Date(d.Date)} · {dayOf.Zh} · {dayOf.En}";
            progress.style.width = Length.Percent(frame.DayCount > 0 ? 100f * number / frame.DayCount : 0);

            double? outLine = round.Threshold == ArenaThresholdKind.Drawdown ? frame.Feed?.ThresholdValue : null;
            outNote.style.display = outLine.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (outLine.HasValue)
            {
                ArenaWords words = ArenaText.Get(ArenaTextKey.PlayOutNote);
                outNote.text = $"{words.Zh} {words.En} {ArenaFormat.Drawdown(outLine.Value, 2)}";
            }
            bool drawdownRound = round.Threshold == ArenaThresholdKind.Drawdown;
            player.Show(d?.Agent, outLine, jump, d != null && drawdownRound && d.VerdictSoFar == ArenaVerdict.Fail);
            agent.Show(agentDay?.Agent, outLine, jump, agentDay != null && drawdownRound && agentDay.VerdictSoFar == ArenaVerdict.Fail);
            rival.Show(d?.Opponent, outLine, jump, false);
        }

        /// <summary>这个函数把三条血条的动效往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds)
        {
            player.Health.Tick(seconds);
            agent.Health.Tick(seconds);
            rival.Health.Tick(seconds);
        }

        /// <summary>这个函数让三条血条的动效马上停在终点。</summary>
        public void FinishMotion() => Tick(float.MaxValue);

        /// <summary>顶栏的一块：头像、名字、收益、资产、血条、回撤和最深回撤。</summary>
        sealed class Block
        {
            readonly VisualElement line, rows;
            readonly Label equity, ret, dd, max;
            readonly string ddPrefix, maxPrefix;

            /// <summary>这个构造函数建一块；<paramref name="card"/> 为 true 时带粉底卡片（人那一块）。</summary>
            public Block(VisualElement bar, ArenaUi ui, string who, Texture2D picture, ArenaWords name, Color nameColor, Color colour,
                Color badgeBack, bool card)
            {
                Root = ui.Box(bar, 0, P.BlockTop, 0, P.BlockHeight, null, $"{who}-block");
                if (card)
                {
                    ui.Box(Root, 4, P.CardTop + 4, 0, P.CardHeight, ArenaPalette.Ink, $"{who}-card-shadow").style.width = Length.Percent(100);
                    VisualElement face = ui.Box(Root, 0, P.CardTop, 0, P.CardHeight, ArenaPalette.PlayerBack, $"{who}-card");
                    face.style.width = Length.Percent(100);
                    ArenaUi.Border(face, 2, ArenaPalette.Ink);
                }
                float pad = card ? P.BlockPad : 0;
                VisualElement badge = ui.Card(Root, pad, (P.BlockHeight - P.Badge) / 2, P.Badge, P.Badge, badgeBack, 3, $"{who}-badge");
                if (picture != null)
                {
                    var image = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    image.style.position = Position.Absolute;
                    image.style.left = 4;
                    image.style.top = 4;
                    image.style.width = P.Badge - 12;
                    image.style.height = P.Badge - 12;
                    badge.Add(image);
                }
                InfoLeft = pad + P.Badge + P.BadgeGap;
                Pad = pad;

                // 第一行：名字（中文在上、英文小字在下），右边收益和资产
                line = ui.Box(Root, InfoLeft, 6, 0, 38, null, $"{who}-line");
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.FlexEnd;
                VisualElement names = ArenaUi.Flow(line, FlexDirection.Column, $"{who}-name");
                names.style.flexShrink = 1;
                names.style.minWidth = 0;
                names.style.overflow = Overflow.Hidden;
                ui.Inline(names, name.Zh, 22, nameColor, ArenaFontKind.Bold, true);
                Label en = ui.Inline(names, name.En, 11, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false);
                en.style.letterSpacing = 1.6f;
                en.style.textOverflow = TextOverflow.Ellipsis;
                en.style.overflow = Overflow.Hidden;
                var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
                spacer.style.flexGrow = 1;
                spacer.style.minWidth = ArenaLayout.TopValueGap;
                line.Add(spacer);
                ret = ui.Inline(line, "", 14, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                ret.name = $"{who}-return";
                ret.style.flexShrink = 0;
                ret.style.marginBottom = 3;
                ret.style.marginRight = 8;
                equity = ui.Inline(line, "", 24, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                equity.name = $"{who}-equity";
                equity.style.flexShrink = 0;

                Health = new ArenaHealthBar(Root, ui, who, InfoLeft, P.BarTop, 0, P.BarHeight, colour, false);

                rows = ui.Box(Root, InfoLeft, P.BarTop + P.BarHeight + 4, 0, 16, null, $"{who}-rows");
                rows.style.flexDirection = FlexDirection.Row;
                rows.style.justifyContent = Justify.SpaceBetween;
                ArenaWords ddWords = ArenaText.Get(ArenaTextKey.Drawdown), maxWords = ArenaText.Get(ArenaTextKey.MaxDrawdown);
                ddPrefix = $"{ddWords.Zh} {ddWords.En} ";
                maxPrefix = $"{maxWords.Zh} {maxWords.En} ";
                dd = ui.Inline(rows, "", 12, ArenaPalette.InkSoft, ArenaFontKind.Mono, false);
                dd.name = $"{who}-dd";
                max = ui.Inline(rows, "", 12, ArenaPalette.InkSoft, ArenaFontKind.Mono, false);
                max.name = $"{who}-max";
            }

            /// <summary>这一块的根。</summary>
            public VisualElement Root { get; }
            /// <summary>这一块的血条。</summary>
            public ArenaHealthBar Health { get; }
            float InfoLeft { get; }
            float Pad { get; }

            /// <summary>这个函数把这一块放在顶栏的横坐标 <paramref name="x"/>，宽 <paramref name="width"/>。</summary>
            public void Place(float x, float width)
            {
                Root.style.left = x;
                Root.style.width = width;
                float info = width - InfoLeft - Pad;
                line.style.width = info;
                Health.Track.style.width = info;
                rows.style.width = info;
            }

            /// <summary>这个函数按这一边这一天的账重写；<paramref name="side"/> 为 null 时是还没走。</summary>
            public void Show(ArenaSideDay side, double? outLine, bool jump, bool knockedOut)
            {
                equity.text = side == null ? ArenaTopBar.Blank : ArenaFormat.Money(side.Equity);
                ret.text = side == null ? ArenaTopBar.Blank : ArenaFormat.SignedPercent(side.Return);
                ret.style.color = side == null || side.Return >= 0 ? ArenaPalette.UpText : ArenaPalette.DownText;
                dd.text = ddPrefix + (side == null ? ArenaTopBar.Blank : ArenaFormat.Drawdown(side.Drawdown));
                max.text = maxPrefix + (side == null ? ArenaTopBar.Blank : ArenaFormat.Drawdown(side.MaxDrawdown));
                Health.Show(side, outLine, jump, knockedOut);
            }
        }
    }
}
