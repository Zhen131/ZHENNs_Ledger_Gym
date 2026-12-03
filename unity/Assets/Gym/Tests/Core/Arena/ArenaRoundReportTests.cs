// 这个文件测观战底座第 68 批新加的几样数。
// 有结算单、开场前预跑的对手、每天谁领先和反超、总分差。
// 它存在是为了防开场和结算页上的数和真走一遍的不一样。
// 比如门槛先跑和后跑不同、年底资产和流水对不上。
// 用手造的 2,000 根小时 K 线（2024-01-01 起），分成三段当三个回合，不用真数据、不用模型。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Arena
{
    public class ArenaRoundReportTests
    {
        static readonly DateTime FirstDay = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>三段日子：熊市 1 月、回暖 2 月、牛市 3 月 1 日到 3 月 22 日（K 线到 3 月 23 日 7 点）。</summary>
        static readonly SegmentSpec[] Segments =
        {
            new SegmentSpec(ArenaRounds.Bear.Name, FirstDay, new DateTime(2024, 1, 31, 0, 0, 0, DateTimeKind.Utc)),
            new SegmentSpec(ArenaRounds.Recovery.Name, new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Utc)),
            new SegmentSpec(ArenaRounds.Bull.Name, new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2024, 3, 22, 0, 0, 0, DateTimeKind.Utc)),
        };

        static readonly CandleSeries Candles = TestData.RandomWalk(2000, 68, 0.02, 20000);

        /// <summary>这个帮手在一段上建旋钮环境，按评估方式开局，费用是观战那一份。</summary>
        static TradingEnv EnvOn(SegmentSpec segment)
        {
            var dial = new DialSettings(Baselines.OpponentLevels, Baselines.OpponentDecisionHours, Baselines.OpponentBand);
            TradingEnv env = TradingEnv.ForSegment(Candles, SymbolRules.BtcUsdt, segment, dial: dial);
            env.ResetForEvaluation(0, ArenaRoundFeed.Cost());
            return env;
        }

        /// <summary>这个帮手让智能体每 2 天换一档走完，交出这一回合的底座。</summary>
        static ArenaRoundFeed Walk(int round, TradingEnv env)
        {
            var feed = new ArenaRoundFeed(ArenaRounds.All[round], Segments[round], env,
                ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0, false));
            var observation = new float[env.ObservationSize];
            while (!env.Done)
            {
                env.WriteObservation(observation);
                feed.RecordDay(observation, env.StepDial(env.Decisions / 2 % 3));
            }
            return feed;
        }

        static bool Same(double a, double b) => TestData.SameBits(a, b);

        // 走完一回合：结算单两边的年底资产、收益、回撤、买卖笔数、手续费就是 Metrics.From 的数；
        // 换档次数是环境数的；多出的钱是两边年底资产相减；对手一次档都没换。
        [Test]
        public void TheReport_TakesEveryNumberFromTheEnvironments()
        {
            for (int r = 0; r < Segments.Length; r++)
            {
                TradingEnv env = EnvOn(Segments[r]);
                ArenaRoundFeed feed = Walk(r, env);
                EpisodeMetrics agent = Metrics.From(env);
                ArenaRoundReport report = feed.Report();
                Assert.IsTrue(Same(agent.FinalEquity, report.Agent.FinalEquity), $"round {r}");
                Assert.IsTrue(Same(agent.TotalReturn, report.Agent.Return));
                Assert.IsTrue(Same(agent.MaxDrawdown, report.Agent.MaxDrawdown));
                Assert.AreEqual(agent.Trades, report.Agent.Trades);
                Assert.IsTrue(Same(agent.FeesPaid, report.Agent.FeesPaid));
                Assert.AreEqual(env.DialChanges, report.Agent.DialChanges);
                Assert.Greater(report.Agent.DialChanges, 3, "the walk shifts every 2 days");
                Assert.IsTrue(Same(feed.OpponentMetrics.FinalEquity, report.Opponent.FinalEquity));
                Assert.AreEqual(feed.OpponentMetrics.Trades, report.Opponent.Trades);
                Assert.AreEqual(0, report.Opponent.DialChanges, "always 50% never shifts");
                Assert.IsTrue(Same(report.Agent.FinalEquity - report.Opponent.FinalEquity, report.EquityLead));
                ArenaRoundScore score = feed.Finish();
                Assert.IsTrue(Same(score.AgentScore, report.Agent.RoundScore));
                Assert.IsTrue(Same(score.OpponentScore, report.Opponent.RoundScore));
                Assert.AreEqual(score.Verdict, report.Score.Verdict);
                Assert.AreEqual(score.Verdict == ArenaVerdict.Fail, report.KnockedOut);
                Assert.AreEqual(ArenaScore.Round4(score.OpponentScore) > ArenaScore.Round4(score.AgentScore), report.OpponentScoredHigher);
            }
        }

        // 离门槛多远：回撤线 0.4132、智能体回撤 0.5007 → −0.0875（深了 8.75 个点）；
        // 收益线 0.3901、智能体收益 0.4282 → +0.0381；回暖回合没有门槛 → 空。
        [Test]
        public void TheMargin_IsMeasuredOnTheGoodSideOfTheLine()
        {
            var bear = new ArenaRoundScore(ArenaRounds.Bear, -0.4644, 0.5007, -0.3825, 0.4132);
            var bull = new ArenaRoundScore(ArenaRounds.Bull, 0.4282, 0.1734, 0.3901, 0.1618);
            var recovery = new ArenaRoundScore(ArenaRounds.Recovery, 1.2375, 0.1793, 1.0339, 0.1610);
            ArenaRoundReport Report(ArenaRoundScore s) =>
                new ArenaRoundReport(s, Side(s.AgentReturn, s.AgentMaxDrawdown, s.AgentScore), Side(s.OpponentReturn, s.OpponentMaxDrawdown, s.OpponentScore));
            Assert.AreEqual(-0.0875, Report(bear).ThresholdMargin.Value, 1e-12);
            Assert.IsTrue(Report(bear).KnockedOut);
            Assert.AreEqual(0.0381, Report(bull).ThresholdMargin.Value, 1e-12);
            Assert.IsFalse(Report(bull).KnockedOut);
            Assert.IsNull(Report(recovery).ThresholdMargin);
            Assert.IsFalse(Report(recovery).KnockedOut);
        }

        // 对手得分更高，要两边先四舍五入到 4 位小数再比。
        // 智能体 −0.9498、对手 −0.9258 → 对手高；2.4700 对 2.47004 → 舍完一样，不算对手高。
        [Test]
        public void TheRivalScoresHigher_OnlyWhenItIsHigherAfterRounding()
        {
            ArenaRoundReport Report(double agentScore, double rivalScore)
            {
                var s = new ArenaRoundScore(ArenaRounds.Recovery, agentScore, 0.5, rivalScore, 0.5);
                return new ArenaRoundReport(s, Side(0, 0, 0), Side(0, 0, 0));
            }
            Assert.IsTrue(Report(-0.9498 * 0.5, -0.9258 * 0.5).OpponentScoredHigher);
            Assert.IsFalse(Report(2.47 * 0.5, 2.47004 * 0.5).OpponentScoredHigher);
        }

        // 开场前预跑：拿熊市回合的环境当样子，先跑回暖和牛市的对手。
        // 收益、最深回撤、门槛、天数，和这两个回合真开局时跑出来的逐位相同。
        // 第一天开盘价、最后一天收盘价也和真走一遍的第一天、最后一天一样。
        [Test]
        public void APreview_EqualsTheRivalOfTheRealRound()
        {
            TradingEnv template = EnvOn(Segments[0]);
            for (int r = 0; r < Segments.Length; r++)
            {
                ArenaRoundFeed preview = ArenaRoundFeed.Preview(ArenaRounds.All[r], Segments[r], template);
                ArenaRoundFeed real = Walk(r, EnvOn(Segments[r]));
                Assert.IsTrue(Same(real.OpponentMetrics.TotalReturn, preview.OpponentMetrics.TotalReturn), $"round {r}");
                Assert.IsTrue(Same(real.OpponentMetrics.MaxDrawdown, preview.OpponentMetrics.MaxDrawdown));
                Assert.AreEqual(real.ThresholdValue.HasValue, preview.ThresholdValue.HasValue);
                if (real.ThresholdValue.HasValue) Assert.IsTrue(Same(real.ThresholdValue.Value, preview.ThresholdValue.Value));
                Assert.AreEqual(real.OpponentDayCount, preview.OpponentDayCount);
                Assert.AreEqual(real.Days[0].Open, preview.FirstOpen);
                Assert.AreEqual(real.Days[real.Days.Count - 1].Close, preview.LastClose);
                Assert.AreEqual(0, preview.Days.Count, "a preview walks only the rival");
            }
        }

        // 每天：多出的钱是两边资产相减；领先和前一天不同的那天才算反超，第一天不算。
        [Test]
        public void EveryDay_TheLeadAndTheOvertakeFollowTheEquities()
        {
            ArenaRoundFeed feed = Walk(0, EnvOn(Segments[0]));
            IReadOnlyList<ArenaDay> days = feed.Days;
            Assert.IsFalse(days[0].Overtook);
            for (int d = 0; d < days.Count; d++)
            {
                Assert.IsTrue(Same(days[d].Agent.Equity - days[d].Opponent.Equity, days[d].AgentLead), $"day {d}");
                Assert.AreEqual(days[d].AgentLead >= 0, days[d].AgentAhead);
                if (d > 0) Assert.AreEqual(days[d].AgentAhead != days[d - 1].AgentAhead, days[d].Overtook, $"day {d}");
            }
        }

        // 三回合的总分差：2.8073 对 2.6351 那一组，多出的就是两个总分相减。
        [Test]
        public void TheTrioLead_IsTheDifferenceOfTheTotals()
        {
            ArenaTrio trio = ArenaTrio.From(new[]
            {
                new ArenaRoundScore(ArenaRounds.Bear, -0.28926221351778003, 0.30456831623884212, -0.38254941994604996, 0.41320517404320689),
                new ArenaRoundScore(ArenaRounds.Recovery, 1.2375011637022193, 0.17929885278826213, 1.0338959762670301, 0.16103751529875635),
                new ArenaRoundScore(ArenaRounds.Bull, 0.42822070602778028, 0.17337841379211227, 0.39013319485813991, 0.16183069052054061),
            });
            Assert.IsTrue(Same(trio.AgentTotal - trio.OpponentTotal, trio.AgentLead));
            Assert.AreEqual(0.1722, trio.AgentLead, 1e-4);
        }

        /// <summary>这个帮手造一边的结果：只填收益、回撤和得分，别的是 0。</summary>
        static ArenaSideResult Side(double totalReturn, double maxDrawdown, double score) =>
            new ArenaSideResult(new EpisodeMetrics(totalReturn, maxDrawdown, 0, 0, 0, 0, 0, 0, 0, 0, 10000, 10000), 0, score);
    }
}
