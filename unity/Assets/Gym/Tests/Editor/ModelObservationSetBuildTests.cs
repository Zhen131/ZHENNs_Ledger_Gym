using System;
using System.IO;
using Gym.Editor;
using NUnit.Framework;

namespace Gym.Tests.Editor
{
    /// <summary>打评估包时从哪拿模型的观测集名字（W26 91B 第 1 节「43 个数撞车」）：-gymModelObs，或模型旁边的 config-used.yaml。</summary>
    public class ModelObservationSetBuildTests
    {
        string tempDir;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "gym-model-obs-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(tempDir, "run-a"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }

        const string Yaml = "# base: config/v4/dd-1.yaml\nbehaviors:\n  TradingAgent:\n    trainer_type: ppo\n" +
                            "environment_parameters:\n  fee_rate: 0.001\n  obs_set: 3\n  action_mode: 1\n  drawdown_penalty: 1\n" +
                            "torch_settings:\n  device: cpu\n";

        [Test]
        public void ObsSetValue_IsReadOnlyFromTheEnvironmentParameters()
        {
            Assert.AreEqual("3", BuildScript.ObsSetValueIn(Yaml));
            Assert.AreEqual("4", BuildScript.ObsSetValueIn("environment_parameters:\r\n  obs_set: 4 # long-chain\r\n"));
            Assert.IsNull(BuildScript.ObsSetValueIn("behaviors:\n  obs_set: 3\nenvironment_parameters:\n  fee_rate: 0.001\n"));
            Assert.IsNull(BuildScript.ObsSetValueIn(""));
        }

        [Test]
        public void TheModelsSet_ComesFromTheArgument_OrFromConfigUsed_OrIsLeftEmpty()
        {
            string model = Path.Combine(tempDir, "run-a", "TradingAgent.onnx");
            File.WriteAllText(model, "not a real model");
            Assert.IsNull(BuildScript.ReadModelObservationSet(new[] { "x" }, model, out string source));
            StringAssert.Contains("no -gymModelObs", source);

            Assert.AreEqual("long-ta", BuildScript.ReadModelObservationSet(new[] { "x", "-gymModelObs", "LONG-TA" }, model, out source));
            Assert.AreEqual("-gymModelObs", source);

            File.WriteAllText(Path.Combine(tempDir, "run-a", "config-used.yaml"), Yaml);
            Assert.AreEqual("long-dd", BuildScript.ReadModelObservationSet(new[] { "x" }, model, out source));
            StringAssert.EndsWith("config-used.yaml", source);
            Assert.AreEqual("long-dd", BuildScript.ReadModelObservationSet(new[] { "x", "-gymModelObs", "long-dd" }, model, out _));
            Assert.Throws<ArgumentException>(() => BuildScript.ReadModelObservationSet(new[] { "x", "-gymModelObs", "long-ta" }, model, out _),
                "the argument and config-used.yaml disagree");
            Assert.Throws<ArgumentException>(() => BuildScript.ReadModelObservationSet(new[] { "x", "-gymModelObs", "longer" }, model, out _));

            File.WriteAllText(Path.Combine(tempDir, "run-a", "config-used.yaml"), Yaml.Replace("obs_set: 3", "obs_set: 7"));
            Assert.Throws<FormatException>(() => BuildScript.ReadModelObservationSet(new[] { "x" }, model, out _));
        }
    }
}
