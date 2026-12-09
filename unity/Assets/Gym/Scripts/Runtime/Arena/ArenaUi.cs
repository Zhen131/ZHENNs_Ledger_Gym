// 这个文件是搭新观战画面用的小帮手：放一个框、放一行中英两种字、画一条线。
// 它不管哪一块放什么（ArenaView），颜色和字都从颜色表、文字表来。
// 一条决定：每个元素都按设计稿的像素绝对定位，画面固定 1600 × 900，由 UI Toolkit 整体缩放。
// 2026-12-03 定（W28 64A 第三节第 2 条：读数面板用 Unity 自带的 UI Toolkit）。

using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是搭画面的几个小帮手，只设样子，不放数。</summary>
    public sealed class ArenaUi
    {
        readonly ArenaFonts fonts;

        /// <summary>这个构造函数记下要用的字体；<paramref name="fonts"/> 为 null 时用默认字体（测试里）。</summary>
        public ArenaUi(ArenaFonts fonts) => this.fonts = fonts;

        /// <summary>这个函数放一个绝对定位的框，单位是设计稿像素。</summary>
        public VisualElement Box(VisualElement parent, float x, float y, float width, float height, Color? fill = null, string name = null)
        {
            var box = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = x;
            box.style.top = y;
            box.style.width = width;
            box.style.height = height;
            if (fill.HasValue) box.style.backgroundColor = fill.Value;
            parent.Add(box);
            return box;
        }

        /// <summary>这个函数给框加一圈边。</summary>
        public static void Border(VisualElement element, float width, Color color)
        {
            element.style.borderLeftWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderTopWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftColor = color;
            element.style.borderRightColor = color;
            element.style.borderTopColor = color;
            element.style.borderBottomColor = color;
        }

        /// <summary>
        /// 这个函数放一块设计稿样子的卡片：白底、黑边，右下角一块错开的深色影子。
        /// 交出的是卡片本身，影子在它后面。
        /// </summary>
        public VisualElement Card(VisualElement parent, float x, float y, float width, float height, Color fill, float shadow, string name = null)
        {
            if (shadow > 0) Box(parent, x + shadow, y + shadow, width, height, ArenaPalette.Ink);
            VisualElement card = Box(parent, x, y, width, height, fill, name);
            Border(card, 2, ArenaPalette.Ink);
            return card;
        }

        /// <summary>这个函数放一段字，左上角在（x, y）；<paramref name="width"/> 给了就在那个宽度里按 <paramref name="align"/> 排。</summary>
        public Label Text(VisualElement parent, float x, float y, string text, float size, Color color, ArenaFontKind font,
            string name = null, float width = -1, TextAnchor align = TextAnchor.UpperLeft, bool bold = false)
        {
            var label = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.left = x;
            label.style.top = y;
            if (width >= 0) label.style.width = width;
            label.style.fontSize = size;
            label.style.color = color;
            label.style.unityTextAlign = align;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.paddingLeft = 0;
            label.style.paddingRight = 0;
            label.style.paddingTop = 0;
            label.style.paddingBottom = 0;
            label.style.marginLeft = 0;
            label.style.marginRight = 0;
            label.style.marginTop = 0;
            label.style.marginBottom = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            fonts?.Apply(label, font);
            parent.Add(label);
            return label;
        }

        /// <summary>
        /// 这个函数放一行中英两种字：中文在前、大一点，英文小字紧跟在后。交出两段字，方便以后改。
        /// </summary>
        public (Label zh, Label en) Pair(VisualElement parent, float x, float y, ArenaWords words, float zhSize, Color zhColor,
            float enSize, string name = null, bool zhBold = true)
        {
            var row = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            row.style.position = Position.Absolute;
            row.style.left = x;
            row.style.top = y;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexEnd;
            parent.Add(row);
            Label zh = Inline(row, words.Main, zhSize, zhColor, ArenaFontKind.Bold, zhBold);
            Label en = SubInline(row, words, enSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            en.style.marginLeft = 6;
            en.style.letterSpacing = enSize * 0.12f;
            return (zh, en);
        }

        /// <summary>这个函数在一行里接着放一段字（不绝对定位）。</summary>
        public Label Inline(VisualElement row, string text, float size, Color color, ArenaFontKind font, bool bold)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.paddingLeft = 0;
            label.style.paddingRight = 0;
            label.style.paddingTop = 0;
            label.style.paddingBottom = 0;
            label.style.marginLeft = 0;
            label.style.marginRight = 0;
            label.style.marginTop = 0;
            label.style.marginBottom = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            fonts?.Apply(label, font);
            row.Add(label);
            return label;
        }

        /// <summary>
        /// 这个函数在一行里接着放一条字的副字（中英画面的英文小字）。
        /// 英文画面没有副字，这段字就不占地方，免得留下空行或空隙。
        /// </summary>
        public Label SubInline(VisualElement row, ArenaWords words, float size, Color color, ArenaFontKind font, bool bold)
        {
            Label label = Inline(row, words.Sub, size, color, font, bold);
            if (label.text.Length == 0) label.style.display = DisplayStyle.None;
            return label;
        }

        /// <summary>
        /// 这个函数把一段已建好的字改成一条字的副字；英文画面没有副字，就把这段字藏起来。
        /// 藏起来是为了排成一列时不留空行。
        /// </summary>
        public static void ShowSub(Label label, ArenaWords words)
        {
            label.text = words.Sub;
            label.style.display = label.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>这个函数给一段字换字体（例如数字换成等宽字）。</summary>
        public void Font(VisualElement element, ArenaFontKind kind) => fonts?.Apply(element, kind);

        /// <summary>
        /// 这个函数放一个跟着排的容器（不绝对定位），里面的东西按 <paramref name="direction"/> 一个接一个排。
        /// 开场、结算、总分三页用它排一行行的字，省得每段字都算坐标。
        /// </summary>
        public static VisualElement Flow(VisualElement parent, FlexDirection direction, string name = null)
        {
            var flow = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            flow.style.flexDirection = direction;
            parent.Add(flow);
            return flow;
        }

        /// <summary>这个函数给一块设四边的内边距：上下 <paramref name="vertical"/>，左右 <paramref name="horizontal"/>。</summary>
        public static void Pad(VisualElement element, float vertical, float horizontal)
        {
            element.style.paddingTop = vertical;
            element.style.paddingBottom = vertical;
            element.style.paddingLeft = horizontal;
            element.style.paddingRight = horizontal;
        }

        /// <summary>
        /// 这个函数把一段跟着排的字做成深底浅字的小牌子，例如「ROUND 1 / 3」。
        /// <paramref name="spacing"/> 是字距（像素）。
        /// </summary>
        public Label DarkTag(VisualElement parent, string text, float size, float spacing, string name = null)
        {
            Label tag = Inline(parent, text, size, ArenaPalette.Background, ArenaFontKind.Bold, true);
            tag.name = name;
            tag.style.backgroundColor = ArenaPalette.Ink;
            tag.style.letterSpacing = spacing;
            tag.style.alignSelf = Align.FlexStart;
            Pad(tag, ArenaLayout.Pages.TagPadV, ArenaLayout.Pages.TagPadH);
            return tag;
        }

        /// <summary>
        /// 这个函数放一个黄色的键帽和它下面的一行说明，例如键帽「空格 SPACE」、说明「开始 Start」。
        /// 交出放说明的那段字。
        /// </summary>
        public Label KeyCap(VisualElement parent, string key, ArenaWords caption, string name)
        {
            VisualElement column = Flow(parent, FlexDirection.Column, name);
            column.style.alignItems = Align.Center;
            Label cap = Inline(column, key, ArenaLayout.Pages.KeyCapSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
            cap.style.backgroundColor = ArenaPalette.Sun;
            Border(cap, 2, ArenaPalette.Ink);
            cap.style.borderRightWidth = 5;
            cap.style.borderBottomWidth = 5;
            Pad(cap, ArenaLayout.Pages.KeyCapPadV, ArenaLayout.Pages.KeyCapPadH);
            Label line = Inline(column, caption.Join(" "), ArenaLayout.Pages.SmallSize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false);
            line.style.marginTop = 5;
            return line;
        }
    }
}
