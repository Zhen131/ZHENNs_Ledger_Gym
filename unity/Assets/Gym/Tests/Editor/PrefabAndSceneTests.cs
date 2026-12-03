using System.Collections.Generic;
using System.Linq;
using Gym.Runtime.Agents;
using Gym.Runtime.Evaluation;
using Gym.Runtime.Play;
using NUnit.Framework;
using Unity.MLAgents;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Gym.Editor;

namespace Gym.Tests.Editor
{
    public class PrefabAndSceneTests
    {
        const string PrefabPath = GymSceneBuilder.PrefabPath;
        const string TrainingScenePath = GymSceneBuilder.TrainingScenePath;
        const string PlayScenePath = GymSceneBuilder.PlayScenePath;
        const string EvalScenePath = GymSceneBuilder.EvalScenePath;

        static List<T> ComponentsIn<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToList();

        // ---- prefab

        [Test]
        public void AgentPrefab_HasTheExpectedBehaviourAndActions()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);

            var behavior = prefab.GetComponent<BehaviorParameters>();
            Assert.AreEqual("TradingAgent", behavior.BehaviorName);
            Assert.AreEqual(BehaviorType.Default, behavior.BehaviorType);
            Assert.AreEqual(35, behavior.BrainParameters.VectorObservationSize);
            Assert.AreEqual(1, behavior.BrainParameters.NumStackedVectorObservations);
            Assert.AreEqual(1, behavior.BrainParameters.ActionSpec.NumContinuousActions);
            CollectionAssert.AreEqual(new[] { 3 }, behavior.BrainParameters.ActionSpec.BranchSizes);

            var requester = prefab.GetComponent<DecisionRequester>();
            Assert.IsNotNull(requester);
            Assert.AreEqual(1, requester.DecisionPeriod);
            Assert.IsFalse(requester.TakeActionsBetweenDecisions);

            var agent = prefab.GetComponent<TradingAgent>();
            Assert.AreEqual(0, agent.MaxStep);
            Assert.AreEqual(AgentStartMode.Training, agent.StartMode);
            Assert.AreEqual(0.001, agent.DefaultFeeRate);
            Assert.AreEqual(0.0, agent.DefaultFixedFee);
            Assert.AreEqual(0.0, agent.DefaultSlippage);
            Assert.AreEqual(0.0, agent.DefaultRiskAversion);
        }

        // ---- 各个 scene

        [Test]
        public void TrainingScene_HasSixteenDefaultAgents()
        {
            Scene scene = EditorSceneManager.OpenScene(TrainingScenePath, OpenSceneMode.Additive);
            try
            {
                List<TradingAgent> agents = ComponentsIn<TradingAgent>(scene);
                Assert.AreEqual(16, agents.Count);
                CollectionAssert.AreEquivalent(Enumerable.Range(0, 16), agents.Select(a => a.AgentIndex));
                foreach (TradingAgent agent in agents)
                {
                    Assert.AreEqual(BehaviorType.Default, agent.GetComponent<BehaviorParameters>().BehaviorType);
                    Assert.AreEqual(AgentStartMode.Training, agent.StartMode);
                    Assert.AreEqual(PrefabPath, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(agent.gameObject));
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void PlayScene_HasOneHeuristicAgentWithItsViews()
        {
            Scene scene = EditorSceneManager.OpenScene(PlayScenePath, OpenSceneMode.Additive);
            try
            {
                List<TradingAgent> agents = ComponentsIn<TradingAgent>(scene);
                Assert.AreEqual(1, agents.Count);
                TradingAgent agent = agents[0];
                Assert.AreEqual(BehaviorType.HeuristicOnly, agent.GetComponent<BehaviorParameters>().BehaviorType);
                Assert.AreEqual(AgentStartMode.PlayFromConfig, agent.StartMode);

                List<PlayController> controllers = ComponentsIn<PlayController>(scene);
                Assert.AreEqual(1, controllers.Count);
                Assert.AreSame(agent, controllers[0].Agent);

                List<HudView> huds = ComponentsIn<HudView>(scene);
                Assert.AreEqual(1, huds.Count);
                Assert.AreSame(agent, huds[0].Agent);
                Assert.AreSame(controllers[0], huds[0].Controller);

                List<CandleChartView> charts = ComponentsIn<CandleChartView>(scene);
                Assert.AreEqual(1, charts.Count);
                Assert.AreSame(agent, charts[0].Agent);
                Assert.IsNotNull(charts[0].GetComponent<MeshRenderer>().sharedMaterial);

                List<Camera> cameras = ComponentsIn<Camera>(scene);
                Assert.AreEqual(1, cameras.Count);
                Assert.IsTrue(cameras[0].orthographic);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void EvalScene_HasOneEvaluationAgentAndItsRunner()
        {
            Scene scene = EditorSceneManager.OpenScene(EvalScenePath, OpenSceneMode.Additive);
            try
            {
                List<TradingAgent> agents = ComponentsIn<TradingAgent>(scene);
                Assert.AreEqual(1, agents.Count);
                Assert.AreEqual(AgentStartMode.Evaluation, agents[0].StartMode);
                Assert.AreEqual(BehaviorType.Default, agents[0].GetComponent<BehaviorParameters>().BehaviorType,
                    "the committed scene has no model; BuildMacEval switches its copy to Inference Only");
                List<EvalRunner> runners = ComponentsIn<EvalRunner>(scene);
                Assert.AreEqual(1, runners.Count);
                Assert.AreSame(agents[0], runners[0].Agent);
                Assert.IsTrue(runners[0].QuitWhenDone);
                Assert.AreEqual(0, ComponentsIn<Camera>(scene).Count);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void BuildSettings_ListTheThreeScenesInOrder()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(3, scenes.Length);
            Assert.AreEqual(TrainingScenePath, scenes[0].path);
            Assert.AreEqual(PlayScenePath, scenes[1].path);
            Assert.AreEqual(EvalScenePath, scenes[2].path);
            Assert.IsTrue(scenes.All(x => x.enabled));
        }
    }
}
