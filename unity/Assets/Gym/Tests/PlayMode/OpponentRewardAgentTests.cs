// 这个文件测第五轮的开关从 Agent 走到环境和 TensorBoard 统计这一段。
// 它存在是为了防两种错：开关开了却没到环境、统计里看不到；
// 开关的值不对或组合不对时 Agent 悄悄当成关接着跑。
// PlayMode 测试送不进训练器参数，所以用 OpponentRewardOverride 代替。
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using Gym.Core.Env;
using Gym.Runtime.Agents;
using NUnit.Framework;
using Unity.MLAgents;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Gym.Editor;

namespace Gym.Tests.PlayMode
{
    public class OpponentRewardAgentTests
    {
        const string PrefabPath = GymSceneBuilder.PrefabPath;

        GameObject holder;

        [TearDown]
        public void TearDown()
        {
            if (holder != null) Object.Destroy(holder);
            if (Academy.IsInitialized) Academy.Instance.AutomaticSteppingEnabled = true;
        }

        /// <summary>
        /// 这个帮手在没启用的 holder 下放一个预制体实例。
        /// 它设好开局方式、动作模式、开关和 Inspector 里的风险系数。
        /// </summary>
        TradingAgent Make(string name, AgentStartMode mode, ActionMode actionMode, double? opponentReward, double riskAversion = 0)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            holder = new GameObject("Opponent reward test");
            holder.SetActive(false);
            GameObject agentObject = Object.Instantiate(prefab, holder.transform);
            agentObject.name = name;
            var agent = agentObject.GetComponent<TradingAgent>();
            agent.StartMode = mode;
            agent.ActionModeOverride = actionMode;
            agent.OpponentRewardOverride = opponentReward;
            if (riskAversion != 0)
            {
                var serialized = new SerializedObject(agent);
                serialized.FindProperty("defaultRiskAversion").doubleValue = riskAversion;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return agent;
        }

        // 用覆盖属性打开开关，旋钮模式训练一局，启发式永远选 50%。
        // 期望日志有「opponent reward on」一行，统计里开关是 1、对手收益有数，得分是 0。
        [UnityTest]
        public IEnumerator SwitchOn_ReachesTheEnvironment_AndTheEpisodeStats()
        {
            using var logs = new LogGuard();
            TradingAgent agent = Make("TradingAgent (dial, opponent reward)", AgentStartMode.Training, ActionMode.Dial, 1);
            double rewardSeen = 0;
            agent.Stepped += a => rewardSeen += Math.Abs(a.LastResult.Reward);
            Academy.Instance.AutomaticSteppingEnabled = false;
            holder.SetActive(true);
            yield return null;
            for (int i = 0; i < 95; i++) Academy.Instance.EnvironmentStep(); // 一局 90 次决策，再多走几步
            Assert.GreaterOrEqual(agent.FinishedEpisodes, 1, "an episode finished");
            Assert.IsTrue(agent.Env.OpponentReward, "the next episode is on too");
            Assert.IsNotNull(agent.Env.Opponent);

            EpisodeStats stats = agent.LastEpisodeStats;
            Assert.AreEqual(1.0, stats.OpponentReward, EpisodeStats.OpponentRewardKey);
            Assert.IsFalse(double.IsNaN(stats.OpponentReturn), EpisodeStats.OpponentReturnKey);
            Assert.IsTrue(TestData_SameBits(stats.Return, stats.OpponentReturn), "always 50%: the model's return is the opponent's");
            Assert.AreEqual(0.0, rewardSeen, "always 50% with no drawdown penalty scores 0 every decision");
            Assert.IsTrue(logs.Seen.Any(l => Regex.IsMatch(l.message, @"opponent reward on \(1, from OpponentRewardOverride\)")),
                "the log line for the smoke test");
            logs.AssertNoErrors();
        }

        // 不设覆盖属性：缺省是关，统计里开关是 0、对手收益不记，日志写「opponent reward off」。
        [UnityTest]
        public IEnumerator ByDefault_TheSwitchIsOff()
        {
            using var logs = new LogGuard();
            TradingAgent agent = Make("TradingAgent (dial, default)", AgentStartMode.Evaluation, ActionMode.Dial, null);
            Academy.Instance.AutomaticSteppingEnabled = false;
            holder.SetActive(true);
            yield return null;
            Assert.IsFalse(agent.Env.OpponentReward);
            Assert.IsNull(agent.Env.Opponent);
            Assert.AreEqual(0.0, EpisodeStats.From(agent.Env).OpponentReward);
            Assert.IsTrue(double.IsNaN(EpisodeStats.From(agent.Env).OpponentReturn));
            Assert.IsTrue(logs.Seen.Any(l => l.message.Contains("opponent reward off (0, from the agent's default)")));
            logs.AssertNoErrors();
        }

        /// <summary>这个帮手启用一个注定报错的 Agent，断言写出了含 <paramref name="pattern"/> 的错误，并且没有开局。</summary>
        IEnumerator ExpectRefusal(TradingAgent agent, string pattern)
        {
            LogAssert.Expect(LogType.Error, new Regex(@"(?s)\[Gym\].*" + pattern));
            LogAssert.Expect(LogType.Exception, new Regex(@"(?s)GymConfigException.*" + pattern));
            Academy.Instance.AutomaticSteppingEnabled = false;
            holder.SetActive(true);
            yield return null;
            Assert.IsFalse(agent.HasStepped);
            Assert.IsTrue(agent.Env == null || agent.Env.Account == null, "no silent episode with the switch off");
            // 测试里没有退出进程这一步。拆掉这个没开局的 Agent 时，
            // ML-Agents 还会再要一次观测，环境报「还没开局」
            LogAssert.Expect(LogType.Exception, new Regex("Call Reset before using the environment"));
            Object.Destroy(holder);
            holder = null;
            yield return null;
        }

        // 覆盖属性给 0.5、2、−1：报「不是开关」的英文错，不悄悄当成关。
        [UnityTest]
        public IEnumerator AValueOtherThanZeroOrOne_IsRefused()
        {
            foreach (double bad in new[] { 0.5, 2, -1 })
            {
                string text = bad.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                TradingAgent agent = Make($"TradingAgent (switch {text})", AgentStartMode.Evaluation, ActionMode.Dial, bad);
                yield return ExpectRefusal(agent,
                    Regex.Escape($"opponent_reward = {text} (from OpponentRewardOverride) is not a switch; use 0 (off) or 1 (on)"));
            }
        }

        // 下单模式下开着：报「只有旋钮模式能用」的英文错。
        [UnityTest]
        public IEnumerator SwitchOn_InOrdersMode_IsRefused()
        {
            TradingAgent agent = Make("TradingAgent (orders, switch on)", AgentStartMode.Evaluation, ActionMode.Orders, 1);
            yield return ExpectRefusal(agent, Regex.Escape("only works in the dial action mode"));
        }

        // 风险系数 0.01 时开着：报「要风险系数 0」的英文错。
        [UnityTest]
        public IEnumerator SwitchOn_WithRiskAversion_IsRefused()
        {
            TradingAgent agent = Make("TradingAgent (dial, switch on, risk 0.01)", AgentStartMode.Evaluation, ActionMode.Dial, 1, 0.01);
            yield return ExpectRefusal(agent, Regex.Escape("needs risk_aversion = 0; got 0.01"));
        }

        static bool TestData_SameBits(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
    }
}
#endif
