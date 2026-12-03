// 这个文件测观战底座按天切数据：用手造的小时 K 线和旋钮环境，不用真数据、不用模型。
// 它存在是为了防按天切错（天数、根数、开高低收、手续费、换档对不上）、对手另走了一条路、
// 训练设置改了动作而不只是得分读数，以及该拒绝开工时悄悄开了工。

using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Arena
{
    public class ArenaRoundFeedTests
    {
        /// <summary>手造的 K 线：随机游走 1,000 根，评估从 32 起走到 999，共 967 根 = 40 天 × 24 + 7。</summary>
        static CandleSeries Series() => TestData.RandomWalk(1000, 66, 0.02, 20000);

        static DialSettings OpponentDial(int hours = 24) =>
            new DialSettings(Baselines.OpponentLevels, hours, Baselines.OpponentBand);

        /// <summary>这个帮手建一个旋钮环境并按评估方式开局，费用是观战那一份。</summary>
        static TradingEnv Env(double risk = 0, double drawdown = 0, bool opponent = false, DialSettings dial = null,
            CostModel cost = null)
        {
            var env = new TradingEnv(Series(), SymbolRules.BtcUsdt, 0, 999, dial: dial ?? OpponentDial());
            env.ResetForEvaluation(0, cost ?? ArenaRoundFeed.Cost(), risk, drawdown, opponent);
            return env;
        }

        static ModelTrainingSettings Known(double risk = 0, double drawdown = 0, bool opponent = false) =>
            ModelTrainingSettings.FromConfig("hand-made config-used.yaml", risk, drawdown, opponent);

        /// <summary>第 n 次决策选的档：每 3 次换一档，0、1、2 轮着来。</summary>
        static int Schedule(int decision) => decision / 3 % 3;

        /// <summary>这个帮手让智能体照 <see cref="Schedule"/> 走完，每天交给底座；返回每一步的结果。</summary>
        static List<DialStepResult> Walk(TradingEnv env, ArenaRoundFeed feed)
        {
            var steps = new List<DialStepResult>();
            var observation = new float[env.ObservationSize];
            while (!env.Done)
            {
                env.WriteObservation(observation);
                DialStepResult step = env.StepDial(Schedule(env.Decisions));
                steps.Add(step);
                feed.RecordDay(observation, step);
            }
            return steps;
        }

        static bool Same(double a, double b) => TestData.SameBits(a, b);

        // 对手：底座跑出来的收益、最深回撤和直接调 Baselines.RunConstantMix50 逐位相同；
        // 每天的对手资产连起来，就是对手小时曲线在每天收盘处的取值。
        [Test]
        public void TheOpponent_IsBaselinesConstantMix50_AndItsDaysSampleItsHourlyCurve()
        {
            TradingEnv env = Env();
            var feed = new ArenaRoundFeed(ArenaRounds.Bear, env, Known());
            EpisodeMetrics direct = Baselines.RunConstantMix50(Env(), ArenaRoundFeed.Cost(), out TradingEnv directEnv);
            Assert.IsTrue(Same(direct.TotalReturn, feed.OpponentMetrics.TotalReturn));
            Assert.IsTrue(Same(direct.MaxDrawdown, feed.OpponentMetrics.MaxDrawdown));
            Assert.IsTrue(Same(direct.FeesPaid, feed.OpponentMetrics.FeesPaid));
            Assert.AreEqual(direct.Trades, feed.OpponentMetrics.Trades);

            Walk(env, feed);
            int hour = 0;
            foreach (ArenaDay day in feed.Days)
            {
                hour += day.Candles;
                Assert.IsTrue(Same(directEnv.EquityCurve[hour], day.Opponent.Equity), $"day {day.Number}");
            }
            Assert.AreEqual(directEnv.EquityCurve.Count - 1, hour);
        }

        // 按天切：天数 = 决策次数，根数之和 = 步数，开高低收和日期对得上手算；
        // 手续费之和 = 账户手续费，换档之和 = DialChanges，最后一天的收益和最深回撤和 Metrics 逐位相同。
        [Test]
        public void TheDays_AddUpToTheEpisode_AndTheLastDayIsTheEvaluationResult()
        {
            TradingEnv env = Env();
            var feed = new ArenaRoundFeed(ArenaRounds.Bull, env, Known());
            Walk(env, feed);
            IReadOnlyList<ArenaDay> days = feed.Days;
            Assert.AreEqual(env.Decisions, days.Count);
            Assert.AreEqual(41, days.Count, "40 whole days and one of 7 candles");
            Assert.AreEqual(7, days[days.Count - 1].Candles);

            int candles = 0, changes = 0;
            double agentFees = 0, opponentFees = 0;
            foreach (ArenaDay day in days)
            {
                candles += day.Candles;
                if (day.Changed) changes++;
                foreach (TradeRecord t in day.Agent.Trades) agentFees += t.Fee;
                foreach (TradeRecord t in day.Opponent.Trades) opponentFees += t.Fee;
            }
            Assert.AreEqual(env.StepCount, candles);
            Assert.AreEqual(env.DialChanges, changes);
            Assert.IsTrue(Same(env.Account.FeesPaid, agentFees), "the agent's fees, added in the same order");
            Assert.IsTrue(Same(feed.OpponentMetrics.FeesPaid, opponentFees), "the opponent's fees");

            // 第一天：决策在第 32 根收盘，走 33～56 号这 24 根
            CandleSeries s = env.Series;
            ArenaDay first = days[0];
            Assert.AreEqual(33, first.FirstCandle);
            Assert.AreEqual(56, first.LastCandle);
            Assert.AreEqual(s.OpenTimeUtc(33).Date, first.Date);
            Assert.AreEqual(s[33].Open, first.Open);
            Assert.AreEqual(s[56].Close, first.Close);
            double high = double.MinValue, low = double.MaxValue;
            for (int i = 33; i <= 56; i++)
            {
                high = Math.Max(high, s[i].High);
                low = Math.Min(low, s[i].Low);
            }
            Assert.AreEqual(high, first.High);
            Assert.AreEqual(low, first.Low);
            Assert.AreEqual(-1, first.PreviousLevel);

            EpisodeMetrics metrics = Metrics.From(env);
            ArenaDay last = days[days.Count - 1];
            Assert.IsTrue(Same(metrics.TotalReturn, last.Agent.Return));
            Assert.IsTrue(Same(metrics.MaxDrawdown, last.Agent.MaxDrawdown));
            Assert.IsTrue(Same(feed.OpponentMetrics.TotalReturn, last.Opponent.Return));
            Assert.IsTrue(Same(feed.OpponentMetrics.MaxDrawdown, last.Opponent.MaxDrawdown));
            Assert.IsTrue(Same(env.EpisodeDrawdownNow, last.Agent.Drawdown), "the current drawdown is the environment's own");
            Assert.IsTrue(Same(env.Account.PositionRatio(env.CurrentClose), last.Agent.Position));

            ArenaRoundScore score = feed.Finish();
            Assert.IsTrue(Same(metrics.TotalReturn, score.AgentReturn));
            Assert.IsTrue(Same(metrics.MaxDrawdown, score.AgentMaxDrawdown));
        }

        // 每天「到今天为止」的判定，和回合判定用的是同一个比较函数：熊市拿今天的最深回撤比对手整回合的最深回撤。
        [Test]
        public void TheVerdictSoFar_UsesTheRoundsOwnJudgement_EveryDay()
        {
            foreach (ArenaRound round in ArenaRounds.All)
            {
                TradingEnv env = Env();
                var feed = new ArenaRoundFeed(round, env, Known());
                Walk(env, feed);
                foreach (ArenaDay day in feed.Days)
                    Assert.AreEqual(ArenaScore.Judge(round.Threshold, day.Agent.Return, day.Agent.MaxDrawdown,
                        feed.OpponentMetrics.TotalReturn, feed.OpponentMetrics.MaxDrawdown), day.VerdictSoFar, $"{round} day {day.Number}");
                Assert.AreEqual(feed.Days[feed.Days.Count - 1].VerdictSoFar, feed.Finish().Verdict, $"{round}: the last day is the round");
            }
        }

        // 训练设置只改得分读数：缺省设置、回撤系数 0.5、对手开关开着加回撤系数 0.7，三次走完每天的目标档和两边资产逐位相同，得分不同。
        [Test]
        public void TheTrainingSettings_ChangeOnlyTheScoreReadings()
        {
            TradingEnv plainEnv = Env();
            var plain = new ArenaRoundFeed(ArenaRounds.Bear, plainEnv, Known());
            Walk(plainEnv, plain);
            foreach ((double drawdown, bool opponent) in new[] { (0.5, false), (0.7, true) })
            {
                TradingEnv env = Env(drawdown: drawdown, opponent: opponent);
                var feed = new ArenaRoundFeed(ArenaRounds.Bear, env, Known(drawdown: drawdown, opponent: opponent));
                Walk(env, feed);
                Assert.AreEqual(plain.Days.Count, feed.Days.Count);
                bool someRewardDiffers = false;
                for (int i = 0; i < feed.Days.Count; i++)
                {
                    ArenaDay a = plain.Days[i], b = feed.Days[i];
                    Assert.AreEqual(a.Level, b.Level);
                    Assert.IsTrue(Same(a.Target, b.Target));
                    Assert.IsTrue(Same(a.Agent.Equity, b.Agent.Equity), $"day {i} agent equity");
                    Assert.IsTrue(Same(a.Opponent.Equity, b.Opponent.Equity), $"day {i} opponent equity");
                    someRewardDiffers |= !Same(a.Reward.Value, b.Reward.Value);
                }
                Assert.IsTrue(someRewardDiffers, $"drawdown {drawdown}, opponent {opponent}: the score readings differ");
            }
        }

        // 第五轮的设置（开关开着、回撤系数 0.5）：每天得分等于环境这一步的 Reward，累计等于 RewardSum，
        // 每天得分加起来和累计差不到 1e-9；说明里开关是开的。
        [Test]
        public void WithTheOpponentRewardOn_EachDaysScoreIsTheStepsReward_AndTheyAddUpToTheSum()
        {
            TradingEnv env = Env(drawdown: 0.5, opponent: true);
            var feed = new ArenaRoundFeed(ArenaRounds.Recovery, env, Known(drawdown: 0.5, opponent: true));
            Assert.AreEqual(true, feed.Training.OpponentReward);
            Assert.AreEqual(0.5, feed.Training.DrawdownPenalty);
            var observation = new float[env.ObservationSize];
            double added = 0;
            while (!env.Done)
            {
                env.WriteObservation(observation);
                DialStepResult step = env.StepDial(Schedule(env.Decisions));
                ArenaDay day = feed.RecordDay(observation, step);
                Assert.IsTrue(Same(step.Reward, day.Reward.Value));
                Assert.IsTrue(Same(env.RewardSum, day.RewardSum.Value));
                added += day.Reward.Value;
            }
            Assert.AreEqual(env.RewardSum, added, 1e-9);
        }

        // 读不到训练设置时照常走，但每天的得分、累计得分都留空，说明里写着「不知道训练时的设置」。
        [Test]
        public void WithoutTrainingSettings_TheScoresAreLeftEmpty()
        {
            TradingEnv env = Env();
            var feed = new ArenaRoundFeed(ArenaRounds.Bull, env, ModelTrainingSettings.Unknown("no config-used.yaml next to the model"));
            Walk(env, feed);
            Assert.IsFalse(feed.Training.Known);
            StringAssert.StartsWith("training settings unknown", feed.Training.UnknownReason);
            Assert.IsNull(feed.Training.DrawdownPenalty);
            foreach (ArenaDay day in feed.Days)
            {
                Assert.IsNull(day.Reward);
                Assert.IsNull(day.RewardSum);
            }
        }

        // 每天的观测向量是模型那一步看到的那串数，原样拷贝：之后改了原数组，底座里的不变。
        [Test]
        public void TheObservation_IsACopyOfWhatTheModelSaw()
        {
            TradingEnv env = Env();
            var feed = new ArenaRoundFeed(ArenaRounds.Bull, env, Known());
            var observation = new float[env.ObservationSize];
            env.WriteObservation(observation);
            float[] seen = (float[])observation.Clone();
            ArenaDay day = feed.RecordDay(observation, env.StepDial(1));
            Array.Clear(observation, 0, observation.Length);
            Assert.AreEqual(seen.Length, day.Observation.Count);
            for (int i = 0; i < seen.Length; i++) Assert.IsTrue(TestData.SameBits(seen[i], day.Observation[i]), $"number {i}");
        }

        // 拒绝开工的四种：下单模式、一天 12 根、档位 20/50/80%、回合名 test，各报一条写明两边数字的错，不开始走。
        [Test]
        public void TheArenaRefusesToStart_WhenTheAgentIsNotLikeTheOpponent()
        {
            var orders = new TradingEnv(Series(), SymbolRules.BtcUsdt, 0, 999);
            orders.ResetForEvaluation(0, ArenaRoundFeed.Cost());
            StringAssert.Contains("the action mode orders, the arena needs dial",
                Assert.Throws<ArgumentException>(() => new ArenaRoundFeed(ArenaRounds.Bear, orders, Known())).Message);

            TradingEnv twelve = Env(dial: OpponentDial(12));
            StringAssert.Contains("every 12 candles, the opponent every 24",
                Assert.Throws<ArgumentException>(() => new ArenaRoundFeed(ArenaRounds.Bear, twelve, Known())).Message);

            TradingEnv levels = Env(dial: new DialSettings(new[] { 0.2, 0.5, 0.8 }, 24, 0.05));
            StringAssert.Contains("levels are 0.2, 0.5, 0.8, the opponent's 0.3, 0.5, 0.7",
                Assert.Throws<ArgumentException>(() => new ArenaRoundFeed(ArenaRounds.Bear, levels, Known())).Message);

            StringAssert.Contains("'test' is not an arena round; use validation-bear, validation-recovery, validation",
                Assert.Throws<ArgumentException>(() => ArenaRounds.Get("test")).Message);

            Assert.AreEqual(0, twelve.StepCount, "nothing was walked");
        }

        // 走完后两边天数对不上就报错，不悄悄截齐：智能体换了一份短一截的段，第一天的 K 线范围就和对手的不同。
        [Test]
        public void DaysThatDoNotLineUpWithTheOpponent_AreAnError()
        {
            TradingEnv env = Env();
            var feed = new ArenaRoundFeed(ArenaRounds.Bear, env, Known());
            var observation = new float[env.ObservationSize];
            env.WriteObservation(observation);
            env.StepDial(1);
            var e = Assert.Throws<InvalidOperationException>(() => feed.Finish());
            StringAssert.Contains("not over yet", e.Message);
            var walked = new DialStepResult(1, 0.5, false, 23, 0, 0, false, false, false, EndReason.None);
            StringAssert.Contains("the opponent 33..56",
                Assert.Throws<InvalidOperationException>(() => feed.RecordDay(observation, walked)).Message);
        }
    }
}
