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

        /// <summary>智能体站的位置：容器横坐标 938，最新一根柱子的右边。</summary>
        public const float AgentX = 938;
        /// <summary>对手躺的位置：容器横坐标 872。</summary>
        public const float RivalX = 872;
        /// <summary>智能体的图 68 像素见方。</summary>
        public const float AgentSize = 68;
        /// <summary>对手的图 64 像素见方。</summary>
        public const float RivalSize = 64;
        /// <summary>旗牌的上沿最高到舞台的这一行，再往上就贴住按钮下的键名了。</summary>
        public const float FlagTopLimit = 82;
        /// <summary>旗杆被往下压时最短留多长。</summary>
        public const float MinFlagPole = 6;
        /// <summary>「走完了」那条横幅的左上角：舞台左下，三条道说明的上面，那里没有字。</summary>
        public static readonly Vector2 RoundOverBanner = new Vector2(24, 470);
        /// <summary>换档旗杆高 34。</summary>
        public const float FlagPole = 34;
        /// <summary>旗子只插在第 6 根以后的柱子上，太远的不插，免得挤在淡出的地方。</summary>
        public const int FlagFromPillar = 6;
        /// <summary>换档后小人头上的话留几天。</summary>
        public const int BubbleDays = 3;
        /// <summary>小人跳道要多少秒。</summary>
        public const float JumpSeconds = 0.4f;
        /// <summary>小人跳道时最高跳多高。</summary>
        public const float JumpHeight = 46;
        /// <summary>舞台左边淡出的宽度 150。</summary>
        public const float FadeWidth = 150;
        /// <summary>舞台按设计稿像素的几倍渲染，边缘才不糊。</summary>
        public const int StageSupersample = 2;

        // ---- 右栏

        /// <summary>右栏小图的柱数等于价格窗口的个数；得分小图画最近 28 天。</summary>
        public const int RewardBars = 28;

        // ---- 底栏

        /// <summary>资产对比的曲线框 392 × 104。</summary>
        public static readonly Vector2 RaceChart = new Vector2(392, 104);
        /// <summary>战况最多列几条。</summary>
        public const int LogEntries = 4;

        // ---- 播放

        /// <summary>舞台上最多看得见几根柱子（几天）。</summary>
        public const int VisibleDays = 50;
        /// <summary>[ 和 ] 在这几档速度里换，单位是每秒几天，慢的在前。</summary>
        public static readonly float[] DaysPerSecond = { 1, 2, 4, 8 };
        /// <summary>开场用第二档：每秒 2 天，和设计稿一样。</summary>
        public const int StartSpeedIndex = 1;
    }
}
