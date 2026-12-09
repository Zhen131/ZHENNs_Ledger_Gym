// 这个文件测新观战画面上的字和图都照观战底座的数。
// 用手造的小时 K 线和旋钮环境走一个回合，每天交给画面再读回来。
// 它存在是为了防画面自己再算一遍、或者接错了数。
// 查的有顶栏的资产收益回撤、小人站的道、旗子和战况。
// 还有柱子高度和涨跌、右栏的数和得分说明。
// 不用真数据、不用模型、不开场景（真模型那条在 PlayMode 的 ArenaSceneTests）。

using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using Gym.Runtime.Arena;
using NUnit.Framework;

namespace Gym.Tests.Runtime.Arena
{
    public class ArenaViewTests
    {
        static readonly DateTime FirstDay = new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>这个帮手造 1,200 根小时 K 线（2022-01-01 起的随机游走，每小时最多 ±2%）。</summary>
        static CandleSeries Series()
        {
            var random = new Random(67);
            var candles = new List<Candle>();
            double price = 40000;
            for (int i = 0; i < 1200; i++)
            {
                double open = price;
                price *= 1 + (random.NextDouble() * 2 - 1) * 0.02;
                long time = new DateTimeOffset(FirstDay).ToUnixTimeMilliseconds() + i * CandleSeries.HourMs;
                candles.Add(new Candle(time, open, Math.Max(open, price) * 1.001, Math.Min(open, price) * 0.999, price, 1));
            }
            return CandleSeries.FromCandles(candles);
        }

        /// <summary>这个帮手按评估方式开一个熊市回合的旋钮环境，接上底座。
        /// 它照「每 3 天换一档」走完，交出底座。</summary>
        static (ArenaRoundFeed feed, ArenaSession session) Walk(ModelTrainingSettings training)
        {
            CandleSeries series = Series();
            var segment = new SegmentSpec(ArenaRounds.Bear.Name, FirstDay, series.OpenTimeUtc(series.Count - 1).Date);
            var dial = new DialSettings(Baselines.OpponentLevels, Baselines.OpponentDecisionHours, Baselines.OpponentBand);
            TradingEnv env = TradingEnv.ForSegment(series, SymbolRules.BtcUsdt, segment, dial: dial);
            env.ResetForEvaluation(0, ArenaRoundFeed.Cost(), training.RiskAversion ?? 0, training.DrawdownPenalty ?? 0, training.OpponentReward ?? false);
            var feed = new ArenaRoundFeed(ArenaRounds.Bear, segment, env, training);
            var observation = new float[env.ObservationSize];
            while (!env.Done)
            {
                env.WriteObservation(observation);
                DialStepResult step = env.StepDial(env.Decisions / 3 % 3);
                feed.RecordDay(observation, step);
            }
            var segments = new List<SegmentSpec> { segment, new SegmentSpec(ArenaRounds.Recovery.Name, FirstDay, FirstDay), new SegmentSpec(ArenaRounds.Bull.Name, FirstDay, FirstDay) };
            var session = new ArenaSession(ArenaRounds.Bear, segments, "hand-made", "BTCUSDT", Baselines.OpponentLevels, Baselines.OpponentBand, env.ObservationSet);
            return (feed, session);
        }

        static ArenaFrame Frame(ArenaSession session, ArenaRoundFeed feed, int day) => new ArenaFrame(session, feed, day, new ArenaStatus(true, false, 2));

