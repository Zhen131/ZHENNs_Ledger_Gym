// 这个文件测试玩里人的那一边：用手造的小时 K 线，不用真数据、不用模型。
// 它存在是为了防人另走了一套买卖算法、按键当天就生效、走完后结算单对不上。

using System;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Arena
{
    public class ArenaPlayerTests
    {
        /// <summary>手造的 K 线：随机游走 1,000 根，评估从 32 起走到 999，共 40 天多一点。</summary>
        static TradingEnv Fresh() =>
            new TradingEnv(TestData.RandomWalk(1000, 69, 0.02, 20000), SymbolRules.BtcUsdt, 0, 999, dial: ArenaPlayer.Dial());

        static bool Same(double a, double b) => TestData.SameBits(a, b);

        // 一个键都不按走到底：人每天的资产、收益、回撤、仓位和对手逐位相同。
        // 结算单两边也一样。
        [Test]
        public void NoKeys_ThePersonIsTheRivalBitForBit()
        {
            var player = new ArenaPlayer(ArenaRounds.Bear, Fresh());
            Assert.AreEqual(1, player.Level, "the person starts at 50%");
            while (!player.Done) player.Step();
            Assert.AreEqual(player.Feed.OpponentDayCount, player.Feed.Days.Count);
            foreach (ArenaDay day in player.Feed.Days)
            {
                Assert.IsTrue(Same(day.Opponent.Equity, day.Agent.Equity), $"equity, day {day.Number}");
                Assert.IsTrue(Same(day.Opponent.Return, day.Agent.Return), $"return, day {day.Number}");
                Assert.IsTrue(Same(day.Opponent.MaxDrawdown, day.Agent.MaxDrawdown), $"max drawdown, day {day.Number}");
                Assert.IsTrue(Same(day.Opponent.Position, day.Agent.Position), $"position, day {day.Number}");
                Assert.AreEqual(day.Opponent.Trades.Count, day.Agent.Trades.Count, $"trades, day {day.Number}");
                Assert.IsNull(day.Reward, "a person has no reward");
            }
            ArenaRoundReport report = player.Report();
            Assert.IsTrue(Same(report.Opponent.FinalEquity, report.Agent.FinalEquity));
            Assert.AreEqual(report.Opponent.Trades, report.Agent.Trades);
            Assert.AreEqual(0, report.Agent.DialChanges);
        }

        // 第 5 天走之前按 3：第 5 天起目标是 70%，前 4 天不变；换档记一次，从 50% 换到 70%。
        // 人的账户和「每次照同样的档直接拧对手那套旋钮」逐位相同，没有另一套买卖算法。
        [Test]
        public void AKeyCountsFromTheNextDecision_OnTheRivalsOwnDial()
        {
            var player = new ArenaPlayer(ArenaRounds.Bear, Fresh());
            TradingEnv twin = Fresh();
            twin.ResetForEvaluation(0, ArenaRoundFeed.Cost());
            for (int day = 0; !player.Done; day++)
            {
                if (day == 4) player.Choose(2);
                ArenaDay walked = player.Step();
                DialStepResult direct = twin.StepDial(day < 4 ? 1 : 2);
                Assert.AreEqual(day < 4 ? 0.5 : 0.7, walked.Target, $"target, day {day}");
                Assert.AreEqual(direct.Changed, walked.Changed, $"changed, day {day}");
                Assert.IsTrue(Same(twin.EquityCurve[twin.StepCount], walked.Agent.Equity), $"equity, day {day}");
            }
            ArenaDay shift = player.Feed.Days[4];
            Assert.IsTrue(shift.Changed);
            Assert.AreEqual(1, shift.PreviousLevel);
            Assert.AreEqual(2, shift.Level);
            Assert.AreEqual(1, player.Report().Agent.DialChanges);
            Assert.AreEqual(twin.DialChanges, player.Report().Agent.DialChanges);
        }

        // 结算单的判定就是底座对人的账户判的：用 ArenaScore.Judge 对人最后一天的数核一遍。
        [Test]
        public void TheVerdict_IsTheFeedsJudgementOfThePerson()
        {
            var player = new ArenaPlayer(ArenaRounds.Bear, Fresh());
            player.Choose(2);
            while (!player.Done) player.Step();
            ArenaRoundReport report = player.Report();
            ArenaDay last = player.Feed.Days[player.Feed.Days.Count - 1];
            ArenaVerdict expected = ArenaScore.Judge(ArenaThresholdKind.Drawdown, last.Agent.Return, last.Agent.MaxDrawdown,
                player.Feed.OpponentMetrics.TotalReturn, player.Feed.OpponentMetrics.MaxDrawdown);
            Assert.AreEqual(expected, report.Score.Verdict);
            Assert.AreEqual(last.VerdictSoFar, report.Score.Verdict);
        }

        // 走完再走、选不存在的档、不是对手那套旋钮：都明着报错。
        [Test]
        public void WrongUse_Throws()
        {
            var player = new ArenaPlayer(ArenaRounds.Bear, Fresh());
            Assert.Throws<ArgumentOutOfRangeException>(() => player.Choose(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => player.Choose(-1));
            while (!player.Done) player.Step();
            Assert.Throws<InvalidOperationException>(() => player.Step());
            var wide = new TradingEnv(TestData.RandomWalk(1000, 69, 0.02, 20000), SymbolRules.BtcUsdt, 0, 999,
                dial: new DialSettings(Baselines.OpponentLevels, 24, 0.1));
            Assert.Throws<ArgumentException>(() => new ArenaPlayer(ArenaRounds.Bear, wide));
        }
    }
}
