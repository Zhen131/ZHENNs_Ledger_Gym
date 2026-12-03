// 这个文件管舞台上贴在 3D 画面前面的东西。
// 有价格刻度的数、道上的 70%/50%/30%、「未来」、旗子。
// 还有价格牌、站在道上的小人和换档的话。
// 观战有智能体和对手两个小人；试玩多一个人，没有模型时少智能体。
// 它不画柱子和地面（ArenaStageMesh），位置都按 ArenaStageGeometry 的同一套透视算，所以和柱子对得齐。
// 一条决定：小人站在目标档那条道上，换档时跳过去；对手一直在中间那条道。
// 道上的字和「未来」躺在地上；换档那句话不许盖住道上的字。
// 2026-12-03 定（W28 67B「做什么」第 3 条、「怎样算做完」第 2 条；68B 第 8 条；69B 第 5 条）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>
    /// 舞台上一个会走的小人长什么样：名字、图、站在哪一列、多大。
    /// 还有换档那句话的底色和用哪条字。
    /// </summary>
    public readonly struct ArenaWalkerLook
    {
        /// <summary>这个构造函数记下一个小人的样子；<paramref name="bubbleName"/> 是换档那句话的元素名。</summary>
        public ArenaWalkerLook(string name, Texture2D picture, float x, float size, Color bubbleColor, ArenaTextKey bubbleWords,
            string bubbleName)
        {
            Name = name;
            Picture = picture;
            X = x;
            Size = size;
            BubbleColor = bubbleColor;
            BubbleWords = bubbleWords;
            BubbleName = bubbleName;
        }

        /// <summary>元素名的前缀，例如 agent、player。</summary>
        public string Name { get; }
        /// <summary>小人的图；为 null 时不放图（测试里）。</summary>
        public Texture2D Picture { get; }
        /// <summary>站的位置：舞台容器里的横坐标。</summary>
        public float X { get; }
        /// <summary>图多大（设计稿像素，见方）。</summary>
        public float Size { get; }
        /// <summary>换档那句话的底色。</summary>
        public Color BubbleColor { get; }
        /// <summary>换档那句话用文字表里哪一条，{0} 是新的档。</summary>
        public ArenaTextKey BubbleWords { get; }
        /// <summary>换档那句话的元素名。</summary>
        public string BubbleName { get; }
    }

    /// <summary>这个类是舞台前面那一层：建一次，每天挪位置、改字；小人跳道由 <see cref="Tick"/> 一帧帧推。</summary>
    public sealed class ArenaStageOverlay
    {
        readonly ArenaUi ui;
        readonly VisualElement layer;
        readonly Label[] priceLabels = new Label[ArenaLayout.PriceLines.Length];
        readonly Label[] laneLabels = new Label[ArenaLayout.LaneTops.Length];
        readonly Label futureZh, futureEn, priceTag;
        readonly VisualElement rivalShadow, rivalFigure;
        readonly float rivalX, rivalSize;
        readonly Walker[] walkers;
        readonly VisualElement flags;
        readonly List<int> flagDays = new List<int>();
        readonly List<Rect> labelledFlags = new List<Rect>();
        int rivalLane;

        /// <summary>这个构造函数在 <paramref name="stage"/> 上建好观战的这一层：智能体一个小人，对手躺在中间。</summary>
        public ArenaStageOverlay(VisualElement stage, ArenaUi ui, Texture2D agentPicture, Texture2D rivalPicture)
            : this(stage, ui, rivalPicture, ArenaLayout.RivalX, ArenaLayout.RivalSize, new ArenaWalkerLook("agent", agentPicture,
                ArenaLayout.AgentX, ArenaLayout.AgentSize, ArenaPalette.AgentText, ArenaTextKey.Shift, "shift-bubble"))
        {
        }

        /// <summary>
        /// 这个构造函数在 <paramref name="stage"/> 上建好这一层：对手站在 <paramref name="rivalX"/>。
        /// <paramref name="looks"/> 是会走的几个小人，第一个的道上那几个字会亮。
        /// </summary>
        public ArenaStageOverlay(VisualElement stage, ArenaUi ui, Texture2D rivalPicture, float rivalX, float rivalSize,
            params ArenaWalkerLook[] looks)
        {
            this.ui = ui;
            this.rivalX = rivalX;
            this.rivalSize = rivalSize;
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
            walkers = new Walker[looks.Length];
            for (int i = looks.Length - 1; i >= 0; i--) walkers[i] = new Walker(looks[i], Shadow());
            rivalFigure = Figure(rivalPicture, "rival-figure");
            for (int i = looks.Length - 1; i >= 0; i--) walkers[i].Figure = Figure(looks[i].Picture, $"{looks[i].Name}-figure");

            priceTag = ui.Text(layer, 0, 0, "", 20, ArenaPalette.Ink, ArenaFontKind.Mono, "price-tag", -1, TextAnchor.MiddleLeft, true);
            Tag(priceTag, ArenaPalette.Panel, ArenaPalette.Ink, 3);
            foreach (Walker w in walkers)
            {
                w.Bubble = ui.Text(layer, 0, 0, "", 15, ArenaPalette.Panel, ArenaFontKind.Mono, w.Look.BubbleName, -1, TextAnchor.MiddleCenter, true);
                Tag(w.Bubble, w.Look.BubbleColor, ArenaPalette.Ink, 2);
            }
        }

        /// <summary>第一个小人现在站在哪条道（0 是 70%，2 是 30%）；还没走时是 −1。测试用。</summary>
        public int AgentLane => walkers[0].Lane;
        /// <summary>第 <paramref name="walker"/> 个小人现在站在哪条道；不在台上时是 −1。测试用。</summary>
        public int LaneOf(int walker) => walkers[walker].Lane;
        /// <summary>写了字的那几面旗的字牌在舞台上的框，互不相交。测试用。</summary>
        public IReadOnlyList<Rect> LabelledFlags => labelledFlags;
        /// <summary>舞台上插着旗的那几天（从 0 数）。测试用。</summary>
        public IReadOnlyList<int> FlagDays => flagDays;
        /// <summary>对手那条道（0 是 70%，2 是 30%）；第一次 <see cref="Show"/> 之后才有。</summary>
        public int RivalLane => rivalLane;
        /// <summary>第一个小人还在跳。</summary>
        public bool Jumping => walkers[0].Jumping;

        /// <summary>
        /// 这个函数按观战这一帧挪字、插旗、放小人。<paramref name="pillars"/> 是舞台上看得见的柱子。
        /// 换了道时小人从原来的道起跳；<paramref name="jump"/> 为 false 时直接站过去（重来、跳着走时）。
        /// </summary>
        public void Show(ArenaFrame frame, IReadOnlyList<ArenaPillar> pillars, bool jump) =>
            Show(frame.Session.Levels, new[] { frame.Feed?.Days }, frame.DayIndex, pillars, frame.Feed?.Days, ArenaPalette.AgentText, jump);

        /// <summary>
        /// 这个函数按这一天挪字、插旗、放几个小人。
        /// <paramref name="walkerDays"/> 和建的时候给的小人一一对应：每个小人走过的天；为 null 的小人不上台。
        /// <paramref name="flagSource"/> 是插旗看谁的换档（按天号取）；为 null 时不插旗。
        /// <paramref name="flagColor"/> 是旗面的颜色：观战蓝，试玩用人的粉。
        /// </summary>
        public void Show(IReadOnlyList<double> levels, IReadOnlyList<IReadOnlyList<ArenaDay>> walkerDays, int dayIndex,
            IReadOnlyList<ArenaPillar> pillars, IReadOnlyList<ArenaDay> flagSource, Color flagColor, bool jump)
        {
            rivalLane = ArenaStageGeometry.LaneOf(levels, RivalLevel(levels));
            layer.style.display = DisplayStyle.Flex;
            for (int k = 0; k < walkers.Length; k++)
            {
                IReadOnlyList<ArenaDay> days = k < walkerDays.Count ? walkerDays[k] : null;
                ArenaDay day = days != null && dayIndex >= 0 && dayIndex < days.Count ? days[dayIndex] : null;
                walkers[k].Show(days, day, levels, rivalLane, jump);
            }
            int lit = walkers[0].Lane;
            for (int i = 0; i < laneLabels.Length; i++)
            {
                laneLabels[i].text = ArenaFormat.Percent(levels[levels.Count - 1 - i], 0);
                laneLabels[i].style.color = i == lit ? ArenaPalette.Ink : ArenaPalette.Fade(ArenaPalette.Ink, 0.3f);
                Lie(laneLabels[i], new Vector3(ArenaLayout.LaneLabelX, ArenaLayout.ContainerHeight, ArenaStageGeometry.LaneZ(i)), 0, 0.5f);
            }
            Lie(futureZh, new Vector3(ArenaLayout.FutureLabelX, ArenaLayout.ContainerHeight, ArenaStageGeometry.GroundZ(ArenaLayout.FutureZhDepth)), 0, 0);
            Lie(futureEn, new Vector3(ArenaLayout.FutureLabelX, ArenaLayout.ContainerHeight, ArenaStageGeometry.GroundZ(ArenaLayout.FutureEnDepth)), 0, 0);

            ShowScale(pillars);
            ShowFlags(pillars, flagSource, flagColor);
            ShowPriceTag(pillars);
            PlaceFigures();
        }

        /// <summary>这个函数把小人跳道往前推 <paramref name="seconds"/> 秒。</summary>
        public void Tick(float seconds)
        {
            bool any = false;
            foreach (Walker w in walkers) any |= w.Tick(seconds);
            if (any) PlaceFigures();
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
        /// 这个函数给换档的柱子插旗，从最新的一天往回插；换没换档看 <paramref name="source"/> 那一天。
        /// 旗上的字牌和已经写了字的旗相交时，这一面只留旗杆和一个不带字的小旗块。
        /// 为什么用字框相交来判断：换档很密的模型（一年换 124 次）字会互相压住。
        /// （2026-12-03 派活会话看图后定。）
        /// </summary>
        void ShowFlags(IReadOnlyList<ArenaPillar> pillars, IReadOnlyList<ArenaDay> source, Color color)
        {
            flags.Clear();
            flagDays.Clear();
            labelledFlags.Clear();
            if (source == null) return;
            for (int i = pillars.Count - 1; i >= 0; i--)
            {
                ArenaPillar p = pillars[i];
                int number = p.Day.Number;
                if (number >= source.Count || !source[number].Changed || p.Slot < ArenaLayout.FlagFromPillar) continue;
                flagDays.Insert(0, number);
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
                    ui.Box(flags, foot.X + 1, foot.Y - pole, block.x, block.y, color, $"flag-block-{number}");
                    continue;
                }
                labelledFlags.Add(plate);
                Label label = ui.Text(flags, 0, 0, ArenaText.Get(ArenaTextKey.Flag, ArenaFormat.Percent(source[number].Target, 0)).En, 14,
                    ArenaPalette.Panel, ArenaFontKind.Mono, $"flag-{number}", -1, TextAnchor.MiddleCenter, true);
                Tag(label, color, ArenaPalette.Ink, 0);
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

        void PlaceFigures()
        {
            Stand(rivalFigure, rivalShadow, rivalX, ArenaStageGeometry.LaneZ(rivalLane), 0, rivalSize);
            foreach (Walker w in walkers)
            {
                w.Figure.style.display = w.OnStage ? DisplayStyle.Flex : DisplayStyle.None;
                w.Shadow.style.display = w.Figure.style.display;
                float lane = w.CurrentLane();
                float z = Mathf.Lerp(ArenaStageGeometry.LaneZ(Mathf.FloorToInt(lane)), ArenaStageGeometry.LaneZ(Mathf.CeilToInt(lane)), lane - Mathf.Floor(lane));
                float lift = Mathf.Sin(Mathf.PI * w.JumpProgress) * ArenaLayout.JumpHeight;
                ArenaScreenPoint foot = Stand(w.Figure, w.Shadow, w.Look.X, z, lift, w.Look.Size);
                // 那句话的右边不越过道上那几个字的左边，免得盖住 70%（第 67 批第 2 次验收，牛市第 136 天）
                Label bubble = w.Bubble;
                float width = float.IsNaN(bubble.resolvedStyle.width) || bubble.resolvedStyle.width <= 0 ? ArenaLayout.BubbleGuessWidth : bubble.resolvedStyle.width;
                float right = Math.Min(foot.X + width / 2, LaneLabelsLeft() - ArenaLayout.BubbleGap);
                bubble.style.left = right - width;
                bubble.style.translate = new Translate(0, 0);
                bubble.style.top = foot.Y - (w.Look.Size + lift) * foot.Scale - 34;
            }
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
        static ArenaScreenPoint Stand(VisualElement figure, VisualElement shadow, float x, float z, float lift, float size)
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

        /// <summary>舞台上一个会走的小人：站哪条道、跳道走到哪了、头上的话。</summary>
        sealed class Walker
        {
            float laneShown = -1, jumpFrom, jumpTo, jumpElapsed = ArenaMotion.JumpSeconds;

            /// <summary>这个构造函数记下样子和脚下的影子。</summary>
            public Walker(ArenaWalkerLook look, VisualElement shadow)
            {
                Look = look;
                Shadow = shadow;
            }

            public ArenaWalkerLook Look { get; }
            public VisualElement Shadow { get; }
            public VisualElement Figure { get; set; }
            public Label Bubble { get; set; }
            /// <summary>现在站在哪条道；不在台上或还没走时是 −1。</summary>
            public int Lane { get; private set; } = -1;
            /// <summary>这个小人在台上（有走过的天）。</summary>
            public bool OnStage { get; private set; }
            public bool Jumping => jumpElapsed < ArenaMotion.JumpSeconds;
            public float JumpProgress => jumpElapsed / ArenaMotion.JumpSeconds;

            /// <summary>
            /// 这个函数按这一天放好道和头上的话。
            /// 不在台上时站在对手那条道上、藏起来；还没走第一天时也站在对手那条道上。
            /// </summary>
            public void Show(IReadOnlyList<ArenaDay> days, ArenaDay day, IReadOnlyList<double> levels, int rivalLane, bool jump)
            {
                OnStage = day != null;
                int lane = day == null ? rivalLane : ArenaStageGeometry.LaneOf(levels, day.Level);
                Lane = day == null ? -1 : lane;
                if (laneShown < 0 || !jump) JumpTo(lane, false);
                else if (Math.Abs(lane - jumpTo) > 0.01f) JumpTo(lane, true);
                bool on = false;
                if (day != null)
                    for (int i = day.Number; i >= 0 && i > day.Number - ArenaLayout.BubbleDays; i--)
                        if (days[i].Changed) on = true;
                Bubble.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) return;
                ArenaWords words = ArenaText.Get(Look.BubbleWords, ArenaFormat.Percent(day.Target, 0));
                Bubble.text = $"{words.Zh} {words.En}";
            }

            /// <summary>这个函数把跳道往前推 <paramref name="seconds"/> 秒；还在跳时答 true。</summary>
            public bool Tick(float seconds)
            {
                if (!Jumping) return false;
                jumpElapsed = Math.Min(ArenaMotion.JumpSeconds, jumpElapsed + seconds);
                return true;
            }

            /// <summary>这个函数回答小人此刻在两条道之间的哪里（跳的途中是小数）。</summary>
            public float CurrentLane() => Mathf.Lerp(jumpFrom, jumpTo, jumpElapsed / ArenaMotion.JumpSeconds);

            void JumpTo(int lane, bool animate)
            {
                jumpFrom = laneShown < 0 || !animate ? lane : CurrentLane();
                jumpTo = lane;
                jumpElapsed = animate ? 0 : ArenaMotion.JumpSeconds;
                laneShown = lane;
            }
        }
    }
}
