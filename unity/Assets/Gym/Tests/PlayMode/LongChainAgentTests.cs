#if UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text;
using Gym.Core.Env;
using Gym.Core.Market;
using Gym.Runtime.Agents;
using Gym.Runtime.Configuration;
using NUnit.Framework;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Gym.Editor;

namespace Gym.Tests.PlayMode
{
    /// <summary>
    /// 第四轮从 Agent 进 long-chain（W26 91B 第 6 步）：用 <see cref="TradingAgent.ObservationSetOverride"/> 选档、
    /// <see cref="TradingAgent.OnChainOverride"/> 塞编出来的链上数据（不读真文件），回撤系数用共用设置里的
    /// <see cref="GymSettings.DrawdownPenaltyArg"/> 代替 -gymDrawdownPenalty 1，测试完还原。
    /// </summary>
    public class LongChainAgentTests
    {
        const string PrefabPath = GymSceneBuilder.PrefabPath;

        GameObject holder;
        GymSettings settings;
        double? savedArg;

        [TearDown]
        public void TearDown()
        {
            if (settings != null) settings.DrawdownPenaltyArg = savedArg;
            if (holder != null) Object.Destroy(holder);
            if (Academy.IsInitialized) Academy.Instance.AutomaticSteppingEnabled = true;
        }

        static OnChainDaily FakeData()
        {
            var text = new StringBuilder(OnChainDaily.Header).Append('\n');
            int k = 0;
            for (var d = new DateTime(2016, 1, 1); d <= new DateTime(2026, 12, 31); d = d.AddDays(1), k++)
                text.Append(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                    .Append(',').Append((1.2 + 0.4 * Math.Sin(k * 0.05)).ToString("R", CultureInfo.InvariantCulture))
                    .Append(',').Append(1000 + k % 13 * 20).Append(",1100,17000000\n");
            return OnChainDaily.Parse(text.ToString(), "fake on-chain data (PlayMode test)");
        }

        [UnityTest]
        public IEnumerator TrainingOnLongChain_CollectsFortyFiveNumbers_AndTheDrawdownCoefficientReachesTheEpisode()
        {
            using var logs = new LogGuard();
            settings = GymConfigLoader.LoadForRuntime();
            savedArg = settings.DrawdownPenaltyArg;
            Assert.IsNull(savedArg, "premise: the test process has no -gymDrawdownPenalty");
            settings.DrawdownPenaltyArg = 1;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            holder = new GameObject("Long-chain test");
            holder.SetActive(false);
            GameObject agentObject = Object.Instantiate(prefab, holder.transform);
            agentObject.name = "TradingAgent (long-chain)";
            var agent = agentObject.GetComponent<TradingAgent>();
            agent.StartMode = AgentStartMode.Training;
            agent.ObservationSetOverride = ObservationSet.LongChain;
            agent.OnChainOverride = FakeData();
            var behavior = agentObject.GetComponent<BehaviorParameters>();

            Academy.Instance.AutomaticSteppingEnabled = false;
            holder.SetActive(true);
            yield return null;
            Assert.IsNotNull(agent.Env, "the agent initialised");
            Assert.AreEqual(ObservationSet.LongChain, agent.ObservationSet);
            Assert.AreEqual(45, behavior.BrainParameters.VectorObservationSize);
            Assert.AreSame(agent.OnChainOverride, agent.Env.OnChain);

            const int steps = 30;
            for (int i = 0; i < steps; i++) Academy.Instance.EnvironmentStep();
            Assert.AreEqual(45, agent.GetObservations().Count, "the sensor holds 45 numbers");
            Assert.AreEqual(1.0, agent.Env.DrawdownPenalty, "the coefficient reached the episode");
            Assert.AreEqual(100 * agent.Env.EpisodeMaxDrawdown, agent.Env.DrawdownPenaltySum, 1e-9);
            float[] observation = agent.GetObservations().ToArray();
            Assert.That(observation, Has.All.InRange(-1f, 1f));

            EpisodeStats stats = EpisodeStats.From(agent.Env);
            Assert.AreEqual(1.0, stats.DrawdownPenalty);
            Assert.That(logs.Seen.Any(l => l.message.Contains("drawdown penalty 1 (from -gymDrawdownPenalty)")),
                "the first episode logs its coefficient");
            Debug.Log($"[Gym] long-chain agent test: {steps} steps, start {agent.Env.StartIndex}, " +
                      $"max drawdown {agent.Env.EpisodeMaxDrawdown.ToString("R", CultureInfo.InvariantCulture)}, " +
                      $"penalty sum {agent.Env.DrawdownPenaltySum.ToString("R", CultureInfo.InvariantCulture)}, " +
                      $"obs[41..44] = {string.Join(", ", observation.Skip(41).Select(v => v.ToString("R", CultureInfo.InvariantCulture)))}");
            logs.AssertNoErrors();
        }
    }
}
#endif
