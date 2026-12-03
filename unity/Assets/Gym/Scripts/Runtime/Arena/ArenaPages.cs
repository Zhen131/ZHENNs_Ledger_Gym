// 这个文件放开场、结算、总分三个整页共用的零件。
// 零件有整页的底、方格、圆、斜着的 VS 牌、任务那几句话、两句话的卡片。
// 它不管哪一页放什么（ArenaIntroScreen、ArenaResultScreen、ArenaFinalScreen），颜色和字从颜色表、文字表来。
// 一条决定：三页都是整块 1600 × 900，盖在观战主画面上面；底上的方格和圆用画笔画，不用图片。
// 2026-12-03 定（W28 68B「做什么」第 2～4 条；样子照设计稿 WarmRoundIntro、WarmResult、WarmFinal）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是三个整页共用的零件，每样只写一次。</summary>
    public static class ArenaPages
    {
        /// <summary>
        /// 这个函数建一整页：1600 × 900，底色是暖白，<paramref name="drawBackdrop"/> 在底上画方格、圆或斜线。
        /// 建好先藏着，要显示时由那一页自己打开。
        /// </summary>
        public static VisualElement NewPage(VisualElement root, ArenaUi ui, string name, Action<Painter2D> drawBackdrop)
        {
            VisualElement page = ui.Box(root, 0, 0, ArenaLayout.ScreenWidth, ArenaLayout.ScreenHeight, ArenaPalette.Background, name);
            page.style.overflow = Overflow.Hidden;
            VisualElement back = ui.Box(page, 0, 0, ArenaLayout.ScreenWidth, ArenaLayout.ScreenHeight, null, name + "-backdrop");
            back.generateVisualContent += c => drawBackdrop(c.painter2D);
            page.style.display = DisplayStyle.None;
            return page;
        }

        /// <summary>这个函数放一个绝对定位、里面从上往下排的容器。</summary>
        public static VisualElement Column(VisualElement parent, float x, float y, float width, string name)
        {
            var column = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            column.style.position = Position.Absolute;
            column.style.left = x;
            column.style.top = y;
            column.style.width = width;
            column.style.flexDirection = FlexDirection.Column;
            parent.Add(column);
            return column;
        }

        /// <summary>这个函数在整页上铺一层方格，每格 80 像素，线是深棕色、不透明度 <paramref name="alpha"/>。</summary>
        public static void Grid(Painter2D p, float alpha)
        {
            p.strokeColor = ArenaPalette.Fade(ArenaPalette.Ink, alpha);
            p.lineWidth = 1;
            for (float x = ArenaLayout.PageGrid; x < ArenaLayout.ScreenWidth; x += ArenaLayout.PageGrid) Line(p, new Vector2(x, 0), new Vector2(x, ArenaLayout.ScreenHeight));
            for (float y = ArenaLayout.PageGrid; y < ArenaLayout.ScreenHeight; y += ArenaLayout.PageGrid) Line(p, new Vector2(0, y), new Vector2(ArenaLayout.ScreenWidth, y));
        }

        /// <summary>这个函数画一个实心圆（结算和总分角上那个淡黄的大圆）。</summary>
        public static void Disc(Painter2D p, Vector2 centre, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(centre, radius, 0, 360);
            p.Fill();
        }

        /// <summary>这个函数画一个实心多边形。</summary>
        public static void Polygon(Painter2D p, Color color, params Vector2[] corners)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(corners[0]);
            for (int i = 1; i < corners.Length; i++) p.LineTo(corners[i]);
            p.ClosePath();
            p.Fill();
        }

        /// <summary>
        /// 这个函数放一块往右斜的深色 VS 牌，右下角错开一块红影子，正中写黄色的 VS。
        /// 斜的样子用画笔画成平行四边形（UI 没有斜切），字本身不斜。
        /// </summary>
        public static VisualElement Skewed(VisualElement parent, ArenaUi ui, Rect at, float skewDegrees, float shadow, float fontSize, string name)
        {
            VisualElement box = ui.Box(parent, at.x, at.y, at.width + shadow, at.height + shadow, null, name);
            float lean = at.height * Mathf.Tan(skewDegrees * Mathf.Deg2Rad) / 2;
            box.generateVisualContent += c =>
            {
                Painter2D p = c.painter2D;
                Polygon(p, ArenaPalette.Down, Lean(at.width, at.height, lean, shadow));
                Polygon(p, ArenaPalette.Ink, Lean(at.width, at.height, lean, 0));
            };
            Label vs = ui.Text(box, 0, 0, "VS", fontSize, ArenaPalette.Sun, ArenaFontKind.Bold, name + "-text", at.width, TextAnchor.MiddleCenter, true);
            vs.style.height = at.height;
            vs.style.unityFontStyleAndWeight = FontStyle.BoldAndItalic;
            return box;
        }

        /// <summary>这个函数回答平行四边形的四个角：上边往右、下边往左各挪 <paramref name="lean"/>，整个再错开 <paramref name="offset"/>。</summary>
        static Vector2[] Lean(float width, float height, float lean, float offset) => new[]
        {
            new Vector2(lean + offset, offset), new Vector2(width + lean + offset, offset),
            new Vector2(width - lean + offset, height + offset), new Vector2(-lean + offset, height + offset),
        };

        /// <summary>
        /// 这个函数回答任务卡上那两句话：任务（中英）和底下的小字（中英）。
        /// 回撤线写「活下来」，收益线写「跟上」，没有门槛写「只计分」；数取自对手这一回合的成绩。
        /// 举例：回撤线 0.4132 → 答「活下来：最深回撤不超过 41.32%」和「这条线是对手自己这一回合的成绩。」
        /// </summary>
        public static (ArenaWords mission, ArenaWords note) MissionWords(ArenaThresholdKind kind, double? line)
        {
            string value = Tint(line.HasValue ? ArenaFormat.Percent(line.Value, 2) : ArenaTopBar.Blank, ArenaPalette.DownText);
            switch (kind)
            {
                case ArenaThresholdKind.Drawdown:
                    return (ArenaText.Get(ArenaTextKey.MissionSurvive, value), ArenaText.Get(ArenaTextKey.MissionLineNote));
                case ArenaThresholdKind.Return:
                    return (ArenaText.Get(ArenaTextKey.MissionKeepUp, value), ArenaText.Get(ArenaTextKey.MissionLineNote));
                default:
                    return (ArenaText.Get(ArenaTextKey.MissionScoreOnly), ArenaText.Get(ArenaTextKey.MissionNoLineNote));
            }
        }

        /// <summary>
        /// 这个函数回答结算页任务下面那一条画多长、门槛虚线在哪（都是 0～1 的比例）。
        /// 回撤线：血条长 1 − 最深回撤，虚线在 1 − 门槛。
        /// 收益线：条长 = 收益 ÷ 满刻度，满刻度是收益和门槛里较大那个的 1.25 倍；收益为负时条是空的。
        /// 没有门槛：不画这一条，答 0 和 null。
        /// 举例：收益 0.4282、门槛 0.3901 → 满刻度 0.5353，条长约 0.80，虚线约 0.73。
        /// 这里只把底座给的数换成长度，不另算收益。
        /// </summary>
        public static (double fill, double? line) MissionBar(ArenaThresholdKind kind, double agentReturn, double agentMaxDrawdown, double? threshold)
        {
            switch (kind)
            {
                case ArenaThresholdKind.Drawdown:
                    return (Math.Max(0, 1 - agentMaxDrawdown), threshold.HasValue ? 1 - threshold.Value : (double?)null);
                case ArenaThresholdKind.Return:
                    double top = Math.Max(agentReturn, threshold ?? 0) * ArenaLayout.Result.ReturnBarHeadroom;
                    if (!(top > 0)) return (0, null);
                    double? at = threshold.HasValue ? Math.Max(0, threshold.Value) / top : (double?)null;
                    return (Math.Max(0, agentReturn) / top, at);
                default:
                    return (0, null);
            }
        }

        /// <summary>
        /// 这个函数回答一个回合的门槛简写，回合牌和总分表用。
        /// 举例：回撤线 0.4132 → 答「回撤 ≤ 41.32%」；没有门槛 → 答「只计分」。
        /// </summary>
        public static ArenaWords GateShort(ArenaThresholdKind kind, double? line)
        {
            string value = line.HasValue ? ArenaFormat.Percent(line.Value, 2) : ArenaTopBar.Blank;
            switch (kind)
            {
                case ArenaThresholdKind.Drawdown: return ArenaText.Get(ArenaTextKey.ChipDrawdown, value);
                case ArenaThresholdKind.Return: return ArenaText.Get(ArenaTextKey.ChipReturn, value);
                default: return ArenaText.Get(ArenaTextKey.GateScoreOnly);
            }
        }

        /// <summary>
        /// 这个函数回答一个走完的回合的判定那几个字：过关、出局、只计分。
        /// 它只看底座给的判定，不自己比。
        /// </summary>
        public static ArenaWords VerdictWords(ArenaVerdict verdict)
        {
            switch (verdict)
            {
                case ArenaVerdict.Pass: return ArenaText.Get(ArenaTextKey.GateCleared);
                case ArenaVerdict.Fail: return ArenaText.Get(ArenaTextKey.StampOut);
                default: return ArenaText.Get(ArenaTextKey.GateScoreOnly);
            }
        }

        /// <summary>这个函数回答判定用什么颜色：过关绿、出局红、只计分深棕。</summary>
        public static Color VerdictColor(ArenaVerdict verdict) =>
            verdict == ArenaVerdict.Pass ? ArenaPalette.UpText : verdict == ArenaVerdict.Fail ? ArenaPalette.DownText : ArenaPalette.Ink;

        /// <summary>这个函数回答判定用什么底色：过关浅绿、出局浅红、只计分浅黄。</summary>
        public static Color VerdictBack(ArenaVerdict verdict) =>
            verdict == ArenaVerdict.Pass ? ArenaPalette.ClearedBack : verdict == ArenaVerdict.Fail ? ArenaPalette.OutBack : ArenaPalette.MissionNow;

        /// <summary>
        /// 这个函数给一段字里的一个数上色（富文本），例如门槛 41.32% 用红色，和设计稿一样。
        /// 颜色仍从颜色表来，这里只把它写成标签。
        /// </summary>
        public static string Tint(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

        /// <summary>这个函数把旋钮的几档写成一行，例如 "30% / 50% / 70%"。</summary>
        public static string LevelsText(IReadOnlyList<double> levels)
        {
            var parts = new List<string>();
            foreach (double level in levels) parts.Add(ArenaFormat.Percent(level, 0));
            return string.Join(" / ", parts);
        }

        /// <summary>
        /// 这个函数放一张「谁说了一句话」的卡片：上面一行是谁，中间是中文，下面是英文。
        /// 交出放中文和英文的两段字，每回合重写。
        /// </summary>
        public static (Label zh, Label en) Quote(VisualElement parent, ArenaUi ui, ArenaWords who, Color whoColor, Color back, float zhSize,
            string name)
        {
            VisualElement card = ArenaUi.Flow(parent, FlexDirection.Column, name);
            card.style.backgroundColor = back;
            ArenaUi.Border(card, 2, ArenaPalette.Ink);
            card.style.borderRightWidth = 2 + ArenaLayout.SmallShadow;
            card.style.borderBottomWidth = 2 + ArenaLayout.SmallShadow;
            ArenaUi.Pad(card, ArenaLayout.Pages.QuotePadV, ArenaLayout.Pages.QuotePadH);
            ui.Inline(card, $"{who.Zh} {who.En}", ArenaLayout.Pages.SmallSize, whoColor, ArenaFontKind.Bold, true).style.letterSpacing = 1.4f;
            Label zh = ui.Inline(card, "", zhSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            zh.name = name + "-zh";
            zh.style.whiteSpace = WhiteSpace.Normal;
            Label en = ui.Inline(card, "", ArenaLayout.Pages.QuoteEnSize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false);
            en.name = name + "-en";
            en.style.whiteSpace = WhiteSpace.Normal;
            return (zh, en);
        }

        /// <summary>这个函数放右上角那块模型牌和底下一行小字；交出模型牌那段字。</summary>
        public static Label ModelBadge(VisualElement parent, ArenaUi ui, float top, string name)
        {
            VisualElement column = Column(parent, ArenaLayout.PageMargin, top, ArenaLayout.PageWidth, name);
            column.style.alignItems = Align.FlexEnd;
            Label badge = ui.Inline(column, "", ArenaLayout.Pages.BadgeSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
            badge.name = name + "-text";
            badge.style.backgroundColor = ArenaPalette.Panel;
            ArenaUi.Border(badge, 2, ArenaPalette.Ink);
            ArenaUi.Pad(badge, ArenaLayout.Pages.BadgePadV, ArenaLayout.Pages.BadgePadH);
            ArenaWords note = ArenaText.Get(ArenaTextKey.SourceNote);
            ui.Inline(column, note.Zh, ArenaLayout.Pages.SmallSize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false).style.marginTop = 6;
            ui.Inline(column, note.En, ArenaLayout.Pages.TinySize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            return badge;
        }

        /// <summary>这个函数把模型牌写成「模型 MODEL 名字」。</summary>
        public static string ModelText(string modelName)
        {
            ArenaWords tag = ArenaText.Get(ArenaTextKey.ModelTag);
            return $"{tag.Zh} {tag.En} {modelName}";
        }

        static void Line(Painter2D p, Vector2 from, Vector2 to)
        {
            p.BeginPath();
            p.MoveTo(from);
            p.LineTo(to);
            p.Stroke();
        }
    }
}
