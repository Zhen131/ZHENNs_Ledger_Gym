// 这个文件把新观战画面拼在一起：顶栏、舞台、右栏、底栏。
// 还有右上角四个按钮和提示。舞台是 3D 画面加前面那层字。
// 开场、结算、总分三个整页也挂在这里，盖在观战主画面上面。
// 它不算数（观战底座），也不推播放（ArenaController）；每一块怎么画在各自的文件里。
// 一条决定：按钮和键做同一件事，按钮按下只发一个命令，由控制器去做。
// 2026-12-03 定（W28 67B「做什么」第 6 条：暂停、调慢、调快、重来四个按钮，键是 P [ ] R）。

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>画面上的一个命令：按钮或键都发它。</summary>
    public enum ArenaCommand
    {
        /// <summary>暂停或继续（P）。</summary>
        Pause,
        /// <summary>调慢一档（[）。</summary>
        Slower,
        /// <summary>调快一档（]）。</summary>
        Faster,
        /// <summary>回到回合开头（R）。</summary>
        Restart,
        /// <summary>暂停时走一天（N）。</summary>
        StepOne,
    }

    /// <summary>这个类是整块画面：建一次，每天交一帧进来重画。</summary>
    public sealed class ArenaView
    {
        readonly ArenaUi ui;
        readonly ArenaTopBar top;
        readonly ArenaStageOverlay overlay;
        readonly ArenaLoopPanel loop;
        readonly ArenaBottomBar bottom;
        readonly VisualElement stage, notice;
        readonly Label symbol, model, speed, speedEn, noticeZh, noticeEn;
        readonly VisualElement pauseIcon, playIcon;
        readonly List<ArenaPillar> pillars = new List<ArenaPillar>();
        readonly List<int> trailLanes = new List<int>();

        /// <summary>
        /// 这个构造函数建好整块画面。<paramref name="fonts"/> 为 null 时用默认字体，两张图为 null 时不放小人（测试里）。
        /// </summary>
        public ArenaView(ArenaFonts fonts, Texture2D agentPicture, Texture2D rivalPicture)
        {
            ui = new ArenaUi(fonts);
            Root = new VisualElement { name = "arena", pickingMode = PickingMode.Ignore };
            Root.style.position = Position.Absolute;
            Root.style.width = ArenaLayout.ScreenWidth;
            Root.style.height = ArenaLayout.ScreenHeight;
            Root.style.backgroundColor = ArenaPalette.Background;
            Root.style.overflow = Overflow.Hidden;

            Rect s = ArenaLayout.Stage;
            stage = ui.Box(Root, s.x, s.y, s.width, s.height, ArenaPalette.Stage, "stage");
            stage.style.overflow = Overflow.Hidden;
            overlay = new ArenaStageOverlay(stage, ui, agentPicture, rivalPicture);
            symbol = ui.Text(stage, 24, 16, "", 22, ArenaPalette.Ink, ArenaFontKind.Bold, "symbol", -1, TextAnchor.UpperLeft, true);
            symbol.style.letterSpacing = 2;
            ArenaWords subtitle = ArenaText.Get(ArenaTextKey.StageSubtitle);
            ui.Text(stage, 170, 22, subtitle.Zh, 14, ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
            ui.Text(stage, 24, 44, subtitle.En, 12, ArenaPalette.InkFaint, ArenaFontKind.Medium);
            model = ui.Text(stage, 24, 64, "", 12, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "model");
            model.style.backgroundColor = ArenaPalette.PanelWarm;
            ArenaUi.Border(model, 1.5f, ArenaPalette.Ink);
            model.style.paddingLeft = 8;
            model.style.paddingRight = 8;
            model.style.paddingTop = 2;
            model.style.paddingBottom = 2;
            ArenaWords lanes = ArenaText.Get(ArenaTextKey.LanesCaption);
            ui.Text(stage, 24, s.height - 52, lanes.Zh, 14, ArenaPalette.InkSoft, ArenaFontKind.SemiBold);
            ui.Text(stage, 24, s.height - 30, lanes.En, 12, ArenaPalette.InkFaint, ArenaFontKind.Medium);

            float step = ArenaLayout.ButtonStep, bx = s.width - ArenaLayout.ButtonsRight - 4 * step - ArenaLayout.SpeedWidth;
            pauseIcon = Button(bx, ArenaTextKey.KeyPause, ArenaCommand.Pause, DrawPause);
            playIcon = pauseIcon.parent.Q<VisualElement>("icon-play");
            Button(bx + step, ArenaTextKey.KeySlower, ArenaCommand.Slower, DrawMinus);
            float speedX = bx + 2 * step;
            speed = ui.Text(stage, speedX, 18, "", 15, ArenaPalette.Ink, ArenaFontKind.Mono, "speed", ArenaLayout.SpeedWidth, TextAnchor.UpperCenter, true);
            speedEn = ui.Text(stage, speedX, 38, "", 11, ArenaPalette.InkFaint, ArenaFontKind.Mono, "speed-en", ArenaLayout.SpeedWidth, TextAnchor.UpperCenter);
            Button(speedX + ArenaLayout.SpeedWidth, ArenaTextKey.KeyFaster, ArenaCommand.Faster, DrawPlus);
            Button(speedX + ArenaLayout.SpeedWidth + step, ArenaTextKey.KeyRestart, ArenaCommand.Restart, DrawRestart);

            loop = new ArenaLoopPanel(Root, ui);
            bottom = new ArenaBottomBar(Root, ui);
            top = new ArenaTopBar(Root, ui, agentPicture, rivalPicture);

            notice = ui.Box(stage, 0, 0, s.width, s.height, null, "notice");
            VisualElement card = ui.Card(notice, 170, 190, 840, 150, ArenaPalette.Panel, 6);
            noticeZh = ui.Text(card, 24, 28, "", 19, ArenaPalette.Ink, ArenaFontKind.Bold, "notice-zh", 788, TextAnchor.UpperCenter, true);
            noticeEn = ui.Text(card, 24, 92, "", 14, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, "notice-en", 788, TextAnchor.UpperCenter);
            noticeZh.style.whiteSpace = WhiteSpace.Normal;
            noticeEn.style.whiteSpace = WhiteSpace.Normal;
            notice.style.display = DisplayStyle.None;

            Intro = new ArenaIntroScreen(Root, ui, agentPicture, rivalPicture);
            Result = new ArenaResultScreen(Root, ui, agentPicture, rivalPicture);
            Final = new ArenaFinalScreen(Root, ui, agentPicture, rivalPicture);
        }

        /// <summary>回合开场那一整页。</summary>
        public ArenaIntroScreen Intro { get; }
        /// <summary>回合结算那一整页。</summary>
        public ArenaResultScreen Result { get; }
        /// <summary>三回合总分那一整页。</summary>
        public ArenaFinalScreen Final { get; }
        /// <summary>顶栏（测试读血条的动效）。</summary>
        public ArenaTopBar Top => top;

        /// <summary>
        /// 这个函数只留流程这一步该看的那一页。
        /// 开场、结算、总分各是一整页，观战时三页都藏起来。
        /// 观战主画面一直在底下照常更新，三页盖在它上面。
        /// </summary>
        public void ShowPhase(ArenaPhase phase)
        {
            if (phase != ArenaPhase.Intro) Intro.Hide();
            if (phase != ArenaPhase.Result) Result.Hide();
            if (phase != ArenaPhase.Final) Final.Hide();
        }

        /// <summary>这个函数把所有动效往前推 <paramref name="seconds"/> 秒：跳道、血条、反超、开场、盖章。</summary>
        public void Tick(float seconds)
        {
            overlay.Tick(seconds);
            top.Tick(seconds);
            bottom.Tick(seconds);
            Intro.Tick(seconds);
            Result.Tick(seconds);
        }

        /// <summary>这个函数让所有动效马上停在终点（截图用）。</summary>
        public void FinishMotion()
        {
            overlay.FinishMotion();
            top.FinishMotion();
            bottom.FinishMotion();
            Intro.FinishMotion();
            Result.FinishMotion();
        }

        /// <summary>整块画面的根，交给 UIDocument 挂上去。</summary>
        public VisualElement Root { get; }
        /// <summary>舞台前面那一层（小人、旗子、刻度的字）。</summary>
        public ArenaStageOverlay Overlay => overlay;
        /// <summary>底栏（测试读战况）。</summary>
        public ArenaBottomBar Bottom => bottom;
        /// <summary>这一帧舞台上看得见的柱子，3D 网格照它画。</summary>
        public IReadOnlyList<ArenaPillar> Pillars => pillars;
        /// <summary>每根柱子那一天智能体在哪条道，和 <see cref="Pillars"/> 一一对应。</summary>
        public IReadOnlyList<int> TrailLanes => trailLanes;
        /// <summary>提示框开着（没有模型时）。</summary>
        public bool NoticeShown => notice.style.display == DisplayStyle.Flex;

        /// <summary>按钮被按下时发出命令。</summary>
        public event Action<ArenaCommand> Pressed;

        /// <summary>这个函数把舞台的 3D 画面（相机画进的那张图）铺在舞台底下。</summary>
        public void SetStageImage(Texture texture)
        {
            stage.style.backgroundImage = texture is RenderTexture rt ? Background.FromRenderTexture(rt) : Background.FromTexture2D(texture as Texture2D);
        }

        /// <summary>这个函数按这一场建好随场变的部分（右栏格子、任务栏）；没有预跑和结算单时任务栏只写门槛种类。</summary>
        public void ShowSession(ArenaSession session) => ShowSession(session, null);

        /// <summary>
        /// 这个函数按这一场建好随场变的部分（右栏格子、任务栏）。
        /// <paramref name="match"/> 给任务栏另两个回合的门槛和已走完回合的判定。
        /// </summary>
        public void ShowSession(ArenaSession session, ArenaMatch match)
        {
            symbol.text = ArenaFormat.Pair(session.Symbol);
            model.text = ArenaText.Get(ArenaTextKey.ModelBadge, session.ModelName).Zh + " · " + ArenaText.Get(ArenaTextKey.ModelBadge, "").En;
            model.style.display = session.ModelName.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            loop.ShowSession(session);
            bottom.ShowSession(session, match);
            notice.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// 这个函数按这一帧重画所有的块。<paramref name="jump"/> 为 true 时小人换道要跳过去。
        /// </summary>
        public void Show(ArenaFrame frame, bool jump)
        {
            pillars.Clear();
            trailLanes.Clear();
            pillars.AddRange(ArenaStageGeometry.Pillars(frame.Days, frame.DayIndex));
            foreach (ArenaPillar p in pillars) trailLanes.Add(ArenaStageGeometry.LaneOf(frame.Session.Levels, p.Day.Level));
            top.Show(frame, jump);
            overlay.Show(frame, pillars, jump);
            loop.Show(frame);
            bottom.Show(frame, jump);
            ArenaWords pace = ArenaText.Get(ArenaTextKey.Speed, frame.Status.DaysPerSecond.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            speed.text = pace.Zh;
            speedEn.text = pace.En;
            pauseIcon.style.display = frame.Status.Paused ? DisplayStyle.None : DisplayStyle.Flex;
            playIcon.style.display = frame.Status.Paused ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>这个函数在舞台上说还没有模型、该点哪个菜单。</summary>
        public void ShowNoModel(string menuPath)
        {
            ArenaWords words = ArenaText.Get(ArenaTextKey.NoModel, menuPath);
            noticeZh.text = words.Zh;
            noticeEn.text = words.En;
            notice.style.display = DisplayStyle.Flex;
        }

        /// <summary>这个函数读提示框里正在显示的中英两段字。测试用。</summary>
        public ArenaWords NoticeText => new ArenaWords(noticeZh.text, noticeEn.text);

        /// <summary>这个函数按名字找画面上的一段字；找不到返回 null。测试用。</summary>
        public Label Find(string name) => Root.Q<Label>(name);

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
            ui.Text(stage, x - 8, ArenaLayout.ButtonTop + size + 4, $"{words.En} {words.Zh}", 11, ArenaPalette.InkFaint, ArenaFontKind.Mono, null, 60, TextAnchor.UpperCenter);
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
