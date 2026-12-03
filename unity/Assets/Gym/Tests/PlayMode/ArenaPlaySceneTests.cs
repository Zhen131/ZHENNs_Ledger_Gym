// 这个文件测试玩场景：挂真模型时三方比，没模型时两方比，都能从倒数走到结算。
// 它存在是为了防智能体在试玩里的数和观战底座、评估流水对不上。
// 还防人一个键都不按时和对手不一样，以及没选模型时流程卡住。另测观战里动效没播完时按暂停，流程照常往下走。
// 读 GYM_ARENA_MODEL（dd-0.5-s4-20261203 的 .onnx）和 GYM_ARENA_EVAL_LOG（evaluations/log.csv），没设就报告为忽略。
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
using Unity.MLAgents;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Gym.Tests.PlayMode
{
    public class ArenaPlaySceneTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-arena-play-tests-" + Guid.NewGuid().ToString("N"));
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

        /// <summary>这个帮手打开试玩场景，等它开好局，交出总控（时钟改成手拨，从倒数重新开始）。</summary>
        static IEnumerator OpenPlay(Action<ArenaPlayController> found)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(GymSceneBuilder.ArenaPlayScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            ArenaPlayController controller = null;
            for (int i = 0; i < 100 && (controller == null || controller.Game == null); i++)
            {
                yield return null;
                controller = Object.FindFirstObjectByType<ArenaPlayController>();
            }
            Assert.IsNotNull(controller?.Game, "the play has started");
            // 打开场景到这里，真时钟可能已经走过倒数；手拨时钟以后按 R 从倒数重来
            controller.ManualClock = true;
            controller.Press(ArenaCommand.Restart);
            found(controller);
        }

        /// <summary>这个帮手只让时钟自己走（每次拨 0.25 秒），从倒数走到结算。</summary>
        static IEnumerator ClockToTheResult(ArenaPlayController controller)
        {
            Assert.AreEqual(ArenaPlayPhase.Countdown, controller.Phase);
            Assert.IsTrue(controller.View.CountdownShown);
            Assert.AreEqual("3", controller.View.CountdownText);
            for (int guard = 0; guard < 100000; guard++)
            {
                if (controller.Phase == ArenaPlayPhase.Result) yield break;
                controller.Tick((float)WatchPlayback.MaxCatchUpSeconds);
                if (guard % 400 == 0) yield return null;
            }
            Assert.Fail("the play never reached the result");
        }

        // 挂上 dd-0.5-s4-20261203 试玩熊市，一个键都不按、只让时钟走。
        // 智能体每天的资产、收益、最深回撤、档位，和观战同一回合底座给的逐位相同；年底收益和最深回撤和评估流水那一行逐字相同。
        // 人每天的资产和对手逐位相同；结算页三列七行等于两张结算单，印章等于底座对人判的结果。
        [UnityTest]
        public IEnumerator RealModel_ThreeSides_AgentMatchesTheWatchAndTheLog_AndThePersonWithoutKeysIsTheRival()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            string log = ArenaModelForTests.EvalLogOrIgnore();
            using var logs = new LogGuard();
            WatchSetup.Remember(model);
            ArenaPlayController play = null;
            yield return OpenPlay(c => play = c);
            Assert.IsTrue(play.Game.HasAgent, "the remembered model plays");
            IReadOnlyList<ArenaDay> agentDays = play.Game.AgentDays;
            yield return ClockToTheResult(play);

            IReadOnlyList<ArenaDay> mine = play.Game.Player.Feed.Days;
            Assert.AreEqual(agentDays.Count, mine.Count);
            for (int d = 0; d < mine.Count; d++)
            {
                Assert.IsTrue(Same(mine[d].Opponent.Equity, mine[d].Agent.Equity), $"day {d}: no keys, the person is the rival");
                Assert.IsTrue(Same(mine[d].Opponent.Equity, agentDays[d].Opponent.Equity), $"day {d}: one rival for both");
            }
            string runId = Path.GetFileName(Path.GetDirectoryName(model));
            ArenaRoundReport agentReport = play.Game.AgentReport;
            Dictionary<string, string> row = ArenaModelForTests.LatestRow(log, r => r["kind"] == "agent" && r["model_run_id"] == runId &&
                                                                                    ArenaModelForTests.Btc0001(r, ArenaRounds.Bear.Name));
            Assert.AreEqual(row["total_return"], EvaluationLog.Number(agentReport.Agent.Return));
            Assert.AreEqual(row["max_drawdown"], EvaluationLog.Number(agentReport.Agent.MaxDrawdown));

            ArenaRoundReport mineReport = play.PlayerReport;
            Assert.AreEqual(ArenaPages.VerdictWords(mineReport.Score.Verdict).Zh, play.View.Find("play-result-stamp-zh").text);
            ArenaSideResult[] sides = { mineReport.Agent, agentReport.Agent, mineReport.Opponent };
            for (int c = 0; c < sides.Length; c++)
            {
                Assert.AreEqual(ArenaFormat.Money(sides[c].FinalEquity), play.View.Result.Cell(0, c), $"column {c}");
                Assert.AreEqual(ArenaFormat.Percent(sides[c].MaxDrawdown, 2), play.View.Result.Cell(2, c), $"column {c}");
            }

            // 观战同一个模型、同一回合：底座每天给的数和试玩里智能体那一份逐位相同
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(GymSceneBuilder.ArenaScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            ArenaController watch = null;
            for (int i = 0; i < 100 && (watch == null || watch.ShownFeed == null); i++)
            {
                yield return null;
                watch = Object.FindFirstObjectByType<ArenaController>();
            }
            watch.ManualClock = true;
            watch.Next();
            watch.Press(ArenaCommand.Pause);
            while (!watch.Playback.Finished) watch.Press(ArenaCommand.StepOne);
            IReadOnlyList<ArenaDay> watched = watch.Feed.LastRound.Days;
            Assert.AreEqual(watched.Count, agentDays.Count);
            for (int d = 0; d < watched.Count; d++)
            {
                Assert.IsTrue(Same(watched[d].Agent.Equity, agentDays[d].Agent.Equity), $"day {d} equity");
                Assert.IsTrue(Same(watched[d].Agent.Return, agentDays[d].Agent.Return), $"day {d} return");
                Assert.IsTrue(Same(watched[d].Agent.MaxDrawdown, agentDays[d].Agent.MaxDrawdown), $"day {d} max drawdown");
                Assert.AreEqual(watched[d].Level, agentDays[d].Level, $"day {d} level");
            }
        }

        // 没选模型：只有人和对手两方，从倒数走到结算；结算页两列；空格再玩一次回到倒数、第一天、50%。
        [UnityTest]
        public IEnumerator NoModel_TwoSides_ReachesTheResult_AndSpacePlaysAgain()
        {
            using var logs = new LogGuard();
            ArenaPlayController play = null;
            yield return OpenPlay(c => play = c);
            Assert.IsFalse(play.Game.HasAgent);
            play.Choose(2);
            yield return ClockToTheResult(play);
            Assert.IsTrue(play.View.Result.Shown);
            Assert.IsNull(play.View.Find("play-result-agent-0"), "two columns");
            Assert.AreEqual(ArenaFormat.Money(play.PlayerReport.Agent.FinalEquity), play.View.Result.Cell(0, 0));
            Assert.AreEqual(0.7, play.Game.Player.Feed.Days[0].Target, "a key during the countdown sets the opening position");
            play.Next();
            Assert.AreEqual(ArenaPlayPhase.Countdown, play.Phase);
            Assert.IsFalse(play.View.Result.Shown);
            Assert.AreEqual(-1, play.Game.DayIndex);
            Assert.AreEqual(ArenaPlayer.StartLevel, play.Game.Player.Level);
        }

        // 观战：第 1 回合结算页的印章没盖完时按暂停，再按空格，照样去第 2 回合开场；
        // 开场动效没播完时再按暂停，直接进观战，按 N 照样走一天。
        [UnityTest]
        public IEnumerator Watch_PauseWhileAMotionRuns_DoesNotStopTheFlow()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            using var logs = new LogGuard();
            WatchSetup.Remember(model);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(GymSceneBuilder.ArenaScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            ArenaController watch = null;
            for (int i = 0; i < 100 && (watch == null || watch.ShownFeed == null); i++)
            {
                yield return null;
                watch = Object.FindFirstObjectByType<ArenaController>();
            }
            watch.ManualClock = true;
            watch.Next();
            watch.Press(ArenaCommand.Pause);
            while (!watch.Playback.Finished) watch.Press(ArenaCommand.StepOne);
            Assert.AreEqual(ArenaPhase.Result, watch.Stop.Phase);
            Assert.IsTrue(watch.View.Result.StampPress.Running, "premise: the stamp is still pressing");
            watch.Press(ArenaCommand.Pause);
            watch.Next();
            Assert.AreEqual(new ArenaStop(ArenaPhase.Intro, 1).ToString(), watch.Stop.ToString());
            Assert.IsTrue(watch.View.Intro.SlideIn.Running, "premise: the intro is still sliding in");
            watch.Press(ArenaCommand.Pause);
            Assert.AreEqual(ArenaPhase.Watch, watch.Stop.Phase);
            if (!watch.Playback.Paused) watch.Press(ArenaCommand.Pause);
            int before = watch.ShownDay;
            watch.Press(ArenaCommand.StepOne);
            Assert.AreEqual(before + 1, watch.ShownDay, "N still walks a day");
        }

        static bool Same(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
    }
}
#endif