        // 每一天：顶栏两边的资产、收益、现在的回撤、最深回撤，都是底座的数按 ArenaFormat 写出来的字；
        // 小人站的道就是底座的目标档；换档那天（第 6 格以后）柱子插旗、战况里有这一条换档。
        [Test]
        public void EveryDay_TheTopBarTheLaneTheFlagsAndTheLog_ComeFromTheFeed()
        {
            (ArenaRoundFeed feed, ArenaSession session) = Walk(ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0.5, false));
            var view = new ArenaView(null, null, null);
            view.ShowSession(session);
            Assert.Greater(feed.Days.Count, 40);
            int shifts = 0;
            for (int d = 0; d < feed.Days.Count; d++)
            {
                ArenaDay day = feed.Days[d];
                view.Show(Frame(session, feed, d), false);
                Assert.AreEqual(ArenaFormat.Money(day.Agent.Equity), view.Find("agent-equity").text, $"day {d}");
                Assert.AreEqual(ArenaFormat.SignedPercent(day.Agent.Return), view.Find("agent-return").text);
                StringAssert.EndsWith(ArenaFormat.Drawdown(day.Agent.Drawdown), view.Find("agent-dd").text);
                StringAssert.EndsWith(ArenaFormat.Drawdown(day.Agent.MaxDrawdown), view.Find("agent-max").text);
                Assert.AreEqual(ArenaFormat.Money(day.Opponent.Equity), view.Find("rival-equity").text);
                Assert.AreEqual(ArenaFormat.SignedPercent(day.Opponent.Return), view.Find("rival-return").text);
                StringAssert.EndsWith(ArenaFormat.Drawdown(day.Opponent.Drawdown), view.Find("rival-dd").text);
                StringAssert.EndsWith(ArenaFormat.Drawdown(day.Opponent.MaxDrawdown), view.Find("rival-max").text);
                StringAssert.Contains(ArenaFormat.Drawdown(feed.ThresholdValue.Value, 2), view.Find("agent-out-text").text, "the bear round has its out line");

                Assert.AreEqual(ArenaStageGeometry.LaneOf(session.Levels, day.Level), view.Overlay.AgentLane, $"day {d}: the agent stands on its target lane");
                if (!day.Changed) continue;
                shifts++;
                if (view.Pillars[view.Pillars.Count - 1].Slot >= ArenaLayout.FlagFromPillar)
                    CollectionAssert.Contains(view.Overlay.FlagDays, day.Number, $"day {d}: a flag on the day it shifted");
                ArenaWords shift = ArenaText.Get(ArenaTextKey.LogShift, ArenaFormat.Percent(session.Levels[day.PreviousLevel], 0), ArenaFormat.Percent(day.Target, 0));
                CollectionAssert.Contains(view.Bottom.LogShown, shift, $"day {d}: the log lists the shift");
            }
            Assert.Greater(shifts, 5, "the hand-made walk shifts every 3 days");
        }

