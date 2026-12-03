// 这个文件测观战底座开局时核日期。
// 环境走的必须正好是这个回合在配置里的那一段。
// 它存在是为了防有人把别的段的环境挂上熊市的名字，例如测试段。
// 那样画面上的成绩就成了假的。
// 用手造的 1,000 根小时 K 线（2024-01-01 00:00 起），不用真数据。

using System;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Arena
{
    public class ArenaRoundFeedDatesTests
    {
        static readonly DateTime FirstDay = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        /// <summary>1,000 根的最后一根开在 2024-02-11 15:00。</summary>
        static readonly DateTime LastDay = new DateTime(2024, 2, 11, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>这个帮手在 <paramref name="segment"/> 那一段上建旋钮环境，按评估方式开局，费用是观战那一份。</summary>
        static TradingEnv EnvOn(SegmentSpec segment)
        {
            CandleSeries series = TestData.RandomWalk(1000, 67, 0.02, 20000);
            var dial = new DialSettings(Baselines.OpponentLevels, Baselines.OpponentDecisionHours, Baselines.OpponentBand);
            TradingEnv env = TradingEnv.ForSegment(series, SymbolRules.BtcUsdt, segment, dial: dial);
            env.ResetForEvaluation(0, ArenaRoundFeed.Cost());
            return env;
        }

        static ModelTrainingSettings Known() => ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0, false);

        // 回合 validation-bear、段名也是它、环境正好走这一段的首尾：开工，对手照常跑出门槛。
        [Test]
        public void TheRoundsOwnDates_AreAccepted()
        {
            var segment = new SegmentSpec(ArenaRounds.Bear.Name, FirstDay, LastDay);
            var feed = new ArenaRoundFeed(ArenaRounds.Bear, segment, EnvOn(segment), Known());
            Assert.IsNotNull(feed.ThresholdValue);
        }

        // 段名是 test、却要当熊市开：拒，报错写明段和回合。
        [Test]
        public void ASegmentOfAnotherName_IsRefused()
        {
            var test = new SegmentSpec("test", FirstDay, LastDay);
            var e = Assert.Throws<ArgumentException>(() => new ArenaRoundFeed(ArenaRounds.Bear, test, EnvOn(test), Known()));
            StringAssert.Contains("is not the round validation-bear", e.Message);
        }

        // 段名对，但环境走的是另一段日期（少了最后 10 天）：拒，报错写明两边的首尾下标。
        [Test]
        public void AnEnvironmentOnOtherDates_IsRefused()
        {
            var round = new SegmentSpec(ArenaRounds.Bear.Name, FirstDay, LastDay);
            var shorter = new SegmentSpec(ArenaRounds.Bear.Name, FirstDay, LastDay.AddDays(-10));
            var e = Assert.Throws<ArgumentException>(() => new ArenaRoundFeed(ArenaRounds.Bear, round, EnvOn(shorter), Known()));
            StringAssert.Contains("the agent's environment walks candles 0..", e.Message);
            StringAssert.Contains("candles 0..999", e.Message);
        }
    }
}
