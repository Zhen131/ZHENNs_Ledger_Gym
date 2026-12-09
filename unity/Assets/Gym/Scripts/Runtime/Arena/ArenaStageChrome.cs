// 这个文件管舞台上那几行固定的字和右上角的按钮。
// 字有币对、一行说明、模型牌、地上三条道的说明；按钮是暂停、调慢、调快、重来，中间写速度。
// 观战和试玩共用这一份，只是说明的字不一样。
// 它不推播放（控制器），按钮按下只发一个命令。
// 一条决定：按钮和键做同一件事，键是 P [ ] R。
// 2026-12-03 定（W28 67B「做什么」第 6 条；69B 为试玩从观战画面里抽成一处）。

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是舞台上的固定字和四个按钮：建一次，每帧改速度和暂停的样子。</summary>
    public sealed class ArenaStageChrome
    {
        readonly ArenaUi ui;
        readonly VisualElement stage;
        readonly Label symbol, model, lanesZh, lanesEn, speed, speedEn;
        readonly VisualElement pauseIcon, playIcon;

        /// <summary>
        /// 这个构造函数在 <paramref name="stage"/> 上放好字和按钮。
        /// <paramref name="subtitle"/> 是币对旁边那句说明，<paramref name="lanes"/> 是左下角那两行。
        /// </summary>
        public ArenaStageChrome(VisualElement stage, ArenaUi ui, ArenaTextKey subtitle, ArenaTextKey lanes)
        {
            this.ui = ui;
            this.stage = stage;
            Rect s = ArenaLayout.Stage;
            symbol = ui.Text(stage, 24, 16, "", 22, ArenaPalette.Ink, ArenaFontKind.Bold, "symbol", -1, TextAnchor.UpperLeft, true);
            symbol.style.letterSpacing = 2;
            ArenaWords sub = ArenaText.Get(subtitle);
            ui.Text(stage, 170, 22, sub.Main, 14, ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
            ui.Text(stage, 24, 44, sub.Sub, 12, ArenaPalette.InkFaint, ArenaFontKind.Medium);
            model = ui.Text(stage, 24, 64, "", 12, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "model");
            model.style.backgroundColor = ArenaPalette.PanelWarm;
            ArenaUi.Border(model, 1.5f, ArenaPalette.Ink);
            model.style.paddingLeft = 8;
            model.style.paddingRight = 8;
            model.style.paddingTop = 2;
            model.style.paddingBottom = 2;
            lanesZh = ui.Text(stage, 24, s.height - 52, "", 14, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "lanes-caption");
            lanesEn = ui.Text(stage, 24, s.height - 30, "", 12, ArenaPalette.InkFaint, ArenaFontKind.Medium, "lanes-caption-en");
            ShowLanes(lanes);

            float step = ArenaLayout.ButtonStep, bx = s.width - ArenaLayout.ButtonsRight - 4 * step - ArenaLayout.SpeedWidth;
            pauseIcon = Button(bx, ArenaTextKey.KeyPause, ArenaCommand.Pause, DrawPause);
            playIcon = pauseIcon.parent.Q<VisualElement>("icon-play");
            Button(bx + step, ArenaTextKey.KeySlower, ArenaCommand.Slower, DrawMinus);
            float speedX = bx + 2 * step;
            speed = ui.Text(stage, speedX, 18, "", 15, ArenaPalette.Ink, ArenaFontKind.Mono, "speed", ArenaLayout.SpeedWidth, TextAnchor.UpperCenter, true);
            speedEn = ui.Text(stage, speedX, 38, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Mono, "speed-en", ArenaLayout.SpeedWidth, TextAnchor.UpperCenter);
            Button(speedX + ArenaLayout.SpeedWidth, ArenaTextKey.KeyFaster, ArenaCommand.Faster, DrawPlus);
            Button(speedX + ArenaLayout.SpeedWidth + step, ArenaTextKey.KeyRestart, ArenaCommand.Restart, DrawRestart);
        }

        /// <summary>按钮被按下时发出命令。</summary>
        public event Action<ArenaCommand> Pressed;

        /// <summary>这个函数写左上角的币对，例如 BTC / USDT。</summary>
        public void ShowSymbol(string pair) => symbol.text = pair;

        /// <summary>这个函数写币对下面那块小牌子；<paramref name="text"/> 为空时藏起来。</summary>
        public void ShowBadge(string text)
        {
            model.text = text ?? "";
            model.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>这个函数换左下角那两行说明。</summary>
        public void ShowLanes(ArenaTextKey key)
        {
            ArenaWords words = ArenaText.Get(key);
            lanesZh.text = words.Main;
            lanesEn.text = words.Sub;
        }

        /// <summary>这个函数按播放的状态写速度，换暂停和继续的图标。</summary>
        public void ShowStatus(ArenaStatus status)
        {
            ArenaWords pace = ArenaText.Get(ArenaTextKey.Speed, status.DaysPerSecond.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            speed.text = pace.Main;
            speedEn.text = pace.Sub;
            pauseIcon.style.display = status.Paused ? DisplayStyle.None : DisplayStyle.Flex;
            playIcon.style.display = status.Paused ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>这个函数放一个右上角的按钮：图标、底下的键名，按下发 <paramref name="command"/>。</summary>
        VisualElement Button(float x, ArenaTextKey key, ArenaCommand command, Action<Painter2D> draw)
        {
            float size = ArenaLayout.ButtonSize;
            VisualElement button = ui.Card(stage, x, ArenaLayout.ButtonTop, size, size, ArenaPalette.Panel, 2, $"button-{command}");
            button.pickingMode = PickingMode.Position;
            button.RegisterCallback<ClickEvent>(_ => Pressed?.Invoke(command));
            VisualElement icon = Icon(button, "icon", draw);
            if (command == ArenaCommand.Pause) Icon(button, "icon-play", DrawPlay).style.display = DisplayStyle.None;
            ArenaWords words = ArenaText.Get(key);
            ui.Text(stage, x - 8, ArenaLayout.ButtonTop + size + 4, words.JoinEnFirst(" "), 11, ArenaPalette.InkFaint, ArenaFontKind.Mono, null, 60, TextAnchor.UpperCenter);
            return icon;
        }

        static VisualElement Icon(VisualElement button, string name, Action<Painter2D> draw)
        {
            var icon = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            icon.style.position = Position.Absolute;
            icon.style.left = 11;
            icon.style.top = 11;
            icon.style.width = 18;
            icon.style.height = 18;
            icon.generateVisualContent += c => draw(c.painter2D);
            button.Add(icon);
            return icon;
        }

        static void DrawPause(Painter2D p)
        {
            p.fillColor = ArenaPalette.Ink;
            Rect(p, 3.5f, 2.5f, 4, 13);
            Rect(p, 10.5f, 2.5f, 4, 13);
        }

        static void DrawPlay(Painter2D p)
        {
            p.fillColor = ArenaPalette.Ink;
            p.BeginPath();
            p.MoveTo(new Vector2(4.5f, 2.5f));
            p.LineTo(new Vector2(15.5f, 9));
            p.LineTo(new Vector2(4.5f, 15.5f));
            p.ClosePath();
            p.Fill();
        }

        static void DrawMinus(Painter2D p) => Stroke(p, new Vector2(3.5f, 9), new Vector2(14.5f, 9));

        static void DrawPlus(Painter2D p)
        {
            DrawMinus(p);
            Stroke(p, new Vector2(9, 3.5f), new Vector2(9, 14.5f));
        }

        static void DrawRestart(Painter2D p)
        {
            p.strokeColor = ArenaPalette.Ink;
            p.lineWidth = 2.2f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(new Vector2(9, 9), 5.5f, -150, 180);
            p.Stroke();
            Stroke(p, new Vector2(2.5f, 2.5f), new Vector2(2.5f, 6.5f));
            Stroke(p, new Vector2(2.5f, 6.5f), new Vector2(6.5f, 6.5f));
        }

        static void Rect(Painter2D p, float x, float y, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        static void Stroke(Painter2D p, Vector2 from, Vector2 to)
        {
            p.strokeColor = ArenaPalette.Ink;
            p.lineWidth = 2.5f;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(from);
            p.LineTo(to);
            p.Stroke();
        }
    }
}
