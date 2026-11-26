using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using NUnit.Framework;

namespace Gym.Tests.Core.Evaluation
{
    /// <summary>
    /// 基准规则和两个对手不看观测、只看历史长度：validation-bear、费率 0.001 上，long、long-dd、long-chain 三档的
    /// 收益和回撤逐位相同（W26 91B 第 5 步、通过线 8）。long-chain 用编出来的链上数据，对手新建环境时带过去。
    /// </summary>
    public class BaselinesRoundFourTests
    {
        static readonly SegmentSpec Bear = SegmentSpec.Parse("validation-bear", "2022-01-01", "2022-12-31");
        static readonly CostModel Fee = new CostModel(0.001, 0, 0);

        static TradingEnv EnvFor(ObservationSet set) =>
            TradingEnv.ForSegment(TestData.Btc, SymbolRules.BtcUsdt, Bear, 10_000, 0, 0, set, null,
                set == ObservationSet.LongChain ? FakeOnChain.Data() : null);

        static IEnumerable<(string name, Func<TradingEnv, EpisodeMetrics> run)> Policies()
        {
            yield return ("buy_and_hold", e => Baselines.RunBuyAndHold(e, Fee));
            yield return ("cash", e => Baselines.RunCash(e, Fee));
            yield return ("random seed 3", e => Baselines.RunRandom(e, Fee, 3));
            yield return ("momentum", e => Baselines.RunMomentum(e, Fee));
            yield return ("sma", e => Baselines.RunSmaCross(e, Fee));
            yield return ("voltarget", e => Baselines.RunVolTarget(e, Fee));
            yield return ("constant_mix_50", e => Baselines.RunConstantMix50(e, Fee));
            yield return ("dial_momentum_90d", e => Baselines.RunDialMomentum(e, Fee));
        }

        [Test]
        public void EveryRuleAndBothOpponents_GiveTheSameNumbersOnLongAndOnTheRoundFourSets()
        {
            TradingEnv longEnv = EnvFor(ObservationSet.Long);
            foreach (ObservationSet set in new[] { ObservationSet.LongDd, ObservationSet.LongChain })
            {
                TradingEnv other = EnvFor(set);
                foreach ((string name, Func<TradingEnv, EpisodeMetrics> run) in Policies())
                {
                    EpisodeMetrics a = run(longEnv), b = run(other);
                    Assert.IsTrue(TestData.SameBits(a.TotalReturn, b.TotalReturn), $"{name} on {set.Name()}: return");
                    Assert.IsTrue(TestData.SameBits(a.MaxDrawdown, b.MaxDrawdown), $"{name} on {set.Name()}: drawdown");
                    Assert.AreEqual(a.Trades, b.Trades, $"{name} on {set.Name()}: trades");
                }
            }
        }

        [Test]
        public void TheOpponents_CarryTheOnChainDataIntoTheirDialEnvironment()
        {
            TradingEnv chain = EnvFor(ObservationSet.LongChain);
            Baselines.RunDialMomentum(chain, Fee, out TradingEnv dialEnv);
            Assert.AreEqual(ObservationSet.LongChain, dialEnv.ObservationSet);
            Assert.AreSame(chain.OnChain, dialEnv.OnChain);
        }
    }
}
