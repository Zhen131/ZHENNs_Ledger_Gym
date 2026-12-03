// 这个文件测开场、结算、总分三页和六个动效。
// 动效什么时候开始、多久停、停在哪，动效不改任何数。
// 还有给最长的数时，三页上和舞台上的字框互不相叠。
// 它存在是为了防动效改了数或停不下来、长数字把字挤到一起。
// 第 67 批顶栏就出过这种事。
// 用手造的 K 线走回合，不用模型；打开新观战场景只是为了让画面真的排版、量得出字框。
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using Gym.Editor;
using Gym.Runtime.Arena;
using Gym.Runtime.Watch;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Gym.Tests.PlayMode
{
    public class ArenaRoundsViewTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-arena-rounds-view-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            WatchModelMemory.Location = Path.Combine(folder, WatchModelMemory.FileName);
            ArenaController.RoundChoice = null;
        }

        [TearDown]
        public void TearDown()
        {
            WatchModelMemory.Location = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        /// <summary>这个帮手打开新观战场景（没有模型），交出画面。</summary>
        static IEnumerator LoadView(Action<ArenaController> found)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(GymSceneBuilder.ArenaScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 5; i++) yield return null;
            found(Object.FindFirstObjectByType<ArenaController>());
        }

        static ArenaFrame Frame(ArenaSession session, ArenaRoundFeed feed, int day) =>
            new ArenaFrame(session, feed, day, new ArenaStatus(true, false, 2));

        static int FirstDay(ArenaRoundFeed feed, Func<ArenaDay, bool> wanted)
        {
            for (int d = 1; d < feed.Days.Count; d++)
                if (wanted(feed.Days[d])) return d;
            Assert.Fail("the hand-made walk has no such day");
            return -1;
        }


        // 开场：一打开，两边在屏幕外（智能体在左边 900 像素外、对手在右边），VS 还没落；
        // 0.5 秒后两边到位、VS 开始落；再 0.35 秒 VS 也到位。前后每一段字都不变。
        [UnityTest]
        public IEnumerator TheIntro_SlidesInThenDropsTheVs_AndKeepsItsWords()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            ArenaRoundFeed preview = ArenaHandMade.Walk(0);
            view.Intro.Show(ArenaHandMade.Session(0), preview, preview.Training);
            string[] names = { "intro-round", "intro-title", "intro-facts", "intro-steps", "intro-sees", "intro-picks", "intro-mission-zh" };
            var before = new List<string>();
            foreach (string n in names) before.Add(view.Find(n).text);
            Assert.IsTrue(view.Intro.SlideIn.Running);
            Assert.AreEqual(-ArenaMotion.SlideInFrom, view.Root.Q("intro-agent").style.translate.value.x.value, 1e-3);
            Assert.AreEqual(ArenaMotion.SlideInFrom, view.Root.Q("intro-rival").style.translate.value.x.value, 1e-3);
            Assert.AreEqual(0f, view.Root.Q("intro-vs").style.opacity.value);
            view.Intro.Tick(ArenaMotion.SlideInSeconds);
            Assert.IsFalse(view.Intro.SlideIn.Running);
            Assert.IsTrue(view.Intro.VsDrop.Running);
            Assert.AreEqual(0f, view.Root.Q("intro-agent").style.translate.value.x.value, 1e-3);
            view.Intro.Tick(ArenaMotion.VsDropSeconds);
            Assert.IsFalse(view.Intro.VsDrop.Running);
            Assert.AreEqual(0f, view.Root.Q("intro-vs").style.translate.value.y.value, 1e-3);
            for (int i = 0; i < names.Length; i++) Assert.AreEqual(before[i], view.Find(names[i]).text, names[i]);
            StringAssert.Contains("500,000", view.Find("intro-steps").text);
            StringAssert.Contains(ArenaFormat.Percent(preview.ThresholdValue.Value, 2), view.Find("intro-mission-zh").text);
        }

        // 掉血：前一天血量 1 − 回撤，今天回撤更深。浅色那一段先停在前一天的长度 0.3 秒，再用 0.5 秒缩到今天的血量；
        // 熊市里今天判了出局：血条从蓝色用 0.6 秒变成灰色。顶栏的数前后不变。
        [UnityTest]
        public IEnumerator TheHealthBar_LeavesATrailThenShrinks_AndTurnsGreyWhenKnockedOut()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            ArenaSession session = ArenaHandMade.Session(0);
            ArenaRoundFeed feed = ArenaHandMade.Walk(0);
            view.ShowSession(session);
            int hurt = FirstDay(feed, d => d.Agent.Drawdown > 0.01 && d.Agent.Drawdown > feed.Days[d.Number - 1].Agent.Drawdown);
            view.Show(Frame(session, feed, hurt - 1), false);
            view.Show(Frame(session, feed, hurt), true);
            string equity = view.Find("agent-equity").text;
            Assert.IsTrue(view.Top.AgentHealthTrail.Running);
            Assert.AreEqual(1 - feed.Days[hurt - 1].Agent.Drawdown, view.Top.AgentTrailShown, 1e-5);
            view.Tick(ArenaMotion.HealthHoldSeconds * 0.9f);
            Assert.AreEqual(1 - feed.Days[hurt - 1].Agent.Drawdown, view.Top.AgentTrailShown, 1e-5, "still held");
            view.Tick(ArenaMotion.HealthHoldSeconds * 0.1f + ArenaMotion.HealthShrinkSeconds + 0.001f);
            Assert.IsFalse(view.Top.AgentHealthTrail.Running);
            Assert.AreEqual(1 - feed.Days[hurt].Agent.Drawdown, view.Top.AgentTrailShown, 1e-5);
            Assert.AreEqual(equity, view.Find("agent-equity").text);

            int knocked = FirstDay(feed, d => d.VerdictSoFar == ArenaVerdict.Fail);
            Assert.AreNotEqual(ArenaVerdict.Fail, feed.Days[knocked - 1].VerdictSoFar);
            view.Show(Frame(session, feed, knocked - 1), false);
            Assert.AreEqual(ArenaPalette.Agent, view.Top.AgentHealthColor);
            view.Show(Frame(session, feed, knocked), true);
            Assert.IsTrue(view.Top.AgentKnockOut.Running);
            view.Tick(ArenaMotion.KnockOutSeconds);
            Assert.IsFalse(view.Top.AgentKnockOut.Running);
            Assert.AreEqual(ArenaPalette.KnockedOut, view.Top.AgentHealthColor);
            view.Show(Frame(session, feed, knocked + 1), true);
            Assert.AreEqual(ArenaPalette.KnockedOut, view.Top.AgentHealthColor, "stays grey");
        }

        // 反超：领先和落后互换的那一天，资产对比闪一下、冒出「反超 OVERTAKE」，0.9 秒后都看不见了；领先多少钱那行字不变。
        // 换档：小人跳道 0.4 秒，跳完站在新的道上。
        [UnityTest]
        public IEnumerator TheOvertakeFlash_AndTheLaneJump_StartAndStop()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            ArenaSession session = ArenaHandMade.Session(0);
            ArenaRoundFeed feed = ArenaHandMade.Walk(0);
            view.ShowSession(session);
            int swap = FirstDay(feed, d => d.Overtook);
            view.Show(Frame(session, feed, swap - 1), false);
            view.Show(Frame(session, feed, swap), true);
            string lead = view.Find("lead").text;
            Assert.IsTrue(view.Bottom.Overtaking.Running);
            StringAssert.Contains(ArenaText.Get(ArenaTextKey.Overtake).En, view.Find("race-overtake").text);
            Assert.Greater(view.Find("race-overtake").style.opacity.value, 0f);
            view.Tick(ArenaMotion.OvertakeSeconds);
            Assert.IsFalse(view.Bottom.Overtaking.Running);
            Assert.AreEqual(0f, view.Find("race-overtake").style.opacity.value);
            Assert.AreEqual(lead, view.Find("lead").text);

            int shift = FirstDay(feed, d => d.Changed);
            view.Show(Frame(session, feed, shift - 1), false);
            view.Show(Frame(session, feed, shift), true);
            Assert.IsTrue(view.Overlay.Jumping);
            view.Tick(ArenaMotion.JumpSeconds);
            Assert.IsFalse(view.Overlay.Jumping);
            Assert.AreEqual(ArenaStageGeometry.LaneOf(session.Levels, feed.Days[shift].Level), view.Overlay.AgentLane);
        }

        // 结算：一打开印章放大、透明，0.35 秒后盖定（1 倍、不透明）；七行的字前后不变。
        [UnityTest]
        public IEnumerator TheStamp_PressesDownInATimeAndKeepsTheTable()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            (ArenaMatch match, ArenaRoundFeed[] feeds) = ArenaHandMade.Match();
            view.Result.Show(ArenaHandMade.Session(0), match.Report(0), match, feeds[0].Days.Count);
            var rows = new List<(string, string)>();
            for (int i = 0; i < 7; i++) rows.Add(view.Result.Row(i));
            VisualElement stamp = view.Root.Q("result-stamp");
            Assert.IsTrue(view.Result.StampPress.Running);
            Assert.AreEqual(ArenaMotion.StampFromScale, stamp.style.scale.value.value.x, 1e-4);
            view.Tick(ArenaMotion.StampSeconds);
            Assert.IsFalse(view.Result.StampPress.Running);
            Assert.AreEqual(1f, stamp.style.scale.value.value.x, 1e-4);
            Assert.AreEqual(1f, stamp.style.opacity.value, 1e-4);
            for (int i = 0; i < 7; i++) Assert.AreEqual(rows[i], view.Result.Row(i));
            Assert.AreEqual(ArenaFormat.Money(match.Report(0).Agent.FinalEquity), view.Result.Row(0).agent);
        }

        // 给最长的数（资产 $999,999、收益 +99999.99%、手续费 $99,999.99、得分 −999.99；开局只有 $10,000）：
        // 结算页每一行名目和两边的数互不相叠、都在表里；两句话在各自的卡片里；底下三块进度牌里回合名和门槛不相叠。
        [UnityTest]
        public IEnumerator TheResultPage_KeepsItsTextsApart_WithTheLongestNumbers()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            ArenaSession session = controller.Session;
            ArenaMatch match = HugeMatch(out ArenaRoundReport huge);
            view.Result.Show(session, huge, match, 609);
            view.FinishMotion();
            for (int i = 0; i < 5; i++) yield return null;
            Rect table = view.Root.Q("result-table").worldBound;
            for (int i = 0; i < 7; i++)
            {
                VisualElement row = view.Root.Q($"result-row-{i}");
                Rect label = row[0][0].worldBound, agent = view.Find($"result-agent-{i}").worldBound, rival = view.Find($"result-rival-{i}").worldBound;
                Apart(label, agent, $"row {i}: name and agent");
                Apart(row[0][1].worldBound, agent, $"row {i}: English name and agent");
                Apart(agent, rival, $"row {i}: agent and rival");
                Inside(rival, table, $"row {i}: rival inside the table");
            }
            foreach (string who in new[] { "result-agent-says", "result-rival-says" })
            {
                Rect card = view.Root.Q(who).worldBound;
                Inside(view.Find(who + "-zh").worldBound, card, who);
                Inside(view.Find(who + "-en").worldBound, card, who);
            }
            for (int i = 0; i < 3; i++)
            {
                VisualElement chip = view.Root.Q($"result-chips-{i}");
                Apart(chip[1].worldBound, view.Find($"result-chips-{i}-state").worldBound, $"chip {i}");
                Inside(view.Find($"result-chips-{i}-state").worldBound, chip.worldBound, $"chip {i}");
            }
            Apart(view.Find("result-margin").worldBound, view.Root.Q("result-table").worldBound, "the margin note stays left of the table");
        }

        // 开场和总分给最长的数：开场两边的资料表不相叠、首尾价格那一行在屏幕里；
        // 总分两张大牌上名字和总分（−999.9999）不相叠、都在牌里。
        [UnityTest]
        public IEnumerator TheIntroAndTheFinalPage_KeepTheirTextsApart_WithTheLongestNumbers()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            ArenaSession session = controller.Session;
            ArenaRoundFeed preview = ArenaHandMade.Walk(1);
            view.Intro.Show(new ArenaSession(ArenaRounds.Recovery, session.Segments, "", session.Symbol, session.Levels, session.Band,
                session.ObservationSet), preview, ModelTrainingSettings.FromConfig("x", 0, 0, false, 999999999));
            view.FinishMotion();
            for (int i = 0; i < 5; i++) yield return null;
            Apart(view.Root.Q("intro-agent").worldBound, view.Root.Q("intro-rival").worldBound, "the two sides");
            Inside(view.Find("intro-facts").worldBound, view.Root.worldBound, "the price line");
            Inside(view.Find("intro-title").worldBound, view.Root.worldBound, "the round title");
            Apart(view.Root.Q("intro-agent").worldBound, view.Root.Q("intro-mission").worldBound, "agent facts and mission");

            ArenaMatch match = HugeMatch(out _);
            view.Final.Show(session, match);
            for (int i = 0; i < 5; i++) yield return null;
            for (int r = 0; r < 3; r++)
            {
                Rect[] cells = new Rect[6];
                for (int i = 0; i < 3; i++)
                {
                    cells[i] = RightText(view.Find($"final-agent-{r}-{i}"));
                    cells[3 + i] = RightText(view.Find($"final-rival-{r}-{i}"));
                }
                for (int a = 0; a < 6; a++)
                for (int b = a + 1; b < 6; b++) Apart(cells[a], cells[b], $"final row {r}: cells {a} and {b}");
                Apart(view.Find($"final-verdict-{r}").worldBound, cells[0], $"final row {r}: gate and agent return");
                // 最深回撤和得分之间至少留出固定的间隔（按画面缩放换算，字框取整允许差 2 像素）
                float scale = view.Root.worldBound.width / ArenaLayout.ScreenWidth;
                Assert.GreaterOrEqual(cells[2].xMin - cells[1].xMax, ArenaLayout.Final.ScoreGap * scale - 2, $"final row {r}: agent gap");
                Assert.GreaterOrEqual(cells[5].xMin - cells[4].xMax, ArenaLayout.Final.ScoreGap * scale - 2, $"final row {r}: rival gap");
            }
            foreach (string who in new[] { "final-agent", "final-rival" })
            {
                VisualElement card = view.Root.Q(who);
                Rect total = view.Find(who + "-total").worldBound;
                Inside(total, card.worldBound, who + " total");
                foreach (VisualElement child in card.Children())
                    if (child.name != who + "-total" && !(child is Image)) Apart(child.worldBound, total, who + ": name and total");
            }
        }

        // 换档那句话（第 7 天换回 70%）在小人头上，不盖住道上的 70%、50%、30%。
        [UnityTest]
        public IEnumerator TheShiftBubble_DoesNotCoverTheLaneLabels()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            ArenaSession session = ArenaHandMade.Session(0);
            ArenaRoundFeed feed = ArenaHandMade.Walk(0);
            view.ShowSession(session);
            for (int d = 0; d < feed.Days.Count; d++)
            {
                view.Show(Frame(session, feed, d), false);
                if (!feed.Days[d].Changed) continue;
                view.FinishMotion();
                for (int i = 0; i < 3; i++) yield return null;
                view.Show(Frame(session, feed, d), false);
                yield return null;
                Rect bubble = view.Find("shift-bubble").worldBound;
                Assert.Greater(bubble.width, 0, $"day {d}: the bubble is shown");
                for (int lane = 0; lane < 3; lane++) Apart(bubble, view.Find($"lane-{lane}").worldBound, $"day {d}: bubble and lane {lane}");
            }
        }

        // 天天换档（30%、70% 轮着来）：画到最后一天，写了字的旗字框两两不相交；压住的那些只留不带字的小旗块。
        [UnityTest]
        public IEnumerator CrowdedFlags_OnlyTheOnesThatFitGetWords()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            ArenaSession session = ArenaHandMade.Session(0);
            ArenaRoundFeed feed = ArenaHandMade.Walk(0, decision => decision % 2 == 0 ? 0 : 2);
            view.ShowSession(session);
            view.Show(Frame(session, feed, feed.Days.Count - 1), false);
            view.FinishMotion();
            for (int i = 0; i < 3; i++) yield return null;
            var labels = new List<Rect>();
            int blocks = 0;
            foreach (int day in view.Overlay.FlagDays)
            {
                Label label = view.Find($"flag-{day}");
                if (label != null) labels.Add(label.worldBound);
                else if (view.Root.Q($"flag-block-{day}") != null) blocks++;
            }
            Assert.Greater(labels.Count, 1, "some flags keep their words");
            Assert.Greater(blocks, 0, "the crowded ones are plain blocks");
            Assert.AreEqual(view.Overlay.FlagDays.Count, labels.Count + blocks);
            for (int a = 0; a < labels.Count; a++)
            for (int b = a + 1; b < labels.Count; b++) Apart(labels[a], labels[b], $"flags {a} and {b}");
            int last = feed.Days.Count - 1;
            Assert.IsNotNull(view.Find($"flag-{view.Overlay.FlagDays[view.Overlay.FlagDays.Count - 1]}"), "the newest flag has words");
            Assert.Greater(last, 0);
        }

        // 结算页任务下面那一条按门槛种类画：熊市血条（1 − 最深回撤）带出局线；回暖不画；
        // 牛市收益条照 ArenaPages.MissionBar。同一张结算单，结算页和总分页的得分写法一样（同一处定的小数位）。
        [UnityTest]
        public IEnumerator TheMissionBar_AndTheScoreDecimals_FollowTheRules()
        {
            ArenaController controller = null;
            yield return LoadView(c => controller = c);
            ArenaView view = controller.View;
            (ArenaMatch match, ArenaRoundFeed[] feeds) = ArenaHandMade.Match();
            ArenaSession session = ArenaHandMade.Session(0);
            for (int r = 0; r < 3; r++)
            {
                ArenaRoundReport report = match.Report(r);
                view.Result.Show(session, report, match, feeds[r].Days.Count);
                VisualElement bar = view.Root.Q("result-bar");
                if (report.Round.Threshold == ArenaThresholdKind.None)
                {
                    Assert.AreEqual(DisplayStyle.None, bar.style.display.value, "no bar without a line");
                    continue;
                }
                Assert.AreEqual(DisplayStyle.Flex, bar.style.display.value);
                (double fill, double? line) expected = ArenaPages.MissionBar(report.Round.Threshold, report.Agent.Return, report.Agent.MaxDrawdown,
                    report.Score.ThresholdValue);
                Assert.AreEqual(100 * expected.fill, view.Root.Q("result-bar-fill").style.width.value.value, 1e-3, report.Round.Name);
                // 收益和收益线都不是正数时（手造的牛市一路跌）条是空的、不画虚线
                VisualElement line = view.Root.Q("result-bar-line");
                if (!expected.line.HasValue) Assert.AreEqual(DisplayStyle.None, line.style.display.value, report.Round.Name);
                else Assert.AreEqual(100 * expected.line.Value, line.style.left.value.value, 1e-3, report.Round.Name);
            }
            view.Final.Show(session, match);
            for (int r = 0; r < 3; r++)
            {
                view.Result.Show(session, match.Report(r), match, feeds[r].Days.Count);
                Assert.AreEqual(view.Result.Row(6).agent, view.Find($"final-agent-{r}-2").text, $"round {r}");
                Assert.AreEqual(view.Result.Row(6).rival, view.Find($"final-rival-{r}-2").text, $"round {r}");
            }
        }

        /// <summary>这个帮手造一场三个回合都走完、每个数都取最长的样子；交出第二回合那张结算单。</summary>
        static ArenaMatch HugeMatch(out ArenaRoundReport recovery)
        {
            var match = new ArenaMatch();
            recovery = null;
            foreach (ArenaRound round in ArenaRounds.All)
            {
                var score = new ArenaRoundScore(round, -9.999999, 0.01, -9.999998, 0.01);
                var metrics = new EpisodeMetrics(999.9999, 0.9999, 0, 99999, 0, 0, 99999.99, 0, 0, 0, 10000, 999999.4);
                var report = new ArenaRoundReport(score, new ArenaSideResult(metrics, 99999, -999.99), new ArenaSideResult(metrics, 99999, -999.98));
                match.Finished(report);
                if (round == ArenaRounds.Recovery) recovery = report;
            }
            return match;
        }

        /// <summary>
        /// 这个帮手量一段靠右排的字真正占的框：字的宽度按字体量，贴着内容区的右边。
        /// 格子比字宽时，格子的框不等于字的框，所以要这样量。
        /// </summary>
        static Rect RightText(Label label)
        {
            Rect content = label.LocalToWorld(label.contentRect);
            float k = content.width / Mathf.Max(1e-3f, label.contentRect.width);
            float width = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * k;
            return new Rect(content.xMax - width, content.y, width, content.height);
        }

        /// <summary>这个帮手断言两个字框不相交（允许贴边 1 像素）。</summary>
        static void Apart(Rect a, Rect b, string what)
        {
            Assert.Greater(a.width, 0, what + ": laid out");
            Assert.Greater(b.width, 0, what + ": laid out");
            bool overlap = a.xMin < b.xMax - 1 && b.xMin < a.xMax - 1 && a.yMin < b.yMax - 1 && b.yMin < a.yMax - 1;
            Assert.IsFalse(overlap, $"{what}: {a} and {b} overlap");
        }

        /// <summary>这个帮手断言一个字框在另一个框里（允许差 1 像素）。</summary>
        static void Inside(Rect inner, Rect outer, string what)
        {
            Assert.Greater(inner.width, 0, what + ": laid out");
            Assert.IsTrue(inner.xMin >= outer.xMin - 1 && inner.xMax <= outer.xMax + 1 && inner.yMin >= outer.yMin - 1 && inner.yMax <= outer.yMax + 1,
                $"{what}: {inner} is not inside {outer}");
        }
    }
}
#endif
