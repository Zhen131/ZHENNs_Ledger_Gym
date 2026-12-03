using System;
using System.IO;
using Gym.Core.Env;
using Gym.Editor;
using Gym.Runtime.Agents;
using Gym.Runtime.Evaluation;
using Gym.Runtime.Arena;
using Gym.Tests.Runtime.Arena;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gym.Tests.Editor
{
    /// <summary>
    /// 从真模型读向量观测输入维数，并用它走一遍评估包和观战的核对。要模型：从 GYM_WATCH_MODEL 拿（第一轮的模型是 35 维），
    /// 没给就报告为忽略，和另外三个要模型的测试一样。比较本身是纯函数，不要模型的测试在 ObservationSetTests、EvalRunnerTests。
    /// </summary>
    public class ModelInputsTests
    {
        string folder;
        GameObject agentObject;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-model-inputs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            WatchModelMemory.Location = Path.Combine(folder, WatchModelMemory.FileName);
        }

        [TearDown]
        public void TearDown()
        {
            WatchModelMemory.Location = null;
            if (agentObject != null) Object.DestroyImmediate(agentObject);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [Test]
        public void AnImportedModel_ReportsItsInputSize_AndIsRefusedByEveryOtherObservationSet()
        {
            string model = ModelForTests.PathOrIgnore();
            string asset = WatchSetup.Remember(model);
            int size = ModelInputs.VectorObservationSizeAt(asset);
            TestContext.WriteLine($"{model}: {size} vector observation inputs");
            Debug.Log($"[Gym] model inputs test: {model} takes {size} vector observations");
            Assert.That(size, Is.EqualTo(35).Or.EqualTo(41).Or.EqualTo(43).Or.EqualTo(45), "a model of one of the five observation sets");

            var info = new EvalBuildInfo { run_id = "test", vector_observation_size = size };
            // 66 批起挂模型先读模型旁 config-used.yaml 记的观测集：记了只有那一档挂得上，没记照旧
            ObservationSet? recorded = ObservationSets.TryParse(BuildScript.ReadModelObservationSet(Array.Empty<string>(), model, out _),
                out ObservationSet named) ? named : (ObservationSet?)null;
            foreach (ObservationSet set in ObservationSets.All)
            {
                bool sizeFits = size == set.Size();
                // long-dd、long-chain 要包里记了观测集名字；这里的包没记，所以个数对上也被拒（W26 91B 第 1 节）
                bool fits = sizeFits && !EvalRunner.NeedsRecordedName(set);
                string evaluation = EvalRunner.CheckModelInput(info, set, out string notChecked);
                Assert.IsNull(notChecked);
                Assert.AreEqual(fits, evaluation == null, $"evaluation player on {set.Name()}: {evaluation}");
                if (!sizeFits) StringAssert.Contains($"takes {size} observations but the observation set {set.Name()} has {set.Size()}", evaluation);
                else if (!fits) StringAssert.Contains("does not record the model's observation set", evaluation);

                string watch = WatchSetup.FitProblem(asset, set);
                Assert.AreEqual(fits, watch == null, $"watch on {set.Name()}: {watch}");

                agentObject = new GameObject("Agent under test");
                var agent = agentObject.AddComponent<TradingAgent>();
                agent.ObservationSetOverride = set;
                bool attached = ArenaController.ModelSource.TryAttach(agent, asset, out string problem);
                Assert.AreEqual(recorded.HasValue ? set == recorded.Value : fits, attached, $"attach on {set.Name()}: {problem}");
                if (recorded.HasValue && set != recorded.Value) StringAssert.Contains($"trained with the observation set {recorded.Value.Name()}", problem);
                else if (!sizeFits) StringAssert.Contains($"has {set.Size()}", problem);
                else if (!fits) StringAssert.Contains($"cannot use the observation set {set.Name()}", problem);
                Object.DestroyImmediate(agentObject);
                agentObject = null;
            }
        }
    }
}
