// 这个文件测试玩：人按键、三方一起放、画面上的字和名次、走完的结算页。
// 用手造的小时 K 线，不用真数据、不用模型、不开场景（真模型那条在 PlayMode 的 ArenaPlaySceneTests）。
// 它存在是为了防按键当天就生效、智能体的数和底座对不上。
// 还防没选模型时留着智能体的空格子、名次排错、结算页的数和底座的结算单对不上。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using Gym.Runtime.Arena;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Tests.Runtime.Arena
{
    public class ArenaPlayTests
    {
        static readonly DateTime FirstDay = new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        static readonly CandleSeries Candles = Series();
        static readonly SegmentSpec Bear = new SegmentSpec(ArenaRounds.Bear.Name, FirstDay.AddDays(95), FirstDay.AddDays(135));

        /// <summary>
        /// 这个帮手造 3,400 根小时 K 线（2022-01-01 起的随机游走，每小时最多 ±1%）。
        /// 回合从第 96 天起，前面留够 long 观测要的 90 天历史。
        /// </summary>
        static CandleSeries Series()
        {
            var random = new System.Random(69);
            var candles = new List<Candle>();
            double price = 40000;
            for (int i = 0; i < 3400; i++)
            {
                double open = price;
                price *= 1 + (random.NextDouble() * 2 - 1) * 0.01;
                long time = new DateTimeOffset(FirstDay).ToUnixTimeMilliseconds() + i * CandleSeries.HourMs;
                candles.Add(new Candle(time, open, Math.Max(open, price) * 1.001, Math.Min(open, price) * 0.999, price, 1));
            }
            return CandleSeries.FromCandles(candles);
        }

        static ArenaPlayer NewPlayer() => new ArenaPlayer(ArenaRounds.Bear, Bear, Candles, SymbolRules.BtcUsdt, 10_000, ObservationSet.Long, null);

        /// <summary>这个帮手让一个「智能体」照每 4 天换一档走完熊市，交出它的底座和结算单。
        /// 和观战记智能体同一个做法。</summary>
        static (ArenaRoundFeed feed, ArenaRoundReport report) Agent()
        {
            TradingEnv env = TradingEnv.ForSegment(Candles, SymbolRules.BtcUsdt, Bear, 10_000, 0, 0, ObservationSet.Long, ArenaPlayer.Dial());
            env.ResetForEvaluation(0, ArenaRoundFeed.Cost());
            var feed = new ArenaRoundFeed(ArenaRounds.Bear, Bear, env, ModelTrainingSettings.Unknown("hand-made agent"));
            var observation = new float[env.ObservationSize];
            while (!env.Done)
            {
                env.WriteObservation(observation);
                feed.RecordDay(observation, env.StepDial(env.Decisions / 4 % 3));
            }
            return (feed, feed.Report());
        }

        static ArenaSession Session(ArenaPlayGame game) =>
            new ArenaSession(ArenaRounds.Bear, new List<SegmentSpec> { Bear, Bear, Bear }, game.HasAgent ? "hand-made" : "", "BTCUSDT",
                game.Player.Levels, Baselines.OpponentBand, game.Player.Env.ObservationSet);

        static ArenaFrame Frame(ArenaSession session, ArenaPlayGame game) =>
            new ArenaFrame(session, game.Player.Feed, game.DayIndex, new ArenaStatus(true, game.Over, 2));

        static ArenaPlayView View(ArenaSession session, ArenaPlayGame game)
        {
            var view = new ArenaPlayView(null, null, null, null);
            view.ShowSession(session, null, game.HasAgent);
            return view;
        }

        // 第 5 天走之前按 3：第 5 天起人的目标是 70%，小人站到 70% 那条道，战况多一条「你换档 50% → 70%」；前 4 天还是 50%。
        [Test]
        public void AKey_CountsFromTheNextDecision_TheFigureMoves_AndTheLogGrows()
        {
            var game = new ArenaPlayGame(NewPlayer, null, null);
            ArenaSession session = Session(game);
            ArenaPlayView view = View(session, game);
            for (int d = 0; d < 4; d++) game.Step();
            view.Show(Frame(session, game), game, false);
            Assert.AreEqual(1, view.Overlay.LaneOf(0), "50% lane before the key");
            int logBefore = view.Bottom.LogShown.Count;
            game.Choose(2);
            Assert.AreEqual(0.5, game.Player.Feed.Days[3].Target, "a key does not change a day already walked");
            game.Step();
            view.Show(Frame(session, game), game, true);
            ArenaDay shift = game.Player.Feed.Days[4];
            Assert.AreEqual(0.7, shift.Target);
            Assert.IsTrue(shift.Changed);
            Assert.AreEqual(0, view.Overlay.LaneOf(0), "the person jumps to the 70% lane");
            Assert.AreEqual(logBefore + 1, view.Bottom.LogShown.Count);
            ArenaWords last = view.Bottom.LogShown[view.Bottom.LogShown.Count - 1];
            Assert.AreEqual(ArenaText.Get(ArenaTextKey.LogPlayerShift, "50%", "70%").Zh, last.Zh);
        }

        // 有智能体时：每一天顶栏三块的资产和收益、右栏名次，都是两份底座这一天的数；名次按资产从高到低。
        // 走完后结算页三列七行等于两张结算单，印章等于底座对人判的结果。
        [Test]
        public void ThreeSides_EveryDayAndTheResult_ComeFromTheFeeds()
        {
            (ArenaRoundFeed agentFeed, ArenaRoundReport agentReport) = Agent();
            var game = new ArenaPlayGame(NewPlayer, agentFeed, agentReport);
            ArenaSession session = Session(game);
            ArenaPlayView view = View(session, game);
            Assert.AreEqual(DisplayStyle.Flex, view.Root.Q("agent-block").style.display.value, "the agent block is on the top bar");
            Assert.AreEqual(ArenaText.Get(ArenaTextKey.SameInfo).Zh, view.Find("same-info").text);
            while (!game.Over)
            {
                if (game.DayIndex == 10) game.Choose(0);
                if (game.DayIndex == 25) game.Choose(2);
                game.Step();
                view.Show(Frame(session, game), game, false);
                int d = game.DayIndex;
                ArenaDay mine = game.Player.Feed.Days[d], agent = agentFeed.Days[d];
                Assert.AreEqual(ArenaFormat.Money(mine.Agent.Equity), view.Find("player-equity").text, $"day {d}");
                Assert.AreEqual(ArenaFormat.Money(agent.Agent.Equity), view.Find("agent-equity").text, $"day {d}");
                Assert.AreEqual(ArenaFormat.SignedPercent(agent.Agent.Return), view.Find("agent-return").text, $"day {d}");
                Assert.AreEqual(ArenaFormat.Money(mine.Opponent.Equity), view.Find("rival-equity").text, $"day {d}");
                List<ArenaStanding> ranking = game.Standings(d);
                Assert.AreEqual(3, ranking.Count);
                for (int i = 1; i < ranking.Count; i++) Assert.GreaterOrEqual(ranking[i - 1].Equity, ranking[i].Equity, $"day {d}: rank order");
                Assert.AreEqual(ArenaFormat.Money(ranking[0].Equity), view.Find("standing-equity-0").text, $"day {d}");
            }

            ArenaRoundReport mineReport = game.Player.Report();
            view.Result.Show(session, mineReport, agentReport, game.Player.Feed.Days.Count);
            Assert.AreEqual(ArenaPages.VerdictWords(mineReport.Score.Verdict).Zh, view.Find("play-result-stamp-zh").text);
            ArenaSideResult[] sides = { mineReport.Agent, agentReport.Agent, mineReport.Opponent };
            int decimals = ArenaFormat.ScoreDecimals(new[] { sides[0].RoundScore, sides[1].RoundScore, sides[2].RoundScore });
            for (int c = 0; c < sides.Length; c++)
            {
                Assert.AreEqual(ArenaFormat.Money(sides[c].FinalEquity), view.Result.Cell(0, c), $"column {c} equity");
                Assert.AreEqual(ArenaFormat.SignedPercent(sides[c].Return, 2), view.Result.Cell(1, c), $"column {c} return");
                Assert.AreEqual(ArenaFormat.Percent(sides[c].MaxDrawdown, 2), view.Result.Cell(2, c), $"column {c} max drawdown");
                Assert.AreEqual(ArenaFormat.Count(sides[c].DialChanges), view.Result.Cell(3, c), $"column {c} shifts");
                Assert.AreEqual(ArenaFormat.Count(sides[c].Trades), view.Result.Cell(4, c), $"column {c} trades");
                Assert.AreEqual(ArenaFormat.Fee(sides[c].FeesPaid), view.Result.Cell(5, c), $"column {c} fees");
                Assert.AreEqual(ArenaFormat.Plain(sides[c].RoundScore, decimals), view.Result.Cell(6, c), $"column {c} score");
            }
            Assert.AreEqual(2, game.Player.Report().Agent.DialChanges, "two keys, two shifts");
            Assert.IsTrue(SameBits(mineReport.Opponent.FinalEquity, agentReport.Opponent.FinalEquity), "one rival for both");
            List<ArenaStanding> final = ArenaPlayRules.Standings(new[]
            {
                (ArenaSide.Player, sides[0].FinalEquity), (ArenaSide.Agent, sides[1].FinalEquity), (ArenaSide.Rival, sides[2].FinalEquity),
            });
            for (int i = 0; i < final.Count; i++)
                Assert.AreEqual(ArenaFormat.Money(final[i].Equity), view.Result.Standing(i).equity, $"standing {i}");
        }

        // 没选模型：只有人和对手两方，能走到结算。
        // 顶栏、右栏、舞台和结算页都没有智能体的格子。
        [Test]
        public void NoModel_TwoSidesOnly_AndItReachesTheResult()
        {
            var game = new ArenaPlayGame(NewPlayer, null, null);
            ArenaSession session = Session(game);
            ArenaPlayView view = View(session, game);
            while (!game.Over)
            {
                game.Step();
                view.Show(Frame(session, game), game, false);
            }
            Assert.AreEqual(DisplayStyle.None, view.Root.Q("agent-block").style.display.value, "no agent block on the top bar");
            Assert.AreEqual(ArenaText.Get(ArenaTextKey.SameInfoNoAgent).Zh, view.Find("same-info").text, "no \"same as the agent\" without an agent");
            Assert.IsNull(view.Find("hold-Agent-value"), "no agent row in who holds what");
            Assert.AreEqual(2, game.Standings(game.DayIndex).Count);
            Assert.IsNull(view.Find("standing-name-2"), "two standings rows");
            Assert.AreEqual(-1, view.Overlay.LaneOf(1), "the agent is not on the stage");
            Assert.AreEqual(DisplayStyle.None, view.Root.Q("agent-figure").style.display.value);
            Assert.AreEqual(0, view.Overlay.FlagDays.Count, "no agent, no flags");

            ArenaRoundReport report = game.Player.Report();
            view.Result.Show(session, report, null, game.Player.Feed.Days.Count);
            Assert.IsNull(view.Root.Q<Label>("play-result-agent-0"), "two columns only");
            Assert.AreEqual(ArenaFormat.Money(report.Agent.FinalEquity), view.Result.Cell(0, 0));
            Assert.AreEqual(ArenaFormat.Money(report.Opponent.FinalEquity), view.Result.Cell(0, 1));
            Assert.IsNull(view.Root.Q<Label>("play-result-standing-name-2"), "two standings rows");
        }

        // 重来：人回到第一天、档回到 50%；智能体那一份不变。
        [Test]
        public void Restart_GivesANewPersonAtFiftyPercent()
        {
            (ArenaRoundFeed agentFeed, ArenaRoundReport agentReport) = Agent();
            var game = new ArenaPlayGame(NewPlayer, agentFeed, agentReport);
            game.Choose(0);
            for (int d = 0; d < 6; d++) game.Step();
            game.Restart();
            Assert.AreEqual(-1, game.DayIndex);
            Assert.AreEqual(ArenaPlayer.StartLevel, game.Player.Level);
            Assert.AreSame(agentFeed, game.AgentRound);
        }

        // 人和智能体的对手对不上（不同的日子）时不开局。
        [Test]
        public void ADifferentRival_IsRefused()
        {
            (ArenaRoundFeed agentFeed, ArenaRoundReport agentReport) = Agent();
            var shorter = new SegmentSpec(ArenaRounds.Bear.Name, FirstDay.AddDays(95), FirstDay.AddDays(125));
            Assert.Throws<InvalidOperationException>(() => new ArenaPlayGame(
                () => new ArenaPlayer(ArenaRounds.Bear, shorter, Candles, SymbolRules.BtcUsdt, 10_000, ObservationSet.Long, null), agentFeed, agentReport));
        }

        // 名次：资产高的在前，一样多的名次相同、并列，下一名跳过；英文序数；几个得分一起写的小数位。
        [Test]
        public void Standings_Ordinals_AndScoreDecimals()
        {
            List<ArenaStanding> r = ArenaPlayRules.Standings(new[]
                { (ArenaSide.Player, 9136.0), (ArenaSide.Agent, 9148.0), (ArenaSide.Rival, 9284.0) });
            CollectionAssert.AreEqual(new[] { ArenaSide.Rival, ArenaSide.Agent, ArenaSide.Player }, r.ConvertAll(x => x.Side));
            Assert.AreEqual(3, ArenaPlayRules.PlaceOf(r, ArenaSide.Player));
            Assert.IsFalse(ArenaPlayRules.Tied(r, ArenaSide.Player));
            List<ArenaStanding> tie = ArenaPlayRules.Standings(new[]
                { (ArenaSide.Agent, 9000.0), (ArenaSide.Player, 10000.0), (ArenaSide.Rival, 10000.0) });
            Assert.AreEqual(1, ArenaPlayRules.PlaceOf(tie, ArenaSide.Player));
            Assert.AreEqual(1, ArenaPlayRules.PlaceOf(tie, ArenaSide.Rival));
            Assert.AreEqual(3, ArenaPlayRules.PlaceOf(tie, ArenaSide.Agent));
            Assert.IsTrue(ArenaPlayRules.Tied(tie, ArenaSide.Player));
            Assert.AreEqual("1st", ArenaFormat.Ordinal(1));
            Assert.AreEqual("2nd", ArenaFormat.Ordinal(2));
            Assert.AreEqual("3rd", ArenaFormat.Ordinal(3));
            Assert.AreEqual("11th", ArenaFormat.Ordinal(11));
            Assert.AreEqual(3, ArenaFormat.ScoreDecimals(new[] { -0.95, -0.9284, -0.9262 }));
            Assert.AreEqual(2, ArenaFormat.ScoreDecimals(new[] { -0.95, 1.2, 2.5 }));
        }

        // 人的三种颜色和设计稿 README 一样；键位 1 2 3 对 30%、50%、70%；倒数 3 秒、开局每秒 2 天。
        [Test]
        public void ThePlayersColoursKeysAndClock_FollowTheDesign()
        {
            Assert.AreEqual("E64980", ColorUtility.ToHtmlStringRGB(ArenaPalette.Player));
            Assert.AreEqual("B8245A", ColorUtility.ToHtmlStringRGB(ArenaPalette.PlayerText));
            Assert.AreEqual("FFE0EC", ColorUtility.ToHtmlStringRGB(ArenaPalette.PlayerBack));
            CollectionAssert.Contains(ArenaPlayRules.LevelKeys, (KeyCode.Alpha1, 0));
            CollectionAssert.Contains(ArenaPlayRules.LevelKeys, (KeyCode.Alpha2, 1));
            CollectionAssert.Contains(ArenaPlayRules.LevelKeys, (KeyCode.Alpha3, 2));
            Assert.AreEqual(3f, ArenaPlayRules.CountdownSeconds);
            Assert.AreEqual(2f, ArenaLayout.DaysPerSecond[ArenaPlayRules.StartSpeedIndex]);
            CollectionAssert.AreEqual(Baselines.OpponentLevels, ArenaPlayer.Dial().Levels);
        }

        // 试玩里人某天按键换档，那根柱子插一面人的旗（粉色）；智能体换档的那天不插旗。
        [Test]
        public void Flags_AreThePersonsShifts_NotTheAgents()
        {
            (ArenaRoundFeed agentFeed, ArenaRoundReport agentReport) = Agent();
            var game = new ArenaPlayGame(NewPlayer, agentFeed, agentReport);
            ArenaSession session = Session(game);
            ArenaPlayView view = View(session, game);
            while (!game.Over)
            {
                if (game.DayIndex == 18) game.Choose(2);
                game.Step();
            }
            view.Show(Frame(session, game), game, false);
            int shift = 19;
            Assert.IsTrue(game.Player.Feed.Days[shift].Changed, "premise: the person shifts on day 19");
            CollectionAssert.Contains(view.Overlay.FlagDays, shift, "a flag on the person's shift");
            Label flag = view.Find($"flag-{shift}");
            Assert.IsNotNull(flag, "the newest flag has words");
            Assert.AreEqual(ArenaPalette.PlayerText, flag.style.backgroundColor.value);
            int agentShifts = 0;
            foreach (ArenaPillar p in view.Pillars)
            {
                int n = p.Day.Number;
                if (!agentFeed.Days[n].Changed || game.Player.Feed.Days[n].Changed) continue;
                agentShifts++;
                CollectionAssert.DoesNotContain(view.Overlay.FlagDays, n, $"no flag on the agent's shift, day {n}");
            }
            Assert.Greater(agentShifts, 0, "premise: the agent shifts on some visible day");
        }

        // 人一个键都不按走到底：人和对手每天资产一样，名次相同、并列；底栏那句话写并列，结算页两人的名次数字一样。
        [Test]
        public void NoKeys_ThePersonAndTheRival_ShareAPlace()
        {
            (ArenaRoundFeed agentFeed, ArenaRoundReport agentReport) = Agent();
            var game = new ArenaPlayGame(NewPlayer, agentFeed, agentReport);
            ArenaSession session = Session(game);
            ArenaPlayView view = View(session, game);
            while (!game.Over) game.Step();
            view.Show(Frame(session, game), game, false);
            List<ArenaStanding> ranking = game.Standings(game.DayIndex);
            Assert.AreEqual(ArenaPlayRules.PlaceOf(ranking, ArenaSide.Rival), ArenaPlayRules.PlaceOf(ranking, ArenaSide.Player));
            Assert.IsTrue(ArenaPlayRules.Tied(ranking, ArenaSide.Player));
            int place = ArenaPlayRules.PlaceOf(ranking, ArenaSide.Player);
            ArenaWords tied = ArenaText.Get(ArenaTextKey.PlayRankTied, place, ArenaFormat.Ordinal(place));
            Assert.AreEqual($"{tied.Zh} · {tied.En}", view.Find("lead").text);

            ArenaRoundReport mine = game.Player.Report();
            view.Result.Show(session, mine, agentReport, game.Player.Feed.Days.Count);
            var places = new List<string>();
            for (int i = 0; i < 3; i++)
                if (view.Result.Standing(i).name == ArenaText.Get(ArenaTextKey.PlayerShort).Zh ||
                    view.Result.Standing(i).name == ArenaResultScreen.RivalTitle().Zh) places.Add(view.Result.Place(i));
            Assert.AreEqual(2, places.Count);
            Assert.AreEqual(places[0], places[1], "the person and the rival share a place on the result page");
        }

        static bool SameBits(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
    }
}
