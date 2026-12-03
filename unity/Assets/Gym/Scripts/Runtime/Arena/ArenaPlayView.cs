// 这个文件把试玩画面拼在一起：顶栏三块、舞台、右栏「轮到你了」、底栏。
// 还有开始前中间的倒数和走完后的结算页。
// 它不算数（底座和 ArenaPlayer），也不推播放（ArenaPlayController）；每一块怎么画在各自的文件里。
// 一条决定：舞台和底栏用观战那一份，只是多一个人；没选模型时智能体那一块整个不出现。
// 一条决定：柱子上的旗插人的换档、用人的粉；智能体的换档看蓝色细条，不插旗。
// （2026-12-03 派活会话看图后定，设计稿那里画错了。）
// 2026-12-03 定（W28 69B「做什么」第 4、5 条）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using UnityEngine;
using UnityEngine.UIElements;
using P = Gym.Runtime.Arena.ArenaLayout.Play;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是试玩的整块画面：建一次，开局时定几方，每天交一帧进来重画。</summary>
    public sealed class ArenaPlayView
    {
        readonly ArenaPlayTopBar top;
        readonly ArenaStageOverlay overlay;
        readonly ArenaStageChrome chrome;
        readonly ArenaMovePanel move;
        readonly ArenaBottomBar bottom;
        readonly VisualElement stage, countdown;
        readonly Label countdownNumber;
        readonly List<ArenaPillar> pillars = new List<ArenaPillar>();
        readonly List<int> playerLanes = new List<int>(), agentLanes = new List<int>();
        bool hasAgent;

        /// <summary>这个构造函数建好整块画面；<paramref name="fonts"/> 为 null 时用默认字体，图为 null 时不放（测试里）。</summary>
        public ArenaPlayView(ArenaFonts fonts, Texture2D playerPicture, Texture2D agentPicture, Texture2D rivalPicture)
        {
            var ui = new ArenaUi(fonts);
            Root = new VisualElement { name = "arena-play", pickingMode = PickingMode.Ignore };
            Root.style.position = Position.Absolute;
            Root.style.width = ArenaLayout.ScreenWidth;
            Root.style.height = ArenaLayout.ScreenHeight;
            Root.style.backgroundColor = ArenaPalette.Background;
            Root.style.overflow = Overflow.Hidden;

            Rect s = ArenaLayout.Stage;
            stage = ui.Box(Root, s.x, s.y, s.width, s.height, ArenaPalette.Stage, "stage");
            stage.style.overflow = Overflow.Hidden;
            overlay = new ArenaStageOverlay(stage, ui, rivalPicture, P.RivalX, P.RivalSize,
                new ArenaWalkerLook("player", playerPicture, P.PlayerX, P.PlayerSize, ArenaPalette.PlayerText, ArenaTextKey.PlayerShift, "player-bubble"),
                new ArenaWalkerLook("agent", agentPicture, P.AgentX, P.AgentSize, ArenaPalette.AgentText, ArenaTextKey.Shift, "shift-bubble"));
            chrome = new ArenaStageChrome(stage, ui, ArenaTextKey.PlayStageSubtitle, ArenaTextKey.PlayLanesCaption);
            chrome.Pressed += command => Pressed?.Invoke(command);

            move = new ArenaMovePanel(Root, ui);
            bottom = new ArenaBottomBar(Root, ui);
            top = new ArenaPlayTopBar(Root, ui, playerPicture, agentPicture, rivalPicture);

            countdown = ui.Box(stage, 0, 0, s.width, s.height, ArenaPalette.Fade(ArenaPalette.Stage, 0.55f), "countdown");
            countdownNumber = ui.Text(countdown, 0, s.height / 2 - P.CountdownSize * 0.75f, "", P.CountdownSize, ArenaPalette.PlayerText,
                ArenaFontKind.Mono, "countdown-number", s.width, TextAnchor.UpperCenter, true);
            ArenaWords note = ArenaText.Get(ArenaTextKey.PlayCountdown);
            ui.Text(countdown, 0, s.height / 2 + P.CountdownSize * 0.45f, $"{note.Zh} · {note.En}", P.CountdownNoteSize, ArenaPalette.InkSoft,
                ArenaFontKind.SemiBold, "countdown-note", s.width, TextAnchor.UpperCenter, true);
            countdown.style.display = DisplayStyle.None;

            Result = new ArenaPlayResultScreen(Root, ui);
        }

        /// <summary>整块画面的根，交给 UIDocument 挂上去。</summary>
        public VisualElement Root { get; }
        /// <summary>走完后的结算页。</summary>
        public ArenaPlayResultScreen Result { get; }
        /// <summary>舞台前面那一层；第 0 个小人是人，第 1 个是智能体。</summary>
        public ArenaStageOverlay Overlay => overlay;
        /// <summary>底栏（测试读战况）。</summary>
        public ArenaBottomBar Bottom => bottom;
        /// <summary>这一帧舞台上看得见的柱子，3D 网格照它画。</summary>
        public IReadOnlyList<ArenaPillar> Pillars => pillars;
        /// <summary>中间的倒数正在显示。</summary>
        public bool CountdownShown => countdown.style.display == DisplayStyle.Flex;
        /// <summary>中间倒数现在写的数（测试用）。</summary>
        public string CountdownText => countdownNumber.text;

        /// <summary>按钮被按下时发出命令。</summary>
        public event Action<ArenaCommand> Pressed;

        /// <summary>这个函数把舞台的 3D 画面铺在舞台底下。</summary>
        public void SetStageImage(Texture texture)
        {
            stage.style.backgroundImage = texture is RenderTexture rt ? Background.FromRenderTexture(rt) : Background.FromTexture2D(texture as Texture2D);
        }

        /// <summary>
        /// 这个函数按这一局建好随局变的部分：几方、任务栏、币对、模型牌。
        /// <paramref name="match"/> 给任务栏另两个回合的门槛。
        /// </summary>
        public void ShowSession(ArenaSession session, ArenaMatch match, bool withAgent)
        {
            hasAgent = withAgent;
            top.UseCast(withAgent);
            move.UseCast(withAgent);
            bottom.ShowSession(session, match);
            chrome.ShowSymbol(ArenaFormat.Pair(session.Symbol));
            chrome.ShowBadge(withAgent ? ArenaView.ModelBadgeText(session.ModelName)
                : $"{ArenaText.Get(ArenaTextKey.PlayTwoSides).Zh} · {ArenaText.Get(ArenaTextKey.PlayTwoSides).En}");
            chrome.ShowLanes(withAgent ? ArenaTextKey.PlayLanesCaption : ArenaTextKey.PlayLanesCaptionNoAgent);
        }

        /// <summary>
        /// 这个函数按这一天重画所有的块。<paramref name="frame"/> 是人的那一份；<paramref name="game"/> 给智能体那一份和名次。
        /// <paramref name="jump"/> 为 true 时小人换道要跳过去。
        /// </summary>
        public void Show(ArenaFrame frame, ArenaPlayGame game, bool jump)
        {
            int index = frame.DayIndex;
            IReadOnlyList<ArenaDay> agentDays = hasAgent ? game.AgentDays : null;
            ArenaDay agentDay = agentDays != null && index >= 0 ? agentDays[index] : null;
            pillars.Clear();
            playerLanes.Clear();
            agentLanes.Clear();
            pillars.AddRange(ArenaStageGeometry.Pillars(frame.Days, index));
            IReadOnlyList<double> levels = frame.Session.Levels;
            foreach (ArenaPillar p in pillars)
            {
                playerLanes.Add(ArenaStageGeometry.LaneOf(levels, p.Day.Level));
                if (agentDays != null) agentLanes.Add(ArenaStageGeometry.LaneOf(levels, agentDays[p.Day.Number].Level));
            }
            List<ArenaStanding> ranking = game.Standings(index);

            top.Show(frame, agentDay, jump);
            overlay.Show(levels, new[] { frame.Days, agentDays }, index, pillars, frame.Days, ArenaPalette.PlayerText, jump);
            move.Show(frame, agentDay, ranking, game.Player.Level);
            bottom.ShowPlay(frame, agentDays, ArenaPlayRules.PlaceOf(ranking, ArenaSide.Player), ArenaPlayRules.Tied(ranking, ArenaSide.Player));
            chrome.ShowStatus(frame.Status);
        }

        /// <summary>这个函数交出舞台上要画的几条走过的道。
        /// 人的粉色格子在下，智能体的蓝色细条在上。</summary>
        public IReadOnlyList<ArenaTrail> Trails()
        {
            var trails = new List<ArenaTrail> { new ArenaTrail(playerLanes, ArenaPalette.Player, P.PlayerCell, true) };
            if (hasAgent) trails.Add(new ArenaTrail(agentLanes, ArenaPalette.Agent, P.AgentStrip, false));
            return trails;
        }

        /// <summary>这个函数在舞台中间写倒数的数；<paramref name="seconds"/> 不大于 0 时藏起来。</summary>
        public void ShowCountdown(float seconds)
        {
            countdown.style.display = seconds > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            countdownNumber.text = seconds > 0 ? Mathf.CeilToInt(seconds).ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        }

        /// <summary>这个函数把所有动效往前推 <paramref name="seconds"/> 秒：跳道、血条、盖章。</summary>
        public void Tick(float seconds)
        {
            overlay.Tick(seconds);
            top.Tick(seconds);
            bottom.Tick(seconds);
            Result.Tick(seconds);
        }

        /// <summary>这个函数让所有动效马上停在终点（截图用）。</summary>
        public void FinishMotion()
        {
            overlay.FinishMotion();
            top.FinishMotion();
            bottom.FinishMotion();
            Result.FinishMotion();
        }

        /// <summary>这个函数按名字找画面上的一段字；找不到返回 null。测试用。</summary>
        public Label Find(string name) => Root.Q<Label>(name);

        /// <summary>这个函数回答一方叫什么（中英）、名字用什么色、条用什么色；右栏和结算页都用它。</summary>
        public static (ArenaWords name, Color text, Color fill) Look(ArenaSide side)
        {
            switch (side)
            {
                case ArenaSide.Player: return (ArenaText.Get(ArenaTextKey.PlayerShort), ArenaPalette.PlayerText, ArenaPalette.Player);
                case ArenaSide.Agent: return (ArenaText.Get(ArenaTextKey.AgentShort), ArenaPalette.AgentText, ArenaPalette.Agent);
                default: return (ArenaResultScreen.RivalTitle(), ArenaPalette.RivalText, ArenaPalette.Rival);
            }
        }
    }
}
