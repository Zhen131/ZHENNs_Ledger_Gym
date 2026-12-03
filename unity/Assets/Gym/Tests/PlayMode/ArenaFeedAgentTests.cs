// 这个文件测观战底座接在真的 TradingAgent 上：按名字选三个回合、走对应的日期、每天的观测就是模型那一步收到的。
// 它存在是为了防三种错：段名走错了日期、测试段混进来、底座记下的观测和模型实际看到的不是同一串数。
// 不要模型：Agent 没挂模型时由启发式代替，旋钮永远拧在 50%。
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Market;
using Gym.Editor;
using Gym.Runtime.Agents;
using Gym.Runtime.Arena;
using Gym.Runtime.Configuration;
using NUnit.Framework;
using Unity.MLAgents;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Gym.Tests.PlayMode
{
    public class ArenaFeedAgentTests
    {
        GameObject holder;

        [TearDown]
        public void TearDown()
        {
            if (holder != null) Object.Destroy(holder);
            if (Academy.IsInitialized) Academy.Instance.AutomaticSteppingEnabled = true;
        }

        /// <summary>这个帮手在没启用的 holder 下放一个预制体实例，按评估方式开局、旋钮模式。</summary>
        TradingAgent Make()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GymSceneBuilder.PrefabPath);
            Assert.IsNotNull(prefab, GymSceneBuilder.PrefabPath);
            holder = new GameObject("Arena feed test");
            holder.SetActive(false);
            var agent = Object.Instantiate(prefab, holder.transform).GetComponent<TradingAgent>();
            agent.StartMode = AgentStartMode.Evaluation;
            agent.ActionModeOverride = ActionMode.Dial;
            return agent;
        }

        // 三个回合名各走一遍（启发式永远 50%）：环境走的是 gym-config.json 里这个段的日期，第一天是段首那天，最后一天走到段尾；
        // 每天记下的观测和模型那一步收到的逐位相同；没挂模型、没有训练设置，所以得分留空。
        [UnityTest]
        public IEnumerator EachRoundName_WalksItsOwnDates_AndRecordsWhatTheModelSaw()
        {
            using var logs = new LogGuard();
            foreach (ArenaRound round in ArenaRounds.All)
            {
                TradingAgent agent = Make();
                var feed = new AgentArenaFeed(agent, round.Name);
                var seen = new List<float[]>();
                bool firstEpisode = true;
                // 这一步之前环境停在哪，模型这一步看到的就是那一刻写出的观测：开局一次，之后每走完一步写下一步的。
                // 开局可能连着报两次（初始化一次、ML-Agents 第一步前又一次），以最后那次为准
                agent.EpisodeStarted += a =>
                {
                    if (!firstEpisode) return;
                    seen.Clear();
                    var o = new float[a.Env.ObservationSize];
                    a.Env.WriteObservation(o);
                    seen.Add(o);
                };
                agent.Stepped += a =>
                {
                    if (a.Env.Done) return;
                    var o = new float[a.Env.ObservationSize];
                    a.Env.WriteObservation(o);
                    seen.Add(o);
                };
                agent.EpisodeFinished += (a, m) => firstEpisode = false;

                Academy.Instance.AutomaticSteppingEnabled = false;
                holder.SetActive(true);
                yield return null;
                GymSettings settings = agent.Settings;
                Assert.IsTrue(settings.TryGetEvaluationSegment(round.Name, out SegmentSpec segment));
                Assert.AreEqual(segment.FirstIndex(settings.Series), agent.Env.First, round.Name);
                Assert.AreEqual(segment.LastIndex(settings.Series), agent.Env.Last, round.Name);
                Assert.IsNotNull(feed.Current, "the round started with the agent");
                Assert.AreEqual(round.Threshold == ArenaThresholdKind.None, feed.Current.ThresholdValue == null);

                for (int i = 0; feed.LastScore == null; i++)
                {
                    Academy.Instance.EnvironmentStep();
                    if (i % 200 == 199) yield return null;
                }
                // 走完后 Agent 自己又开了一局，底座跟着新开；走完的那一局在 LastRound 里
                IReadOnlyList<ArenaDay> days = feed.LastRound.Days;
                Assert.AreEqual(seen.Count, days.Count, round.Name);
                Assert.AreEqual(segment.StartDate, days[0].Date, $"{round.Name}: the first day is the segment's first date");
                Assert.AreEqual(segment.LastIndex(settings.Series), days[days.Count - 1].LastCandle);
                for (int d = 0; d < days.Count; d++)
                {
                    Assert.IsNull(days[d].Reward, "no training settings, no score");
                    Assert.AreEqual(seen[d].Length, days[d].Observation.Count);
                    for (int k = 0; k < seen[d].Length; k++)
                        Assert.AreEqual(BitConverter.SingleToInt32Bits(seen[d][k]), BitConverter.SingleToInt32Bits(days[d].Observation[k]),
                            $"{round.Name} day {d} number {k}");
                }
                Assert.IsFalse(ModelTrainingSettingsRecord.Of(agent).Known);
                feed.Dispose();
                Object.Destroy(holder);
                holder = null;
                yield return null;
            }
            logs.AssertNoErrors();
        }

        // Agent 开局连报两次：初始化一次、第一步前又一次，中间没走一天。
        // 这时底座只开一份数据、只发一次「回合开始」，
        // 走完第一天时那一份里正好记了 1 天。
        [UnityTest]
        public IEnumerator TwoStartReportsBeforeTheFirstDay_OpenOneRoundOnly()
        {
            using var logs = new LogGuard();
            TradingAgent agent = Make();
            var feed = new AgentArenaFeed(agent, ArenaRounds.Bear.Name);
            int agentStarts = 0, roundStarts = 0;
            ArenaRoundFeed firstRound = null;
            agent.EpisodeStarted += a => agentStarts++;
            feed.RoundStarted += r =>
            {
                roundStarts++;
                firstRound ??= r;
            };
            Academy.Instance.AutomaticSteppingEnabled = false;
            holder.SetActive(true);
            yield return null;
            Academy.Instance.EnvironmentStep();
            Assert.AreEqual(2, agentStarts, "the agent reports the start twice before its first day");
            Assert.AreEqual(1, roundStarts, "the arena opens one round");
            Assert.AreSame(firstRound, feed.Current);
            Assert.AreEqual(1, feed.Current.Days.Count);
            feed.Dispose();
            logs.AssertNoErrors();
        }

        // 测试段和不认识的名字：底座一律拒，报错列出三个回合名，Agent 的段名不动。
        [Test]
        public void TheTestSegment_IsRefusedByTheArena()
        {
            TradingAgent agent = Make();
            var e = Assert.Throws<ArgumentException>(() => new AgentArenaFeed(agent, "test"));
            StringAssert.Contains("validation-bear, validation-recovery, validation", e.Message);
            Assert.Throws<ArgumentException>(() => new AgentArenaFeed(agent, "Validation"), "names are exact");
            Assert.IsNull(agent.SegmentOverride);
        }
    }
}
#endif
