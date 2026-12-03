// 这个文件管新观战画面最上面一条：左边智能体、右边对手，中间回合牌。
// 两边各有头像、名字、资产、收益、血条。
// 它不算数：资产、收益、回撤、最深回撤、门槛都取自观战底座。
// 这里只按 ArenaFormat 写成字、按比例画条。
// 一条决定：血条长度是「1 − 现在的回撤」，最深回撤画一道刻度。
// 出局线只在有回撤线的回合出现。
// 掉血时浅色那一段先留一会儿再缩；熊市里出局了，智能体的血条变灰。
// 2026-12-03 定（W28 67B「做什么」第 2 条；动效是 68B 第 6 条）。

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

        /// <summary>这个函数按这一帧重写顶栏；<paramref name="jump"/> 为 false 时（重来、换回合）血条直接到位，不播动效。</summary>
        public void Show(ArenaFrame frame) => Show(frame, false);

        /// <summary>这个函数按这一帧重写顶栏；<paramref name="jump"/> 为 true 时掉血和出局要播动效。</summary>
        public void Show(ArenaFrame frame, bool jump)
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
            // 还没有回合数据（没选模型）时只放一道横线，不拼「第 0 / 0 天」
            if (frame.DayCount == 0) day.text = Blank;
            else day.text = d == null ? $"{dayOf.Zh} · {dayOf.En}" : $"{ArenaFormat.Date(d.Date)} · {dayOf.Zh} · {dayOf.En}";
            progress.style.width = Length.Percent(frame.DayCount > 0 ? 100f * number / frame.DayCount : 0);

            double? outLine = round.Threshold == ArenaThresholdKind.Drawdown ? frame.Feed?.ThresholdValue : null;
            // 出局只看底座给的到今天为止的判定：熊市里判没过就是出局了
            bool knockedOut = d != null && round.Threshold == ArenaThresholdKind.Drawdown && d.VerdictSoFar == ArenaVerdict.Fail;
            agent.Show(d?.Agent, outLine, jump, knockedOut);
            rival.Show(d?.Opponent, outLine, jump, false);
        }

        /// <summary>智能体血条后面那段浅色的动效（测试读它的进度）。</summary>
        public ArenaTween AgentHealthTrail => agent.Trail;
        /// <summary>智能体血条变灰的动效。</summary>
        public ArenaTween AgentKnockOut => agent.Grey;
        /// <summary>智能体血条后面那段浅色现在有多长（0～1，和血条同一个比例）。</summary>
        public float AgentTrailShown => agent.TrailShown;
        /// <summary>智能体血条现在的颜色。</summary>
        public Color AgentHealthColor => agent.FillColor;

        /// <summary>这个函数把两个血条的动效往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds)
        {
            agent.Tick(seconds);
            rival.Tick(seconds);
        }

        /// <summary>这个函数让两个血条的动效马上停在终点。</summary>
        public void FinishMotion()
        {
            agent.Tick(float.MaxValue);
            rival.Tick(float.MaxValue);
        }

        /// <summary>顶栏一边：头像、名字、资产、收益、血条和三个回撤读数。</summary>
        sealed class Side
        {
            const float Info = ArenaLayout.SideWidth - ArenaLayout.BadgeSize - 18;
            readonly bool left;
            readonly Label equity, ret, dd, max, outText;
            readonly VisualElement fill, trail, worst, outMark;
            readonly Color colour;
            float healthShown = 1, trailFrom = 1;
            bool grey;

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
                // 第一行排成一排：名字、空白、收益、资产（右边那一块倒过来排）。
                // 收益和资产之间、名字和收益之间都留固定的间隔；放不下时只让英文小字缩短。
                VisualElement line = ui.Box(bar, ix, ArenaLayout.TopLineY, Info, ArenaLayout.TopLineHeight, null, $"{who}-line");
                line.style.flexDirection = left ? FlexDirection.Row : FlexDirection.RowReverse;
                line.style.alignItems = Align.FlexEnd;
                var nameRow = new VisualElement { name = $"{who}-name", pickingMode = PickingMode.Ignore };
                nameRow.style.flexDirection = left ? FlexDirection.Row : FlexDirection.RowReverse;
                nameRow.style.alignItems = Align.FlexEnd;
                nameRow.style.flexShrink = 1;
                nameRow.style.minWidth = 0;
                nameRow.style.overflow = Overflow.Hidden;
                line.Add(nameRow);
                ui.Inline(nameRow, name.Zh, 26, nameColor, ArenaFontKind.Bold, true).style.flexShrink = 0;
                Label en = ui.Inline(nameRow, name.En, 13, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false);
                en.style.flexShrink = 1;
                en.style.minWidth = 0;
                en.style.overflow = Overflow.Hidden;
                en.style.textOverflow = TextOverflow.Ellipsis;
                en.style.letterSpacing = 2;
                en.style.marginLeft = left ? 8 : 0;
                en.style.marginRight = left ? 0 : 8;
                en.style.marginBottom = 4;
                var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
                spacer.style.flexGrow = 1;
                spacer.style.minWidth = ArenaLayout.TopValueGap;
                line.Add(spacer);
                ret = ui.Inline(line, "", 16, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                ret.name = $"{who}-return";
                ret.style.flexShrink = 0;
                ret.style.marginBottom = 4;
                var gap = new VisualElement { pickingMode = PickingMode.Ignore };
                gap.style.width = ArenaLayout.TopValueGap;
                gap.style.flexShrink = 0;
                line.Add(gap);
                equity = ui.Inline(line, "", 28, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                equity.name = $"{who}-equity";
                equity.style.flexShrink = 0;

                VisualElement track = ui.Box(bar, ix, 56, Info, ArenaLayout.HealthBarHeight, ArenaPalette.Track, $"{who}-health");
                ArenaUi.Border(track, 2, ArenaPalette.Ink);
                colour = left ? ArenaPalette.Agent : ArenaPalette.Rival;
                trail = ui.Box(track, 0, 0, 0, ArenaLayout.HealthBarHeight - 4, ArenaPalette.Fade(colour, 0.35f), $"{who}-health-trail");
                fill = ui.Box(track, 0, 0, 0, ArenaLayout.HealthBarHeight - 4, colour, $"{who}-health-fill");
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

            /// <summary>血条后面那段浅色：掉血时先留着、再缩到现在的血量。</summary>
            public ArenaTween Trail { get; } = new ArenaTween(ArenaMotion.HealthShrinkSeconds, ArenaMotion.HealthHoldSeconds);
            /// <summary>出局时血条从原色变灰。</summary>
            public ArenaTween Grey { get; } = new ArenaTween(ArenaMotion.KnockOutSeconds);
            /// <summary>浅色那一段现在有多长（0～1）。</summary>
            public float TrailShown { get; private set; } = 1;
            /// <summary>血条现在的颜色。</summary>
            public Color FillColor { get; private set; }

            /// <summary>
            /// 这个函数按这一边这一天的账重写；<paramref name="side"/> 为 null 时是还没走。
            /// <paramref name="jump"/> 为 true 且血少了时，浅色那一段从原来的长度慢慢缩；出局时血条变灰。
            /// </summary>
            public void Show(ArenaSideDay side, double? outLine, bool jump, bool knockedOut)
            {
                equity.text = side == null ? Blank : ArenaFormat.Money(side.Equity);
                ret.text = side == null ? Blank : ArenaFormat.SignedPercent(side.Return);
                ret.style.color = side == null || side.Return >= 0 ? ArenaPalette.UpText : ArenaPalette.DownText;
                dd.text = DdPrefix + (side == null ? Blank : ArenaFormat.Drawdown(side.Drawdown));
                max.text = MaxPrefix + (side == null ? Blank : ArenaFormat.Drawdown(side.MaxDrawdown));

                float health = side == null ? 1 : (float)(1 - side.Drawdown);
                fill.style.width = Length.Percent(100 * health);
                fill.style.left = left ? Length.Percent(100 * (1 - health)) : 0;
                if (jump && health < healthShown)
                {
                    trailFrom = Mathf.Max(health, CurrentTrail(healthShown));
                    Trail.Start();
                }
                else if (!jump || health > healthShown) Trail.Finish();
                healthShown = health;
                if (knockedOut && !grey && jump) Grey.Start();
                else if (!knockedOut || !jump) Grey.Finish();
                grey = knockedOut;
                Paint();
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

            /// <summary>这个函数把两个动效往前推 <paramref name="seconds"/> 秒，再画血条。</summary>
            public void Tick(float seconds)
            {
                Trail.Tick(seconds);
                Grey.Tick(seconds);
                Paint();
            }

            /// <summary>这个函数回答浅色那一段此刻多长：从出发时的长度缩向现在的血量。</summary>
            float CurrentTrail(float to) => Mathf.Lerp(trailFrom, to, Trail.EaseOut);

            /// <summary>这个函数按两个动效的进度画浅色那一段和血条的颜色；动效不改血条本身的长度。</summary>
            void Paint()
            {
                TrailShown = Trail.Running ? CurrentTrail(healthShown) : healthShown;
                trail.style.width = Length.Percent(100 * TrailShown);
                trail.style.left = left ? Length.Percent(100 * (1 - TrailShown)) : 0;
                FillColor = grey ? Color.Lerp(colour, ArenaPalette.KnockedOut, Grey.Progress) : colour;
                fill.style.backgroundColor = FillColor;
            }
        }
    }
}
