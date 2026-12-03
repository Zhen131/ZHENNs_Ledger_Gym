// 这个文件测一场观战的流程规矩、动效的小钟、几种新的数字写法和播放速度。
// 它存在是为了防按空格走错站，例如结算后跳过了下一回合的开场。
// 还防总分页按 R 回不到第一回合。
// 还防动效的时长算错、得分小数位写错、少了每秒 16 天和 32 天两档。
// 不用模型、不开场景。

using Gym.Core.Arena;
using Gym.Runtime.Arena;
using NUnit.Framework;
using UnityEngine;

namespace Gym.Tests.Runtime.Arena
{
    public class ArenaFlowTests
    {
        static ArenaStop At(ArenaPhase phase, int round) => new ArenaStop(phase, round);

        static void AssertStop(ArenaStop expected, ArenaStop actual) => Assert.AreEqual(expected.ToString(), actual.ToString());

        // 从第 1 回合开场只按空格：开场 → 观战 → 结算 → 下一回合开场……
        // 观战走到最后一天自己进结算；第 3 回合结算后是总分。
        // 观战和总分时按空格原地不动。
        [Test]
        public void Space_WalksIntroWatchResultForEachRound_ThenTheFinalScore()
        {
            ArenaStop at = ArenaFlow.Start(ArenaRounds.Bear);
            AssertStop(At(ArenaPhase.Intro, 0), at);
            var seen = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 20 && at.Phase != ArenaPhase.Final; i++)
            {
                seen.Add(at.ToString());
                at = at.Phase == ArenaPhase.Watch ? ArenaFlow.RoundOver(at) : ArenaFlow.Next(at);
            }
            seen.Add(at.ToString());
            CollectionAssert.AreEqual(new[]
            {
                "Intro 0", "Watch 0", "Result 0", "Intro 1", "Watch 1", "Result 1", "Intro 2", "Watch 2", "Result 2", "Final 2",
            }, seen);
            AssertStop(At(ArenaPhase.Watch, 1), ArenaFlow.Next(At(ArenaPhase.Watch, 1)));
            AssertStop(At(ArenaPhase.Final, 2), ArenaFlow.Next(At(ArenaPhase.Final, 2)));
            Assert.AreEqual(KeyCode.Space, ArenaFlow.NextKey);
        }

        // 从菜单选了第 2 回合：从第 2 回合的开场开始。
        [Test]
        public void AChosenRound_StartsAtItsOwnIntro()
        {
            AssertStop(At(ArenaPhase.Intro, 1), ArenaFlow.Start(ArenaRounds.Recovery));
            AssertStop(At(ArenaPhase.Intro, 2), ArenaFlow.Start(ArenaRounds.Bull));
        }

        // R：观战和结算时回到这一回合的观战（第一天）；总分时回到第 1 回合开场；开场时不动。
        // 开场时按暂停或走一天，直接进这一回合的观战。
        [Test]
        public void R_AndThePlayKeys_GoWhereTheRulesSay()
        {
            AssertStop(At(ArenaPhase.Watch, 1), ArenaFlow.Restart(At(ArenaPhase.Watch, 1)));
            AssertStop(At(ArenaPhase.Watch, 2), ArenaFlow.Restart(At(ArenaPhase.Result, 2)));
            AssertStop(At(ArenaPhase.Intro, 0), ArenaFlow.Restart(At(ArenaPhase.Final, 2)));
            AssertStop(At(ArenaPhase.Intro, 1), ArenaFlow.Restart(At(ArenaPhase.Intro, 1)));
            AssertStop(At(ArenaPhase.Watch, 1), ArenaFlow.PlayKey(At(ArenaPhase.Intro, 1)));
            AssertStop(At(ArenaPhase.Result, 0), ArenaFlow.PlayKey(At(ArenaPhase.Result, 0)));
            AssertStop(At(ArenaPhase.Intro, 0), ArenaFlow.RoundOver(At(ArenaPhase.Intro, 0)));
        }

