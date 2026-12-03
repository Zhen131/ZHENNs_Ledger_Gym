// 这个文件管舞台的几何：价格怎么换成柱子高度、每根柱子在哪。
// 还有 3D 里的一点落在屏幕哪里。
// 它不画东西（ArenaStageMesh 画柱子和地面，ArenaView 放字和小人），也不算钱（观战底座）。
// 一条决定：透视照设计稿的 CSS 一步步算，有视距 2400、视点、两次转动。
// 3D 和贴上去的字用同一套算法。
// 2026-12-03 定（W28 64A 第三节第 2、4 条：一根柱子是一天，透视相机加不受光照的纯色面）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>
    /// 这个类是舞台上价格的刻度：看得见的这几天里最低到最高。
    /// 下面多留一截、上面留一点。
    /// 举例：最低 17,622、最高 23,363 → 底 15,613、顶 23,593，收盘 20,000 的柱子高约 153 像素。
    /// </summary>
    public sealed class ArenaPriceScale
    {
        /// <summary>刻度下面多留价格跨度的 35%，柱子才有个底座的样子。照设计稿抄的。</summary>
        public const double BelowShare = 0.35;
        /// <summary>刻度上面多留价格跨度的 4%。照设计稿抄的。</summary>
        public const double AboveShare = 0.04;
        /// <summary>跨度至少是最高价的 10%，几天不怎么动时柱子不会忽高忽低。照设计稿抄的。</summary>
        public const double MinSpanShare = 0.1;

        ArenaPriceScale(double floor, double ceiling)
        {
            Floor = floor;
            Ceiling = ceiling;
        }

        /// <summary>高度为 0 的那个价格。</summary>
        public double Floor { get; }
        /// <summary>高度为最高（<see cref="ArenaLayout.PillarMaxHeight"/>）的那个价格。</summary>
        public double Ceiling { get; }

        /// <summary>
        /// 这个函数按看得见的这几天定刻度。
        /// 出错：一天都没有时抛 ArgumentException。
        /// </summary>
        public static ArenaPriceScale For(IReadOnlyList<ArenaDay> visible)
        {
            if (visible == null || visible.Count == 0) throw new ArgumentException("no days to scale", nameof(visible));
            double low = double.MaxValue, high = double.MinValue;
            foreach (ArenaDay day in visible)
            {
                low = Math.Min(low, day.Low);
                high = Math.Max(high, day.High);
            }
            double span = Math.Max(high - low, high * MinSpanShare);
            return new ArenaPriceScale(low - span * BelowShare, high + span * AboveShare);
        }

        /// <summary>
        /// 这个函数把价格换成柱子高度（像素）。
        /// 举例：底 15,000、顶 25,000，价格 20,000 → 答 139。
        /// </summary>
        public float Height(double price) => (float)((price - Floor) / (Ceiling - Floor) * ArenaLayout.PillarMaxHeight);

        /// <summary>这个函数回答刻度线 <paramref name="share"/>（从下往上的比例）那一处是什么价，取整到 100。</summary>
        public double LineValue(float share) =>
            Math.Round((Floor + (Ceiling - Floor) * share) / ArenaLayout.PriceLineRounding, MidpointRounding.AwayFromZero) * ArenaLayout.PriceLineRounding;
    }

    /// <summary>舞台上的一根柱子：哪一天、放在第几格、多高，涨的那段和跌的那框多高。</summary>
    public readonly struct ArenaPillar
    {
        /// <summary>这个构造函数按刻度算出一根柱子；涨跌看收盘和开盘谁大。</summary>
        public ArenaPillar(ArenaDay day, int slot, ArenaPriceScale scale)
        {
            Day = day;
            Slot = slot;
            Height = scale.Height(day.Close);
            Up = day.Close >= day.Open;
            float body = Math.Max(ArenaLayout.MinBodyHeight, Math.Abs(scale.Height(day.Close) - scale.Height(day.Open)));
            UpBand = Up ? Math.Min(body, Height) : 0;
            DownBox = Up ? 0 : body;
            WickBottom = scale.Height(day.Low);
            WickTop = scale.Height(day.High);
        }

        /// <summary>这一天。</summary>
        public ArenaDay Day { get; }
        /// <summary>第几格（0 最左，<see cref="ArenaLayout.VisibleDays"/> − 1 是最新的一根）。</summary>
        public int Slot { get; }
        /// <summary>柱子高度 = 收盘价按刻度换算的高度。</summary>
        public float Height { get; }
        /// <summary>这一天收盘不低于开盘。</summary>
        public bool Up { get; }
        /// <summary>涨的那天，柱子顶上绿色那段的高度（开盘到收盘）；跌的那天是 0。</summary>
        public float UpBand { get; }
        /// <summary>跌的那天，柱子上方红框的高度（收盘到开盘）；涨的那天是 0。</summary>
        public float DownBox { get; }
        /// <summary>影线下端的高度（最低价）。</summary>
        public float WickBottom { get; }
        /// <summary>影线上端的高度（最高价）。</summary>
        public float WickTop { get; }
        /// <summary>柱子左边在舞台容器里的横坐标。</summary>
        public float X => Slot * ArenaLayout.PillarStep;
    }

    /// <summary>屏幕上的一点：在舞台里的横纵坐标（像素）和那里的放大倍数（越近越大）。</summary>
    public readonly struct ArenaScreenPoint
    {
        /// <summary>这个构造函数记下一点的位置和放大倍数。</summary>
        public ArenaScreenPoint(float x, float y, float scale)
        {
            X = x;
            Y = y;
            Scale = scale;
        }

        /// <summary>离舞台左沿多少像素。</summary>
        public float X { get; }
        /// <summary>离舞台上沿多少像素。</summary>
        public float Y { get; }
        /// <summary>这一点的放大倍数：在后墙那么远是 1 左右，越近越大。</summary>
        public float Scale { get; }
    }

    /// <summary>
    /// 这个类管舞台的透视：舞台容器里的一点先照设计稿转两次，再按视距投到屏幕。
    /// 容器里 x 向右、y 向下、z 朝着看的人。
    /// 3D 网格、相机和贴在上面的字都用它，所以字和柱子对得齐。
    /// </summary>
    public static class ArenaStageGeometry
    {
        static readonly Matrix4x4 Tilt = RotateX(ArenaLayout.TiltX) * RotateY(ArenaLayout.TiltY);
        static readonly Vector3 Pivot = new Vector3(ArenaLayout.PivotX, ArenaLayout.ContainerHeight, 0);
        static readonly Vector3 PivotOnStage = new Vector3(ArenaLayout.ContainerLeft + ArenaLayout.PivotX,
            ArenaLayout.Stage.height - ArenaLayout.ContainerBottom, 0);

        /// <summary>透视的视点在舞台里的横坐标（像素）。</summary>
        public static float OriginX => ArenaLayout.PerspectiveOriginX * ArenaLayout.Stage.width;
        /// <summary>透视的视点在舞台里的纵坐标（像素，负数在舞台上沿以上）。</summary>
        public static float OriginY => ArenaLayout.PerspectiveOriginY * ArenaLayout.Stage.height;

        /// <summary>
        /// 这个函数把舞台容器里的一点换成舞台里的 3D 坐标（还没投影）。
        /// 举例：支点（931, 400, 0）→ 答（907, 356, 0），转动不动它。
        /// </summary>
        public static Vector3 OnStage(Vector3 inContainer) => PivotOnStage + Tilt.MultiplyVector(inContainer - Pivot);

        /// <summary>
        /// 这个函数把舞台里的 3D 坐标投到屏幕上，交出舞台里的像素位置和放大倍数。
        /// 举例：z = 0 的点不放大；z = 1200 的点放大 2 倍，离视点的距离也变成 2 倍。
        /// </summary>
        public static ArenaScreenPoint Project(Vector3 onStage)
        {
            float scale = ArenaLayout.Perspective / (ArenaLayout.Perspective - onStage.z);
            return new ArenaScreenPoint(OriginX + (onStage.x - OriginX) * scale, OriginY + (onStage.y - OriginY) * scale, scale);
        }

        /// <summary>这个函数把舞台容器里的一点直接投到屏幕上。</summary>
        public static ArenaScreenPoint ProjectContainer(Vector3 inContainer) => Project(OnStage(inContainer));

        /// <summary>
        /// 这个函数反过来算：要让一点在屏幕上落在（<paramref name="x"/>, <paramref name="y"/>）、深度是 <paramref name="z"/>，它在舞台里该放哪。
        /// 太阳和左边淡出这两样画在屏幕平面上的东西用它放进 3D。
        /// </summary>
        public static Vector3 Unproject(float x, float y, float z)
        {
            float back = (ArenaLayout.Perspective - z) / ArenaLayout.Perspective;
            return new Vector3(OriginX + (x - OriginX) * back, OriginY + (y - OriginY) * back, z);
        }

        /// <summary>
        /// 这个函数把舞台里的 3D 坐标换成 Unity 世界坐标：y 朝上、z 朝里，单位还是像素。
        /// 相机放在 <see cref="CameraPosition"/>，朝 +z 看。
        /// </summary>
        public static Vector3 ToWorld(Vector3 onStage) => new Vector3(onStage.x, -onStage.y, -onStage.z);

        /// <summary>相机在 Unity 世界里的位置：视点正前方视距那么远。</summary>
        public static Vector3 CameraPosition => new Vector3(OriginX, -OriginY, -ArenaLayout.Perspective);

        /// <summary>
        /// 这个函数造相机的投影：近平面上正好框住整个舞台，视点不在正中，所以是偏心的。
        /// </summary>
        public static Matrix4x4 Projection(float near, float far)
        {
            float k = near / ArenaLayout.Perspective;
            float left = (0 - OriginX) * k, right = (ArenaLayout.Stage.width - OriginX) * k;
            float top = (OriginY - 0) * k, bottom = (OriginY - ArenaLayout.Stage.height) * k;
            return Matrix4x4.Frustum(left, right, bottom, top, near, far);
        }

        /// <summary>
        /// 这个函数回答一段躺在地上的字在屏幕上怎么摆。
        /// 答：放在哪一点、转几度、横竖各缩放几倍。
        /// 字的横向顺着道（容器的 x），字的上方朝着后墙（容器的 −z），用同一套透视量出来。
        /// UI 只能转和缩放、不能斜切。
        /// 所以只取透视在这一点附近的转角和两个方向的长短，斜切的那一点点不要。
        /// 举例：道上的 70% 那一点 → 转零点几度，竖向压到半高左右，看起来就是躺在地上。
        /// </summary>
        public static (ArenaScreenPoint at, float degrees, Vector2 scale) LieOnGround(Vector3 inContainer)
        {
            ArenaScreenPoint o = ProjectContainer(inContainer);
            ArenaScreenPoint x = ProjectContainer(inContainer + Vector3.right);
            ArenaScreenPoint up = ProjectContainer(inContainer + Vector3.back);
            var across = new Vector2(x.X - o.X, x.Y - o.Y);
            var along = new Vector2(up.X - o.X, up.Y - o.Y);
            float radians = Mathf.Atan2(across.y, across.x);
            // 转过以后字的「上方」在屏幕上指向哪：没转时是 (0, −1)
            var upAxis = new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
            return (o, radians * Mathf.Rad2Deg, new Vector2(across.magnitude, Vector2.Dot(along, upAxis)));
        }

        /// <summary>这个函数回答地面上第 <paramref name="lane"/> 条道（0 是 70%，2 是 30%）正中离后墙多远（z）。</summary>
        public static float LaneZ(int lane) => GroundZ(ArenaLayout.LaneTops[lane] + ArenaLayout.LaneWidth / 2);

        /// <summary>这个函数把地面上「离地面最里边 <paramref name="depth"/>」换成 z。</summary>
        public static float GroundZ(float depth) => depth - (ArenaLayout.GroundDepth - ArenaLayout.GroundFront);

        /// <summary>
        /// 这个函数回答目标仓位落在哪条道：70% 是 0，50% 是 1，30% 是 2；三档从高到低排。
        /// 出错：档位不是三档之一时抛 ArgumentException。
        /// </summary>
        public static int LaneOf(IReadOnlyList<double> levels, int level)
        {
            if (levels == null || levels.Count != ArenaLayout.LaneTops.Length || level < 0 || level >= levels.Count)
                throw new ArgumentException($"level {level} of {levels?.Count ?? 0} levels does not fit the {ArenaLayout.LaneTops.Length} lanes");
            return levels.Count - 1 - level;
        }

        /// <summary>
        /// 这个函数挑出舞台上看得见的那几天，最新的一天放在最右一格。
        /// 举例：走到第 10 天（下标 9）→ 答 10 根，放在第 40～49 格。
        /// </summary>
        public static List<ArenaPillar> Pillars(IReadOnlyList<ArenaDay> days, int lastIndex)
        {
            var pillars = new List<ArenaPillar>();
            if (days == null || lastIndex < 0) return pillars;
            int first = Math.Max(0, lastIndex - ArenaLayout.VisibleDays + 1);
            var visible = new List<ArenaDay>();
            for (int i = first; i <= lastIndex; i++) visible.Add(days[i]);
            ArenaPriceScale scale = ArenaPriceScale.For(visible);
            int offset = ArenaLayout.VisibleDays - visible.Count;
            for (int j = 0; j < visible.Count; j++) pillars.Add(new ArenaPillar(visible[j], offset + j, scale));
            return pillars;
        }

        /// <summary>这个函数造绕 X 轴转 <paramref name="degrees"/> 度的矩阵，照 CSS 的 rotateX（y 向下、z 朝人）。</summary>
        static Matrix4x4 RotateX(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            var m = Matrix4x4.identity;
            m.m11 = c; m.m12 = -s;
            m.m21 = s; m.m22 = c;
            return m;
        }

        /// <summary>这个函数造绕 Y 轴转 <paramref name="degrees"/> 度的矩阵，照 CSS 的 rotateY。</summary>
        static Matrix4x4 RotateY(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            var m = Matrix4x4.identity;
            m.m00 = c; m.m02 = s;
            m.m20 = -s; m.m22 = c;
            return m;
        }
    }
}
