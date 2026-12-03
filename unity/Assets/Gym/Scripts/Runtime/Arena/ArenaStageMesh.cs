// 这个文件把舞台画成一张网格：太阳、地面、三条道、走过的格子。
// 还有对手的橙线、后墙刻度、柱子和左边的淡出。
// 它不放字和小人（ArenaView 贴在上面），也不定位置的算法（ArenaStageGeometry）。
// 一条决定：每个面都是纯色、不受光照；不透明的写深度，半透明的按画的先后叠。
// 2026-12-03 定（W28 64A 第三节第 2 条：3D 柱子用不受光照的纯色面配一台透视相机）。

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>地上一条走过的道：每天在哪条道、什么颜色、一格多大，要不要越旧越淡。</summary>
    public readonly struct ArenaTrail
    {
        /// <summary>这个构造函数记下一条走过的道；<paramref name="lanes"/> 和舞台上的柱子一一对应。</summary>
        public ArenaTrail(IReadOnlyList<int> lanes, Color color, Vector3 cell, bool fades)
        {
            Lanes = lanes;
            Color = color;
            Cell = cell;
            Fades = fades;
        }

        /// <summary>每根柱子那天在哪条道（0 是 70%，2 是 30%）。</summary>
        public IReadOnlyList<int> Lanes { get; }
        /// <summary>格子的颜色。</summary>
        public Color Color { get; }
        /// <summary>一格宽、长、离道边多远（设计稿像素）。</summary>
        public Vector3 Cell { get; }
        /// <summary>越旧的格子越淡。</summary>
        public bool Fades { get; }
    }

    /// <summary>这个类每天重画一次舞台的网格：第 0 组是不透明的面，第 1 组是半透明的面。</summary>
    public sealed class ArenaStageMesh
    {
        /// <summary>太阳在舞台里的圆心和半径（像素，照设计稿）。</summary>
        static readonly Vector3 SunCircle = new Vector3(890, 222, 200);
        /// <summary>太阳外面那圈细线的半径。</summary>
        const float SunRingRadius = 230;
        /// <summary>太阳画在多远（z 越小越远），比后墙还远。</summary>
        const float SunDepth = -1500;
        /// <summary>左边淡出画在多近，比任何柱子都近。</summary>
        const float FadeDepth = 1800;
        /// <summary>画圆用几段。</summary>
        const int CircleSegments = 72;
        /// <summary>地面上的东西各抬高一点点，免得和地面打架：道、格子、对手线、斜线。</summary>
        const float LaneLift = 0.2f, GridLift = 0.1f, TrailLift = 0.3f, RivalLift = 0.4f, HatchLift = 0.15f;
        /// <summary>未来那块斜线的宽度和间距：12 像素一条，隔 12 像素。</summary>
        const float HatchStripe = 12;

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> solid = new List<int>();
        readonly List<int> seeThrough = new List<int>();

        /// <summary>这一次画的网格；第一次 <see cref="Draw"/> 之前就有，是空的。</summary>
        public Mesh Mesh { get; } = new Mesh { name = "Arena stage" };

        /// <summary>
        /// 这个函数按这一天的柱子和走过的道重画网格（观战：只有智能体一条走过的道）。
        /// <paramref name="lanes"/> 和 <paramref name="pillars"/> 一一对应：那一天智能体在哪条道。
        /// <paramref name="rivalLane"/> 是对手那条道。
        /// </summary>
        public void Draw(IReadOnlyList<ArenaPillar> pillars, IReadOnlyList<int> lanes, int rivalLane) =>
            Draw(pillars, new[] { new ArenaTrail(lanes, ArenaPalette.Agent, ArenaLayout.TrailCell, true) }, rivalLane);

        /// <summary>
        /// 这个函数按这一天的柱子和几条走过的道重画网格，先给的道先画（在下面）。
        /// 试玩时是人的粉色格子和智能体的蓝色细条（W28 69B「做什么」第 5 条）。
        /// </summary>
        public void Draw(IReadOnlyList<ArenaPillar> pillars, IReadOnlyList<ArenaTrail> trails, int rivalLane)
        {
            vertices.Clear();
            colors.Clear();
            solid.Clear();
            seeThrough.Clear();
            DrawSun();
            DrawGround();
            DrawFuture();
            foreach (ArenaTrail trail in trails) DrawTrail(pillars, trail);
            DrawRivalLine(pillars, rivalLane);
            DrawPriceLines();
            foreach (ArenaPillar pillar in pillars) DrawPillar(pillar);
            DrawFade();

            Mesh.Clear();
            Mesh.SetVertices(vertices);
            Mesh.SetColors(colors);
            Mesh.subMeshCount = 2;
            Mesh.SetTriangles(solid, 0);
            Mesh.SetTriangles(seeThrough, 1);
            Mesh.RecalculateBounds();
        }

        /// <summary>这个函数画太阳和外圈：画在舞台平面上，所以先反算到很远的地方再放。</summary>
        void DrawSun()
        {
            Color sun = ArenaPalette.Mix(ArenaPalette.Stage, ArenaPalette.Sun, 0.62f);
            for (int i = 0; i < CircleSegments; i++)
            {
                Vector3 a = SunPoint(SunCircle.z, i), b = SunPoint(SunCircle.z, i + 1);
                Vector3 centre = ArenaStageGeometry.Unproject(SunCircle.x, SunCircle.y, SunDepth);
                Triangle(centre, a, b, sun, solid, onStage: true);
                Vector3 c = SunPoint(SunRingRadius - 1, i), d = SunPoint(SunRingRadius - 1, i + 1);
                Vector3 e = SunPoint(SunRingRadius + 1, i), f = SunPoint(SunRingRadius + 1, i + 1);
                Quad(c, d, f, e, ArenaPalette.Fade(ArenaPalette.Ink, 0.12f), seeThrough, onStage: true);
            }
        }

        /// <summary>这个函数回答太阳那一圈上第 <paramref name="i"/> 个点放在 3D 里哪。</summary>
        static Vector3 SunPoint(float radius, int i)
        {
            float angle = i * Mathf.PI * 2 / CircleSegments;
            return ArenaStageGeometry.Unproject(SunCircle.x + radius * Mathf.Cos(angle), SunCircle.y + radius * Mathf.Sin(angle), SunDepth);
        }

        /// <summary>这个函数画地面、格子线和三条道。</summary>
        void DrawGround()
        {
            float left = ArenaLayout.GroundLeft, right = ArenaLayout.GroundLeft + ArenaLayout.GroundWidth;
            float back = ArenaStageGeometry.GroundZ(0), front = ArenaStageGeometry.GroundZ(ArenaLayout.GroundDepth);
            FloorQuad(left, right, back, front, 0, ArenaPalette.Ground, solid);

            Color grid = ArenaPalette.Fade(ArenaPalette.Ink, 0.12f);
            for (float x = Mathf.Ceil(left / ArenaLayout.GroundGrid) * ArenaLayout.GroundGrid; x <= right; x += ArenaLayout.GroundGrid)
                FloorQuad(x - 0.5f, x + 0.5f, back, front, GridLift, grid, seeThrough);
            for (float z = ArenaStageGeometry.GroundZ(90); z <= front; z += ArenaLayout.GroundGrid)
                FloorQuad(left, right, z - 0.5f, z + 0.5f, GridLift, grid, seeThrough);

            Color edge = ArenaPalette.Fade(ArenaPalette.Ink, 0.45f);
            foreach (float top in ArenaLayout.LaneTops)
            {
                float near = ArenaStageGeometry.GroundZ(top), far = ArenaStageGeometry.GroundZ(top + ArenaLayout.LaneWidth);
                FloorQuad(0, ArenaLayout.LaneLength, near, far, LaneLift, ArenaPalette.Lane, seeThrough);
                FloorQuad(0, ArenaLayout.LaneLength, near, near + 2, LaneLift, edge, seeThrough);
                FloorQuad(0, ArenaLayout.LaneLength, far - 2, far, LaneLift, edge, seeThrough);
            }
        }

        /// <summary>这个函数在最新一根柱子右边画「未来」那块斜线。</summary>
        void DrawFuture()
        {
            float left = ArenaLayout.FutureLeft, right = ArenaLayout.GroundLeft + ArenaLayout.GroundWidth;
            float back = ArenaStageGeometry.GroundZ(0), front = ArenaStageGeometry.GroundZ(ArenaLayout.GroundDepth);
            Color stripe = ArenaPalette.Fade(ArenaPalette.Ink, 0.07f);
            for (float c = left + back; c < right + front; c += HatchStripe * 2)
            {
                // 一条斜线是 x + z 落在 [c, c + 12] 的那一窄条，裁到这块长方形里
                List<Vector2> band = ClipBand(left, right, back, front, c, c + HatchStripe);
                for (int i = 1; i + 1 < band.Count; i++)
                    Triangle(Floor(band[0], HatchLift), Floor(band[i], HatchLift), Floor(band[i + 1], HatchLift), stripe, seeThrough);
            }
        }

        /// <summary>这个函数画一条走过的道：每根柱子那天一格，要淡出的越旧越淡。</summary>
        void DrawTrail(IReadOnlyList<ArenaPillar> pillars, ArenaTrail trail)
        {
            Vector3 cell = trail.Cell;
            int count = Math.Min(pillars.Count, trail.Lanes.Count);
            for (int i = 0; i < count; i++)
            {
                float x = pillars[i].X;
                float near = ArenaStageGeometry.GroundZ(ArenaLayout.LaneTops[trail.Lanes[i]] + cell.z);
                float alpha = trail.Fades ? 0.25f + 0.7f * pillars[i].Slot / ArenaLayout.VisibleDays : 1;
                FloorQuad(x, x + cell.x, near, near + cell.y, TrailLift, ArenaPalette.Fade(trail.Color, alpha), seeThrough);
            }
        }

        /// <summary>这个函数画对手的橙线：从最左那根柱子画到最新一根。</summary>
        void DrawRivalLine(IReadOnlyList<ArenaPillar> pillars, int rivalLane)
        {
            if (pillars.Count == 0) return;
            float z = ArenaStageGeometry.LaneZ(rivalLane);
            FloorQuad(pillars[0].X, ArenaLayout.PivotX + ArenaLayout.PillarWidth, z - ArenaLayout.RivalLineWidth / 2,
                z + ArenaLayout.RivalLineWidth / 2, RivalLift, ArenaPalette.Rival, seeThrough);
        }

        /// <summary>这个函数在后墙上画价格刻度线：左边淡，到 35% 处变实。</summary>
        void DrawPriceLines()
        {
            Color strong = ArenaPalette.Fade(ArenaPalette.Ink, 0.25f), faint = ArenaPalette.Fade(ArenaPalette.Ink, 0f);
            float middle = ArenaLayout.PriceLineLength * 0.35f;
            foreach (float share in ArenaLayout.PriceLines)
            {
                float y = ArenaLayout.ContainerHeight - ArenaLayout.PillarMaxHeight * share;
                Gradient(new Vector3(0, y, -2), new Vector3(middle, y, -2), faint, strong);
                Gradient(new Vector3(middle, y, -2), new Vector3(ArenaLayout.PriceLineLength, y, -2), strong, strong);
            }
        }

        /// <summary>这个函数画一根柱子：正面、右侧面、顶盖、涨的那段、跌的红框和影线。</summary>
        void DrawPillar(ArenaPillar p)
        {
            float x0 = p.X, x1 = p.X + ArenaLayout.PillarWidth, d = ArenaLayout.PillarDepth;
            float bottom = ArenaLayout.ContainerHeight, top = bottom - p.Height, bandBottom = top + p.UpBand;
            // 正面：下面是柱子色，涨的那天顶上一段是绿的
            Rect3(x0, x1, bandBottom, bottom, d, ArenaPalette.PillarFront, solid);
            if (p.UpBand > 0) Rect3(x0, x1, top, bandBottom, d, ArenaPalette.Up, solid);
            // 右侧面
            Side(x1, top, bandBottom, ArenaPalette.UpSide);
            Side(x1, bandBottom, bottom, ArenaPalette.PillarSide);
            // 顶盖
            Quad(new Vector3(x0, top, 0), new Vector3(x1, top, 0), new Vector3(x1, top, d), new Vector3(x0, top, d),
                p.Up ? ArenaPalette.UpCap : ArenaPalette.DownCap, solid);
            // 跌的那天：柱顶上方开盘到收盘那一截画一个红框
            if (p.DownBox > 0)
            {
                float boxTop = top - p.DownBox;
                Rect3(x0, x1, boxTop, top, d, ArenaPalette.Fade(ArenaPalette.Down, 0.18f), seeThrough);
                const float edge = 1.5f;
                Rect3(x0, x1, boxTop, boxTop + edge, d + 0.1f, ArenaPalette.DownEdge, seeThrough);
                Rect3(x0, x1, top - edge, top, d + 0.1f, ArenaPalette.DownEdge, seeThrough);
                Rect3(x0, x0 + edge, boxTop, top, d + 0.1f, ArenaPalette.DownEdge, seeThrough);
                Rect3(x1 - edge, x1, boxTop, top, d + 0.1f, ArenaPalette.DownEdge, seeThrough);
            }
            float wx = x0 + (ArenaLayout.PillarWidth - ArenaLayout.WickWidth) / 2;
            Rect3(wx, wx + ArenaLayout.WickWidth, bottom - p.WickTop, bottom - p.WickBottom, d + 1, ArenaPalette.Fade(ArenaPalette.Ink, 0.6f), seeThrough);
        }

        /// <summary>这个函数画舞台左边 150 像素的淡出：从舞台底色渐变到透明，盖在所有东西前面。</summary>
        void DrawFade()
        {
            Color full = ArenaPalette.Stage, none = ArenaPalette.Fade(ArenaPalette.Stage, 0);
            float w = ArenaLayout.FadeWidth, h = ArenaLayout.Stage.height;
            int at = vertices.Count;
            Add(ArenaStageGeometry.Unproject(0, 0, FadeDepth), full, true);
            Add(ArenaStageGeometry.Unproject(w, 0, FadeDepth), none, true);
            Add(ArenaStageGeometry.Unproject(w, h, FadeDepth), none, true);
            Add(ArenaStageGeometry.Unproject(0, h, FadeDepth), full, true);
            seeThrough.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
        }

        // ---- 小帮手：坐标都是舞台容器里的（x 向右、y 向下、z 朝人）

        /// <summary>这个函数在地面上画一块长方形，抬高 <paramref name="lift"/>。</summary>
        void FloorQuad(float x0, float x1, float z0, float z1, float lift, Color color, List<int> into)
        {
            float y = ArenaLayout.ContainerHeight - lift;
            Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), color, into);
        }

        /// <summary>这个函数在离后墙 <paramref name="z"/> 的竖直平面上画一块长方形。</summary>
        void Rect3(float x0, float x1, float yTop, float yBottom, float z, Color color, List<int> into) =>
            Quad(new Vector3(x0, yTop, z), new Vector3(x1, yTop, z), new Vector3(x1, yBottom, z), new Vector3(x0, yBottom, z), color, into);

        /// <summary>这个函数画柱子右侧面从 <paramref name="yTop"/> 到 <paramref name="yBottom"/> 那一段。</summary>
        void Side(float x, float yTop, float yBottom, Color color)
        {
            if (yBottom - yTop <= 0) return;
            float d = ArenaLayout.PillarDepth;
            Quad(new Vector3(x, yTop, d), new Vector3(x, yTop, 0), new Vector3(x, yBottom, 0), new Vector3(x, yBottom, d), color, solid);
        }

        /// <summary>这个函数画一条 1 像素高、颜色从左到右渐变的线。</summary>
        void Gradient(Vector3 from, Vector3 to, Color left, Color right)
        {
            int at = vertices.Count;
            Add(from + new Vector3(0, -0.5f, 0), left);
            Add(to + new Vector3(0, -0.5f, 0), right);
            Add(to + new Vector3(0, 0.5f, 0), right);
            Add(from + new Vector3(0, 0.5f, 0), left);
            seeThrough.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
        }

        /// <summary>这个函数把地面上的（x, z）点换成舞台容器里的 3D 点。</summary>
        static Vector3 Floor(Vector2 xz, float lift) => new Vector3(xz.x, ArenaLayout.ContainerHeight - lift, xz.y);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, List<int> into, bool onStage = false)
        {
            int at = vertices.Count;
            Add(a, color, onStage);
            Add(b, color, onStage);
            Add(c, color, onStage);
            Add(d, color, onStage);
            into.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, List<int> into, bool onStage = false)
        {
            int at = vertices.Count;
            Add(a, color, onStage);
            Add(b, color, onStage);
            Add(c, color, onStage);
            into.AddRange(new[] { at, at + 1, at + 2 });
        }

        /// <summary>这个函数加一个顶点：容器里的点先转到舞台上，再换成 Unity 世界坐标。</summary>
        void Add(Vector3 point, Color color, bool onStage = false)
        {
            vertices.Add(ArenaStageGeometry.ToWorld(onStage ? point : ArenaStageGeometry.OnStage(point)));
            colors.Add(color);
        }

        /// <summary>
        /// 这个函数把长方形 [x0, x1] × [z0, z1] 裁成 x + z 落在 [low, high] 的那一块。
        /// 它交出多边形的顶点，可能是空的。
        /// </summary>
        static List<Vector2> ClipBand(float x0, float x1, float z0, float z1, float low, float high)
        {
            var polygon = new List<Vector2> { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1) };
            polygon = Clip(polygon, p => p.x + p.y - low);
            return Clip(polygon, p => high - (p.x + p.y));
        }

        /// <summary>这个函数留下多边形里 <paramref name="inside"/> ≥ 0 的那一半（一次裁一刀）。</summary>
        static List<Vector2> Clip(List<Vector2> polygon, Func<Vector2, float> inside)
        {
            var kept = new List<Vector2>();
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                float fa = inside(a), fb = inside(b);
                if (fa >= 0) kept.Add(a);
                if (fa >= 0 != fb >= 0) kept.Add(Vector2.Lerp(a, b, fa / (fa - fb)));
            }
            return kept;
        }
    }
}
