// 这个文件测第五轮的奖励：每小时得分换成「模型比对手永远 50% 多赚了多少」。
// 它存在是为了防三种错：公式算错（尤其先截后减）、对手被模型的选择带偏、
// 开关关着时第四轮以前的得分被改动了一位。
// 数字例子取自 W28 76B 第 1 节；黄金数在起点 6cdc8bc 的代码上取。

using System;
using System.Collections.Generic;
using System.Linq;
using Gym.Core.Accounting;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Env
{
    public class OpponentRewardTests
    {
        static readonly SegmentSpec Bear = SegmentSpec.Parse("validation-bear", "2022-01-01", "2022-12-31");
        static readonly CostModel Fee = new CostModel(0.001, 0, 0);

        /// <summary>造出和默认配置一样的旋钮：0.3、0.5、0.7 三档，每次决策走 <paramref name="hours"/> 根，带宽 0.05。</summary>
        static DialSettings Dial(int hours = 24) => new DialSettings(new[] { 0.3, 0.5, 0.7 }, hours, 0.05);

        /// <summary>造出真实 BTC 训练段上的旋钮环境，一局 2160 根，观测 long。</summary>
        static TradingEnv TrainDialEnv(int hours = 24) =>
            TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, DefaultSplits.Train, episodeLength: 2160,
                observationSet: ObservationSet.Long, dial: Dial(hours));

        /// <summary>造出 2022 年跌段上的旋钮环境，按评估方式走完整段。</summary>
        static TradingEnv BearDialEnv(int hours = 24) =>
            TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear, observationSet: ObservationSet.Long, dial: Dial(hours));

        /// <summary>给出第 d 次决策选的档：每三次换一档，0、1、2 轮流（和 DrawdownPenaltyTests 同一串）。</summary>
        static int Rotating(int d) => (d / 3) % 3;

        static double Golden(string text) => double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        // ---- 纯函数

        // 模型 10,000 → 10,140、对手 10,000 → 10,100：得约 0.3953，没被截。
        [Test]
        public void TheExampleFromTheRoundFivePlan_ScoresAboutPointFourAndIsNotClipped()
        {
            double r = RewardFunction.Relative(10_000, 10_140, 10_000, 10_100, out bool clipped);
            Assert.AreEqual(0.3953, r, 1e-4);
            Assert.AreEqual(100 * (Math.Log(1.014) - Math.Log(1.01)), r, 1e-9);
            Assert.IsFalse(clipped);
        }

        // 模型 +3%、对手 +2%：先减后截得约 0.9756；两边各自先截再减会得 0，那是错的。
        [Test]
        public void ThreeAgainstTwoPercent_IsSubtractedBeforeClipping_SoItIsNotZero()
        {
            double r = RewardFunction.Relative(10_000, 10_300, 10_000, 10_200, out bool clipped);
            Assert.AreEqual(0.9756, r, 1e-4);
            Assert.IsFalse(clipped);
            double clipFirst = RewardFunction.Compute(10_000, 10_300, out _) - RewardFunction.Compute(10_000, 10_200, out _);
            Assert.AreEqual(0.0, clipFirst, "premise: clipping each side first would give 0");
            Assert.Greater(r, 0.9, "the relative score is not the clip-first 0");
        }

        // 模型 +3%、对手 +1%：约 1.9608，截成 1，记被截。
        [Test]
        public void ThreeAgainstOnePercent_IsClippedToOne()
        {
            Assert.AreEqual(1.9608, 100 * (Math.Log(1.03) - Math.Log(1.01)), 1e-4, "premise");
            double r = RewardFunction.Relative(10_000, 10_300, 10_000, 10_100, out bool clipped);
            Assert.AreEqual(1.0, r);
            Assert.IsTrue(clipped);
        }

        // 模型这一小时后总资产 ≤ 0：得 −1、被截，哪怕对手也 ≤ 0。
        [Test]
        public void TheModelAtZeroOrBelow_ScoresMinusOne_First()
        {
            Assert.AreEqual(-1.0, RewardFunction.Relative(10_000, 0, 10_000, 10_100, out bool a));
            Assert.IsTrue(a);
            Assert.AreEqual(-1.0, RewardFunction.Relative(10_000, -5, 10_000, 0, out bool b));
            Assert.IsTrue(b);
        }

        // 模型还有钱、对手这一小时后 ≤ 0：得 +1、被截。
        [Test]
        public void TheOpponentAtZeroOrBelow_ScoresPlusOne()
        {
            Assert.AreEqual(1.0, RewardFunction.Relative(10_000, 9_000, 10_000, 0, out bool clipped));
            Assert.IsTrue(clipped);
        }

        // 这一小时前的总资产不是有限正数：模型的、对手的都抛异常。
        [Test]
        public void AnEquityBeforeThatIsNotFinitePositive_Throws()
        {
            foreach (double bad in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => RewardFunction.Relative(bad, 10_000, 10_000, 10_000, out _), $"model {bad}");
                Assert.Throws<ArgumentOutOfRangeException>(() => RewardFunction.Relative(10_000, 10_000, bad, 10_000, out _), $"opponent {bad}");
            }
        }

        // 开关只认 0 和 1；0.5、2、−1、NaN 都不合法。
        [Test]
        public void TheSwitch_AcceptsOnlyZeroAndOne()
        {
            Assert.IsTrue(RewardFunction.IsValidOpponentRewardSwitch(0));
            Assert.IsTrue(RewardFunction.IsValidOpponentRewardSwitch(1));
            foreach (double bad in new[] { 0.5, 2, -1, double.NaN })
                Assert.IsFalse(RewardFunction.IsValidOpponentRewardSwitch(bad), bad.ToString("R"));
        }

        // ---- 永远 50% 得 0

        /// <summary>
        /// 这个帮手让模型每次都选 50% 那档走完一局，逐次决策核对两个账户和得分。
        /// 决策根数为 1 时就是逐小时核对。交回走了几次决策。
        /// </summary>
        static int WalkAlwaysFifty(TradingEnv env, string what)
        {
            int d = 0;
            while (!env.Done)
            {
                DialStepResult r = env.StepDial(1);
                d++;
                Assert.AreEqual(0.0, r.Reward, $"{what}: decision {d}");
                Assert.IsTrue(TestData.SameBits(env.Account.Cash, env.Opponent.Account.Cash), $"{what}: cash after decision {d}");
                Assert.AreEqual(env.Account.CoinUnits, env.Opponent.Account.CoinUnits, $"{what}: coin after decision {d}");
            }
            Assert.AreEqual(env.EquityCurve.Count, env.Opponent.EquityCurve.Count, what);
            for (int i = 0; i < env.EquityCurve.Count; i++)
                Assert.IsTrue(TestData.SameBits(env.EquityCurve[i], env.Opponent.EquityCurve[i]), $"{what}: equity at hour {i}");
            Assert.AreEqual(0.0, env.RewardSum, what);
            Assert.AreEqual(0, env.ClippedRewards, what);
            return d;
        }

        // 训练开局（全现金和带币的都有）和评估开局，模型永远选 50%、回撤系数 0。
        // 期望每小时得分恰好是 0，两个账户每小时相同。
        [Test]
        public void AlwaysFifty_WithBandFivePoints_ScoresExactlyZeroEveryHour()
        {
            int[] seeds = { 1, 2, 3, 4, 5, 6 };
            var startedWithCoin = new List<bool>();
            foreach (int hours in new[] { 1, 24 })
            {
                foreach (int seed in seeds)
                {
                    TradingEnv env = TrainDialEnv(hours);
                    env.ResetForTraining(seed, Fee, 0, 0, opponentReward: true);
                    if (hours == 1) startedWithCoin.Add(env.StartedWithCoin);
                    Assert.AreEqual(env.Account.CoinUnits, env.Opponent.Account.CoinUnits, $"seed {seed}: the opponent starts with the same coin");
                    WalkAlwaysFifty(env, $"training seed {seed}, {hours} h");
                }
                TradingEnv eval = BearDialEnv(hours);
                eval.ResetForEvaluation(0, Fee, 0, 0, opponentReward: true);
                WalkAlwaysFifty(eval, $"evaluation, {hours} h");
            }
            Assert.IsTrue(startedWithCoin.Contains(true) && startedWithCoin.Contains(false),
                "premise: the seeds include an all-cash start and a start with coin");
        }

        // ---- 对手不受模型影响

        // 评估开局，模型「永远 70%」和「一串变来变去的档」各走一遍。
        // 期望对手每小时的总资产逐位相同，也和评估用的 constant_mix_50 逐位相同。
        [Test]
        public void TheOpponent_IgnoresTheModelsChoices_AndMatchesConstantMix50()
        {
            TradingEnv seventy = BearDialEnv(), rotating = BearDialEnv();
            seventy.ResetForEvaluation(0, Fee, 0, 0, opponentReward: true);
            rotating.ResetForEvaluation(0, Fee, 0, 0, opponentReward: true);
            while (!seventy.Done) seventy.StepDial(2);
            int d = 0;
            while (!rotating.Done) rotating.StepDial(Rotating(d++));
            Assert.AreNotEqual(seventy.Trades.Count, rotating.Trades.Count, "premise: the two models traded differently");

            Baselines.RunConstantMix50(BearDialEnv(), Fee, out TradingEnv mix);
            IReadOnlyList<double> a = seventy.Opponent.EquityCurve, b = rotating.Opponent.EquityCurve, c = mix.EquityCurve;
            Assert.AreEqual(c.Count, a.Count);
            Assert.AreEqual(c.Count, b.Count);
            for (int i = 0; i < c.Count; i++)
            {
                Assert.IsTrue(TestData.SameBits(a[i], b[i]), $"hour {i}: the two runs");
                Assert.IsTrue(TestData.SameBits(c[i], a[i]), $"hour {i}: constant_mix_50");
            }
        }

        // ---- 模型不受开关影响

        /// <summary>这个帮手核对两局里模型的账一位不差：总资产曲线、成交、换档次数、最终账户。</summary>
        static void AssertSameModel(TradingEnv off, TradingEnv on, string what)
        {
            Assert.AreEqual(off.EquityCurve.Count, on.EquityCurve.Count, what);
            for (int i = 0; i < off.EquityCurve.Count; i++)
                Assert.IsTrue(TestData.SameBits(off.EquityCurve[i], on.EquityCurve[i]), $"{what}: equity at hour {i}");
            Assert.AreEqual(off.Trades.Count, on.Trades.Count, what);
            for (int i = 0; i < off.Trades.Count; i++)
            {
                Assert.AreEqual(off.Trades[i].CandleIndex, on.Trades[i].CandleIndex, $"{what}: trade {i}");
                Assert.AreEqual(off.Trades[i].Side, on.Trades[i].Side, $"{what}: trade {i}");
                Assert.IsTrue(TestData.SameBits(off.Trades[i].Fraction, on.Trades[i].Fraction), $"{what}: trade {i}");
            }
            Assert.AreEqual(off.DialChanges, on.DialChanges, what);
            Assert.AreEqual(off.Account.Trades, on.Account.Trades, what);
            Assert.AreEqual(off.Account.Rejected, on.Account.Rejected, $"{what}: the opponent's rejections are not the model's");
            Assert.AreEqual(off.HoldingSteps, on.HoldingSteps, what);
            Assert.AreEqual(off.StepsSinceTrade, on.StepsSinceTrade, what);
            Assert.IsTrue(TestData.SameBits(off.Account.Cash, on.Account.Cash), what);
            Assert.AreEqual(off.Account.CoinUnits, on.Account.CoinUnits, what);
            Assert.IsTrue(TestData.SameBits(off.EpisodeMaxDrawdown, on.EpisodeMaxDrawdown), what);
        }

        // 同一个种子、同一串档位，开和关各走一局。
        // 期望模型的总资产、成交、换档次数、最终账户逐位相同，训练开局的起点和带币也相同。
        [Test]
        public void TheSwitch_DoesNotChangeTheModelsMoneyOrTheTrainingStart()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                TradingEnv off = TrainDialEnv(), on = TrainDialEnv();
                off.ResetForTraining(seed, Fee, 0, 0.5);
                on.ResetForTraining(seed, Fee, 0, 0.5, opponentReward: true);
                Assert.AreEqual(off.StartIndex, on.StartIndex, $"seed {seed}");
                Assert.AreEqual(off.StartedWithCoin, on.StartedWithCoin, $"seed {seed}");
                Assert.AreEqual(off.Account.CoinUnits, on.Account.CoinUnits, $"seed {seed}");
                Assert.IsTrue(TestData.SameBits(off.Account.Cash, on.Account.Cash), $"seed {seed}");
                int d = 0;
                while (!off.Done)
                {
                    off.StepDial(Rotating(d));
                    on.StepDial(Rotating(d));
                    d++;
                }
                Assert.IsTrue(on.Done, $"seed {seed}");
                AssertSameModel(off, on, $"training seed {seed}");
            }
            TradingEnv evalOff = BearDialEnv(), evalOn = BearDialEnv();
            evalOff.ResetForEvaluation(0, Fee);
            evalOn.ResetForEvaluation(0, Fee, 0, 0, opponentReward: true);
            int k = 0;
            while (!evalOff.Done)
            {
                evalOff.StepDial(Rotating(k));
                evalOn.StepDial(Rotating(k));
                k++;
            }
            AssertSameModel(evalOff, evalOn, "evaluation");
        }

        // ---- 关着逐位不变：起点 6cdc8bc 上取的黄金数

        /// <summary>
        /// 黄金数取法：2026-12-03 在起点 gym-w28-74-plain-comments@6cdc8bc 的代码上实测，"R" 格式。
        /// G1：2022 年跌段、观测 long、旋钮 0.3/0.5/0.7、24 根、带宽 0.05、费率 0.001、评估开局、回撤系数 0.5，档位按 <see cref="Rotating"/>。
        /// G2：训练段、同样的旋钮、一局 2160 根、回撤系数 0.5、训练开局种子 3 和 4，档位按 (k / 2) % 3。
        /// 原始输出在 W28 76C 报告。
        /// </summary>
        const string GoldenBearRewardSum = "-67.132954414109491";
        const string GoldenBearEquity = "6216.9431655394019";
        const int GoldenBearTrades = 123;
        static readonly (int seed, int start, long units, string rewardSum, string equity, int trades)[] GoldenTraining =
        {
            (3, 7559, 49221, "-14.872859475728031", "9555.9944236828014", 44),
            (4, 45467, 15542, "-3.4672699886736345", "10759.847867095297", 44),
        };

        // 开关关着（不传和明说关都试），旋钮模式、回撤系数 0.5 走 2022 年跌段。
        // 期望得分之和、最终总资产、成交笔数和起点的黄金数逐位相同。
        [Test]
        public void SwitchOff_DialModeWithHalfDrawdown_MatchesTheGoldenNumbersOfTheStartCommit()
        {
            foreach (bool passOff in new[] { false, true })
            {
                TradingEnv env = BearDialEnv();
                if (passOff) env.ResetForEvaluation(0, Fee, 0, 0.5, opponentReward: false);
                else env.ResetForEvaluation(0, Fee, 0, 0.5);
                int d = 0;
                while (!env.Done) env.StepDial(Rotating(d++));
                Assert.IsNull(env.Opponent);
                Assert.IsTrue(TestData.SameBits(Golden(GoldenBearRewardSum), env.RewardSum), env.RewardSum.ToString("R"));
                Assert.IsTrue(TestData.SameBits(Golden(GoldenBearEquity), env.EquityCurve[env.EquityCurve.Count - 1]));
                Assert.AreEqual(GoldenBearTrades, env.Trades.Count);
            }
        }

        // 开关关着，训练开局种子 3、4，回撤系数 0.5。
        // 期望起点、开局带币、得分之和、最终总资产、成交笔数和黄金数逐位相同。
        [Test]
        public void SwitchOff_TrainingStarts_MatchTheGoldenNumbersOfTheStartCommit()
        {
            foreach (var g in GoldenTraining)
            {
                TradingEnv env = TrainDialEnv();
                env.ResetForTraining(g.seed, Fee, 0, 0.5);
                Assert.AreEqual(g.start, env.StartIndex, $"seed {g.seed}");
                Assert.AreEqual(g.units, env.Account.CoinUnits, $"seed {g.seed}");
                int k = 0;
                while (!env.Done) env.StepDial((k++ / 2) % 3);
                Assert.IsTrue(TestData.SameBits(Golden(g.rewardSum), env.RewardSum), $"seed {g.seed}: {env.RewardSum:R}");
                Assert.IsTrue(TestData.SameBits(Golden(g.equity), env.EquityCurve[env.EquityCurve.Count - 1]), $"seed {g.seed}");
                Assert.AreEqual(g.trades, env.Trades.Count, $"seed {g.seed}");
            }
        }

        // ---- 开着加回撤系数 0.5

        // 开关开着、回撤系数 0.5：一局罚分之和 = 0.5 × 100 × 模型自己的最深回撤；模型永远选 50% 时每小时得分 = −这一小时的罚分。
        [Test]
        public void SwitchOn_WithHalfDrawdown_PenalisesTheModelsOwnDrawdownOnly()
        {
            TradingEnv rotating = BearDialEnv();
            rotating.ResetForEvaluation(0, Fee, 0, 0.5, opponentReward: true);
            int d = 0;
            while (!rotating.Done) rotating.StepDial(Rotating(d++));
            Assert.AreEqual(Metrics.MaxDrawdown(rotating.EquityCurve), rotating.EpisodeMaxDrawdown, 1e-12);
            Assert.AreEqual(0.5 * 100 * rotating.EpisodeMaxDrawdown, rotating.DrawdownPenaltySum, 1e-9);

            TradingEnv fifty = BearDialEnv(hours: 1);
            fifty.ResetForEvaluation(0, Fee, 0, 0.5, opponentReward: true);
            int hours = 0;
            while (!fifty.Done)
            {
                double before = fifty.DrawdownPenaltySum;
                DialStepResult r = fifty.StepDial(1);
                hours++;
                Assert.AreEqual(-(fifty.DrawdownPenaltySum - before), r.Reward, 1e-12, $"hour {hours}");
            }
            Assert.Greater(fifty.DrawdownPenaltySum, 0, "premise: always 50% has a drawdown in 2022");
            Assert.AreEqual(-fifty.DrawdownPenaltySum, fifty.RewardSum, 1e-9);
            Assert.AreEqual(0.5 * 100 * fifty.EpisodeMaxDrawdown, fifty.DrawdownPenaltySum, 1e-9);
        }

        // ---- 一局没有小时被截时，得分之和就是两边对数收益之差

        // 回撤系数 0、档位轮流换、一局里没有小时被截：RewardSum = 100 ×（ln 模型期末 ÷ 期初 − ln 对手期末 ÷ 期初）。
        // 用验证段 2024-09～2025-08：2022 年跌段有 3 个小时被截，不满足前提，所以换了这一段。
        [Test]
        public void NoHourClipped_TheEpisodeSumIsTheDifferenceOfTheLogReturns()
        {
            TradingEnv env = TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt,
                SegmentSpec.Parse("validation", "2024-09-01", "2025-08-31"), observationSet: ObservationSet.Long, dial: Dial());
            env.ResetForEvaluation(0, Fee, 0, 0, opponentReward: true);
            int d = 0;
            while (!env.Done) env.StepDial(Rotating(d++));
            Assert.AreEqual(0, env.ClippedRewards, "premise: no hour was clipped on this segment");
            IReadOnlyList<double> e = env.EquityCurve, o = env.Opponent.EquityCurve;
            double expected = 100 * (Math.Log(e[e.Count - 1] / e[0]) - Math.Log(o[o.Count - 1] / o[0]));
            Assert.AreEqual(expected, env.RewardSum, 1e-9);
            Assert.AreNotEqual(0.0, env.RewardSum, "premise: the model and the opponent ended apart");
        }

        // ---- 报错

        // 下单模式下开着：三种开局都抛异常，写明只有旋钮模式能用。
        [Test]
        public void SwitchOn_InOrdersMode_IsRefused()
        {
            TradingEnv env = TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear, observationSet: ObservationSet.Long);
            var errors = new List<Exception>
            {
                Assert.Throws<InvalidOperationException>(() => env.ResetForEvaluation(0, Fee, 0, 0, opponentReward: true)),
                Assert.Throws<InvalidOperationException>(() => env.Reset(Fee, env.FirstDecisionIndex, 0, 0, opponentReward: true)),
                Assert.Throws<InvalidOperationException>(() => TestData.TrainEnv().ResetForTraining(1, Fee, 0, 0, opponentReward: true)),
            };
            foreach (Exception e in errors) StringAssert.Contains("dial action mode", e.Message);
        }

        // 风险系数 0.01（第二轮真用过的最小非零值）时开着：抛异常；风险系数 0 时不抛。
        [Test]
        public void SwitchOn_WithARiskCoefficient_IsRefused()
        {
            TradingEnv env = BearDialEnv();
            var e = Assert.Throws<ArgumentOutOfRangeException>(() => env.ResetForEvaluation(0, Fee, 0.01, 0, opponentReward: true));
            StringAssert.Contains("opponent reward", e.Message);
            Assert.Throws<ArgumentOutOfRangeException>(() => TrainDialEnv().ResetForTraining(1, Fee, 0.01, 0, opponentReward: true));
            Assert.Throws<ArgumentOutOfRangeException>(() => env.Reset(Fee, env.FirstDecisionIndex, 0.01, 0, opponentReward: true));
            Assert.DoesNotThrow(() => env.ResetForEvaluation(0, Fee, 0, 0.5, opponentReward: true));
            Assert.IsNotNull(env.Opponent);
        }
    }
}
