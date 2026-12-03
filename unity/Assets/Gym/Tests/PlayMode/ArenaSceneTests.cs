// 这个文件测新观战场景真的跑起来：没有模型时画面说去点哪个菜单；挂上真模型走完 2022 熊市，画面每天的字都照底座的数。
// 它存在是为了防场景接错线：Agent 没挂上或提前启用、画面停在旧的一天。
// 还防按键不管用、重来后还留着上一局的数。
// 真模型那条读 GYM_ARENA_MODEL（dd-0.5-s4-20261203 的 .onnx），没设就报告为忽略；场景不在打包清单里，按路径加载。
#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Gym.Core.Arena;
using Gym.Core.Env;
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
    public class ArenaSceneTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-arena-scene-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            WatchModelMemory.Location = Path.Combine(folder, WatchModelMemory.FileName);
            ArenaController.RoundChoice = null;
        }

        [TearDown]
        public void TearDown()
        {
            WatchModelMemory.Location = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (Academy.IsInitialized) Academy.Instance.AutomaticSteppingEnabled = true;
        }

        static IEnumerator LoadArena(Action<ArenaController> found)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(GymSceneBuilder.ArenaScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 5; i++) yield return null;
            found(Object.FindFirstObjectByType<ArenaController>());
        }

        // 没选过模型：提示框写着菜单 Gym/Arena/Watch a Model...（中英两种），Agent 一直不启用，日志里没有错误。
        [UnityTest]
        public IEnumerator WithoutAModel_TheScreenNamesTheMenuAndTheAgentStaysOff()
        {
            using var logs = new LogGuard();
            ArenaController controller = null;
            yield return LoadArena(c => controller = c);
            Assert.IsNotNull(controller.View);
            Assert.IsFalse(controller.IsWatching);
            Assert.IsTrue(controller.View.NoticeShown);
            StringAssert.Contains(ArenaController.MenuPath, controller.View.NoticeText.Zh);
            StringAssert.Contains(ArenaController.MenuPath, controller.View.NoticeText.En);
            Assert.IsFalse(controller.Agent.gameObject.activeSelf, "the agent stays off");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsNull(controller.Agent.Env, "and never initialises");
            logs.AssertNoErrors();
        }

        // 没选模型时，不拼「第 0 / 0 天」「要转 0 圈」「35 个数」这类空数据的话，只放横线或不显示。
        // 顶栏给最长的数：资产六位数、收益四位数。
        // 两边的名字、收益、资产三段字的框互不相交，中间至少留 12 像素（按画面缩放换算）。
        [UnityTest]
        public IEnumerator TheTopBarKeepsItsTextsApart_AndEmptyDataSaysNothing()
        {
            using var logs = new LogGuard();
            ArenaController controller = null;
            yield return LoadArena(c => controller = c);
            ArenaView view = controller.View;
            Assert.AreEqual(ArenaTopBar.Blank, view.Find("round-day").text);
            Assert.AreEqual("", view.Find("loop-footer").text);
            Assert.AreEqual("", view.Find("obs-count").text);
            Assert.AreEqual("", view.Find("think-shape").text);

            foreach (string who in new[] { "agent", "rival" })
            {
                view.Find($"{who}-equity").text = "$999,999";
                view.Find($"{who}-return").text = "+9999.9%";
            }
            for (int i = 0; i < 5; i++) yield return null;
            // 屏幕不是 1600 宽时整块画面会缩放，量出来的像素要按同样的比例换算
            float scale = view.Root.worldBound.width / ArenaLayout.ScreenWidth;
            // 字的框按像素取整，允许差 2 像素；仍然保证两段字中间有空
            float gap = ArenaLayout.TopValueGap * scale - 2;
            foreach (string who in new[] { "agent", "rival" })
            {
                Rect name = view.Root.Q<VisualElement>($"{who}-name").worldBound;
                Rect ret = view.Find($"{who}-return").worldBound;
                Rect equity = view.Find($"{who}-equity").worldBound;
                Rect line = view.Root.Q<VisualElement>($"{who}-line").worldBound;
                Assert.Greater(equity.width, 0, $"{who}: laid out");
                bool left = who == "agent";
                Rect first = left ? name : equity, second = ret, third = left ? equity : name;
                Assert.GreaterOrEqual(second.xMin - first.xMax, gap, $"{who}: {first} then {second}");
                Assert.GreaterOrEqual(third.xMin - second.xMax, gap, $"{who}: {second} then {third}");
                // 间隔大于 0，不靠 TopValueGap 这个常数：常数改成负数时这两句也会变红（第 67 批第 2 次验收建议 1）
                Assert.Greater(second.xMin - first.xMax, 0, $"{who}: a real gap between {first} and {second}");
                Assert.Greater(third.xMin - second.xMax, 0, $"{who}: a real gap between {second} and {third}");
                Assert.GreaterOrEqual(Mathf.Min(name.xMin, equity.xMin), line.xMin - 0.5f, $"{who}: inside its block");
                Assert.LessOrEqual(Mathf.Max(name.xMax, equity.xMax), line.xMax + 0.5f, $"{who}: inside its block");
            }
            logs.AssertNoErrors();
        }
        // 挂上真模型、暂停、一天天按 N 走完 2022 熊市。
        // 每天顶栏两边的资产、收益、回撤，小人站的道都照底座；换档那天有旗、战况有这一条。
        // 走完后右栏、任务栏还留着最后一天的数。再试 ] 调快、[ 调慢、R 回到开头（顶栏回到「—」），P 继续后时钟自己走。
        [UnityTest]
        public IEnumerator WithTheRealModel_EveryDayOfTheBearRoundMatchesTheFeed()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            using var logs = new LogGuard();
            WatchSetup.Remember(model);
            ArenaController controller = null;
            yield return LoadArena(c => controller = c);
            for (int i = 0; i < 100 && controller.ShownFeed == null; i++) yield return null;
            Assert.IsTrue(controller.IsWatching, "the model is attached");
            Assert.AreSame(ArenaRounds.Bear, controller.Feed.Round, "the bear round by default");
            controller.ManualClock = true;
            controller.Press(ArenaCommand.Pause);
            ArenaView view = controller.View;
            int shifts = 0;
            while (!controller.Playback.Finished)
            {
                controller.Press(ArenaCommand.StepOne);
                ArenaDay day = controller.ShownFeed.Days[controller.ShownDay];
                Assert.AreEqual(ArenaFormat.Money(day.Agent.Equity), view.Find("agent-equity").text, $"day {day.Number}");
                Assert.AreEqual(ArenaFormat.SignedPercent(day.Agent.Return), view.Find("agent-return").text);
                Assert.AreEqual(ArenaFormat.Money(day.Opponent.Equity), view.Find("rival-equity").text);
                Assert.AreEqual(ArenaFormat.SignedPercent(day.Opponent.Return), view.Find("rival-return").text);
                StringAssert.EndsWith(ArenaFormat.Drawdown(day.Agent.Drawdown), view.Find("agent-dd").text);
                StringAssert.EndsWith(ArenaFormat.Drawdown(day.Opponent.Drawdown), view.Find("rival-dd").text);
                StringAssert.EndsWith(ArenaFormat.Drawdown(day.Agent.MaxDrawdown), view.Find("agent-max").text);
                Assert.AreEqual(ArenaStageGeometry.LaneOf(controller.Session.Levels, day.Level), view.Overlay.AgentLane);
                if (day.Changed)
                {
                    shifts++;
                    CollectionAssert.Contains(view.Overlay.FlagDays, day.Number);
                    CollectionAssert.Contains(view.Bottom.LogShown, ArenaText.Get(ArenaTextKey.LogShift,
                        ArenaFormat.Percent(controller.Session.Levels[day.PreviousLevel], 0), ArenaFormat.Percent(day.Target, 0)));
                }
                if (day.Number % 60 == 0) yield return null;
            }
            Assert.AreEqual(controller.ShownFeed.OpponentDayCount, controller.ShownDay + 1, "stopped on the last day");
            Assert.Greater(shifts, 0, "the model shifts at least once in 2022");
            // 走完、画面定格后：右栏和任务栏还留着这一回合最后一天的数，不是空的
            for (int i = 0; i < 5; i++) yield return null;
            ArenaRoundFeed done = controller.ShownFeed;
            ArenaDay last = done.Days[done.Days.Count - 1];
            Assert.AreEqual(ArenaFormat.Raw(last.Observation[ObservationBuilder.PositionRatioIndex]), view.Find("obs-position").text);
            Assert.AreEqual(ArenaFormat.Score(last.Reward.Value, 2), view.Find("reward-today").text);
            StringAssert.Contains(ArenaFormat.Score(last.RewardSum.Value, 1), view.Find("reward-total").text);
            StringAssert.Contains(ArenaFormat.Percent(last.Agent.Position), view.Find("position-actual").text);
            StringAssert.Contains(done.OpponentDayCount.ToString(), view.Find("loop-footer").text);
            Assert.AreEqual(ArenaFormat.Drawdown(last.Agent.MaxDrawdown, 2), view.Find("gate-now").text);
            ArenaWords state = ArenaBottomBar.GateState(ArenaRounds.Bear.Threshold, last.VerdictSoFar, true);
            Assert.AreEqual($"{state.Zh} {state.En}", view.Find("gate-state").text);
            StringAssert.Contains(ArenaFormat.Percent(done.ThresholdValue.Value, 2), view.Find("mission-rule").text);
            StringAssert.StartsWith("2 ", view.Find("speed").text);
            controller.Press(ArenaCommand.Faster);
            StringAssert.StartsWith("4 ", view.Find("speed").text);
            controller.Press(ArenaCommand.Slower);
            StringAssert.StartsWith("2 ", view.Find("speed").text);

            controller.Press(ArenaCommand.Restart);
            Assert.AreEqual(-1, controller.ShownDay);
            Assert.AreEqual(0, controller.ShownFeed.Days.Count, "a fresh round");
            Assert.AreEqual(ArenaTopBar.Blank, view.Find("agent-equity").text);
            controller.Press(ArenaCommand.Pause);
            controller.ManualClock = false;
            float until = Time.realtimeSinceStartup + 10;
            while (Time.realtimeSinceStartup < until && controller.ShownDay < 0) yield return null;
            Assert.GreaterOrEqual(controller.ShownDay, 0, "the clock walks again after P");
            logs.AssertNoErrors();
        }
    }
}
#endif
