// 这个文件是开场、结算、总分和动效那几条测试共用的帮手。
// 它造手造的 K 线、三个回合的日子，走一个回合交出底座。
// 不用真数据、不用模型；K 线先涨十天再一路跌，智能体一直拿 70%，所以它先领先、后落后，熊市里会出局。
using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using Gym.Runtime.Arena;

namespace Gym.Tests.PlayMode
{
    static class ArenaHandMade
    {
        static readonly DateTime FirstDay = new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>三个回合的日子：熊市 1 月 1 日～20 日、回暖 21 日～2 月 9 日、牛市 2 月 10 日～3 月 1 日。</summary>
        public static readonly SegmentSpec[] Segments =
        {
            new SegmentSpec(ArenaRounds.Bear.Name, FirstDay, FirstDay.AddDays(19)),
            new SegmentSpec(ArenaRounds.Recovery.Name, FirstDay.AddDays(20), FirstDay.AddDays(39)),
            new SegmentSpec(ArenaRounds.Bull.Name, FirstDay.AddDays(40), FirstDay.AddDays(59)),
        };

        /// <summary>这个帮手造 1,500 根小时 K 线：前 240 根每小时涨 0.2%，之后每小时跌 0.3%，再加一点抖动。</summary>
        public static CandleSeries Series()
        {
            var random = new Random(68);
            var candles = new List<Candle>();
            double price = 40000;
            for (int i = 0; i < 1500; i++)
            {
                double open = price;
                price *= 1 + (i < 240 ? 0.002 : -0.003) + (random.NextDouble() * 2 - 1) * 0.001;
                long time = new DateTimeOffset(FirstDay).ToUnixTimeMilliseconds() + i * CandleSeries.HourMs;
                candles.Add(new Candle(time, open, Math.Max(open, price) * 1.001, Math.Min(open, price) * 0.999, price, 1));
            }
            return CandleSeries.FromCandles(candles);
        }

        static readonly CandleSeries Candles = Series();

        /// <summary>这个帮手在第 <paramref name="round"/> 个回合的日子上建旋钮环境，按评估方式开局。</summary>
        public static TradingEnv Env(int round)
        {
            var dial = new DialSettings(Baselines.OpponentLevels, Baselines.OpponentDecisionHours, Baselines.OpponentBand);
            TradingEnv env = TradingEnv.ForSegment(Candles, SymbolRules.BtcUsdt, Segments[round], dial: dial);
            env.ResetForEvaluation(0, ArenaRoundFeed.Cost(), 0, 0.5, false);
            return env;
        }

        /// <summary>
        /// 这个帮手让智能体走完第 <paramref name="round"/> 个回合，交出底座。
        /// 智能体一直拿 70%，只在第 6 天换到 30%、第 7 天换回来（给跳道用）。
        /// 给了 <paramref name="level"/> 就照它每天选档（参数是第几次决定）。
        /// </summary>
        public static ArenaRoundFeed Walk(int round, Func<int, int> level = null)
        {
            TradingEnv env = Env(round);
            var feed = new ArenaRoundFeed(ArenaRounds.All[round], Segments[round], env,
                ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0.5, false, 500000));
            var observation = new float[env.ObservationSize];
            while (!env.Done)
            {
                env.WriteObservation(observation);
                int choice = level != null ? level(env.Decisions) : env.Decisions == 5 ? 0 : 2;
                feed.RecordDay(observation, env.StepDial(choice));
            }
            return feed;
        }

        /// <summary>这个帮手造第 <paramref name="round"/> 个回合的场次信息。</summary>
        public static ArenaSession Session(int round) =>
            new ArenaSession(ArenaRounds.All[round], Segments, "hand-made-model", "BTCUSDT", Baselines.OpponentLevels, Baselines.OpponentBand,
                ObservationSet.Base);

        /// <summary>这个帮手把三个回合都走完，交出记好预跑和结算单的一场。</summary>
        public static (ArenaMatch match, ArenaRoundFeed[] feeds) Match()
        {
            var match = new ArenaMatch();
            var feeds = new ArenaRoundFeed[3];
            var previews = new ArenaRoundFeed[3];
            for (int i = 0; i < 3; i++)
            {
                feeds[i] = Walk(i);
                previews[i] = ArenaRoundFeed.Preview(ArenaRounds.All[i], Segments[i], Env(0));
                match.Finished(feeds[i].Report());
            }
            match.UsePreviews(previews);
            return (match, feeds);
        }
    }
}
