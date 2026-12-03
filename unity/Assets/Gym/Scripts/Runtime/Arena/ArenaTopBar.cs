// 这个文件管新观战画面最上面一条：左边智能体、右边对手，中间回合牌。
// 两边各有头像、名字、资产、收益、血条。
// 它不算数：资产、收益、回撤、最深回撤、门槛都取自观战底座。
// 这里只按 ArenaFormat 写成字、按比例画条。
// 一条决定：血条长度是「1 − 现在的回撤」，最深回撤画一道刻度。
// 出局线只在有回撤线的回合出现。
// 2026-12-03 定（W28 67B「做什么」第 2 条）。

using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是顶栏：建一次，每天按底座的数重写字和血条。</summary>
    public sealed class ArenaTopBar
    {
        /// <summary>还没走第一天时各个数的占位。</summary>
        public const string Blank = "—";

        readonly Side agent, rival;
        readonly Label roundLine, title, day;
        readonly VisualElement progress;

        /// <summary>这个构造函数把顶栏建在 <paramref name="root"/> 上。</summary>
        public ArenaTopBar(VisualElement root, ArenaUi ui, Texture2D agentPicture, Texture2D rivalPicture)
        {
            Rect r = ArenaLayout.TopBar;
            VisualElement bar = ui.Box(root, r.x, r.y, r.width, r.height, ArenaPalette.PanelWarm, "top-bar");
            ui.Box(bar, 0, r.height - 2, r.width, 2, ArenaPalette.Ink);
            agent = new Side(bar, ui, "agent", 24, true, agentPicture);
            rival = new Side(bar, ui, "rival", r.width - 24 - ArenaLayout.SideWidth, false, rivalPicture);

            float cx = (r.width - ArenaLayout.RoundCardWidth) / 2, w = ArenaLayout.RoundCardWidth;
            roundLine = ui.Text(bar, cx, 14, "", 12, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "round-line", w, TextAnchor.UpperCenter);
            roundLine.style.letterSpacing = 3;
            title = ui.Text(bar, cx, 30, "", ArenaLayout.RoundTitleSize, ArenaPalette.Ink, ArenaFontKind.Bold, "round-title", w, TextAnchor.UpperCenter, true);
            day = ui.Text(bar, cx - 40, 70, "", 13, ArenaPalette.InkSoft, ArenaFontKind.Mono, "round-day", w + 80, TextAnchor.UpperCenter);
            VisualElement track = ui.Box(bar, (r.width - ArenaLayout.ProgressWidth) / 2, 92, ArenaLayout.ProgressWidth, 5, ArenaPalette.Track);
            ArenaUi.Border(track, 1, ArenaPalette.Ink);
            progress = ui.Box(track, 0, 0, 0, 3, ArenaPalette.Ink, "round-progress");
        }

        /// <summary>这个函数按这一帧重写顶栏。</summary>
        public void Show(ArenaFrame frame)
        {
            ArenaSession session = frame.Session;
            ArenaRound round = session.Round;
            ArenaWords roundOf = ArenaText.Get(ArenaTextKey.RoundOf, round.Order + 1, ArenaRounds.All.Count);
            ArenaWords name = ArenaText.RoundTitle(round, session.Period(round));
            roundLine.text = $"{roundOf.En} · {name.En}";
            title.text = name.Zh;
            // 跨年的回合名（例如 2023-01～2024-08 回暖）长，用小一号的字，免得压住两边的资产
            title.style.fontSize = name.Zh.Length > ArenaLayout.RoundTitleLongAfter ? ArenaLayout.RoundTitleSmallSize : ArenaLayout.RoundTitleSize;
            ArenaDay d = frame.Day;
            int number = d == null ? 0 : d.Number + 1;
            ArenaWords dayOf = ArenaText.Get(ArenaTextKey.DayOf, number, frame.DayCount);
            day.text = d == null ? $"{dayOf.Zh} · {dayOf.En}" : $"{ArenaFormat.Date(d.Date)} · {dayOf.Zh} · {dayOf.En}";
            progress.style.width = Length.Percent(frame.DayCount > 0 ? 100f * number / frame.DayCount : 0);

            double? outLine = round.Threshold == ArenaThresholdKind.Drawdown ? frame.Feed?.ThresholdValue : null;
            agent.Show(d?.Agent, outLine);
            rival.Show(d?.Opponent, outLine);
        }

        /// <summary>顶栏一边：头像、名字、资产、收益、血条和三个回撤读数。</summary>
        sealed class Side
        {
            const float Info = ArenaLayout.SideWidth - ArenaLayout.BadgeSize - 18;
            readonly bool left;
            readonly Label equity, ret, dd, max, outText;
            readonly VisualElement fill, worst, outMark;

            /// <summary>这个构造函数建一边；<paramref name="left"/> 为 true 时是左边（智能体），血条从右往左缩。</summary>
            public Side(VisualElement bar, ArenaUi ui, string who, float x, bool left, Texture2D picture)
            {
                this.left = left;
                float badgeX = left ? x : x + ArenaLayout.SideWidth - ArenaLayout.BadgeSize;
                VisualElement badge = ui.Card(bar, badgeX, 18, ArenaLayout.BadgeSize, ArenaLayout.BadgeSize,
                    left ? ArenaPalette.AgentBadge : ArenaPalette.RivalBadge, 4, $"{who}-badge");
                if (picture != null)
                {
                    var image = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                    image.style.position = Position.Absolute;
                    image.style.left = 6;
                    image.style.top = 6;
                    image.style.width = ArenaLayout.BadgeSize - 16;
                    image.style.height = ArenaLayout.BadgeSize - 16;
                    badge.Add(image);
                }
                float ix = left ? x + ArenaLayout.BadgeSize + 18 : x;
                ArenaWords name = left ? ArenaText.Get(ArenaTextKey.AgentName)
                    : ArenaText.Get(ArenaTextKey.RivalName, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0));
                Color nameColor = left ? ArenaPalette.AgentText : ArenaPalette.RivalText;
                if (left)
                {
                    ui.Pair(bar, ix, 20, name, 26, nameColor, 13, $"{who}-name");
                    ret = ui.Text(bar, ix, 26, "", 16, ArenaPalette.Ink, ArenaFontKind.Mono, $"{who}-return", Info - 128, TextAnchor.UpperRight, true);
                    equity = ui.Text(bar, ix + Info - 122, 18, "", 28, ArenaPalette.Ink, ArenaFontKind.Mono, $"{who}-equity", 122, TextAnchor.UpperRight, true);
                }
                else
                {
                    equity = ui.Text(bar, ix, 18, "", 28, ArenaPalette.Ink, ArenaFontKind.Mono, $"{who}-equity", 122, TextAnchor.UpperLeft, true);
                    ret = ui.Text(bar, ix + 134, 26, "", 16, ArenaPalette.Ink, ArenaFontKind.Mono, $"{who}-return", 100, TextAnchor.UpperLeft, true);
                    (Label zh, Label en) pair = ui.Pair(bar, ix + Info - 300, 20, name, 26, nameColor, 13, $"{who}-name");
                    pair.zh.parent.style.width = 300;
                    pair.zh.parent.style.justifyContent = Justify.FlexEnd;
                    pair.zh.parent.style.flexDirection = FlexDirection.RowReverse;
                    pair.en.style.marginLeft = 0;
                    pair.en.style.marginRight = 10;
                }

                VisualElement track = ui.Box(bar, ix, 56, Info, ArenaLayout.HealthBarHeight, ArenaPalette.Track, $"{who}-health");
                ArenaUi.Border(track, 2, ArenaPalette.Ink);
                fill = ui.Box(track, 0, 0, 0, ArenaLayout.HealthBarHeight - 4, left ? ArenaPalette.Agent : ArenaPalette.Rival, $"{who}-health-fill");
                worst = ui.Box(track, 0, -7, 3, ArenaLayout.HealthBarHeight + 6, ArenaPalette.Ink, $"{who}-worst");
                outMark = ui.Box(track, 0, -9, 3, ArenaLayout.HealthBarHeight + 10, null, $"{who}-out");
                for (int i = 0; i < 4; i++) ui.Box(outMark, 0, i * 8, 3, 5, ArenaPalette.DownText);

                ArenaWords ddWords = ArenaText.Get(ArenaTextKey.Drawdown), maxWords = ArenaText.Get(ArenaTextKey.MaxDrawdown);
                float row = 80;
                dd = ui.Text(bar, left ? ix : ix + Info - 200, row, "", 13, ArenaPalette.InkSoft, ArenaFontKind.Mono, $"{who}-dd", 200,
                    left ? TextAnchor.UpperLeft : TextAnchor.UpperRight);
                max = ui.Text(bar, left ? ix + Info - 200 : ix, row, "", 13, ArenaPalette.InkSoft, ArenaFontKind.Mono, $"{who}-max", 200,
                    left ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
                DdPrefix = $"{ddWords.Zh} {ddWords.En} ";
                MaxPrefix = $"{maxWords.Zh} {maxWords.En} ";
                outText = ui.Text(bar, 0, row, "", 13, ArenaPalette.DownText, ArenaFontKind.Mono, $"{who}-out-text", 200, TextAnchor.UpperCenter, true);
                InfoLeft = ix;
            }

            string DdPrefix { get; }
            string MaxPrefix { get; }
            float InfoLeft { get; }

            /// <summary>这个函数按这一边这一天的账重写；<paramref name="side"/> 为 null 时是还没走。</summary>
            public void Show(ArenaSideDay side, double? outLine)
            {
                equity.text = side == null ? Blank : ArenaFormat.Money(side.Equity);
                ret.text = side == null ? Blank : ArenaFormat.SignedPercent(side.Return);
                ret.style.color = side == null || side.Return >= 0 ? ArenaPalette.UpText : ArenaPalette.DownText;
                dd.text = DdPrefix + (side == null ? Blank : ArenaFormat.Drawdown(side.Drawdown));
                max.text = MaxPrefix + (side == null ? Blank : ArenaFormat.Drawdown(side.MaxDrawdown));

                float health = side == null ? 1 : (float)(1 - side.Drawdown);
                fill.style.width = Length.Percent(100 * health);
                fill.style.left = left ? Length.Percent(100 * (1 - health)) : 0;
                worst.style.display = side == null ? DisplayStyle.None : DisplayStyle.Flex;
                if (side != null) worst.style.left = Length.Percent(100 * (float)(left ? side.MaxDrawdown : 1 - side.MaxDrawdown));

                bool hasLine = outLine.HasValue;
                outMark.style.display = hasLine ? DisplayStyle.Flex : DisplayStyle.None;
                outText.style.display = hasLine ? DisplayStyle.Flex : DisplayStyle.None;
                if (!hasLine) return;
                float at = (float)(left ? outLine.Value : 1 - outLine.Value);
                outMark.style.left = Length.Percent(100 * at);
                ArenaWords words = ArenaText.Get(ArenaTextKey.OutLine);
                outText.text = $"{words.Zh} {words.En} {ArenaFormat.Drawdown(outLine.Value, 2)}";
                outText.style.left = InfoLeft + Info * at - 100;
            }
        }
    }
}
