// 这个文件拿真模型 dd-0.5-s4-20261203 测观战底座：经菜单那条导入路挂上，走完三个验证回合，和评估流水逐字比。
// 它存在是为了证明观战和评估是同一条路：智能体和对手的收益、最深回撤，写成文字后和流水里那几行一个字都不差；
// 还证明按训练设置算得分只改得分读数，不改动作和资产。模型和流水从 GYM_ARENA_MODEL、GYM_ARENA_EVAL_LOG 拿，没给就忽略。
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Editor;
using Gym.Runtime.Agents;
using Gym.Runtime.Arena;
using Gym.Runtime.Watch;
using NUnit.Framework;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Gym.Tests.PlayMode
{
    public class ArenaRealModelTests
    {
        /// <summary>每走这么多步让一帧，和评估包一样不限速。</summary>
        const int StepsPerFrame = 200;

        string folder;
        GameObject holder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-arena-real-model-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            WatchModelMemory.Location = Path.Combine(folder, WatchModelMemory.FileName);
        }

        [TearDown]
        public void TearDown()
        {
            WatchModelMemory.Location = null;
            if (holder != null) Object.Destroy(holder);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (Academy.IsInitialized) Academy.Instance.AutomaticSteppingEnabled = true;
        }

        /// <summary>这个帮手放一个预制体实例（没启用），推理设置照评估包那一份，按评估方式开局。</summary>
        TradingAgent Make()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GymSceneBuilder.PrefabPath);
            Assert.IsNotNull(prefab, GymSceneBuilder.PrefabPath);
            holder = new GameObject("Arena real model test");
            holder.SetActive(false);
            var agent = Object.Instantiate(prefab, holder.transform).GetComponent<TradingAgent>();
            agent.StartMode = AgentStartMode.Evaluation;
            BuildScript.UseEvaluationInference(agent.GetComponent<BehaviorParameters>());
            return agent;
        }

        /// <summary>
        /// 这个帮手经菜单那一条路（WatchSetup.Remember 导入并记住、ModelSource 挂上）走完一个回合，交出走完的那一局。
        /// <paramref name="afterAttach"/> 在挂上之后、启用之前改 Agent（换成缺省的训练设置那条测试用）。
        /// </summary>
        IEnumerator WalkRound(string asset, ArenaRound round, Action<TradingAgent> afterAttach, Action<AgentArenaFeed> done)
        {
            TradingAgent agent = Make();
            var feed = new AgentArenaFeed(agent, round.Name);
            Assert.IsTrue(WatchController.ModelSource.TryAttach(agent, asset, out string problem), problem);
            afterAttach?.Invoke(agent);
            Academy.Instance.AutomaticSteppingEnabled = false;
            holder.SetActive(true);
            yield return null;
            Assert.IsFalse(Academy.Instance.IsCommunicatorOn, "no mlagents-learn may be running: the editor would connect to it");
            for (int i = 0; feed.LastRound == null; i++)
            {
                Academy.Instance.EnvironmentStep();
                if (i % StepsPerFrame == StepsPerFrame - 1) yield return null;
            }
            done(feed);
            feed.Dispose();
            Object.Destroy(holder);
            holder = null;
            yield return null;
        }

        /// <summary>这个帮手找评估流水里符合条件的最新一行（时间最大，一样时取文件里靠后的），交回整行的各列。</summary>
        static Dictionary<string, string> LatestRow(string logPath, Func<Dictionary<string, string>, bool> wanted, out int line)
        {
            string[] lines = File.ReadAllLines(logPath);
            string[] header = lines[0].Split(',');
            Dictionary<string, string> best = null;
            line = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                string[] cells = lines[i].Split(',');
                var row = new Dictionary<string, string>();
                for (int c = 0; c < header.Length && c < cells.Length; c++) row[header[c]] = cells[c];
                if (!wanted(row)) continue;
                if (best != null && string.CompareOrdinal(row["timestamp_utc"], best["timestamp_utc"]) < 0) continue;
                best = row;
                line = i + 1;
            }
            Assert.IsNotNull(best, $"{logPath} has no matching row");
            return best;
        }

        static bool Btc0001(Dictionary<string, string> row, string segment) =>
            row["symbol"] == "BTCUSDT" && row["segment"] == segment &&
            double.Parse(row["fee_rate"], System.Globalization.CultureInfo.InvariantCulture) == 0.001;

        // 挂 dd-0.5-s4-20261203（旁边 config-used.yaml 写 obs_set 3）：不给 -gymObs、配置也不是 long-dd，照样挂上，
        // 用 long-dd、旋钮模式、回撤系数 0.5，日志写明从哪个文件读的。
        [Test]
        public void TheRoundFiveModel_IsAttachedWithTheSetItsConfigRecords()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            using var logs = new LogGuard();
            string asset = WatchSetup.Remember(model);
            TradingAgent agent = Make();
            Assert.IsTrue(WatchController.ModelSource.TryAttach(agent, asset, out string problem), problem);
            Assert.AreEqual(ObservationSet.LongDd, agent.ObservationSetOverride);
            Assert.AreEqual(ActionMode.Dial, agent.ActionModeOverride);
            Assert.AreEqual(0.5, agent.DrawdownPenaltyOverride);
            string config = Path.Combine(Path.GetDirectoryName(model), BuildScript.ConfigUsedFile);
            Assert.IsTrue(logs.Seen.Any(l => l.message.Contains($"training settings from {config}") && l.message.Contains("observations long-dd")),
                "the log names the file the settings came from");
            logs.AssertNoErrors();
        }

        // 同一个模型复制到没有 config-used.yaml 的文件夹，Agent 要用 long-dd：拒，报错叫人把训练时的 yaml 放到模型旁边。
        [Test]
        public void TheSameModelWithoutItsConfig_IsRefusedForLongDd()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            string copy = Path.Combine(folder, "arena-test-no-config", "TradingAgent.onnx");
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.Copy(model, copy);
            string asset = WatchSetup.Remember(copy);
            TradingAgent agent = Make();
            agent.ObservationSetOverride = ObservationSet.LongDd;
            agent.ActionModeOverride = ActionMode.Dial;
            Assert.IsFalse(WatchController.ModelSource.TryAttach(agent, asset, out string problem));
            StringAssert.Contains("config-used.yaml from training next to the model", problem);
        }

        // 走完三个验证回合：智能体的收益、最深回撤写成文字，和流水里这个模型、这个回合、费率 0.001、BTCUSDT 的最新一行逐字相同；
        // 对手的两个数和同条件最新的 constant_mix_50 那一行逐字相同。三回合的总分、门槛、输赢写进日志。
        [UnityTest]
        public IEnumerator ThreeRounds_MatchTheEvaluationLogDigitForDigit()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            string log = ArenaModelForTests.EvalLogOrIgnore();
            using var logs = new LogGuard();
            string runId = Path.GetFileName(Path.GetDirectoryName(model));
            string asset = WatchSetup.Remember(model);
            var scores = new List<ArenaRoundScore>();
            var report = new StringBuilder($"[Gym] arena vs evaluation log for {runId}:\n");
            var differing = new List<string>();
            foreach (ArenaRound round in ArenaRounds.All)
            {
                AgentArenaFeed walkedFeed = null;
                yield return WalkRound(asset, round, null, f => walkedFeed = f);
                ArenaRoundFeed walked = walkedFeed.LastRound;
                ArenaRoundScore score = walkedFeed.LastScore;
                scores.Add(score);
                Dictionary<string, string> agentRow = LatestRow(log, r => r["kind"] == "agent" && r["model_run_id"] == runId && Btc0001(r, round.Name),
                    out int agentLine);
                Dictionary<string, string> opponentRow = LatestRow(log, r => r["kind"] == "baseline" && r["policy"] == Baselines.ConstantMix50Name &&
                    Btc0001(r, round.Name), out int opponentLine);
                (string what, string arena, string logged)[] pairs =
                {
                    ("agent total_return", EvaluationLog.Number(score.AgentReturn), agentRow["total_return"]),
                    ("agent max_drawdown", EvaluationLog.Number(score.AgentMaxDrawdown), agentRow["max_drawdown"]),
                    ("opponent total_return", EvaluationLog.Number(score.OpponentReturn), opponentRow["total_return"]),
                    ("opponent max_drawdown", EvaluationLog.Number(score.OpponentMaxDrawdown), opponentRow["max_drawdown"]),
                };
                foreach ((string what, string arena, string logged) in pairs)
                {
                    bool same = arena == logged;
                    report.AppendLine($"{round.Name} {what}: arena {arena}, log line {(what.StartsWith("agent") ? agentLine : opponentLine)} {logged} " +
                                      (same ? "SAME" : "DIFFERENT"));
                    if (!same) differing.Add($"{round.Name} {what}");
                }
                report.AppendLine($"{round.Name}: {walked.Days.Count} days, verdict {score.Verdict}, threshold {score.ThresholdValue}");
            }
            ArenaTrio trio = ArenaTrio.From(scores);
            report.AppendLine($"total: agent {trio.AgentTotalRounded} ({EvaluationLog.Number(trio.AgentTotal)}), opponent {trio.OpponentTotalRounded} " +
                              $"({EvaluationLog.Number(trio.OpponentTotal)}), both thresholds {trio.BothThresholdsPassed}, winner {trio.Winner}");
            Debug.Log(report.ToString());
            CollectionAssert.IsEmpty(differing, "the arena no longer matches the evaluation log");
            logs.AssertNoErrors();
        }

        // 同一个模型、熊市回合，按训练设置（回撤系数 0.5）和按缺省设置（全 0）各走一遍：每天的目标档、两边资产逐位相同，只有得分读数不同。
        [UnityTest]
        public IEnumerator TheTrainingSettings_ChangeOnlyTheScoreReadings_ForTheRealModel()
        {
            string model = ArenaModelForTests.ModelOrIgnore();
            using var logs = new LogGuard();
            string asset = WatchSetup.Remember(model);
            ArenaRoundFeed trained = null, plain = null;
            yield return WalkRound(asset, ArenaRounds.Bear, null, f => trained = f.LastRound);
            yield return WalkRound(asset, ArenaRounds.Bear, agent =>
            {
                agent.DrawdownPenaltyOverride = 0;
                ModelTrainingSettingsRecord.Write(agent, ModelTrainingSettings.FromConfig("defaults for this test", 0, 0, false));
            }, f => plain = f.LastRound);
            Assert.AreEqual(0.5, trained.Training.DrawdownPenalty);
            Assert.AreEqual(trained.Days.Count, plain.Days.Count);
            int differingRewards = 0;
            for (int i = 0; i < trained.Days.Count; i++)
            {
                ArenaDay a = trained.Days[i], b = plain.Days[i];
                Assert.AreEqual(a.Level, b.Level, $"day {i}");
                Assert.AreEqual(BitConverter.DoubleToInt64Bits(a.Agent.Equity), BitConverter.DoubleToInt64Bits(b.Agent.Equity), $"day {i} agent");
                Assert.AreEqual(BitConverter.DoubleToInt64Bits(a.Opponent.Equity), BitConverter.DoubleToInt64Bits(b.Opponent.Equity), $"day {i} opponent");
                if (a.Reward.Value != b.Reward.Value) differingRewards++;
            }
            Debug.Log($"[Gym] arena real model, bear round: {trained.Days.Count} days with the same levels and equity; " +
                      $"the score differs on {differingRewards} days (sum {EvaluationLog.Number(trained.Days.Last().RewardSum.Value)} " +
                      $"with drawdown 0.5, {EvaluationLog.Number(plain.Days.Last().RewardSum.Value)} with defaults)");
            Assert.Greater(differingRewards, 0, "the drawdown penalty shows in the score");
            logs.AssertNoErrors();
        }
    }
}
#endif
