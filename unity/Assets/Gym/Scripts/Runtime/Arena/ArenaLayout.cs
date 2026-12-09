// 这个文件是新观战画面的版面定义：每块区域在哪、多大，舞台的 3D 尺寸。
// 还有播放有几档速度、能看见几根柱子。
// 它不管颜色（ArenaPalette）和字（ArenaText），也不管数（观战底座）。
// 一条决定：数值照设计稿 WarmMain 的像素抄，画面按 1600 × 900 排；像素级的间距为放得下可以调。
// 2026-12-03 定（W28 64A 第二节第 1 行；67B「会变的东西」）。

using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是新观战画面的尺寸和位置，单位是设计稿的像素（画面 1600 × 900）。</summary>
    public static class ArenaLayout
    {
        // ---- 整个画面和四大块

        /// <summary>画面宽 1600 像素，设计稿就是这么大。</summary>
        public const int ScreenWidth = 1600;
        /// <summary>画面高 900 像素。</summary>
        public const int ScreenHeight = 900;
        /// <summary>顶栏（两边对阵）：最上面一条，高 116。</summary>
        public static readonly Rect TopBar = new Rect(0, 0, 1600, 116);
        /// <summary>舞台（3D 柱子和三条道）：左边中间那块。</summary>
        public static readonly Rect Stage = new Rect(0, 116, 1180, 560);
        /// <summary>右栏（智能体的一天）：右边一整条。</summary>
        public static readonly Rect RightColumn = new Rect(1180, 116, 420, 784);
        /// <summary>底栏（任务、资产对比、战况）：左下那块。</summary>
        public static readonly Rect BottomBar = new Rect(0, 676, 1180, 224);

        // ---- 顶栏

        /// <summary>顶栏左右两块（头像、名字、资产、血条）各宽 612。</summary>
        public const float SideWidth = 612;
        /// <summary>顶栏中间回合牌宽 300。</summary>
        public const float RoundCardWidth = 300;
        /// <summary>头像框 80 × 80。</summary>
        public const float BadgeSize = 80;
        /// <summary>顶栏第一行（名字、收益、资产）的上沿和高度。</summary>
        public const float TopLineY = 14, TopLineHeight = 38;
        /// <summary>顶栏第一行里名字、收益、资产之间至少留 12 像素。</summary>
        public const float TopValueGap = 12;
        /// <summary>血条高 18（含 2 像素的边）。</summary>
        public const float HealthBarHeight = 18;
        /// <summary>回合牌上回合名的字号 30，和设计稿一样。</summary>
        public const float RoundTitleSize = 30;
        /// <summary>回合名超过这么多个字时换小字号；「2022 熊市」是 7 个字。</summary>
        public const int RoundTitleLongAfter = 8;
        /// <summary>长的回合名用的字号 20，300 宽的回合牌放得下「2023-01～2024-08 回暖」。</summary>
        public const float RoundTitleSmallSize = 20;
        /// <summary>
        /// 英文画面里回合名超过这么多个字母换小字号。
        /// 「Bear market 2022」有 16 个，试玩 236 宽的回合牌放大字会挤，所以也算长。
        /// </summary>
        public const int RoundTitleLongAfterEnglish = 12;

        /// <summary>
        /// 这个函数回答回合名长不长，长就用小字号。
        /// 一个汉字约占两个字母宽，所以两种画面各用各的字数。
        /// </summary>
        public static bool RoundTitleIsLong(ArenaWords name) =>
            ArenaLanguage.EnglishOnly ? name.Solo.Length > RoundTitleLongAfterEnglish : name.Zh.Length > RoundTitleLongAfter;

        /// <summary>
        /// 这个函数按画面语言挑字号：中英画面用 <paramref name="bilingual"/>，英文画面用 <paramref name="english"/>。
        /// 英文比中文长，有几处要小一号才放得下。
        /// </summary>
        public static float ByLanguage(float bilingual, float english) => ArenaLanguage.EnglishOnly ? english : bilingual;

        /// <summary>
        /// 这个函数写回合牌上面那一行小字。
        /// 中英画面是「ROUND 1 / 3 · BEAR MARKET 2022」；英文画面下面大字已是回合名，只写「ROUND 1 / 3」。
        /// </summary>
        public static string RoundLine(ArenaWords roundOf, ArenaWords name) =>
            ArenaLanguage.EnglishOnly ? roundOf.En : $"{roundOf.En} · {name.En}";
        /// <summary>回合进度条宽 260。</summary>
        public const float ProgressWidth = 260;

        // ---- 舞台的 3D（单位：设计稿里舞台容器的像素）

        /// <summary>透视的视距 2400：设计稿 CSS 的 perspective。</summary>
        public const float Perspective = 2400;
        /// <summary>透视的视点在舞台宽的 62% 处。</summary>
        public const float PerspectiveOriginX = 0.62f;
        /// <summary>透视的视点在舞台高的 −8% 处，也就是舞台上沿再往上一点。</summary>
        public const float PerspectiveOriginY = -0.08f;
        /// <summary>舞台容器绕 X 轴转 −27 度：从上往下看地面。</summary>
        public const float TiltX = -27;
        /// <summary>舞台容器绕 Y 轴转 −5 度：看得到柱子的右侧面。</summary>
        public const float TiltY = -5;
        /// <summary>舞台容器左边离舞台左沿 −24。</summary>
        public const float ContainerLeft = -24;
        /// <summary>舞台容器底边离舞台底沿 204。</summary>
        public const float ContainerBottom = 204;
        /// <summary>舞台容器宽 1160。</summary>
        public const float ContainerWidth = 1160;
        /// <summary>舞台容器高 400；地面就在容器底边那一层。</summary>
        public const float ContainerHeight = 400;
        /// <summary>容器转动的支点在容器里的横坐标 931，正好是最新一根柱子的左边。</summary>
        public const float PivotX = 931;

        /// <summary>柱子之间的步长 19：一根柱子宽 13，空 6。</summary>
        public const float PillarStep = 19;
        /// <summary>柱子正面宽 13。</summary>
        public const float PillarWidth = 13;
        /// <summary>柱子的厚度 18。</summary>
        public const float PillarDepth = 18;
        /// <summary>柱子能长到的最高 278：刻度最上沿就是这么高。</summary>
        public const float PillarMaxHeight = 278;
        /// <summary>跌的那天红框至少高 2，免得开盘收盘差不多时看不见。</summary>
        public const float MinBodyHeight = 2;
        /// <summary>影线宽 2，放在柱子正中。</summary>
        public const float WickWidth = 2;
        /// <summary>价格刻度画在柱子高度的这几处（从下往上的比例）。</summary>
        public static readonly float[] PriceLines = { 0.14f, 0.34f, 0.54f, 0.74f, 0.94f };
        /// <summary>价格刻度的数取整到 100。</summary>
        public const double PriceLineRounding = 100;
        /// <summary>价格刻度线从容器左边画到 1100。</summary>
        public const float PriceLineLength = 1100;
        /// <summary>价格刻度的数字放在容器横坐标 1092。</summary>
        public const float PriceLabelX = 1092;
        /// <summary>现在的价格牌放在容器横坐标 958。</summary>
        public const float PriceTagX = 958;

        /// <summary>地面：左边从容器的 −260 起，宽 1620，往里铺 420。</summary>
        public const float GroundLeft = -260;
        /// <summary>地面宽 1620。</summary>
        public const float GroundWidth = 1620;
        /// <summary>地面往前铺到离后墙 330 的地方（朝着看的人）。</summary>
        public const float GroundFront = 330;
        /// <summary>地面往里铺 420。</summary>
        public const float GroundDepth = 420;
        /// <summary>地面格子的间距 95。</summary>
        public const float GroundGrid = 95;
        /// <summary>三条道在地面上的起点（从地面最里边量）：70%、50%、30% 三档。</summary>
        public static readonly float[] LaneTops = { 144, 214, 284 };
        /// <summary>三条道从容器横坐标 0 起，长 1300。</summary>
        public const float LaneLength = 1300;
        /// <summary>每条道宽 56。</summary>
        public const float LaneWidth = 56;
        /// <summary>智能体走过的格子：宽 16、长 42，离道边 7。</summary>
        public static readonly Vector3 TrailCell = new Vector3(16, 42, 7);
        /// <summary>对手那条橙线宽 6，画在 50% 那条道的正中。</summary>
        public const float RivalLineWidth = 6;
        /// <summary>「未来」那块斜线区从容器横坐标 950 起。</summary>
        public const float FutureLeft = 950;
        /// <summary>道上的 70%、50%、30% 放在容器横坐标 1012。</summary>
        public const float LaneLabelX = 1012;

        /// <summary>「未来 · 它看不见」躺在地上的左边：容器横坐标 976，和设计稿一样。</summary>
        public const float FutureLabelX = 976;
        /// <summary>「未来」中文那一行离地面最里边 94，英文那一行 120（设计稿）。</summary>
        public const float FutureZhDepth = 94, FutureEnDepth = 120;
        /// <summary>换档那句话离道上那几个字至少空 8。</summary>
        public const float BubbleGap = 8;
        /// <summary>换档那句话还没排版、量不出宽时先按 170 算。</summary>
        public const float BubbleGuessWidth = 170;
        /// <summary>小人脚下影子的大小 64 × 22（设计稿），最里一层的大小。</summary>
        public static readonly Vector2 ShadowSize = new Vector2(64, 22);
        /// <summary>影子叠几层、每层放大几倍：越外越大越淡，边缘就是虚的。</summary>
        public static readonly float[] ShadowRings = { 0.6f, 0.8f, 1f, 1.2f, 1.4f };
        /// <summary>影子几层加起来的不透明度 0.3，和设计稿一样。</summary>
        public const float ShadowAlpha = 0.3f;
        /// <summary>智能体站的位置：容器横坐标 938，最新一根柱子的右边。</summary>
        public const float AgentX = 938;
        /// <summary>对手躺的位置：容器横坐标 872。</summary>
        public const float RivalX = 872;
        /// <summary>智能体的图 68 像素见方。</summary>
        public const float AgentSize = 68;
        /// <summary>对手的图 64 像素见方。</summary>
        public const float RivalSize = 64;
        /// <summary>旗牌的上沿最高到舞台的这一行（92），再往上就压住左上角的模型牌和按钮下的键名了。</summary>
        public const float FlagTopLimit = 92;
        /// <summary>旗杆被往下压时最短留多长。</summary>
        public const float MinFlagPole = 6;
        /// <summary>换档旗杆高 34。</summary>
        public const float FlagPole = 34;
        /// <summary>旗子只插在第 6 根以后的柱子上，太远的不插，免得挤在淡出的地方。</summary>
        public const int FlagFromPillar = 6;
        /// <summary>换档后小人头上的话留几天。</summary>
        public const int BubbleDays = 3;
        /// <summary>小人跳道时最高跳多高。</summary>
        public const float JumpHeight = 46;
        /// <summary>舞台左边淡出的宽度 150。</summary>
        public const float FadeWidth = 150;
        /// <summary>舞台按设计稿像素的几倍渲染，边缘才不糊。</summary>
        public const int StageSupersample = 2;

        /// <summary>右上角四个按钮：上沿 14、每个 44 见方、相邻两个隔 52，离舞台右边 20。</summary>
        public const float ButtonTop = 14, ButtonSize = 44, ButtonStep = 52, ButtonsRight = 20;
        /// <summary>按钮中间写速度那一格宽 100。</summary>
        public const float SpeedWidth = 100;
        /// <summary>换档旗子上那块小牌子宽 56、高 22。</summary>
        public const float FlagLabelWidth = 56, FlagLabelHeight = 22;
        /// <summary>字牌放不下时，旗杆顶上那个不带字的小旗块 12 × 9。</summary>
        public static readonly Vector2 FlagBlock = new Vector2(12, 9);

        // ---- 右栏

        /// <summary>右栏里各步的内容从 50 起，宽 350；「看」下面每行数高 32。</summary>
        public const float LoopLeft = 50, LoopWidth = 350, LoopRow = 32;

        /// <summary>右栏小图的柱数等于价格窗口的个数；得分小图画最近 28 天。</summary>
        public const int RewardBars = 28;

        /// <summary>右栏「想」那一格高 64：标题、中文一行、英文一行，再右边一张小图。</summary>
        public const float ThinkHeight = 64;
        /// <summary>「想」里神经网络小图（连两边的数）放在那一格里的位置：靠右，138 × 48，和设计稿一样大。</summary>
        public static readonly Rect NetPicture = new Rect(198, 8, 138, 48);
        /// <summary>小图里左边那个数（看几个数）和右边那个数（选几档）的横坐标，设计稿坐标。</summary>
        public const float NetInX = 0, NetOutX = 128;
        /// <summary>设计稿里那张小图的画布大小 150 × 52，下面的点按它的坐标写。</summary>
        public static readonly Vector2 NetDesignSize = new Vector2(150, 52);
        /// <summary>小图三列点的位置（设计稿坐标）：输入一列、中间一列、出来的三档一列。</summary>
        public static readonly Vector2[][] NetDots =
        {
            new[] { new Vector2(34, 10), new Vector2(34, 26), new Vector2(34, 42) },
            new[] { new Vector2(75, 8), new Vector2(75, 26), new Vector2(75, 44) },
            new[] { new Vector2(116, 10), new Vector2(116, 26), new Vector2(116, 42) },
        };

        // ---- 底栏

        /// <summary>底栏三张卡的上沿 24，下面留 18。</summary>
        public const float BottomCardTop = 24, BottomCardGapBelow = 18;
        /// <summary>底栏三张卡的左边和宽：任务（24, 400）、资产对比（442, 422）、战况（882, 276）。</summary>
        public static readonly Vector2 MissionsCard = new Vector2(24, 400), RaceCard = new Vector2(442, 422), LogCard = new Vector2(882, 276);
        /// <summary>资产对比的曲线框 392 × 104。</summary>
        public static readonly Vector2 RaceChart = new Vector2(392, 104);
        /// <summary>资产对比横轴下写几个月份刻度：5 个，和设计稿一样（1 月、4 月、7 月、10 月、12 月）。</summary>
        public const int MonthTicks = 5;
        /// <summary>战况最多列几条。</summary>
        public const int LogEntries = 4;
        /// <summary>资产对比里智能体和对手那两条线粗 2.5，人的那条粗 3（设计稿）。</summary>
        public const float RaceLineWidth = 2.5f, PlayerRaceLineWidth = 3;

        // ---- 播放

        /// <summary>舞台上最多看得见几根柱子（几天）。</summary>
        public const int VisibleDays = 50;
        /// <summary>
        /// [ 和 ] 在这几档速度里换，单位是每秒几天，慢的在前。
        /// 为什么有 16、32：三个回合一共 1,339 天，每秒 32 天时约 42 秒走完（W28 68B 第 7 条）。
        /// </summary>
        public static readonly float[] DaysPerSecond = { 1, 2, 4, 8, 16, 32 };
        /// <summary>开场用第二档：每秒 2 天，和设计稿一样。</summary>
        public const int StartSpeedIndex = 1;

        // ---- 开场、结算、总分三个整页共用

        /// <summary>整页底上的方格每格 80 像素，和设计稿一样。</summary>
        public const float PageGrid = 80;
        /// <summary>整页左右留白 64 像素：结算和总分的内容从这里排起。</summary>
        public const float PageMargin = 64;
        /// <summary>整页内容的宽度 1472（1600 减去两边各 64）。</summary>
        public const float PageWidth = ScreenWidth - 2 * PageMargin;
        /// <summary>卡片右下角错开的影子，大卡 6、小卡 4。</summary>
        public const float CardShadow = 6, SmallShadow = 4;

        /// <summary>这个类是三个整页共用零件的字号和内边距：两句话卡片、模型牌、深色小牌、键帽。</summary>
        public static class Pages
        {
            /// <summary>小字 14：卡片上谁说的、模型牌下的说明、键帽下的说明。</summary>
            public const float SmallSize = 14;
            /// <summary>更小的英文 13：模型牌下说明的英文。</summary>
            public const float TinySize = 13;
            /// <summary>两句话卡片的英文 15；卡片内边距上下 11、左右 14。</summary>
            public const float QuoteEnSize = 15, QuotePadV = 11, QuotePadH = 14;
            /// <summary>模型牌字号 16；内边距上下 3、左右 12。</summary>
            public const float BadgeSize = 16, BadgePadV = 3, BadgePadH = 12;
            /// <summary>深色小牌（例如 ROUND 1 / 3）内边距上下 2、左右 16。</summary>
            public const float TagPadV = 2, TagPadH = 16;
            /// <summary>黄色键帽字号 17；内边距上下 6、左右 14。</summary>
            public const float KeyCapSize = 17, KeyCapPadV = 6, KeyCapPadH = 14;
        }

        /// <summary>这个类是开场一页的版面（照设计稿 WarmRoundIntro）。</summary>
        public static class Intro
        {
            /// <summary>斜着分开两边的那条线：上端在 864（宽的 54%），下端在 736（宽的 46%）。</summary>
            public const float SplitTop = 864, SplitBottom = 736;
            /// <summary>分界线宽 4。</summary>
            public const float SplitLine = 4;
            /// <summary>回合牌和标题的上沿 36。</summary>
            public const float HeaderTop = 36;
            /// <summary>两边的资料块：上沿 222、离屏幕边 96、宽 560。</summary>
            public const float SideTop = 222, SideInset = 96, SideWidth = 560;
            /// <summary>角色的大图 200 见方。</summary>
            public const float Picture = 200;
            /// <summary>三行资料的表宽 470。</summary>
            public const float FactsWidth = 470;
            /// <summary>中间的 VS 牌：左上角（700, 352），200 × 150，往右斜 8.1 度。</summary>
            public static readonly Rect Vs = new Rect(700, 352, 200, 150);
            /// <summary>VS 牌的斜度（度）和它右下角红影子的距离。</summary>
            public const float VsSkew = 8.1f, VsShadow = 8;
            /// <summary>底下的任务卡：左上角（360, 738），宽 880。</summary>
            public static readonly Rect Mission = new Rect(360, 738, 880, 136);
            /// <summary>回合牌字号 20、字距 7；回合名 70；行情和英文名 22；资料那一行 17；VS 104。</summary>
            public const float TagSize = 20, TagSpacing = 7, TitleSize = 70, KindSize = 22, FactsLineSize = 17, VsSize = 104;
            /// <summary>回合名那块左右内边距 22；资料那一行上下 3、左右 14。</summary>
            public const float TitlePad = 22, FactsPadV = 3, FactsPadH = 14;
            /// <summary>两边的大名字 66；资料表名目 20、数 24，每行上下内边距 5。</summary>
            public const float NameSize = 66, FactSize = 20, FactValueSize = 24, FactPadV = 5;
            /// <summary>任务卡内边距上下 12、左右 26；任务中文 28、英文 17（小字用 Pages 那两个）。</summary>
            public const float MissionPadV = 12, MissionPadH = 26, MissionSize = 28, MissionEnSize = 17;
            /// <summary>
            /// 英文画面里回合名 52、任务 22。
            /// 英文字母多，照中文的字号会挤出任务卡。
            /// 举例：「Keep up: make a return of at least 12.34%」41 个字母。
            /// </summary>
            public const float TitleSizeEnglish = 52, MissionSizeEnglish = 22;
        }

        /// <summary>这个类是回合结算一页的版面（照设计稿 WarmResult、WarmResultOut）。</summary>
        public static class Result
        {
            /// <summary>右上角那个大圆：圆心（1460, 100），半径 280。</summary>
            public static readonly Vector2 SunCentre = new Vector2(1460, 100);
            /// <summary>右上角那个大圆的半径 280。</summary>
            public const float SunRadius = 280;
            /// <summary>顶上的回合牌和标题从 40 起。</summary>
            public const float HeaderTop = 40;
            /// <summary>三块主体的上沿都是 206。</summary>
            public const float BodyTop = 206;
            /// <summary>左边印章和任务那一栏宽 430。</summary>
            public const float LeftWidth = 430;
            /// <summary>印章斜 −5 度。</summary>
            public const float StampTilt = -5;
            /// <summary>任务下面那条血条或收益条高 22。</summary>
            public const float BarHeight = 22;
            /// <summary>收益条的满刻度是收益和收益线里较大那个的 1.25 倍（2026-12-03 派活会话看图后定）。</summary>
            public const double ReturnBarHeadroom = 1.25;
            /// <summary>中间的对比表：左边 540、宽 670；第一列（名目）宽 250，每行高 60。</summary>
            public const float TableLeft = 540, TableWidth = 670, LabelColumn = 250, RowHeight = 60;
            /// <summary>右边两句话：左边 1256、宽 280。</summary>
            public const float QuotesLeft = 1256, QuotesWidth = 280;
            /// <summary>底下三个回合的进度：上沿 776、高 62，三块之间空 18。</summary>
            public const float ChipsTop = 776, ChipHeight = 62, ChipGap = 18;
            /// <summary>底下右边按键那一块宽 150。</summary>
            public const float KeyWidth = 150;

            /// <summary>印章：边粗 7，上下内边距 4、10，左右 30，离上 14、离左 10。</summary>
            public const float StampBorder = 7, StampPadTop = 4, StampPadBottom = 10, StampPadSide = 30, StampMarginTop = 14, StampMarginLeft = 10;
            /// <summary>印章上中文字号 108、英文 20，字距 8。</summary>
            public const float StampSize = 108, StampEnSize = 20, StampSpacing = 8;
            /// <summary>
            /// 英文画面里印章字号 36。
            /// 「KNOCKED OUT」11 个字母，照 108 号比左栏 430 宽得多。
            /// </summary>
            public const float StampSizeEnglish = 36;
            /// <summary>任务那一段离印章 34；小标题 14 号，门槛中文 24、英文 15。</summary>
            public const float MissionMarginTop = 34, MissionHeadSize = 14, GateSize = 24, GateEnSize = 15;
            /// <summary>任务里一行行之间空 8；离线几个点那句中文 17、英文 13。</summary>
            public const float LineGap = 8, MarginSize = 17, MarginEnSize = 13;
            /// <summary>对比表内边距：上 16、下 6、左右 24；表头下面空 12。</summary>
            public const float TablePadTop = 16, TablePadBottom = 6, TablePadSide = 24, TableHeadGap = 12;
            /// <summary>对比表字号：「几天下来」15，名目中文 19、英文 13，数 26，表头名字 24。</summary>
            public const float AfterSize = 15, RowNameSize = 19, RowNameEnSize = 13, ValueSize = 26, HeadSize = 24;
            /// <summary>对比表每格右边空 20；表头小头像 42 见方，离名字 10。</summary>
            public const float CellPadRight = 20, HeadPicture = 42, HeadPictureGap = 10;
            /// <summary>顶上回合牌字号 18、字距 5.4；回合名 60、字距 3.6；行情 20、字距 4，离回合名 18、离底 12。</summary>
            public const float TagSize = 18, TagSpacing = 5.4f, TitleSize = 60, TitleSpacing = 3.6f, KindSize = 20, KindSpacing = 4,
                KindGap = 18, KindLift = 12;
            /// <summary>两句话卡片中文字号 23，两张卡之间空 18。</summary>
            public const float QuoteSize = 23, QuoteGap = 18;
            /// <summary>底下回合进度块：内边距上下 10、左右 14；R1 小牌上下 1、左右 7；字号 16。</summary>
            public const float ChipPadV = 10, ChipPadH = 14, ChipTagPadV = 1, ChipTagPadH = 7, ChipSize = 16;
        }

        /// <summary>这个类是试玩画面的版面（照设计稿 WarmPlay），舞台的透视和观战一样。</summary>
        public static class Play
        {
            /// <summary>顶栏左右留 24，块与块之间空 22。</summary>
            public const float TopInset = 24, TopGap = 22;
            /// <summary>顶栏人那一块宽 430（粉底卡片），回合牌宽 236；智能体和对手平分剩下的。</summary>
            public const float PlayerBlock = 430, RoundCard = 236;
            /// <summary>顶栏每块里的头像 64 见方，离右边的字 12。</summary>
            public const float Badge = 64, BadgeGap = 12;
            /// <summary>顶栏每块的上沿 17、高 82，人那块卡片里左右内边距 12。</summary>
            public const float BlockTop = 17, BlockHeight = 82, BlockPad = 12;
            /// <summary>
            /// 人那块粉底卡片比字多出一圈：从这一块上沿往上 6 起，高 96。
            /// 这样最下面一行字离卡片下边线留 8，不像压在线上。
            /// 派活会话看图后定。
            /// </summary>
            public const float CardTop = -6, CardHeight = 96;
            /// <summary>顶栏每块血条的上沿（相对这一块）48，高 14；下面一行回撤读数。</summary>
            public const float BarTop = 48, BarHeight = 14;
            /// <summary>回合牌上回合名的字号 26；名字长（跨年）时用 17。</summary>
            public const float RoundTitle = 26, RoundTitleSmall = 17;

            /// <summary>舞台上三个小人站的位置（容器横坐标）：对手 838、智能体 888、人 944。</summary>
            public const float RivalX = 838, AgentX = 888, PlayerX = 944;
            /// <summary>三个小人的大小：对手和智能体缩到 0.82 倍，人 72。</summary>
            public const float RivalSize = 52, AgentSize = 56, PlayerSize = 72;
            /// <summary>人走过的格子：宽 16、长 42，离道边 7，和观战智能体的一样。</summary>
            public static readonly Vector3 PlayerCell = TrailCell;
            /// <summary>智能体的蓝色细条：宽 19、长 8，离道边 4。</summary>
            public static readonly Vector3 AgentStrip = new Vector3(19, 8, 4);
            /// <summary>倒数那个大数字的字号 160，下面一行说明 18。</summary>
            public const float CountdownSize = 160, CountdownNoteSize = 18;

            /// <summary>右栏内边距：上 16、左右 20；各块之间空 14。</summary>
            public const float PanelTop = 16, PanelSide = 20, PanelGap = 14;
            /// <summary>三张档位卡：高 104，卡与卡之间空 10；键帽 28 见方。</summary>
            public const float DialHeight = 104, DialGap = 10, KeyCap = 28;
            /// <summary>档位卡下面那条仓位条高 24。</summary>
            public const float BandHeight = 24;
            /// <summary>「这一刻谁拿多少」每行：名字一列宽 128，百分比一列宽 56，行高 30。</summary>
            public const float HoldName = 128, HoldValue = 56, HoldRow = 30;
            /// <summary>行情数那一行高 40，第一格宽 74。</summary>
            public const float MarketRow = 40, MarketLabel = 74;
            /// <summary>名次每行高 40，名次方块 28 见方。</summary>
            public const float StandingRow = 40, StandingBox = 28;

            /// <summary>结算页右边名次那一栏：左边 1290、宽 246，每行高 64。</summary>
            public const float ResultStandingsLeft = 1290, ResultStandingsWidth = 246, ResultStandingRow = 64;
            /// <summary>结算页中间三列的对比表：左边 516、宽 750（三列比两列多要地方）。</summary>
            public const float ResultTableLeft = 516, ResultTableWidth = 750;
            /// <summary>结算页名次：名次数字和资产 22，名字 20，英文 11。</summary>
            public const float ResultStandingSize = 22, ResultNameSize = 20, ResultNameEnSize = 11;
        }

        /// <summary>这个类是三回合总分一页的版面（照设计稿 WarmFinal）。</summary>
        public static class Final
        {
            /// <summary>左上角那个大圆：圆心（140, 80），半径 300。</summary>
            public static readonly Vector2 SunCentre = new Vector2(140, 80);
            /// <summary>左上角那个大圆的半径 300。</summary>
            public const float SunRadius = 300;
            /// <summary>顶上的标题从 36 起。</summary>
            public const float HeaderTop = 36;
            /// <summary>两张大牌：上沿 186、高 156，中间 VS 牌 96 × 72，两边各空 28。</summary>
            public const float CardsTop = 186, CardHeight = 156, VsWidth = 96, VsHeight = 72, CardGap = 28;
            /// <summary>大牌上的角色图 120 见方。</summary>
            public const float Picture = 120;
            /// <summary>三回合明细：上沿 372、高 306；回合一列 340、门槛一列 200。</summary>
            public const float TableTop = 372, TableHeight = 306, RoundColumn = 340, GateColumn = 200;
            /// <summary>明细里每边三格中最后一格（得分）宽 136（设计稿 104，放不下 −999.99），每行高 58。</summary>
            public const float ScoreCell = 136, RowHeight = 58;
            /// <summary>「最深回撤」和「得分」两格之间固定空 24。</summary>
            public const float ScoreGap = 24;
            /// <summary>底下两句话：上沿 740，每张宽 370（设计稿 330，中文一句放不下才放宽），两张之间空 20。</summary>
            public const float BottomTop = 740, QuoteWidth = 370, BottomGap = 20;
            /// <summary>大牌上总分的字号 84（设计稿 92，等宽字在这里更宽，放不下才缩）。</summary>
            public const float TotalSize = 84;
            /// <summary>顶上小牌字号 18、字距 5.4；标题 56；英文标题 20；「赢」「平」牌 24。</summary>
            public const float TagSize = 18, TagSpacing = 5.4f, TitleSize = 56, KindSize = 20, BadgeSize = 24;
            /// <summary>两张大牌中间的 VS 牌：斜 8 度、影子错开 5、字号 44；底下两句话卡片中文 22。</summary>
            public const float VsSkew = 8, VsShadow = 5, VsSize = 44, QuoteSize = 22;
            /// <summary>大牌内边距上下 16、左右 24；名字 34；「赢」牌内边距上下 4、左右 16。</summary>
            public const float CardPadV = 16, CardPadH = 24, NameSize = 34, BadgePadV = 4, BadgePadH = 16;
            /// <summary>明细表上内边距 12、表头下空 8；回合名 19、正文 15、表头名字 17、得分 24，得分格右边空 18。</summary>
            public const float TablePadTop = 12, TableHeadGap = 8, RowSize = 19, BodySize = 15, HeadSize = 17, ScoreSize = 24,
                ScorePadRight = 18;
        }
    }
}
