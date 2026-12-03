// 这个文件管新观战的六个动效各多久，和推着动效往前走的那个小钟。
// 它不管动效画成什么样（开场、顶栏、底栏、结算各自的文件），也不改任何数。
// 一条决定：动效只是样子，流程不等它；按空格或暂停时动效照走或停在终点，不会卡住。
// 2026-12-03 定（W28 64A 第三节第 6 条；68B「会变的东西」每个动效多久放第 2 级）。

using System;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是六个动效各多久（秒），只在这里写一次。</summary>
    public static class ArenaMotion
    {
        /// <summary>开场时两边从屏幕外滑进来要 0.5 秒。</summary>
        public const float SlideInSeconds = 0.5f;
        /// <summary>两边滑完以后 VS 落下来要 0.35 秒。</summary>
        public const float VsDropSeconds = 0.35f;
        /// <summary>换档时小人跳到新的道要 0.4 秒。</summary>
        public const float JumpSeconds = 0.4f;
        /// <summary>掉血时浅色那一段先留 0.3 秒。</summary>
        public const float HealthHoldSeconds = 0.3f;
        /// <summary>浅色那一段再用 0.5 秒缩到现在的血量。</summary>
        public const float HealthShrinkSeconds = 0.5f;
        /// <summary>反超时资产对比闪一下、冒出「反超」要 0.9 秒。</summary>
        public const float OvertakeSeconds = 0.9f;
        /// <summary>结算时印章盖下来要 0.35 秒。</summary>
        public const float StampSeconds = 0.35f;
        /// <summary>出局时血条从蓝色变成灰色要 0.6 秒。</summary>
        public const float KnockOutSeconds = 0.6f;

        /// <summary>开场滑进来时从多远的地方出发（设计稿像素）：比半个屏幕还远，开始时看不见。</summary>
        public const float SlideInFrom = 900;
        /// <summary>VS 从多高的地方落下来（设计稿像素）。</summary>
        public const float VsDropFrom = 420;
        /// <summary>印章一开始放大到几倍，盖下来缩回 1 倍。</summary>
        public const float StampFromScale = 1.8f;
        /// <summary>「反超」那几个字往上飘多高（设计稿像素）。</summary>
        public const float OvertakeRise = 18;
    }

    /// <summary>
    /// 这个类是一个动效的小钟：开始以后按秒往前走，过了「先等多久」再用「走多久」从 0 走到 1。
    /// 举例：先等 0.3 秒、走 0.5 秒，开始后 0.55 秒 → 进度 0.5；0.8 秒以后停在 1。
    /// </summary>
    public sealed class ArenaTween
    {
        readonly float delay;
        readonly float duration;
        float elapsed;

        /// <summary>这个构造函数定好先等多久、走多久；一开始停在终点（没在动）。</summary>
        public ArenaTween(float duration, float delay = 0)
        {
            if (!(duration > 0)) throw new ArgumentOutOfRangeException(nameof(duration), duration, "a motion needs a positive duration");
            this.duration = duration;
            this.delay = Math.Max(0, delay);
            elapsed = this.delay + duration;
        }

        /// <summary>从 0 到 1 走到哪了；没开始等待的时候是 0，走完是 1。</summary>
        public float Progress => Math.Min(1, Math.Max(0, (elapsed - delay) / duration));
        /// <summary>还在动（包括还在等）。</summary>
        public bool Running => elapsed < delay + duration;
        /// <summary>开始以后一共要多少秒才停（先等的加上走的）。</summary>
        public float TotalSeconds => delay + duration;

        /// <summary>这个函数从头开始这个动效。</summary>
        public void Start() => elapsed = 0;

        /// <summary>这个函数让动效马上停在终点。</summary>
        public void Finish() => elapsed = delay + duration;

        /// <summary>这个函数把小钟往前拨 <paramref name="seconds"/> 秒；停着的时候什么都不做。</summary>
        public void Tick(float seconds)
        {
            if (Running) elapsed = Math.Min(delay + duration, elapsed + Math.Max(0, seconds));
        }

        /// <summary>
        /// 这个函数把进度变成先快后慢的样子，看起来像落地。
        /// 举例：进度 0.5 → 答 0.875。
        /// </summary>
        public float EaseOut => 1 - (1 - Progress) * (1 - Progress) * (1 - Progress);
    }
}
