// 这个文件管舞台上贴在 3D 画面前面的东西。
// 有价格刻度的数、道上的 70%/50%/30%、「未来」、旗子。
// 还有价格牌、两个小人、换档的话。
// 它不画柱子和地面（ArenaStageMesh），位置都按 ArenaStageGeometry 的同一套透视算，所以和柱子对得齐。
// 一条决定：小人站在目标档那条道上，换档时跳过去；对手一直在中间那条道。
// 道上的字和「未来」躺在地上；换档那句话不许盖住道上的字。
// 2026-12-03 定（W28 67B「做什么」第 3 条、「怎样算做完」第 2 条；68B 第 8 条）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是舞台前面那一层：建一次，每天挪位置、改字；小人跳道由 <see cref="Tick"/> 一帧帧推。</summary>
    public sealed class ArenaStageOverlay
    {
        readonly ArenaUi ui;
        readonly VisualElement layer;
        readonly Label[] priceLabels = new Label[ArenaLayout.PriceLines.Length];
        readonly Label[] laneLabels = new Label[ArenaLayout.LaneTops.Length];
        readonly Label futureZh, futureEn, priceTag, bubble;
        readonly VisualElement agentShadow, rivalShadow, agentFigure, rivalFigure;
        readonly VisualElement flags;
        readonly List<int> flagDays = new List<int>();
        readonly List<Rect> labelledFlags = new List<Rect>();
        float agentLaneShown = -1, jumpFrom, jumpTo, jumpElapsed = ArenaMotion.JumpSeconds;
        int rivalLane;
        bool hasDay;

        /// <summary>这个构造函数在 <paramref name="stage"/> 上建好这一层。</summary>
        public ArenaStageOverlay(VisualElement stage, ArenaUi ui, Texture2D agentPicture, Texture2D rivalPicture)
        {
            this.ui = ui;
            layer = ui.Box(stage, 0, 0, ArenaLayout.Stage.width, ArenaLayout.Stage.height, null, "stage-overlay");
            for (int i = 0; i < priceLabels.Length; i++)
                priceLabels[i] = ui.Text(layer, 0, 0, "", 15, ArenaPalette.InkSoft, ArenaFontKind.Mono, $"price-line-{i}", -1, TextAnchor.UpperLeft, true);
            for (int i = 0; i < laneLabels.Length; i++)
                laneLabels[i] = ui.Text(layer, 0, 0, "", 30, ArenaPalette.Ink, ArenaFontKind.Mono, $"lane-{i}", -1, TextAnchor.UpperLeft, true);
            ArenaWords future = ArenaText.Get(ArenaTextKey.Future);
            futureZh = ui.Text(layer, 0, 0, future.Zh, 21, ArenaPalette.Fade(ArenaPalette.Ink, 0.7f), ArenaFontKind.Bold, "future", -1, TextAnchor.UpperLeft, true);
            futureEn = ui.Text(layer, 0, 0, future.En, 13, ArenaPalette.Fade(ArenaPalette.Ink, 0.6f), ArenaFontKind.SemiBold);
            futureEn.style.letterSpacing = 3;
            flags = ui.Box(layer, 0, 0, 0, 0, null, "flags");

            rivalShadow = Shadow();
            agentShadow = Shadow();
            rivalFigure = Figure(rivalPicture, "rival-figure");
            agentFigure = Figure(agentPicture, "agent-figure");

            priceTag = ui.Text(layer, 0, 0, "", 20, ArenaPalette.Ink, ArenaFontKind.Mono, "price-tag", -1, TextAnchor.MiddleLeft, true);
            Tag(priceTag, ArenaPalette.Panel, ArenaPalette.Ink, 3);
            bubble = ui.Text(layer, 0, 0, "", 15, ArenaPalette.Panel, ArenaFontKind.Mono, "shift-bubble", -1, TextAnchor.MiddleCenter, true);
            Tag(bubble, ArenaPalette.AgentText, ArenaPalette.Ink, 2);
        }

        /// <summary>小人现在站在哪条道（0 是 70%，2 是 30%）；还没走时是 −1。测试用。</summary>
        public int AgentLane { get; private set; } = -1;
        /// <summary>写了字的那几面旗的字牌在舞台上的框，互不相交。测试用。</summary>
        public IReadOnlyList<Rect> LabelledFlags => labelledFlags;
        /// <summary>舞台上插着旗的那几天（从 0 数）。测试用。</summary>
        public IReadOnlyList<int> FlagDays => flagDays;
        /// <summary>对手那条道（0 是 70%，2 是 30%）；第一次 <see cref="Show"/> 之后才有。</summary>
        public int RivalLane => rivalLane;
        /// <summary>小人还在跳。</summary>
        public bool Jumping => jumpElapsed < ArenaMotion.JumpSeconds;

        /// <summary>
        /// 这个函数按这一帧挪字、插旗、放小人。<paramref name="pillars"/> 是舞台上看得见的柱子。
        /// 换了道时小人从原来的道起跳；<paramref name="jump"/> 为 false 时直接站过去（重来、跳着走时）。
        /// </summary>
        public void Show(ArenaFrame frame, IReadOnlyList<ArenaPillar> pillars, bool jump)
        {
            IReadOnlyList<double> levels = frame.Session.Levels;
            rivalLane = ArenaStageGeometry.LaneOf(levels, RivalLevel(levels));
            ArenaDay day = frame.Day;
            hasDay = day != null;
            layer.style.display = DisplayStyle.Flex;
            int lane = day == null ? rivalLane : ArenaStageGeometry.LaneOf(levels, day.Level);
            for (int i = 0; i < laneLabels.Length; i++)
            {
                laneLabels[i].text = ArenaFormat.Percent(levels[levels.Count - 1 - i], 0);
                laneLabels[i].style.color = day != null && i == lane ? ArenaPalette.Ink : ArenaPalette.Fade(ArenaPalette.Ink, 0.3f);
                Lie(laneLabels[i], new Vector3(ArenaLayout.LaneLabelX, ArenaLayout.ContainerHeight, ArenaStageGeometry.LaneZ(i)), 0, 0.5f);
            }
            Lie(futureZh, new Vector3(ArenaLayout.FutureLabelX, ArenaLayout.ContainerHeight, ArenaStageGeometry.GroundZ(ArenaLayout.FutureZhDepth)), 0, 0);
            Lie(futureEn, new Vector3(ArenaLayout.FutureLabelX, ArenaLayout.ContainerHeight, ArenaStageGeometry.GroundZ(ArenaLayout.FutureEnDepth)), 0, 0);

            ShowScale(pillars);
            ShowFlags(pillars);
            ShowPriceTag(pillars);
            AgentLane = day == null ? -1 : lane;
            if (agentLaneShown < 0 || !jump) JumpTo(lane, false);
            else if (Math.Abs(lane - jumpTo) > 0.01f) JumpTo(lane, true);
            ShowBubble(frame);
            PlaceFigures();
        }

        /// <summary>这个函数把小人跳道往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds)
        {
            if (!Jumping) return;
            jumpElapsed = Math.Min(ArenaMotion.JumpSeconds, jumpElapsed + seconds);
            PlaceFigures();
        }

        /// <summary>这个函数让小人马上落地（截图用）。</summary>
        public void FinishMotion() => Tick(ArenaMotion.JumpSeconds);

        /// <summary>这个函数回答对手那一档：档位里等于「永远 50%」的那一个。</summary>
        static int RivalLevel(IReadOnlyList<double> levels)
        {
            for (int i = 0; i < levels.Count; i++)
                if (levels[i] == Baselines.OpponentMiddleLevel) return i;
            throw new ArgumentException($"the dial levels have no {Baselines.OpponentMiddleLevel} level for the rival");
        }

        void JumpTo(int lane, bool animate)
        {
            jumpFrom = agentLaneShown < 0 || !animate ? lane : CurrentLane();
            jumpTo = lane;
            jumpElapsed = animate ? 0 : ArenaMotion.JumpSeconds;
            agentLaneShown = lane;
        }

        /// <summary>这个函数回答小人此刻在两条道之间的哪里（跳的途中是小数）。</summary>
        float CurrentLane() => Mathf.Lerp(jumpFrom, jumpTo, jumpElapsed / ArenaMotion.JumpSeconds);

        void ShowScale(IReadOnlyList<ArenaPillar> pillars)
        {
            ArenaPriceScale scale = pillars.Count > 0 ? ScaleOf(pillars) : null;
            for (int i = 0; i < priceLabels.Length; i++)
            {
                float share = ArenaLayout.PriceLines[i];
                priceLabels[i].style.display = scale == null ? DisplayStyle.None : DisplayStyle.Flex;
                if (scale == null) continue;
                priceLabels[i].text = ArenaFormat.Price(scale.LineValue(share));
                float y = ArenaLayout.ContainerHeight - ArenaLayout.PillarMaxHeight * share;
                Place(priceLabels[i], new Vector3(ArenaLayout.PriceLabelX, y, -2), 0, 0.5f);
            }
        }

        /// <summary>这个函数按看得见的柱子重新定刻度（和柱子用同一个函数，刻度的数才对得上柱子）。</summary>
        static ArenaPriceScale ScaleOf(IReadOnlyList<ArenaPillar> pillars)
        {
            var days = new List<ArenaDay>();
            foreach (ArenaPillar p in pillars) days.Add(p.Day);
            return ArenaPriceScale.For(days);
        }

        /// <summary>
        /// 这个函数给换档的柱子插旗，从最新的一天往回插。
        /// 旗上的字牌和已经写了字的旗相交时，这一面只留旗杆和一个不带字的小旗块。
        /// 为什么用字框相交来判断：换档很密的模型（一年换 124 次）字会互相压住。
        /// （2026-12-03 派活会话看图后定。）
        /// </summary>
        void ShowFlags(IReadOnlyList<ArenaPillar> pillars)
        {
            flags.Clear();
            flagDays.Clear();
            labelledFlags.Clear();
            for (int i = pillars.Count - 1; i >= 0; i--)
            {
                ArenaPillar p = pillars[i];
                if (!p.Day.Changed || p.Slot < ArenaLayout.FlagFromPillar) continue;
                flagDays.Insert(0, p.Day.Number);
                float top = Math.Max(p.WickTop, p.Height) + 8;
                ArenaScreenPoint foot = ArenaStageGeometry.ProjectContainer(new Vector3(p.X + ArenaLayout.PillarWidth / 2,
                    ArenaLayout.ContainerHeight - top, ArenaLayout.PillarDepth));
                // 高柱子上的旗往下压，旗牌不越过按钮下那行键名
                float pole = Math.Max(ArenaLayout.MinFlagPole, Math.Min(ArenaLayout.FlagPole * foot.Scale, foot.Y - ArenaLayout.FlagLabelHeight - ArenaLayout.FlagTopLimit));
                ui.Box(flags, foot.X - 1, foot.Y - pole, 2, pole, ArenaPalette.Ink);
                var plate = new Rect(foot.X - ArenaLayout.FlagLabelWidth / 2, foot.Y - pole - ArenaLayout.FlagLabelHeight,
                    ArenaLayout.FlagLabelWidth, ArenaLayout.FlagLabelHeight);
                if (labelledFlags.Exists(r => r.Overlaps(plate)))
                {
                    Vector2 block = ArenaLayout.FlagBlock;
                    ui.Box(flags, foot.X + 1, foot.Y - pole, block.x, block.y, ArenaPalette.AgentText, $"flag-block-{p.Day.Number}");
                    continue;
                }
                labelledFlags.Add(plate);
                Label label = ui.Text(flags, 0, 0, ArenaText.Get(ArenaTextKey.Flag, ArenaFormat.Percent(p.Day.Target, 0)).En, 14, ArenaPalette.Panel,
                    ArenaFontKind.Mono, $"flag-{p.Day.Number}", -1, TextAnchor.MiddleCenter, true);
                Tag(label, ArenaPalette.AgentText, ArenaPalette.Ink, 0);
                label.style.left = plate.x;
                label.style.width = plate.width;
                label.style.height = plate.height;
                label.style.top = plate.y;
            }
        }

        void ShowPriceTag(IReadOnlyList<ArenaPillar> pillars)
        {
            priceTag.style.display = pillars.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (pillars.Count == 0) return;
            ArenaPillar last = pillars[pillars.Count - 1];
            priceTag.text = ArenaFormat.Price(last.Day.Close);
            Place(priceTag, new Vector3(ArenaLayout.PriceTagX, ArenaLayout.ContainerHeight - last.Height, ArenaLayout.PillarDepth), 0, 0.5f);
        }

        void ShowBubble(ArenaFrame frame)
        {
            ArenaDay day = frame.Day;
            bool on = false;
            if (day != null)
                for (int i = day.Number; i >= 0 && i > day.Number - ArenaLayout.BubbleDays; i--)
                    if (frame.Feed.Days[i].Changed) on = true;
            bubble.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            ArenaWords shift = ArenaText.Get(ArenaTextKey.Shift, ArenaFormat.Percent(day.Target, 0));
            bubble.text = $"{shift.Zh} {shift.En}";
        }

        void PlaceFigures()
        {
            agentFigure.style.display = hasDay ? DisplayStyle.Flex : DisplayStyle.None;
            agentShadow.style.display = agentFigure.style.display;
            float lane = CurrentLane();
            float z = Mathf.Lerp(ArenaStageGeometry.LaneZ(Mathf.FloorToInt(lane)), ArenaStageGeometry.LaneZ(Mathf.CeilToInt(lane)), lane - Mathf.Floor(lane));
            float t = jumpElapsed / ArenaMotion.JumpSeconds;
            float lift = Mathf.Sin(Mathf.PI * t) * ArenaLayout.JumpHeight;
            ArenaScreenPoint agentFoot = Stand(agentFigure, agentShadow, ArenaLayout.AgentX, z, lift, ArenaLayout.AgentSize);
            Stand(rivalFigure, rivalShadow, ArenaLayout.RivalX, ArenaStageGeometry.LaneZ(rivalLane), 0, ArenaLayout.RivalSize);
            // 那句话的右边不越过道上那几个字的左边，免得盖住 70%（第 67 批第 2 次验收，牛市第 136 天）
            float width = float.IsNaN(bubble.resolvedStyle.width) || bubble.resolvedStyle.width <= 0 ? ArenaLayout.BubbleGuessWidth : bubble.resolvedStyle.width;
            float right = Math.Min(agentFoot.X + width / 2, LaneLabelsLeft() - ArenaLayout.BubbleGap);
            bubble.style.left = right - width;
            bubble.style.translate = new Translate(0, 0);
            bubble.style.top = agentFoot.Y - (ArenaLayout.AgentSize + lift) * agentFoot.Scale - 34;
        }

        /// <summary>这个函数回答道上那三个字里最靠左的那一个在舞台上的左边。</summary>
        static float LaneLabelsLeft()
        {
            float left = float.MaxValue;
            for (int i = 0; i < ArenaLayout.LaneTops.Length; i++)
                left = Math.Min(left, ArenaStageGeometry.ProjectContainer(new Vector3(ArenaLayout.LaneLabelX, ArenaLayout.ContainerHeight,
                    ArenaStageGeometry.LaneZ(i))).X);
            return left;
        }

        /// <summary>这个函数让一个小人站在（x, 地面, z）上，脚下放影子；交出脚下那一点。</summary>
        ArenaScreenPoint Stand(VisualElement figure, VisualElement shadow, float x, float z, float lift, float size)
        {
            ArenaScreenPoint foot = ArenaStageGeometry.ProjectContainer(new Vector3(x, ArenaLayout.ContainerHeight, z));
            float s = size * foot.Scale;
            figure.style.left = foot.X - s / 2;
            figure.style.top = foot.Y - s - lift * foot.Scale;
            figure.style.width = s;
            figure.style.height = s;
            float sw = ArenaLayout.ShadowSize.x * foot.Scale, sh = ArenaLayout.ShadowSize.y * foot.Scale;
            shadow.style.left = foot.X - sw / 2;
            shadow.style.top = foot.Y - sh / 2;
            shadow.style.width = sw;
            shadow.style.height = sh;
            return foot;
        }

        /// <summary>
        /// 这个函数造小人脚下的影子。
        /// 几层椭圆叠起来，一圈比一圈大、一圈比一圈淡，边缘就是虚的。
        /// 为什么叠几层：UI 没有设计稿用的模糊滤镜（blur），这样看起来接近。
        /// </summary>
        VisualElement Shadow()
        {
            VisualElement shadow = ui.Box(layer, 0, 0, ArenaLayout.ShadowSize.x, ArenaLayout.ShadowSize.y, null);
            float[] grow = ArenaLayout.ShadowRings;
            for (int i = 0; i < grow.Length; i++)
            {
                float extra = (grow[i] - 1) * 50;
                var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                ring.style.position = Position.Absolute;
                ring.style.left = Length.Percent(-extra);
                ring.style.top = Length.Percent(-extra);
                ring.style.width = Length.Percent(100 * grow[i]);
                ring.style.height = Length.Percent(100 * grow[i]);
                ring.style.backgroundColor = ArenaPalette.Fade(ArenaPalette.Ink, ArenaLayout.ShadowAlpha / grow.Length);
                ring.style.borderTopLeftRadius = Length.Percent(50);
                ring.style.borderTopRightRadius = Length.Percent(50);
                ring.style.borderBottomLeftRadius = Length.Percent(50);
                ring.style.borderBottomRightRadius = Length.Percent(50);
                shadow.Add(ring);
            }
            return shadow;
        }

        VisualElement Figure(Texture2D picture, string name)
        {
            var image = new Image { name = name, image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            image.style.position = Position.Absolute;
            layer.Add(image);
            return image;
        }

        /// <summary>这个函数把一段字放在 3D 里的一点上；<paramref name="ax"/>、<paramref name="ay"/> 是字的哪一处对准那一点（0 左上，1 右下）。</summary>
        static void Place(VisualElement element, Vector3 inContainer, float ax, float ay)
        {
            ArenaScreenPoint p = ArenaStageGeometry.ProjectContainer(inContainer);
            element.style.left = p.X;
            element.style.top = p.Y;
            element.style.translate = new Translate(Length.Percent(-100 * ax), Length.Percent(-100 * ay));
        }

        /// <summary>
        /// 这个函数把一段字摆成躺在地上的样子：放在 3D 里的一点上，转角和缩放由透视量出来。
        /// <paramref name="ax"/>、<paramref name="ay"/> 是字的哪一处对准那一点（0 左上，1 右下）。
        /// </summary>
        static void Lie(VisualElement element, Vector3 inContainer, float ax, float ay)
        {
            (ArenaScreenPoint at, float degrees, Vector2 scale) = ArenaStageGeometry.LieOnGround(inContainer);
            element.style.left = at.X;
            element.style.top = at.Y;
            element.style.transformOrigin = new TransformOrigin(Length.Percent(100 * ax), Length.Percent(100 * ay));
            element.style.translate = new Translate(Length.Percent(-100 * ax), Length.Percent(-100 * ay));
            element.style.rotate = new Rotate(degrees);
            element.style.scale = new Scale(new Vector3(scale.x, scale.y, 1));
        }

        /// <summary>这个函数把一段字做成小牌子：底色、黑边、右下角错开的影子（用粗一点的边代替）。</summary>
        static void Tag(Label label, Color fill, Color edge, float shadow)
        {
            label.style.backgroundColor = fill;
            ArenaUi.Border(label, 2, edge);
            label.style.borderRightWidth = 2 + shadow;
            label.style.borderBottomWidth = 2 + shadow;
            label.style.paddingLeft = 8;
            label.style.paddingRight = 8;
            label.style.paddingTop = 2;
            label.style.paddingBottom = 2;
        }
    }
}
