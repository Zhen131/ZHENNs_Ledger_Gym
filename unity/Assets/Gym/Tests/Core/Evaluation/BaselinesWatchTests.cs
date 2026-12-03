// 这个文件测「观战看着对手走」这个可选参数：给对手 constant_mix_50 加了每走完一天告诉一声的参数以后，成绩不能变。
// 它存在是为了防观战要的这一点改动动到评估：八条基准规则的成绩在带不带这个参数时都要逐位相同。

using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Evaluation
{
    public class BaselinesWatchTests
    {
        /// <summary>2022 年全年（配置里 validation-bear 的日期），BTC 真数据。</summary>
        static readonly SegmentSpec Bear2022 = SegmentSpec.Parse("validation-bear", "2022-01-01", "2022-12-31");
        static readonly CostModel Fee = new CostModel(0.001);

        static TradingEnv Env() => TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear2022, TradingEnv.DefaultInitialCash, 0, 0,
            ObservationSet.Long);

        /// <summary>这个帮手把一份成绩的每个数按二进制位写成一行，比较时一位不差才算相同。</summary>
        static string Bits(EpisodeMetrics m) => string.Join(" ", Array.ConvertAll(new[]
        {
            m.TotalReturn, m.MaxDrawdown, m.SharpeAnnualized, m.Turnover, m.FeesPaid, m.FeesPct, m.Exposure, m.InitialEquity, m.FinalEquity,
        }, v => BitConverter.DoubleToInt64Bits(v).ToString("X16"))) + $" {m.Trades} {m.Rejected} {m.Steps}";

        /// <summary>这个帮手把八条基准规则在同一个环境上各跑一遍（随机策略用种子 0）。</summary>
        static Dictionary<string, string> AllEight(TradingEnv env) => new Dictionary<string, string>
        {
            [Baselines.BuyAndHoldName] = Bits(Baselines.RunBuyAndHold(env, Fee)),
            [Baselines.CashName] = Bits(Baselines.RunCash(env, Fee)),
            [Baselines.RandomName] = Bits(Baselines.RunRandom(env, Fee, 0)),
            [Baselines.MomentumName] = Bits(Baselines.RunMomentum(env, Fee)),
            [Baselines.SmaCrossName] = Bits(Baselines.RunSmaCross(env, Fee)),
            [Baselines.VolTargetName] = Bits(Baselines.RunVolTarget(env, Fee)),
            [Baselines.ConstantMix50Name] = Bits(Baselines.RunConstantMix50(env, Fee)),
            [Baselines.DialMomentumName] = Bits(Baselines.RunDialMomentum(env, Fee)),
        };

        // 2022 年 BTC、费率 0.1%：带着「每天告诉一声」跑一遍 constant_mix_50，成绩和不带时逐位相同，一天告诉一次；
        // 前后各跑一遍八条基准规则，成绩也逐位相同。
        [Test]
        public void WatchingTheOpponentDayByDay_ChangesNoneOfTheEightBaselines()
        {
            TradingEnv env = Env();
            Dictionary<string, string> before = AllEight(env);

            int days = 0;
            EpisodeMetrics watched = Baselines.RunConstantMix50(env, Fee, out TradingEnv dialEnv, (e, step) =>
            {
                days++;
                Assert.AreEqual(1, step.Level, "always the 50% level");
            });
            Assert.AreEqual(dialEnv.Decisions, days);
            Assert.AreEqual(before[Baselines.ConstantMix50Name], Bits(watched));

            Dictionary<string, string> after = AllEight(env);
            CollectionAssert.AreEquivalent(before, after);
        }
    }
}
