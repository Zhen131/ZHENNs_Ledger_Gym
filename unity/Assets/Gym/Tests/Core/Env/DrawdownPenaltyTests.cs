using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Env
{
    /// <summary>第四轮的回撤罚分（W26 91B 第 1 节、第 6 步）：纯函数、手编 K 线、真实 BTC 上 λ = 0 逐位不变。</summary>
    public class DrawdownPenaltyTests
    {
        static readonly SymbolRules WholeUnits = new SymbolRules("TEST", 0, 1m);

        // ---- 纯函数

        [Test]
        public void OneHour_LambdaOne_MaxDrawdownTenToTwelvePercent_CostsTwoPoints()
        {
            Assert.AreEqual(2.0, RewardFunction.DrawdownPenalty(0.10, 0.12, 1), 1e-9);
            // 用 EpisodeDrawdown 走出来：最高 10,000、此前最深 10%（9,000），这一小时跌到 8,800（离最高 12%）
            var dd = new EpisodeDrawdown();
            dd.Reset(10_000);
            dd.Update(9_000);
            double before = dd.Max;
            dd.Update(8_800);
            Assert.AreEqual(0.10, before, 1e-15);
            Assert.AreEqual(0.12, dd.Current, 1e-15);
            Assert.AreEqual(2.0, RewardFunction.DrawdownPenalty(before, dd.Max, 1), 1e-9);
        }

        [Test]
        public void TheExampleSeries_HalfLambda_CostsFiveZeroTwoAndAHalfZeroZero()
        {
            var dd = new EpisodeDrawdown();
            dd.Reset(10_000);
            double[] equity = { 9_000, 9_500, 8_500, 11_000, 9_900 };
            double[] expected = { 5, 0, 2.5, 0, 0 };
            double[] expectedNow = { 0.10, 0.05, 0.15, 0, 0.10 };
            double sum = 0;
            for (int i = 0; i < equity.Length; i++)
            {
                double before = dd.Max;
                dd.Update(equity[i]);
                double penalty = RewardFunction.DrawdownPenalty(before, dd.Max, 0.5);
                Assert.AreEqual(expected[i], penalty, 1e-9, $"hour {i + 1}");
                Assert.AreEqual(expectedNow[i], dd.Current, 1e-12, $"current drawdown after hour {i + 1}");
                sum += penalty;
            }
            Assert.AreEqual(7.5, sum, 1e-9);
            Assert.AreEqual(0.15, dd.Max, 1e-12);
            Assert.AreEqual(0.5 * 100 * dd.Max, sum, 1e-9);
        }

        [Test]
        public void ZeroOrNegativeEquity_IsAFullDrawdown()
        {
            Assert.AreEqual(1.0, EpisodeDrawdown.Of(10_000, 0));
            Assert.AreEqual(1.0, EpisodeDrawdown.Of(10_000, -5));
            Assert.AreEqual(0.0, EpisodeDrawdown.Of(10_000, 12_000));
        }

        [TestCase(-0.1)]
        [TestCase(5.0001)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void ACoefficientOutsideZeroToFive_IsRefusedEverywhere(double bad)
        {
            Assert.IsFalse(RewardFunction.IsValidDrawdownPenalty(bad));
            var e = Assert.Throws<ArgumentOutOfRangeException>(() => RewardFunction.CheckDrawdownPenalty(bad));
            StringAssert.Contains("[0, 5]", e.Message);
            Assert.Throws<ArgumentOutOfRangeException>(() => RewardFunction.DrawdownPenalty(0, 0.1, bad));
            TradingEnv env = TestData.TrainEnv();
            Assert.Throws<ArgumentOutOfRangeException>(() => env.ResetForTraining(1, new CostModel(), 0, bad));
            Assert.Throws<ArgumentOutOfRangeException>(() => env.ResetForEvaluation(1, new CostModel(), 0, bad));
            Assert.Throws<ArgumentOutOfRangeException>(() => env.Reset(new CostModel(), env.FirstDecisionIndex, 0, bad));
        }

        [TestCase(0.0)]
        [TestCase(5.0)]
        [TestCase(0.5)]
        public void ZeroAndFiveAndValuesBetween_AreAccepted(double good)
        {
            Assert.IsTrue(RewardFunction.IsValidDrawdownPenalty(good));
            TradingEnv env = TestData.TrainEnv();
            Assert.DoesNotThrow(() => env.ResetForTraining(1, new CostModel(), 0, good));
            Assert.AreEqual(good, env.DrawdownPenalty);
        }

        // ---- 手编 K 线：全仓买入后总资产 = 100 × 收盘价

        /// <summary>
        /// 32 根 100 的历史，第 33 根开盘 100（买入成交）收盘 100，之后收盘 90、95、85、110、99，再一根 100。
        /// 从第 32 根全现金开局，第一步全仓买 100 个，总资产依次 10,000、9,000、9,500、8,500、11,000、9,900。
        /// </summary>
        static TradingEnv ExampleEnv(double lambda)
        {
            double[] tail = { 100, 90, 95, 85, 110, 99, 100 };
            CandleSeries s = TestData.Synthetic(40, i => i <= 32 ? 100 : tail[i - 33]);
            var env = new TradingEnv(s, WholeUnits, 0, 39, episodeLength: 0);
            env.Reset(new CostModel(0, 0, 0), 32, 0, lambda); // 不收手续费，总资产才是整数
            return env;
        }

        [Test]
        public void TheExampleSeries_WalkedOnTheEnvironment_PenalisesEachHourAndSumsToLambdaTimesMaxDrawdown()
        {
            TradingEnv env = ExampleEnv(0.5);
            var rewards = new List<double>();
            rewards.Add(env.Step(TradeAction.Buy, ActionCodec.FromFraction(1)).Reward);
            Assert.AreEqual(100, env.Account.CoinUnits, "premise: all in, 100 whole units");
            for (int i = 0; i < 5; i++) rewards.Add(env.Step(TradeAction.Hold, 0f).Reward);
            CollectionAssert.AreEqual(new double[] { 10_000, 10_000, 9_000, 9_500, 8_500, 11_000, 9_900 }, env.EquityCurve);

            double[] penalties = { 0, 5, 0, 2.5, 0, 0 };
            for (int i = 0; i < rewards.Count; i++)
            {
                double raw = RewardFunction.Compute(env.EquityCurve[i], env.EquityCurve[i + 1], 0, out _);
                Assert.AreEqual(raw - penalties[i], rewards[i], 1e-9, $"hour {i}");
            }
            Assert.AreEqual(7.5, env.DrawdownPenaltySum, 1e-9);
            Assert.AreEqual(0.15, env.EpisodeMaxDrawdown, 1e-12);
            Assert.AreEqual(0.10, env.EpisodeDrawdownNow, 1e-12);
            Assert.AreEqual(Metrics.MaxDrawdown(env.EquityCurve), env.EpisodeMaxDrawdown, 1e-12);
            Assert.AreEqual(0.5 * 100 * env.EpisodeMaxDrawdown, env.DrawdownPenaltySum, 1e-9);
        }

        [Test]
        public void ThePenalty_DoesNotCountAsAClippedReward()
        {
            TradingEnv a = ExampleEnv(0), b = ExampleEnv(5);
            foreach (TradingEnv env in new[] { a, b })
            {
                env.Step(TradeAction.Buy, ActionCodec.FromFraction(1));
                for (int i = 0; i < 5; i++) env.Step(TradeAction.Hold, 0f);
            }
            // 10% 的跌幅原得分是 100 × ln(0.9) ≈ −10.5，会被截；回撤罚分不再多算一次
            Assert.AreEqual(a.ClippedRewards, b.ClippedRewards);
            Assert.Greater(b.DrawdownPenaltySum, 0);
            Assert.AreEqual(0, a.DrawdownPenaltySum);
        }

        [Test]
        public void ANewEpisode_StartsTheDrawdownAgain()
        {
            TradingEnv env = ExampleEnv(1);
            env.Step(TradeAction.Buy, ActionCodec.FromFraction(1));
            env.Step(TradeAction.Hold, 0f);
            Assert.Greater(env.EpisodeMaxDrawdown, 0);
            env.Reset(new CostModel(0, 0, 0), 32, 0, 1);
            Assert.AreEqual(0, env.EpisodeMaxDrawdown);
            Assert.AreEqual(0, env.EpisodeDrawdownNow);
            Assert.AreEqual(0, env.DrawdownPenaltySum);
        }

        [Test]
        public void APositiveLambda_DoesNotChangeTheTrainingStartOrTheStartingCoin()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                TradingEnv zero = TestData.TrainEnv(), two = TestData.TrainEnv();
                zero.ResetForTraining(seed, new CostModel(0.001, 0, 0));
                two.ResetForTraining(seed, new CostModel(0.001, 0, 0), 0, 2);
                Assert.AreEqual(zero.StartIndex, two.StartIndex, $"seed {seed}");
                Assert.AreEqual(zero.StartedWithCoin, two.StartedWithCoin, $"seed {seed}");
                Assert.AreEqual(zero.Account.CoinUnits, two.Account.CoinUnits, $"seed {seed}");
                Assert.IsTrue(TestData.SameBits(zero.Account.Cash, two.Account.Cash), $"seed {seed}");
            }
        }

        // ---- 真实 BTC：λ = 0 和 main@3d1d72c 上取的黄金数逐位相同

        /// <summary>
        /// 黄金数取法：在 main@3d1d72c 的代码上，validation-bear（2022-01-01～2022-12-31）、观测集 long、费率 0.001、评估开局，
        /// 下单模式按 <see cref="OrdersAction"/> 走完，旋钮模式（0.3/0.5/0.7、24 小时、带宽 0.05）按 <see cref="DialLevel"/> 走完，
        /// 用 "R" 格式记下 RewardSum、最终总资产、成交笔数（2026-11-26 实测，原始输出见 W26 91C 报告）。
        /// </summary>
        const string GoldenOrdersRewardSum = "-92.274180513133842";
        const string GoldenOrdersEquity = "3231.7011140274963";
        const int GoldenOrdersTrades = 1935;
        const string GoldenDialRewardSum = "-46.948662731688565";
        const string GoldenDialEquity = "6216.9431655394019";
        const int GoldenDialTrades = 123;

        static readonly SegmentSpec Bear = SegmentSpec.Parse("validation-bear", "2022-01-01", "2022-12-31");
        static readonly CostModel Fee = new CostModel(0.001, 0, 0);

        /// <summary>第 k 步：k 是 7 的倍数买一半，否则是 11 的倍数卖三成，否则不动；被挡住的改成不动。</summary>
        static (TradeAction, float) OrdersAction(TradingEnv env, int k)
        {
            TradeAction a = k % 7 == 0 ? TradeAction.Buy : k % 11 == 0 ? TradeAction.Sell : TradeAction.Hold;
            float c = a == TradeAction.Buy ? ActionCodec.FromFraction(0.5) : a == TradeAction.Sell ? ActionCodec.FromFraction(0.3) : 0f;
            if ((a == TradeAction.Buy && !env.BuyEnabled) || (a == TradeAction.Sell && !env.SellEnabled)) return (TradeAction.Hold, 0f);
            return (a, c);
        }

        /// <summary>第 d 次决策选的档：每三次换一档，0、1、2 轮流。</summary>
        static int DialLevel(int d) => (d / 3) % 3;

        static double Golden(string text) => double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        [Test]
        public void LambdaZero_OrdersMode_MatchesTheGoldenNumbersFromMain_HourByHour()
        {
            TradingEnv env = TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear, observationSet: ObservationSet.Long);
            env.ResetForEvaluation(0, Fee);
            int k = 0;
            while (!env.Done)
            {
                (TradeAction a, float c) = OrdersAction(env, k++);
                double before = env.CurrentEquity;
                StepResult r = env.Step(a, c);
                double expected = RewardFunction.Compute(before, env.CurrentEquity, 0, out _);
                Assert.IsTrue(TestData.SameBits(expected, r.Reward), $"hour {k}: {r.Reward:R} vs {expected:R}");
            }
            Assert.IsTrue(TestData.SameBits(Golden(GoldenOrdersRewardSum), env.RewardSum), env.RewardSum.ToString("R"));
            Assert.IsTrue(TestData.SameBits(Golden(GoldenOrdersEquity), env.EquityCurve[env.EquityCurve.Count - 1]));
            Assert.AreEqual(GoldenOrdersTrades, env.Trades.Count);
            Assert.AreEqual(0, env.DrawdownPenaltySum);
            Assert.AreEqual(Metrics.MaxDrawdown(env.EquityCurve), env.EpisodeMaxDrawdown, 1e-12);
        }

        [Test]
        public void LambdaZero_DialMode_MatchesTheGoldenNumbersFromMain_DecisionByDecision()
        {
            TradingEnv env = TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear, observationSet: ObservationSet.Long,
                dial: new DialSettings(new[] { 0.3, 0.5, 0.7 }, 24, 0.05));
            env.ResetForEvaluation(0, Fee);
            int d = 0;
            while (!env.Done)
            {
                int from = env.EquityCurve.Count - 1;
                DialStepResult r = env.StepDial(DialLevel(d++));
                double expected = 0;
                for (int i = from + 1; i < env.EquityCurve.Count; i++)
                    expected += RewardFunction.Compute(env.EquityCurve[i - 1], env.EquityCurve[i], 0, out _);
                Assert.IsTrue(TestData.SameBits(expected, r.Reward), $"decision {d}: {r.Reward:R} vs {expected:R}");
            }
            Assert.IsTrue(TestData.SameBits(Golden(GoldenDialRewardSum), env.RewardSum), env.RewardSum.ToString("R"));
            Assert.IsTrue(TestData.SameBits(Golden(GoldenDialEquity), env.EquityCurve[env.EquityCurve.Count - 1]));
            Assert.AreEqual(GoldenDialTrades, env.Trades.Count);
            Assert.AreEqual(365, d);
        }

        [TestCase(0.5)]
        [TestCase(2.0)]
        public void APositiveLambda_OnRealBtc_SumsToLambdaTimesTheFinalMaxDrawdown(double lambda)
        {
            TradingEnv zero = TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear, observationSet: ObservationSet.Long);
            TradingEnv some = TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear, observationSet: ObservationSet.Long);
            zero.ResetForEvaluation(0, Fee);
            some.ResetForEvaluation(0, Fee, 0, lambda);
            int k = 0;
            while (!some.Done)
            {
                (TradeAction a, float c) = OrdersAction(some, k);
                zero.Step(a, c);
                some.Step(a, c);
                k++;
            }
            CollectionAssert.AreEqual(zero.EquityCurve, some.EquityCurve, "the penalty does not touch the money");
            Assert.AreEqual(zero.ClippedRewards, some.ClippedRewards, "the penalty does not count as clipped");
            Assert.AreEqual(Metrics.MaxDrawdown(some.EquityCurve), some.EpisodeMaxDrawdown, 1e-12);
            Assert.AreEqual(lambda * 100 * some.EpisodeMaxDrawdown, some.DrawdownPenaltySum, 1e-9);
            Assert.AreEqual(zero.RewardSum - some.DrawdownPenaltySum, some.RewardSum, 1e-9);
        }
    }
}
