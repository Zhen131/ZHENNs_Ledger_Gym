using System;
using Gym.Core.Accounting;
using Gym.Core.Env;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Env
{
    /// <summary>第四轮的两档观测（W26 91B 第 1 节、第 6 步）：long-dd 的 41、42 号，long-chain 的 43、44 号和「晚两天」。</summary>
    public class RoundFourObservationTests
    {
        static readonly SymbolRules Btc = SymbolRules.BtcUsdt;
        static readonly SymbolRules WholeUnits = new SymbolRules("TEST", 0, 1m);

        // ---- 观测集的名字、编号、大小、历史长度

        [Test]
        public void TheNewSets_HaveNamesNumbersSizesAndHistory()
        {
            Assert.AreEqual("long-dd", ObservationSet.LongDd.Name());
            Assert.AreEqual("long-chain", ObservationSet.LongChain.Name());
            Assert.AreEqual(3, (int)ObservationSet.LongDd);
            Assert.AreEqual(4, (int)ObservationSet.LongChain);
            Assert.AreEqual(43, ObservationSet.LongDd.Size());
            Assert.AreEqual(45, ObservationSet.LongChain.Size());
            Assert.AreEqual(2160, ObservationSet.LongDd.HistoryLength());
            Assert.AreEqual(2160, ObservationSet.LongChain.HistoryLength());
            Assert.IsTrue(ObservationSets.TryParse("LONG-DD", out ObservationSet set));
            Assert.AreEqual(ObservationSet.LongDd, set);
            Assert.IsTrue(ObservationSets.TryParse("long-chain", out set));
            Assert.AreEqual(ObservationSet.LongChain, set);
            Assert.IsFalse(ObservationSets.TryParse("long_chain", out _));
            Assert.IsTrue(ObservationSets.TryFromParameter(3, out set));
            Assert.AreEqual(ObservationSet.LongDd, set);
            Assert.IsTrue(ObservationSets.TryFromParameter(4.0, out set));
            Assert.AreEqual(ObservationSet.LongChain, set);
            foreach (double bad in new[] { 5, 2.5, -1, 4.0000001 })
                Assert.IsFalse(ObservationSets.TryFromParameter(bad, out _), bad.ToString());
            CollectionAssert.AreEqual(new[]
            {
                ObservationSet.Base, ObservationSet.Long, ObservationSet.LongTa, ObservationSet.LongDd, ObservationSet.LongChain,
            }, ObservationSets.All);
            StringAssert.Contains("3 (long-dd) or 4 (long-chain)", ObservationSets.ParameterValuesText);
        }

        // ---- long-dd

        [Test]
        public void LongDd_KeepsLongsFirstFortyOneNumbers_AndAddsTheTwoDrawdowns()
        {
            CandleSeries s = TestData.RandomWalk(2600, 11, 0.01);
            var account = new Account(Btc, new CostModel(), 10_000);
            var random = new Random(3);
            for (int t = 2160; t < 2600; t += 37)
            {
                var longObs = new float[41];
                var ddObs = new float[43];
                int since = random.Next(0, 1000);
                ObservationBuilder.Write(ObservationSet.Long, s, t, account, since, longObs);
                ObservationBuilder.Write(ObservationSet.LongDd, s, t, account, since, 0.25, 0.4, null, ddObs);
                for (int i = 0; i < 41; i++)
                    Assert.IsTrue(TestData.SameBits(longObs[i], ddObs[i]), $"t {t}, number {i}");
                Assert.AreEqual(0.25f, ddObs[ObservationBuilder.EpisodeDrawdownIndex]);
                Assert.AreEqual(0.4f, ddObs[ObservationBuilder.EpisodeMaxDrawdownIndex]);
            }
            Assert.AreEqual(41, ObservationBuilder.EpisodeDrawdownIndex);
            Assert.AreEqual(42, ObservationBuilder.EpisodeMaxDrawdownIndex);
        }

        [Test]
        public void LongDd_NeedsTheDrawdownOverload_AndDrawdownsInsideZeroToOne()
        {
            CandleSeries s = TestData.RandomWalk(2300, 1, 0.01);
            var account = new Account(Btc, new CostModel(), 10_000);
            Assert.Throws<ArgumentException>(() => ObservationBuilder.Write(ObservationSet.LongDd, s, 2200, account, 0, new float[43]));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ObservationBuilder.Write(ObservationSet.LongDd, s, 2200, account, 0, -0.1, 0, null, new float[43]));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ObservationBuilder.Write(ObservationSet.LongDd, s, 2200, account, 0, 0, double.NaN, null, new float[43]));
        }

        /// <summary>和罚分测试同一串：全仓买 100 个后总资产 10,000 → 9,000 → 9,500 → 8,500 → 11,000 → 9,900。</summary>
        [Test]
        public void LongDd_OnTheEnvironment_FollowsTheEquityCurve_AndTheMaxNeverComesBack()
        {
            double[] tail = { 100, 90, 95, 85, 110, 99, 100 };
            const int start = 2200;
            CandleSeries s = TestData.Synthetic(start + 8, i => i <= start ? 100 : tail[i - start - 1]);
            var env = new TradingEnv(s, WholeUnits, 0, start + 7, episodeLength: 0, observationSet: ObservationSet.LongDd);
            env.Reset(new CostModel(0, 0, 0), start, 0, 1); // 不收手续费，总资产才是整数
            var obs = new float[43];
            env.WriteObservation(obs);
            Assert.AreEqual(0f, obs[41]);
            Assert.AreEqual(0f, obs[42]);
            env.Step(TradeAction.Buy, ActionCodec.FromFraction(1));
            double[] now = { 0.10, 0.05, 0.15, 0, 0.10 };
            double[] max = { 0.10, 0.10, 0.15, 0.15, 0.15 };
            for (int i = 0; i < 5; i++)
            {
                env.Step(TradeAction.Hold, 0f);
                env.WriteObservation(obs);
                Assert.AreEqual((float)now[i], obs[41], 1e-6, $"41 after hour {i + 2}");
                Assert.AreEqual((float)max[i], obs[42], 1e-6, $"42 after hour {i + 2}");
            }
            Assert.AreEqual(0f, (float)now[3], "a new high puts 41 back to 0");
        }

        // ---- long-chain：数字例子

        [Test]
        public void NetFlow_SevenDaysOfElevenHundredInAndOneThousandOutOnAMillion_IsSevenTenThousandths()
        {
            var day = new DateTime(2024, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            OnChainDaily data = FakeOnChain.Data(edit: (d, cells) =>
                d >= day.AddDays(-8) && d <= day.AddDays(-2) ? new[] { "2", "1100", "1000", "1000000" } : cells);
            Assert.AreEqual(0.0007, data.NetFlowShare(day), 1e-15);
            Assert.AreEqual(2.0, data.Mvrv(day));

            CandleSeries s = TestData.RandomWalk(2400, 5, 0.01); // 2024-01-01 起，第 2184 根是 2024-04-01 00:00
            Assert.AreEqual(day, OnChainDaily.DecisionDay(s, 2184));
            var obs = new float[45];
            ObservationBuilder.Write(ObservationSet.LongChain, s, 2184, new Account(Btc, new CostModel(), 10_000), 0, 0, 0, data, obs);
            Assert.AreEqual((float)Math.Tanh(0.0007 / ObservationBuilder.NetFlowScale), obs[43], 1e-6);
            Assert.AreEqual(0.6f, obs[44], 1e-6, "tanh(ln 2) = 3/5");
        }

        [Test]
        public void LongChain_KeepsLongDdsFirstFortyThreeNumbers()
        {
            CandleSeries s = TestData.RandomWalk(2600, 13, 0.01);
            OnChainDaily data = FakeOnChain.Data();
            var account = new Account(Btc, new CostModel(), 10_000);
            for (int t = 2160; t < 2600; t += 41)
            {
                var dd = new float[43];
                var chain = new float[45];
                ObservationBuilder.Write(ObservationSet.LongDd, s, t, account, 5, 0.3, 0.5, null, dd);
                ObservationBuilder.Write(ObservationSet.LongChain, s, t, account, 5, 0.3, 0.5, data, chain);
                for (int i = 0; i < 43; i++)
                    Assert.IsTrue(TestData.SameBits(dd[i], chain[i]), $"t {t}, number {i}");
                Assert.That(chain[43], Is.InRange(-1f, 1f));
                Assert.That(chain[44], Is.InRange(-1f, 1f));
            }
        }

        // ---- 晚两天锁死

        /// <summary>随机游走从 2024-01-01 00:00 起：第 2184 根 2024-04-01 00:00 开盘，D = 2024-04-01。</summary>
        static float[] ChainAt(int t, OnChainDaily data)
        {
            CandleSeries s = TestData.RandomWalk(2400, 5, 0.01);
            var obs = new float[45];
            ObservationBuilder.Write(ObservationSet.LongChain, s, t, new Account(Btc, new CostModel(), 10_000), 0, 0, 0, data, obs);
            return obs;
        }

        static readonly DateTime D = new DateTime(2024, 4, 1, 0, 0, 0, DateTimeKind.Utc);

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(30)]
        [TestCase(-9)]
        public void ChangingADayTheDecisionMayNotUse_LeavesTheObservationAlone(int offset)
        {
            float[] plain = ChainAt(2184, FakeOnChain.Data());
            float[] changed = ChainAt(2184, FakeOnChain.Data(edit: FakeOnChain.SetDay(D.AddDays(offset), "9", "99999", "1", "100")));
            CollectionAssert.AreEqual(plain, changed, $"D{offset:+0;-0;+0}");
        }

        [Test]
        public void ChangingDayDMinusTwo_ChangesBothNumbers_AndDayDMinusEight_ChangesTheNetFlow()
        {
            float[] plain = ChainAt(2184, FakeOnChain.Data());
            float[] twoBack = ChainAt(2184, FakeOnChain.Data(edit: FakeOnChain.SetDay(D.AddDays(-2), "3", "5000", "1000", "15000000")));
            Assert.AreNotEqual(plain[43], twoBack[43], "D-2 is in the seven days");
            Assert.AreNotEqual(plain[44], twoBack[44], "MVRV is D-2's");
            float[] eightBack = ChainAt(2184, FakeOnChain.Data(edit: FakeOnChain.SetCell(D.AddDays(-8), 1, "5000")));
            Assert.AreNotEqual(plain[43], eightBack[43], "D-8 is the oldest of the seven days");
            Assert.AreEqual(plain[44], eightBack[44]);
            for (int i = 0; i < 43; i++) Assert.AreEqual(plain[i], twoBack[i]);
        }

        [Test]
        public void TheDecisionDay_IsTheOpeningDate_So23hAnd00hOfOneDayShareTheData()
        {
            CandleSeries s = TestData.RandomWalk(2400, 5, 0.01);
            Assert.AreEqual(new DateTime(2024, 3, 31, 23, 0, 0, DateTimeKind.Utc), s.OpenTimeUtc(2183));
            Assert.AreEqual(new DateTime(2024, 3, 31, 0, 0, 0, DateTimeKind.Utc), s.OpenTimeUtc(2160));
            Assert.AreEqual(OnChainDaily.DecisionDay(s, 2160), OnChainDaily.DecisionDay(s, 2183));
            Assert.AreEqual(D, OnChainDaily.DecisionDay(s, 2184), "the 23:00 candle closes on 04-01, but its day is 03-31");
            OnChainDaily data = FakeOnChain.Data();
            float[] at00 = ChainAt(2160, data), at23 = ChainAt(2183, data), next = ChainAt(2184, data);
            Assert.AreEqual(at00[43], at23[43]);
            Assert.AreEqual(at00[44], at23[44]);
            Assert.AreNotEqual(at23[44], next[44], "the next day reads a different D-2");
        }

        // ---- 缺数据：一律报错，不填 0

        [Test]
        public void AMissingDay_AnEmptyCell_OrNoSupply_IsAnErrorThatSaysWhat()
        {
            DateTime missingDay = D.AddDays(-5);
            var noRow = FakeOnChain.Data(edit: (d, cells) => d == missingDay ? null : cells);
            var ex = Assert.Throws<InvalidOperationException>(() => ChainAt(2184, noRow));
            StringAssert.Contains("no row for 2024-03-27", ex.Message);

            var empty = FakeOnChain.Data(edit: FakeOnChain.SetCell(D.AddDays(-2), 2, ""));
            ex = Assert.Throws<InvalidOperationException>(() => ChainAt(2184, empty));
            StringAssert.Contains("FlowOutExNtv on 2024-03-30 is empty or not a number", ex.Message);

            var noSupply = FakeOnChain.Data(edit: FakeOnChain.SetCell(D.AddDays(-3), 3, "0"));
            ex = Assert.Throws<InvalidOperationException>(() => ChainAt(2184, noSupply));
            StringAssert.Contains("SplyCur on 2024-03-29 is empty or not a number > 0", ex.Message);

            var text = FakeOnChain.Data(edit: FakeOnChain.SetCell(D.AddDays(-4), 0, "abc"));
            ex = Assert.Throws<InvalidOperationException>(() => ChainAt(2184, text));
            StringAssert.Contains("CapMVRVCur on 2024-03-28", ex.Message);
        }

        [Test]
        public void LongChain_WithoutData_OrWithAGapInTheSegment_CannotBuildAnEnvironment()
        {
            CandleSeries s = TestData.RandomWalk(2400, 5, 0.01);
            var none = Assert.Throws<ArgumentException>(() =>
                new TradingEnv(s, Btc, 0, 2399, episodeLength: 0, observationSet: ObservationSet.LongChain));
            StringAssert.Contains("needs on-chain data", none.Message);
            var gap = FakeOnChain.Data(edit: (d, cells) => d == new DateTime(2024, 4, 3) ? null : cells);
            var e = Assert.Throws<ArgumentException>(() =>
                new TradingEnv(s, Btc, 0, 2399, episodeLength: 0, observationSet: ObservationSet.LongChain, onChain: gap));
            StringAssert.Contains("no row for 2024-04-03", e.Message);
            Assert.DoesNotThrow(() => new TradingEnv(s, Btc, 0, 2399, episodeLength: 0, observationSet: ObservationSet.LongDd));
            Assert.DoesNotThrow(() =>
                new TradingEnv(s, Btc, 0, 2399, episodeLength: 0, observationSet: ObservationSet.LongChain, onChain: FakeOnChain.Data()));
            Assert.Throws<ArgumentException>(() => ObservationBuilder.Write(ObservationSet.LongChain, s, 2200,
                new Account(Btc, new CostModel(), 10_000), 0, 0, 0, null, new float[45]));
        }

        [Test]
        public void TheCsv_RefusesAWrongHeader_ADuplicateDay_OrABadDate()
        {
            Assert.Throws<FormatException>(() => OnChainDaily.Parse("date,a,b,c,d\n2024-01-01,1,1,1,1\n", "x"));
            Assert.Throws<FormatException>(() => OnChainDaily.Parse(OnChainDaily.Header + "\n2024-01-01,1,1,1,1\n2024-01-01,1,1,1,1\n", "x"));
            Assert.Throws<FormatException>(() => OnChainDaily.Parse(OnChainDaily.Header + "\n01/01/2024,1,1,1,1\n", "x"));
            Assert.Throws<FormatException>(() => OnChainDaily.Parse(OnChainDaily.Header + "\n2024-01-01,1,1,1\n", "x"));
            Assert.AreEqual(2, OnChainDaily.Parse(OnChainDaily.Header + "\r\n2024-01-01,1,1,1,1\r\n2024-01-02,1,,1,1\r\n", "x").Count);
        }
    }
}
