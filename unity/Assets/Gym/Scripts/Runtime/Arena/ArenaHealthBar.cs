// 这个文件管顶栏上的一条血条：长度、最深那道刻度、出局线，和掉血、出局两个动效。
// 观战顶栏两边和试玩顶栏三块都用它，样子只写这一次。
// 它不算数：回撤、最深回撤、门槛都取自观战底座，这里只换成长度。
// 一条决定：血条长度是「1 − 现在的回撤」，最深回撤画一道刻度。
// 掉血时浅色那一段先留一会儿再缩；出局了血条变灰。
// 2026-12-03 定（W28 67B「做什么」第 2 条；动效是 68B 第 6 条；69B 为试玩抽成一处）。

using Gym.Core.Arena;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是一条血条：建一次，每天交一边的账进来重画。</summary>
    public sealed class ArenaHealthBar
    {
        readonly bool fromRight;
        readonly VisualElement fill, trail, worst, outMark;
        readonly Color colour;
        float healthShown = 1, trailFrom = 1;
        bool grey;

        /// <summary>
        /// 这个构造函数在 <paramref name="parent"/> 上放一条血条，左上角（x, y），宽 <paramref name="width"/>、高 <paramref name="height"/>。
        /// <paramref name="fromRight"/> 为 true 时血条贴着右边、从左往右缩（观战左边的智能体）。
        /// 元素名字是 <paramref name="who"/> 加 -health、-health-fill、-worst、-out 等，测试按名字找。
        /// </summary>
        public ArenaHealthBar(VisualElement parent, ArenaUi ui, string who, float x, float y, float width, float height, Color colour,
            bool fromRight)
        {
            this.fromRight = fromRight;
            this.colour = colour;
            Track = ui.Box(parent, x, y, width, height, ArenaPalette.Track, $"{who}-health");
            ArenaUi.Border(Track, 2, ArenaPalette.Ink);
            trail = ui.Box(Track, 0, 0, 0, height - 4, ArenaPalette.Fade(colour, 0.35f), $"{who}-health-trail");
            fill = ui.Box(Track, 0, 0, 0, height - 4, colour, $"{who}-health-fill");
            worst = ui.Box(Track, 0, -7, 3, height + 6, ArenaPalette.Ink, $"{who}-worst");
            outMark = ui.Box(Track, 0, -9, 3, height + 10, null, $"{who}-out");
            for (int i = 0; i * 8 < height + 10; i++) ui.Box(outMark, 0, i * 8, 3, 5, ArenaPalette.DownText);
        }

        /// <summary>血条的槽（含边框）。</summary>
        public VisualElement Track { get; }
        /// <summary>浅色那一段：掉血时先留着、再缩到现在的血量。</summary>
        public ArenaTween Trail { get; } = new ArenaTween(ArenaMotion.HealthShrinkSeconds, ArenaMotion.HealthHoldSeconds);
        /// <summary>出局时血条从原色变灰。</summary>
        public ArenaTween Grey { get; } = new ArenaTween(ArenaMotion.KnockOutSeconds);
        /// <summary>浅色那一段现在有多长（0～1）。</summary>
        public float TrailShown { get; private set; } = 1;
        /// <summary>血条现在的颜色。</summary>
        public Color FillColor { get; private set; }

        /// <summary>
        /// 这个函数回答出局线在血条上的哪里（0～1，从左量）。
        /// 举例：出局线 0.4132，从右往左缩的血条 → 答 0.4132；从左往右的 → 答 0.5868。
        /// </summary>
        public float LineAt(double outLine) => (float)(fromRight ? outLine : 1 - outLine);

        /// <summary>
        /// 这个函数按一边这一天的账重画；<paramref name="side"/> 为 null 时是还没走，满血、没有刻度。
        /// <paramref name="jump"/> 为 true 且血少了时，浅色那一段从原来的长度慢慢缩；出局时血条变灰。
        /// <paramref name="outLine"/> 为 null 时不画出局线（没有回撤线的回合）。
        /// </summary>
        public void Show(ArenaSideDay side, double? outLine, bool jump, bool knockedOut)
        {
            float health = side == null ? 1 : (float)(1 - side.Drawdown);
            fill.style.width = Length.Percent(100 * health);
            fill.style.left = fromRight ? Length.Percent(100 * (1 - health)) : 0;
            if (jump && health < healthShown)
            {
                trailFrom = Mathf.Max(health, CurrentTrail(healthShown));
                Trail.Start();
            }
            else if (!jump || health > healthShown) Trail.Finish();
            healthShown = health;
            if (knockedOut && !grey && jump) Grey.Start();
            else if (!knockedOut || !jump) Grey.Finish();
            grey = knockedOut;
            Paint();
            worst.style.display = side == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (side != null) worst.style.left = Length.Percent(100 * (float)(fromRight ? side.MaxDrawdown : 1 - side.MaxDrawdown));
            outMark.style.display = outLine.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (outLine.HasValue) outMark.style.left = Length.Percent(100 * LineAt(outLine.Value));
        }

        /// <summary>这个函数把两个动效往前推 <paramref name="seconds"/> 秒，再画血条。</summary>
        public void Tick(float seconds)
        {
            Trail.Tick(seconds);
            Grey.Tick(seconds);
            Paint();
        }

        /// <summary>这个函数回答浅色那一段此刻多长：从出发时的长度缩向现在的血量。</summary>
        float CurrentTrail(float to) => Mathf.Lerp(trailFrom, to, Trail.EaseOut);

        /// <summary>这个函数按两个动效的进度画浅色那一段和血条的颜色；动效不改血条本身的长度。</summary>
        void Paint()
        {
            TrailShown = Trail.Running ? CurrentTrail(healthShown) : healthShown;
            trail.style.width = Length.Percent(100 * TrailShown);
            trail.style.left = fromRight ? Length.Percent(100 * (1 - TrailShown)) : 0;
            FillColor = grey ? Color.Lerp(colour, ArenaPalette.KnockedOut, Grey.Progress) : colour;
            fill.style.backgroundColor = FillColor;
        }
    }
}