        // 每一天：看得见的柱子一天一根，最新的一天在最右格；高度是收盘价按这几天的刻度换算的；
        // 收盘不低于开盘的那天顶上有绿段、没有红框，跌的那天反过来。
        [Test]
        public void ThePillars_AreOnePerDay_ScaledFromTheCloses()
        {
            (ArenaRoundFeed feed, ArenaSession session) = Walk(ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0, false));
            for (int d = 0; d < feed.Days.Count; d++)
            {
                List<ArenaPillar> pillars = ArenaStageGeometry.Pillars(feed.Days, d);
                Assert.AreEqual(Math.Min(d + 1, ArenaLayout.VisibleDays), pillars.Count);
                Assert.AreEqual(ArenaLayout.VisibleDays - 1, pillars[pillars.Count - 1].Slot);
                var visible = new List<ArenaDay>();
                foreach (ArenaPillar p in pillars) visible.Add(p.Day);
                ArenaPriceScale scale = ArenaPriceScale.For(visible);
                for (int k = 0; k < pillars.Count; k++)
                {
                    ArenaPillar p = pillars[k];
                    Assert.AreSame(feed.Days[d - pillars.Count + 1 + k], p.Day, "one pillar per day, in order");
                    Assert.AreEqual(scale.Height(p.Day.Close), p.Height);
                    Assert.AreEqual(p.Day.Close >= p.Day.Open, p.Up);
                    Assert.AreEqual(p.Up, p.UpBand > 0);
                    Assert.AreEqual(!p.Up, p.DownBox > 0);
                }
            }
        }

        // 右栏：「看」里的每个数是模型那一天看到的原数；选里亮的是目标档。
        // 得分是底座这一天的得分和累计。说明小字随训练设置变。
        // 回撤系数 0.5 → 「我的涨跌 − 0.5 × 回撤加深」；拿掉训练设置写「不知道训练时的设置」。
        [Test]
        public void TheLoopPanel_ShowsTheFeedsNumbers_AndTheScoreNoteFollowsTheTrainingSettings()
        {
            (ArenaRoundFeed feed, ArenaSession session) = Walk(ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0.5, false));
            var view = new ArenaView(null, null, null);
            view.ShowSession(session);
            int d = feed.Days.Count / 2;
            ArenaDay day = feed.Days[d];
            view.Show(Frame(session, feed, d), false);
            foreach (ObservationGroup g in ObservationGroups.For(session.ObservationSet))
            {
                if (g.Count != 1) continue;
                Assert.AreEqual(ArenaFormat.Raw(day.Observation[g.First]), view.Find("obs-" + g.Name).text, g.Name);
            }
            StringAssert.Contains(ArenaFormat.Percent(day.Agent.Position), view.Find("position-actual").text);
            Assert.AreEqual(ArenaFormat.Score(day.Reward.Value, 2), view.Find("reward-today").text);
            StringAssert.Contains(ArenaFormat.Score(day.RewardSum.Value, 1), view.Find("reward-total").text);
            Assert.AreEqual("我的涨跌 − 0.5 × 回撤加深", view.Find("reward-formula").text);
            Assert.AreEqual("my return − 0.5 × deeper drawdown", view.Find("reward-formula-en").text);

            (ArenaRoundFeed unknown, ArenaSession same) = Walk(ModelTrainingSettings.Unknown("no config-used.yaml next to the model"));
            view.Show(Frame(same, unknown, d), false);
            Assert.AreEqual("不知道训练时的设置", view.Find("reward-formula").text);
            Assert.AreEqual("training settings unknown", view.Find("reward-formula-en").text);
            Assert.AreEqual(ArenaTopBar.Blank, view.Find("reward-today").text);

            (ArenaRoundFeed rival, ArenaSession third) = Walk(ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0.5, true));
            view.Show(Frame(third, rival, d), false);
            Assert.AreEqual("我的涨跌 − 对手的涨跌 − 0.5 × 回撤加深", view.Find("reward-formula").text);
        }

        // 英文画面：开场页、比赛页、没有模型的提示上，所有的字都没有中文。
        // 比赛页每隔 7 天查一次；结算页和总分页建好时的字也一起查。
        [Test]
        public void InEnglishOnly_NoLabelOnTheScreenHasChinese()
        {
            ArenaLanguageMode before = ArenaLanguage.Current;
            ArenaLanguage.Current = ArenaLanguageMode.English;
            try
            {
                ModelTrainingSettings training = ModelTrainingSettings.FromConfig("hand-made config-used.yaml", 0, 0.5, false);
                (ArenaRoundFeed feed, ArenaSession session) = Walk(training);
                var view = new ArenaView(null, null, null);
                view.ShowSession(session);
                view.Intro.Show(session, feed, training);
                NoChinese(view.Root, "intro");
                for (int d = 0; d < feed.Days.Count; d += 7)
                {
                    view.Show(Frame(session, feed, d), false);
                    NoChinese(view.Root, $"day {d}");
                }
                view.ShowNoModel(ArenaController.MenuPath);
                NoChinese(view.Root, "no model");
            }
            finally
            {
                ArenaLanguage.Current = before;
            }
        }

        /// <summary>这个帮手把一块画面里所有的 Label 都查一遍，有中文就报出是哪一段。</summary>
        static void NoChinese(UnityEngine.UIElements.VisualElement element, string when)
        {
            if (element is UnityEngine.UIElements.Label label)
                Assert.IsFalse(ArenaTablesTests.HasChinese(label.text), $"{when}: {label.name}: {label.text}");
            foreach (UnityEngine.UIElements.VisualElement child in element.Children()) NoChinese(child, when);
        }

        // 还没有模型时：提示框用中英两种文字说去点哪个菜单。
        [Test]
        public void WithoutAModel_TheNoticeNamesTheMenuInBothLanguages()
        {
            var view = new ArenaView(null, null, null);
            view.ShowNoModel(ArenaController.MenuPath);
            Assert.IsTrue(view.NoticeShown);
            StringAssert.Contains(ArenaController.MenuPath, view.NoticeText.Zh);
            StringAssert.Contains(ArenaController.MenuPath, view.NoticeText.En);
            StringAssert.Contains("还没有选模型", view.NoticeText.Zh);
        }
    }
}