        // 动效的小钟：先等 0.3 秒、走 0.5 秒。开始后 0.2 秒进度 0；0.55 秒进度 0.5；0.8 秒停在 1、不再动。
        // 一开始（没开始过）停在终点；Finish 马上到终点。
        [Test]
        public void ATween_WaitsThenRunsThenStopsAtTheEnd()
        {
            var tween = new ArenaTween(0.5f, 0.3f);
            Assert.IsFalse(tween.Running);
            Assert.AreEqual(1f, tween.Progress);
            tween.Start();
            Assert.IsTrue(tween.Running);
            tween.Tick(0.2f);
            Assert.AreEqual(0f, tween.Progress);
            tween.Tick(0.35f);
            Assert.AreEqual(0.5f, tween.Progress, 1e-5);
            Assert.AreEqual(0.875f, tween.EaseOut, 1e-5);
            tween.Tick(0.25f);
            Assert.AreEqual(1f, tween.Progress);
            Assert.IsFalse(tween.Running);
            Assert.AreEqual(0.8f, tween.TotalSeconds, 1e-6);
            tween.Start();
            tween.Finish();
            Assert.IsFalse(tween.Running);
        }

        // 结算页任务下面那一条：熊市血条长 1 − 回撤 0.3046 = 0.6954，虚线在 1 − 0.4132；
        // 牛市收益 0.4282、收益线 0.3901 → 满刻度 0.53525，条长 0.8、虚线约 0.7288；收益为负条是空的；回暖不画。
        [Test]
        public void TheMissionBar_FollowsTheKindOfLine()
        {
            (double fill, double? line) bear = ArenaPages.MissionBar(ArenaThresholdKind.Drawdown, -0.2893, 0.3046, 0.4132);
            Assert.AreEqual(0.6954, bear.fill, 1e-9);
            Assert.AreEqual(0.5868, bear.line.Value, 1e-9);
            (double fill, double? line) bull = ArenaPages.MissionBar(ArenaThresholdKind.Return, 0.4282, 0.1734, 0.3901);
            Assert.AreEqual(0.8, bull.fill, 1e-9);
            Assert.AreEqual(0.3901 / 0.53525, bull.line.Value, 1e-9);
            (double fill, double? line) losing = ArenaPages.MissionBar(ArenaThresholdKind.Return, -0.1, 0.3, 0.3901);
            Assert.AreEqual(0, losing.fill);
            Assert.AreEqual(1 / ArenaLayout.Result.ReturnBarHeadroom, losing.line.Value, 1e-9);
            Assert.IsNull(ArenaPages.MissionBar(ArenaThresholdKind.None, 1.2, 0.18, null).line);
        }

        // 播放速度六档：每秒 1、2、4、8、16、32 天；开场每秒 2 天。
        [Test]
        public void TheSpeeds_GoUpTo32DaysASecond()
        {
            CollectionAssert.AreEqual(new[] { 1f, 2f, 4f, 8f, 16f, 32f }, ArenaLayout.DaysPerSecond);
            Assert.AreEqual(2f, ArenaLayout.DaysPerSecond[ArenaLayout.StartSpeedIndex]);
        }

        // 得分一起写时：两位能看出差别就两位（−0.95 对 −0.93），两位一样就三位（−0.928 对 −0.926）。
        // 离线几个点：−0.0875 → 8.75；币对 BTCUSDT → BTC / USDT；步数 500000 → 500,000。
        [Test]
        public void TheNewNumberWritings_FollowTheDesign()
        {
            Assert.AreEqual(2, ArenaFormat.ScoreDecimals(-0.9498, -0.9258));
            Assert.AreEqual(3, ArenaFormat.ScoreDecimals(-0.92766, -0.92569));
            Assert.AreEqual("−0.928", ArenaFormat.Plain(-0.92766, 3));
            Assert.AreEqual("8.75", ArenaFormat.Points(-0.0875));
            Assert.AreEqual("BTC / USDT", ArenaFormat.Pair("BTCUSDT"));
            Assert.AreEqual("500,000", ArenaFormat.Count(500000));
            Assert.AreEqual("Jan", ArenaFormat.MonthName(1));
        }
    }
}
