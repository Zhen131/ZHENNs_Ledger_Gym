// 这个文件测一场完整的观战：挂上真模型，从第 1 回合开场起只按空格、让时钟自己走。
// 应该依次是三个回合的开场、观战、结算，最后是总分。
// 它存在是为了防流程走错站、开场时门槛还没有。
// 还防结算页和总分页上的数和底座或评估流水对不上。
// 还防从菜单跳到中间回合时，总分页把没走的回合当成走过。
// 读 GYM_ARENA_MODEL（dd-0.5-s4-20261203 的 .onnx）和 GYM_ARENA_EVAL_LOG（evaluations/log.csv），没设就报告为忽略。
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using Gym.Editor;
using Gym.Runtime.Arena;
using Gym.Runtime.Watch;
using NUnit.Framework;
using Unity.MLAgents;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Gym.Tests.PlayMode
{
    public class ArenaRoundsFlowTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-arena-rounds-flow-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            WatchModelMemory.Location = Path.Combine(folder, WatchModelMemory.FileName);
            ArenaController.RoundChoice = null;
        }

        [TearDown]
        public void TearDown()
        {
            WatchModelMemory.Location = null;
            ArenaController.RoundChoice = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (Academy.IsInitialized) Academy.Instance.AutomaticSteppingEnabled = true;
        }

        /// <summary>这个帮手记住模型、打开新观战场景，等它开始看。</summary>
        static IEnumerator Watch(string model, Action<ArenaController> found)
        {
            WatchSetup.Remember(model);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(GymSceneBuilder.ArenaScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            ArenaController controller = null;
            for (int i = 0; i < 100 && (controller == null || controller.ShownFeed == null); i++)
            {
                yield return null;
                controller = Object.FindFirstObjectByType<ArenaController>();
            }
            Assert.IsTrue(controller.IsWatching, "the model is attached");
            controller.ManualClock = true;
            found(controller);
        }

        /// <summary>
        /// 这个帮手只按空格、让时钟自己走（每次拨 0.25 秒），一直走到总分页；交出依次到过的每一站。
        /// 每到一站先交给 <paramref name="atStop"/> 查。
        /// </summary>
        static IEnumerator WalkToTheEnd(ArenaController controller, List<string> stops, Action<ArenaStop> atStop)
        {
            for (int guard = 0; guard < 200000; guard++)
            {
                ArenaStop at = controller.Stop;
                if (stops.Count == 0 || stops[stops.Count - 1] != at.ToString())
                {
                    stops.Add(at.ToString());
                    atStop(at);
                }
                if (at.Phase == ArenaPhase.Final) yield break;
                if (at.Phase == ArenaPhase.Watch) controller.Playback.Advance(WatchPlayback.MaxCatchUpSeconds);
                else controller.Next();
                if (guard % 400 == 0) yield return null;
            }
            Assert.Fail("the match never reached the final score");
        }

        // 从第 1 回合开场只按空格走到底：开场 → 观战 → 结算，三个回合，最后总分。
        // 第 1 回合开场时，任务栏另两个回合的门槛已经写着（取自先跑好的对手）。
        // 每个结算页七行的数都等于底座的结算单；收益、回撤、买卖笔数、手续费和评估流水逐字相同；印章等于底座判的。
        // 总分页两边总分、谁赢等于底座的三回合总账。开场的动效和盖章没播完时按空格，照样往下走。
        [UnityTest]
        public IEnumerator SpaceOnly_WalksTheWholeMatch_AndEveryPageMatchesTheFeedAndTheLog()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            string log = ArenaModelForTests.EvalLogOrIgnore();
            using var logs = new LogGuard();
            ArenaController controller = null;
            yield return Watch(model, c => controller = c);
            ArenaView view = controller.View;
            string runId = Path.GetFileName(Path.GetDirectoryName(model));
            Assert.IsTrue(controller.Match.Previewed, "the three rivals are run before the first intro");
            for (int r = 1; r < 3; r++)
                StringAssert.StartsWith(ArenaPages.GateShort(ArenaRounds.All[r].Threshold, controller.Match.Threshold(r)).Zh,
                    view.Find($"mission-{r}-state").text, $"round {r + 1} line on the first intro");
            Assert.IsNotNull(controller.Match.Threshold(2), "the bull line is known before round 1 starts");

            var stops = new List<string>();
            var csv = new List<string>();
            yield return WalkToTheEnd(controller, stops, at =>
            {
                if (at.Phase == ArenaPhase.Intro)
                {
                    // 第一个开场在打开场景时就开始播了，等到这里早播完；后面的开场是空格刚换过来的
                    if (at.Round > 0) Assert.IsTrue(view.Intro.SlideIn.Running, $"{at}: the intro motion is still running when space is pressed");
                    StringAssert.Contains(ArenaPages.MissionWords(ArenaRounds.All[at.Round].Threshold, controller.Match.Threshold(at.Round)).mission.En,
                        view.Find("intro-mission-en").text);
                }
                if (at.Phase != ArenaPhase.Result) return;
                Assert.IsTrue(view.Result.StampPress.Running, $"{at}: the stamp is still pressing when space is pressed");
                ArenaRoundReport report = controller.Match.Report(at.Round);
                Assert.AreSame(controller.Feed.LastReport, report);
                ArenaWords stamp = ArenaPages.VerdictWords(report.Score.Verdict);
                Assert.AreEqual(stamp.Zh, view.Find("result-stamp-zh").text);
                int decimals = ArenaFormat.ScoreDecimals(report.Agent.RoundScore, report.Opponent.RoundScore);
                var expected = new[]
                {
                    (ArenaFormat.Money(report.Agent.FinalEquity), ArenaFormat.Money(report.Opponent.FinalEquity)),
                    (ArenaFormat.SignedPercent(report.Agent.Return, 2), ArenaFormat.SignedPercent(report.Opponent.Return, 2)),
                    (ArenaFormat.Percent(report.Agent.MaxDrawdown, 2), ArenaFormat.Percent(report.Opponent.MaxDrawdown, 2)),
                    (ArenaFormat.Count(report.Agent.DialChanges), ArenaFormat.Count(report.Opponent.DialChanges)),
                    (ArenaFormat.Count(report.Agent.Trades), ArenaFormat.Count(report.Opponent.Trades)),
                    (ArenaFormat.Fee(report.Agent.FeesPaid), ArenaFormat.Fee(report.Opponent.FeesPaid)),
                    (ArenaFormat.Plain(report.Agent.RoundScore, decimals), ArenaFormat.Plain(report.Opponent.RoundScore, decimals)),
                };
                for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], view.Result.Row(i), $"{at}: row {i}");

                string segment = report.Round.Name;
                Dictionary<string, string> agentRow = ArenaModelForTests.LatestRow(log, row => row["kind"] == "agent" && row["model_run_id"] == runId &&
                                                                                          ArenaModelForTests.Btc0001(row, segment));
                Dictionary<string, string> rivalRow = ArenaModelForTests.LatestRow(log, row => row["kind"] == "baseline" &&
                                                                                          row["policy"] == Baselines.ConstantMix50Name &&
                                                                                          ArenaModelForTests.Btc0001(row, segment));
                Assert.AreEqual(agentRow["total_return"], EvaluationLog.Number(report.Agent.Return), $"{segment} agent return");
                Assert.AreEqual(agentRow["max_drawdown"], EvaluationLog.Number(report.Agent.MaxDrawdown), $"{segment} agent max drawdown");
                Assert.AreEqual(agentRow["trades"], EvaluationLog.Number(report.Agent.Trades), $"{segment} agent trades");
                Assert.AreEqual(agentRow["fees_paid"], EvaluationLog.Number(report.Agent.FeesPaid), $"{segment} agent fees");
                Assert.AreEqual(rivalRow["total_return"], EvaluationLog.Number(report.Opponent.Return), $"{segment} rival return");
                Assert.AreEqual(rivalRow["max_drawdown"], EvaluationLog.Number(report.Opponent.MaxDrawdown), $"{segment} rival max drawdown");
                Assert.AreEqual(rivalRow["trades"], EvaluationLog.Number(report.Opponent.Trades), $"{segment} rival trades");
                Assert.AreEqual(rivalRow["fees_paid"], EvaluationLog.Number(report.Opponent.FeesPaid), $"{segment} rival fees");
                TestContext.WriteLine($"{segment}: {report.Score.Verdict}, agent {EvaluationLog.Number(report.Agent.Return)} / " +
                                      $"{EvaluationLog.Number(report.Agent.MaxDrawdown)}, trades {report.Agent.Trades}, fees {EvaluationLog.Number(report.Agent.FeesPaid)}");
            });
            CollectionAssert.AreEqual(new[]
            {
                "Intro 0", "Watch 0", "Result 0", "Intro 1", "Watch 1", "Result 1", "Intro 2", "Watch 2", "Result 2", "Final 2",
            }, stops);

            ArenaTrio trio = controller.Match.Trio();
            Assert.IsNotNull(trio);
            Assert.AreEqual(ArenaFormat.Plain((double)trio.AgentTotalRounded, ArenaScore.Decimals), view.Find("final-agent-total").text);
            Assert.AreEqual(ArenaFormat.Plain((double)trio.OpponentTotalRounded, ArenaScore.Decimals), view.Find("final-rival-total").text);
            Assert.AreEqual(trio.Winner == ArenaWinner.Agent ? DisplayStyle.Flex : DisplayStyle.None, view.Find("final-agent-win").style.display.value);
            Assert.AreEqual(trio.Winner == ArenaWinner.Opponent ? DisplayStyle.Flex : DisplayStyle.None, view.Find("final-rival-win").style.display.value);
            Assert.AreEqual(DisplayStyle.None, view.Find("final-missing").style.display.value);
            TestContext.WriteLine($"total: agent {trio.AgentTotalRounded}, rival {trio.OpponentTotalRounded}, winner {trio.Winner}");
            logs.AssertNoErrors();
        }

        // 从菜单跳到第 2 回合走到底：总分页上第 1 回合是横线、写「没走」。
        // 两边总分是横线，不贴「赢」，写明还有回合没走。
        // 再按 R：回到第 1 回合开场，之前的结算单清掉。
        [UnityTest]
        public IEnumerator JumpingToRoundTwo_LeavesRoundOneBlankOnTheFinalPage()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            using var logs = new LogGuard();
            ArenaController.RoundChoice = ArenaRounds.Recovery.Name;
            ArenaController controller = null;
            yield return Watch(model, c => controller = c);
            Assert.AreEqual("Intro 1", controller.Stop.ToString());
            var stops = new List<string>();
            yield return WalkToTheEnd(controller, stops, _ => { });
            CollectionAssert.AreEqual(new[] { "Intro 1", "Watch 1", "Result 1", "Intro 2", "Watch 2", "Result 2", "Final 2" }, stops);
            ArenaView view = controller.View;
            Assert.IsNull(controller.Match.Report(0));
            Assert.AreEqual(ArenaTopBar.Blank, view.Find("final-agent-0-0").text);
            StringAssert.Contains(ArenaText.Get(ArenaTextKey.NotPlayed).Zh, view.Find("final-verdict-0").text);
            Assert.AreEqual(ArenaTopBar.Blank, view.Find("final-agent-total").text);
            Assert.AreEqual(DisplayStyle.None, view.Find("final-agent-win").style.display.value);
            Assert.AreEqual(DisplayStyle.None, view.Find("final-rival-win").style.display.value);
            Assert.AreEqual(DisplayStyle.None, view.Find("final-tie").style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, view.Find("final-missing").style.display.value);

            controller.Press(ArenaCommand.Restart);
            yield return null;
            Assert.AreEqual("Intro 0", controller.Stop.ToString());
            Assert.IsNull(controller.Match.Report(1), "the reports are cleared");
            Assert.AreSame(ArenaRounds.Bear, controller.Feed.Round);
            logs.AssertNoErrors();
        }
    }
}
#endif
