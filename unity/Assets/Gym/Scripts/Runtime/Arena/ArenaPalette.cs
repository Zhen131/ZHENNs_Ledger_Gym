// 这个文件是新观战画面的颜色表：每一种颜色都从这里取。
// 别的文件不写颜色值。
// 它不管颜色用在哪（ArenaView、ArenaStage 用它），只管每种颜色叫什么、是多少。
// 一条决定：设计稿 README 列的 16 种照抄；设计稿源码里另用到的几种浅色也放在这里。
// 2026-12-03 定（W28 64A 第二节第 1 行；值取自 64A-design 的 README.md、WarmMain.dc.html 和 WarmPlay.dc.html）。

using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>
    /// 这个类是新观战画面唯一的颜色表。要淡一点的颜色用 <see cref="Fade"/>，要两色之间的用 <see cref="Mix"/>，
    /// 不在别处另写颜色值（有测试查）。
    /// </summary>
    public static class ArenaPalette
    {
        // ---- 设计稿 README 列的 16 种

        /// <summary>画面的底色，暖白 #FFF3DE。</summary>
        public static readonly Color Background = Hex("#FFF3DE");
        /// <summary>白面板 #FFFFFF。</summary>
        public static readonly Color Panel = Hex("#FFFFFF");
        /// <summary>浅黄面板 #FFF9EC：顶栏、右栏。</summary>
        public static readonly Color PanelWarm = Hex("#FFF9EC");
        /// <summary>线条和正文 #2A1A10。</summary>
        public static readonly Color Ink = Hex("#2A1A10");
        /// <summary>次要文字 #5E4A3C。</summary>
        public static readonly Color InkSoft = Hex("#5E4A3C");
        /// <summary>更淡的文字 #7A6353：英文小字、按键。</summary>
        public static readonly Color InkFaint = Hex("#7A6353");
        /// <summary>智能体的蓝 #2F6BFF。</summary>
        public static readonly Color Agent = Hex("#2F6BFF");
        /// <summary>智能体的字用深一点的蓝 #1F4FD8。</summary>
        public static readonly Color AgentText = Hex("#1F4FD8");
        /// <summary>对手的橙 #FF9A1F。</summary>
        public static readonly Color Rival = Hex("#FF9A1F");
        /// <summary>对手的字用深一点的橙 #A85200。</summary>
        public static readonly Color RivalText = Hex("#A85200");
        /// <summary>太阳的黄 #FFD45E。</summary>
        public static readonly Color Sun = Hex("#FFD45E");
        /// <summary>深一点的黄 #FFC93C：天线、神经网络的点。</summary>
        public static readonly Color Gold = Hex("#FFC93C");
        /// <summary>涨的绿 #23B26A。</summary>
        public static readonly Color Up = Hex("#23B26A");
        /// <summary>涨的字用深一点的绿 #177A43。</summary>
        public static readonly Color UpText = Hex("#177A43");
        /// <summary>跌的红 #EF5350。</summary>
        public static readonly Color Down = Hex("#EF5350");
        /// <summary>跌的字用深一点的红 #C22F36：也是出局线的颜色。</summary>
        public static readonly Color DownText = Hex("#C22F36");

        // ---- 设计稿源码里另用到的浅色

        /// <summary>舞台的底色 #FFEFD2。</summary>
        public static readonly Color Stage = Hex("#FFEFD2");
        /// <summary>地面 #FFE6BE。</summary>
        public static readonly Color Ground = Hex("#FFE6BE");
        /// <summary>地上三条道的底色 #FFF8EA。</summary>
        public static readonly Color Lane = Hex("#FFF8EA");
        /// <summary>血条、进度条的空槽 #F3E2C6。</summary>
        public static readonly Color Track = Hex("#F3E2C6");
        /// <summary>右栏一行行数字之间的细线 #EAD9BC。</summary>
        public static readonly Color Rule = Hex("#EAD9BC");
        /// <summary>柱子正面 #FFDDB0。</summary>
        public static readonly Color PillarFront = Hex("#FFDDB0");
        /// <summary>柱子侧面 #E9B877。</summary>
        public static readonly Color PillarSide = Hex("#E9B877");
        /// <summary>涨的那天柱子侧面顶上那段 #178F52。</summary>
        public static readonly Color UpSide = Hex("#178F52");
        /// <summary>涨的那天柱子的顶盖 #8FE3B3。</summary>
        public static readonly Color UpCap = Hex("#8FE3B3");
        /// <summary>跌的那天柱子的顶盖 #FFF4E0。</summary>
        public static readonly Color DownCap = Hex("#FFF4E0");
        /// <summary>跌的那天柱子上方红框的边 #E5484D。</summary>
        public static readonly Color DownEdge = Hex("#E5484D");
        /// <summary>智能体头像的底 #DCE7FF。</summary>
        public static readonly Color AgentBadge = Hex("#DCE7FF");
        /// <summary>对手头像的底 #FFE3BF。</summary>
        public static readonly Color RivalBadge = Hex("#FFE3BF");
        /// <summary>任务栏里正在走的那一回合的底 #FFF1C9。</summary>
        public static readonly Color MissionNow = Hex("#FFF1C9");
        /// <summary>右栏小图里旧的那些柱 #E3B273。</summary>
        public static readonly Color SparkBar = Hex("#E3B273");
        /// <summary>得分小图里扣分的柱 #C9B79F。</summary>
        public static readonly Color RewardLoss = Hex("#C9B79F");
        /// <summary>右栏「想」那张小图里神经网络的连线 #B79A78。</summary>
        public static readonly Color NetLine = Hex("#B79A78");

        // ---- 开场、结算、总分（取自 WarmRoundIntro、WarmResult、WarmResultOut、WarmFinal）

        /// <summary>开场右半边对手那一大块的名字用更深的橙 #8A3F00。</summary>
        public static readonly Color RivalDeep = Hex("#8A3F00");
        /// <summary>过关的印章和回合牌的底 #E4F6EA。</summary>
        public static readonly Color ClearedBack = Hex("#E4F6EA");
        /// <summary>出局的印章和回合牌的底 #FDE7E7。</summary>
        public static readonly Color OutBack = Hex("#FDE7E7");
        /// <summary>出局以后血条变成的灰 #B9A690。</summary>
        public static readonly Color KnockedOut = Hex("#B9A690");
        /// <summary>对比表里比输的那一边的数 #8F7B6B。</summary>
        public static readonly Color Loser = Hex("#8F7B6B");
        /// <summary>对比表一行行之间的细线 #E6D2B0。</summary>
        public static readonly Color TableRule = Hex("#E6D2B0");

        // ---- 试玩里上台的人（取自设计稿 README 和 WarmPlay，2026-12-03）

        /// <summary>人的粉 #E64980：血条、走过的格子、曲线。</summary>
        public static readonly Color Player = Hex("#E64980");
        /// <summary>人的字用深一点的粉 #B8245A。</summary>
        public static readonly Color PlayerText = Hex("#B8245A");
        /// <summary>人的浅粉底 #FFE0EC：顶栏人那一块。</summary>
        public static readonly Color PlayerBack = Hex("#FFE0EC");

        /// <summary>
        /// 这个函数把一种颜色变淡：同样的颜色，不透明度换成 <paramref name="alpha"/>。
        /// 举例：Ink 配 0.3 → 答 30% 不透明的深棕。
        /// </summary>
        public static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        /// <summary>
        /// 这个函数回答 <paramref name="under"/> 上面盖一层不透明度 <paramref name="alpha"/> 的 <paramref name="over"/> 看起来是什么颜色。
        /// 举例：舞台底色上盖 62% 的太阳黄 → 答设计稿里太阳的颜色。
        /// </summary>
        public static Color Mix(Color under, Color over, float alpha) => Color.Lerp(under, over, alpha);

        /// <summary>这个函数把 #RRGGBB 写法换成颜色；写错时抛 System.FormatException。</summary>
        static Color Hex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out Color color)) throw new System.FormatException($"not a colour: {hex}");
            return color;
        }
    }
}
