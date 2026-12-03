// 这个文件测观战打分的几样小规矩：四舍五入、门槛比法、两道门槛的合成、谁赢、回合名单。
// 它存在是为了防门槛判错：熊市拿收益去比、回暖也判过没过、压线算成没过、测试段混进名单。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using NUnit.Framework;

namespace Gym.Tests.Core.Arena
{
    public class ArenaScoreTests
    {
        // 四舍五入到 4 位：正好一半往远离 0 进，0.41325 → 0.4133、−0.00025 → −0.0003、5E-05 → 0.0001。
        [Test]
        public void Round4_RoundsHalfAwayFromZero_LikeTheScript()
        {
            Assert.AreEqual(0.4133m, ArenaScore.Round4(0.41325));
            Assert.AreEqual(0.3901m, ArenaScore.Round4(0.39005));
            Assert.AreEqual(-0.0003m, ArenaScore.Round4(-0.00025));
            Assert.AreEqual(0.0001m, ArenaScore.Round4(5e-05));
            Assert.AreEqual(0.4132m, ArenaScore.Round4(0.41320517404320689));
        }

        // 回合得分 = 收益 ÷ max(回撤, 0.01)：0.5 ÷ 0.25 = 2；回撤 0.001 按 0.01 算，0.05 → 5。
        [Test]
        public void RoundScore_DividesByTheDrawdown_ButNeverByLessThanOnePercent()
        {
            Assert.AreEqual(2.0, ArenaScore.RoundScore(0.5, 0.25));
            Assert.AreEqual(0.05 / 0.01, ArenaScore.RoundScore(0.05, 0.001));
            Assert.AreEqual(0.0, ArenaScore.RoundScore(0, 0));
        }

        // 三个回合各给一个成绩：熊市只看回撤线、牛市只看收益线、回暖给「不适用」，门槛数值等于对手那一回合的数。
        [Test]
        public void EachRound_IsJudgedOnlyByItsOwnLine_AndTheLineIsTheOpponentsResult()
        {
            // 熊市：智能体收益很差（−0.5）但回撤 0.3 小于对手的 0.41 → 过
            var bear = new ArenaRoundScore(ArenaRounds.Bear, -0.5, 0.3, -0.38, 0.41);
            Assert.AreEqual(ArenaVerdict.Pass, bear.Verdict);
            Assert.AreEqual(0.41, bear.ThresholdValue);
            // 回暖：智能体两样都比对手差，也只计分
            var recovery = new ArenaRoundScore(ArenaRounds.Recovery, 0.1, 0.5, 1.0, 0.16);
            Assert.AreEqual(ArenaVerdict.NotApplicable, recovery.Verdict);
            Assert.IsNull(recovery.ThresholdValue);
            // 牛市：回撤 0.9 很深但收益 0.40 不低于对手的 0.39 → 过
            var bull = new ArenaRoundScore(ArenaRounds.Bull, 0.40, 0.9, 0.39, 0.16);
            Assert.AreEqual(ArenaVerdict.Pass, bull.Verdict);
            Assert.AreEqual(0.39, bull.ThresholdValue);

            ArenaTrio trio = ArenaTrio.From(new[] { bull, bear, recovery });
            Assert.AreSame(bear, trio.Rounds[0], "ordered bear, recovery, bull whatever the order given");
            Assert.IsTrue(trio.BothThresholdsPassed);
            Assert.AreEqual((bear.AgentScore + recovery.AgentScore + bull.AgentScore) / 3, trio.AgentTotal);
        }

        // 压线算过：回撤舍完和对手一样（0.41324 对 0.4132）过，0.41325 不过；收益 0.39005 对 0.3901 过，0.39004999 不过。
        [Test]
        public void ALineMetAfterRoundingPasses_AndOneMoreInTheLastPlaceFails()
        {
            Assert.AreEqual(ArenaVerdict.Pass, ArenaScore.Judge(ArenaThresholdKind.Drawdown, 0, 0.41324, 0, 0.41320517404320689));
            Assert.AreEqual(ArenaVerdict.Fail, ArenaScore.Judge(ArenaThresholdKind.Drawdown, 0, 0.41325, 0, 0.41320517404320689));
            Assert.AreEqual(ArenaVerdict.Pass, ArenaScore.Judge(ArenaThresholdKind.Return, 0.39005, 0, 0.39013319485813991, 0));
            Assert.AreEqual(ArenaVerdict.Fail, ArenaScore.Judge(ArenaThresholdKind.Return, 0.39004999, 0, 0.39013319485813991, 0));
            Assert.AreEqual(ArenaVerdict.NotApplicable, ArenaScore.Judge(ArenaThresholdKind.None, -1, 1, 1, 0));
        }

        // 两道门槛的合成：熊市没过或牛市没过就不算都过；回暖的判定不影响它。谁赢按四位小数比，相等算平。
        [Test]
        public void BothThresholds_NeedBearAndBull_AndTheWinnerIsDecidedAtFourDecimals()
        {
            Assert.IsTrue(ArenaScore.BothThresholdsPassed(new[] { ArenaVerdict.Pass, ArenaVerdict.NotApplicable, ArenaVerdict.Pass }));
            Assert.IsFalse(ArenaScore.BothThresholdsPassed(new[] { ArenaVerdict.Fail, ArenaVerdict.NotApplicable, ArenaVerdict.Pass }));
            Assert.IsFalse(ArenaScore.BothThresholdsPassed(new[] { ArenaVerdict.Pass, ArenaVerdict.NotApplicable, ArenaVerdict.Fail }));
            Assert.AreEqual(ArenaWinner.Agent, ArenaScore.Winner(2.8073359753826033, 2.635052469007981));
            Assert.AreEqual(ArenaWinner.Opponent, ArenaScore.Winner(1.0, 1.00005));
            Assert.AreEqual(ArenaWinner.Tie, ArenaScore.Winner(1.00001, 1.00004));
        }

        // 回合名单只有三个，按熊市、回暖、牛市排；test 和不认识的名字一律拒，报错列出能用的名字。
        [Test]
        public void TheRoundList_HasTheThreeValidationRounds_AndNoTestSegment()
        {
            CollectionAssert.AreEqual(new[] { "validation-bear", "validation-recovery", "validation" },
                new List<ArenaRound>(ArenaRounds.All).ConvertAll(r => r.Name));
            Assert.IsFalse(ArenaRounds.TryGet("test", out _));
            var e = Assert.Throws<ArgumentException>(() => ArenaRounds.Get("test"));
            StringAssert.Contains("validation-bear, validation-recovery, validation", e.Message);
            Assert.Throws<ArgumentException>(() => ArenaRounds.Get("train"));
            Assert.Throws<ArgumentException>(() => ArenaTrio.From(new[] { new ArenaRoundScore(ArenaRounds.Bear, 0, 0.1, 0, 0.1) }),
                "the total needs all three rounds");
        }
    }
}
