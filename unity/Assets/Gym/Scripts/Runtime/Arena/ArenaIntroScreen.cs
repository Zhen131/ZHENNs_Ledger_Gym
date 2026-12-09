// 这个文件管回合开场那一整页：回合名、天数和首尾价格、两边各三行资料。
// 还有中间的 VS、底下这一回合的任务。
// 它不算数：天数、首尾价格、门槛取自开场前预跑的对手。
// 训练步数取自训练设置，都在观战底座里。
// 一条决定：两边从屏幕外滑进来，滑完 VS 落下；按空格时动效没播完也直接往下走。
// 2026-12-03 定（W28 68B「做什么」第 2、6 条；样子照设计稿 WarmRoundIntro）。

using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是开场一页：建一次，每个回合开场前交一次数进来。</summary>
    public sealed class ArenaIntroScreen
    {
        readonly ArenaUi ui;
        readonly VisualElement agentSide, rivalSide, vs;
        readonly Label roundTag, title, kind, facts, steps, sees, picks, missionZh, missionEn, noteZh, noteEn;
        readonly ArenaTween slide = new ArenaTween(ArenaMotion.SlideInSeconds);
        readonly ArenaTween drop = new ArenaTween(ArenaMotion.VsDropSeconds, ArenaMotion.SlideInSeconds);

        /// <summary>这个构造函数把开场一页建在 <paramref name="root"/> 上，先藏着。</summary>
        public ArenaIntroScreen(VisualElement root, ArenaUi ui, Texture2D agentPicture, Texture2D rivalPicture)
        {
            this.ui = ui;
            Page = ArenaPages.NewPage(root, ui, "intro", DrawBackdrop);

            VisualElement header = ArenaPages.Column(Page, 0, ArenaLayout.Intro.HeaderTop, ArenaLayout.ScreenWidth, "intro-header");
            header.style.alignItems = Align.Center;
            roundTag = ui.DarkTag(header, "", ArenaLayout.Intro.TagSize, ArenaLayout.Intro.TagSpacing, "intro-round");
            roundTag.style.alignSelf = Align.Center;
            VisualElement card = ArenaUi.Flow(header, FlexDirection.Row, "intro-title-card");
            card.style.alignItems = Align.FlexEnd;
            card.style.backgroundColor = ArenaPalette.Background;
            ArenaUi.Border(card, 3, ArenaPalette.Ink);
            card.style.borderRightWidth = 3 + ArenaLayout.CardShadow;
            card.style.borderBottomWidth = 3 + ArenaLayout.CardShadow;
            card.style.marginTop = 4;
            ArenaUi.Pad(card, 0, ArenaLayout.Intro.TitlePad);
            title = ui.Inline(card, "", ArenaLayout.ByLanguage(ArenaLayout.Intro.TitleSize, ArenaLayout.Intro.TitleSizeEnglish), ArenaPalette.Ink, ArenaFontKind.Bold, true);
            title.name = "intro-title";
            title.style.letterSpacing = 5;
            kind = ui.Inline(card, "", ArenaLayout.Intro.KindSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
            kind.style.letterSpacing = 4;
            kind.style.marginLeft = 18;
            kind.style.marginBottom = 16;
            facts = ui.Inline(header, "", ArenaLayout.Intro.FactsLineSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
            facts.name = "intro-facts";
            facts.style.backgroundColor = ArenaPalette.Panel;
            ArenaUi.Border(facts, 2, ArenaPalette.Ink);
            ArenaUi.Pad(facts, ArenaLayout.Intro.FactsPadV, ArenaLayout.Intro.FactsPadH);
            facts.style.marginTop = 10;

            agentSide = Side(true, agentPicture, out steps, out sees, out picks);
            rivalSide = Side(false, rivalPicture, out _, out _, out _);

            vs = ArenaPages.Skewed(Page, ui, ArenaLayout.Intro.Vs, ArenaLayout.Intro.VsSkew, ArenaLayout.Intro.VsShadow, ArenaLayout.Intro.VsSize, "intro-vs");

            Rect m = ArenaLayout.Intro.Mission;
            VisualElement mission = ui.Card(Page, m.x, m.y, m.width, m.height, ArenaPalette.Panel, ArenaLayout.CardShadow, "intro-mission");
            ArenaUi.Border(mission, 3, ArenaPalette.Ink);
            mission.style.flexDirection = FlexDirection.Row;
            mission.style.alignItems = Align.Center;
            mission.style.justifyContent = Justify.SpaceBetween;
            ArenaUi.Pad(mission, ArenaLayout.Intro.MissionPadV, ArenaLayout.Intro.MissionPadH);
            VisualElement words = ArenaUi.Flow(mission, FlexDirection.Column);
            ArenaWords header2 = ArenaText.Get(ArenaTextKey.Mission);
            ui.Inline(words, header2.JoinEnFirst(" · "), ArenaLayout.Pages.SmallSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true).style.letterSpacing = 3;
            missionZh = ui.Inline(words, "", ArenaLayout.ByLanguage(ArenaLayout.Intro.MissionSize, ArenaLayout.Intro.MissionSizeEnglish), ArenaPalette.Ink, ArenaFontKind.Bold, true);
            missionZh.name = "intro-mission-zh";
            missionEn = ui.Inline(words, "", ArenaLayout.Intro.MissionEnSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
            missionEn.name = "intro-mission-en";
            noteZh = ui.Inline(words, "", ArenaLayout.Pages.SmallSize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false);
            noteEn = ui.Inline(words, "", ArenaLayout.Pages.TinySize, ArenaPalette.InkSoft, ArenaFontKind.Medium, false);
            ArenaWords space = ArenaText.Get(ArenaTextKey.KeySpace);
            ui.KeyCap(mission, space.Join(" "), ArenaText.Get(ArenaTextKey.KeyBegin), "intro-key");
        }

        /// <summary>开场这一整页；藏着时不显示。</summary>
        public VisualElement Page { get; }
        /// <summary>两边滑进来的那个动效（测试读它的进度）。</summary>
        public ArenaTween SlideIn => slide;
        /// <summary>VS 落下来的那个动效。</summary>
        public ArenaTween VsDrop => drop;

        /// <summary>
        /// 这个函数按这一回合写好开场一页，并从头播两个动效。
        /// <paramref name="preview"/> 是开场前预跑的对手：天数、首尾价格、门槛都取自它。
        /// <paramref name="training"/> 给训练步数；读不到时那一格写横线。
        /// </summary>
        public void Show(ArenaSession session, ArenaRoundFeed preview, ModelTrainingSettings training)
        {
            ArenaRound round = session.Round;
            ArenaWords roundOf = ArenaText.Get(ArenaTextKey.RoundOf, round.Order + 1, ArenaRounds.All.Count);
            ArenaWords name = ArenaText.RoundKind(round);
            roundTag.text = roundOf.En;
            title.text = $"{session.Period(round)} {name.Main}";
            ArenaUi.ShowSub(kind, name);
            kind.text = kind.text.ToUpperInvariant();
            bool fell = preview.LastClose < preview.FirstOpen;
            ArenaWords move = ArenaText.Get(fell ? ArenaTextKey.PriceFell : ArenaTextKey.PriceRose, preview.OpponentDayCount,
                SymbolName.BaseOf(session.Symbol), ArenaFormat.Price(preview.FirstOpen),
                ArenaPages.Tint(ArenaFormat.Price(preview.LastClose), fell ? ArenaPalette.DownText : ArenaPalette.UpText));
            facts.text = move.Join(" · ");

            long? trained = training?.TrainingSteps;
            steps.text = ArenaText.Get(ArenaTextKey.FactSteps, trained.HasValue ? ArenaFormat.Count(trained.Value) : ArenaTopBar.Blank).Main;
            sees.text = ArenaText.Get(ArenaTextKey.FactNumbers, session.ObservationSet.Size()).Main;
            picks.text = ArenaText.Get(ArenaTextKey.FactPosition, ArenaPages.LevelsText(session.Levels)).Main;

            (ArenaWords mission, ArenaWords note) = ArenaPages.MissionWords(round.Threshold, preview.ThresholdValue);
            missionZh.text = mission.Main;
            ArenaUi.ShowSub(missionEn, mission);
            noteZh.text = note.Main;
            ArenaUi.ShowSub(noteEn, note);

            Page.style.display = DisplayStyle.Flex;
            slide.Start();
            drop.Start();
            Place();
        }

        /// <summary>这个函数把两个动效往前推 <paramref name="seconds"/> 秒，再挪两边和 VS。</summary>
        public void Tick(float seconds)
        {
            slide.Tick(seconds);
            drop.Tick(seconds);
            Place();
        }

        /// <summary>这个函数让两个动效马上停在终点（截图用）。</summary>
        public void FinishMotion()
        {
            slide.Finish();
            drop.Finish();
            Place();
        }

        /// <summary>这个函数藏起这一页。</summary>
        public void Hide() => Page.style.display = DisplayStyle.None;

        /// <summary>这个函数按动效的进度挪两边和 VS：两边从屏幕外滑到原位，VS 从上面落下来。</summary>
        void Place()
        {
            float away = (1 - slide.EaseOut) * ArenaMotion.SlideInFrom;
            agentSide.style.translate = new Translate(-away, 0);
            rivalSide.style.translate = new Translate(away, 0);
            vs.style.translate = new Translate(0, -(1 - drop.EaseOut) * ArenaMotion.VsDropFrom);
            vs.style.opacity = drop.Progress > 0 ? 1 : 0;
        }

        /// <summary>
        /// 这个函数建一边的资料块：大图、名字、三行资料。
        /// 智能体在左、对手在右；对手的三行是固定的话，智能体的三行交出来每回合重写。
        /// </summary>
        VisualElement Side(bool agent, Texture2D picture, out Label first, out Label second, out Label third)
        {
            float x = agent ? ArenaLayout.Intro.SideInset : ArenaLayout.ScreenWidth - ArenaLayout.Intro.SideInset - ArenaLayout.Intro.SideWidth;
            VisualElement side = ArenaPages.Column(Page, x, ArenaLayout.Intro.SideTop, ArenaLayout.Intro.SideWidth, agent ? "intro-agent" : "intro-rival");
            side.style.alignItems = agent ? Align.FlexStart : Align.FlexEnd;
            if (picture != null)
            {
                var image = new Image { image = picture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                image.style.width = ArenaLayout.Intro.Picture;
                image.style.height = ArenaLayout.Intro.Picture;
                side.Add(image);
            }
            VisualElement nameRow = ArenaUi.Flow(side, agent ? FlexDirection.Row : FlexDirection.RowReverse);
            nameRow.style.alignItems = Align.FlexEnd;
            nameRow.style.marginTop = 6;
            ArenaWords name = agent ? ArenaText.Get(ArenaTextKey.AgentName)
                : ArenaText.Get(ArenaTextKey.RivalTitle, ArenaFormat.Percent(Baselines.OpponentMiddleLevel, 0));
            ui.Inline(nameRow, name.Main, ArenaLayout.Intro.NameSize, agent ? ArenaPalette.AgentText : ArenaPalette.RivalDeep, ArenaFontKind.Bold, true);
            Label en = ui.SubInline(nameRow, name, ArenaLayout.Intro.KindSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
            en.style.letterSpacing = 5;
            en.style.marginLeft = agent ? 16 : 0;
            en.style.marginRight = agent ? 0 : 16;
            en.style.marginBottom = 12;

            VisualElement table = ArenaUi.Flow(side, FlexDirection.Column);
            table.style.width = ArenaLayout.Intro.FactsWidth;
            table.style.marginTop = 6;
            table.style.borderBottomWidth = 2;
            table.style.borderBottomColor = ArenaPalette.Ink;
            if (agent)
            {
                first = Fact(table, ArenaTextKey.FactTraining, ArenaText.Get(ArenaTextKey.FactSteps, ""), true, "intro-steps");
                second = Fact(table, ArenaTextKey.FactSees, ArenaText.Get(ArenaTextKey.FactNumbers, ""), true, "intro-sees");
                third = Fact(table, ArenaTextKey.FactPicksOnce, ArenaText.Get(ArenaTextKey.FactPosition, ""), true, "intro-picks");
            }
            else
            {
                Fact(table, ArenaTextKey.FactTraining, ArenaText.Get(ArenaTextKey.FactSteps, ""), true, null).text =
                    ArenaText.Get(ArenaTextKey.FactSteps, 0).Main;
                ArenaWords nothing = ArenaText.Get(ArenaTextKey.FactNothing), half = ArenaText.Get(ArenaTextKey.FactAlwaysHalf);
                Fact(table, ArenaTextKey.FactSees, nothing, false, null).text = nothing.Main;
                Fact(table, ArenaTextKey.FactPicks, half, false, null).text = half.Main;
                first = second = third = null;
            }
            return side;
        }

        /// <summary>
        /// 这个函数在资料表里加一行：左边名目中英两行，右边数和英文单位；交出放数的那段字。
        /// 单位取 <paramref name="unit"/> 的副字，英文画面里单位已写进数那一行，这里就不放。
        /// </summary>
        Label Fact(VisualElement table, ArenaTextKey key, ArenaWords unit, bool mono, string name)
        {
            VisualElement row = ArenaUi.Flow(table, FlexDirection.Row);
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.alignItems = Align.Center;
            row.style.borderTopWidth = 2;
            row.style.borderTopColor = ArenaPalette.Ink;
            ArenaUi.Pad(row, ArenaLayout.Intro.FactPadV, 0);
            ArenaWords words = ArenaText.Get(key);
            VisualElement left = ArenaUi.Flow(row, FlexDirection.Column);
            ui.Inline(left, words.Main, ArenaLayout.Intro.FactSize, ArenaPalette.Ink, ArenaFontKind.SemiBold, true);
            ui.SubInline(left, words, ArenaLayout.Pages.SmallSize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false).style.letterSpacing = 1;
            VisualElement right = ArenaUi.Flow(row, FlexDirection.Column);
            right.style.alignItems = Align.FlexEnd;
            Label value = ui.Inline(right, "", ArenaLayout.Intro.FactValueSize, ArenaPalette.Ink, mono ? ArenaFontKind.Mono : ArenaFontKind.Bold, true);
            value.name = name;
            ui.SubInline(right, unit, ArenaLayout.Pages.SmallSize, ArenaPalette.InkSoft, ArenaFontKind.SemiBold, false).style.letterSpacing = 1;
            return value;
        }

        /// <summary>这个函数画开场的底：左边浅、右边黄，中间一条斜线分开，上面铺一层淡方格。</summary>
        static void DrawBackdrop(Painter2D p)
        {
            float w = ArenaLayout.ScreenWidth, h = ArenaLayout.ScreenHeight;
            float top = ArenaLayout.Intro.SplitTop, bottom = ArenaLayout.Intro.SplitBottom;
            ArenaPages.Polygon(p, ArenaPalette.Background, new Vector2(0, 0), new Vector2(top, 0), new Vector2(bottom, h), new Vector2(0, h));
            ArenaPages.Polygon(p, ArenaPalette.Sun, new Vector2(top, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(bottom, h));
            ArenaPages.Grid(p, 0.07f);
            p.strokeColor = ArenaPalette.Ink;
            p.lineWidth = ArenaLayout.Intro.SplitLine;
            p.BeginPath();
            p.MoveTo(new Vector2(top, 0));
            p.LineTo(new Vector2(bottom, h));
            p.Stroke();
        }
    }
}
