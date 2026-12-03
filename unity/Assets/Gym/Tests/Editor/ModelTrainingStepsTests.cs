// 这个文件测开场「训练了多少步」那个数从哪来：模型旁 config-used.yaml 里 behaviors 下的 max_steps。
// 它存在是为了防读错地方（别的节里同名的键、被 # 注释掉的键），或者没写时编一个数。
// 只用手写的 yaml 文字和临时文件夹，不用模型、不靠环境变量。

using System;
using System.IO;
using Gym.Editor;
using NUnit.Framework;

namespace Gym.Tests.Editor
{
    public class ModelTrainingStepsTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-training-steps-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        /// <summary>这个帮手在临时文件夹写一份 config-used.yaml，交出旁边那个（不存在的）模型路径。</summary>
        string ModelNextTo(string yaml)
        {
            File.WriteAllText(Path.Combine(folder, BuildScript.ConfigUsedFile), yaml);
            return Path.Combine(folder, "TradingAgent.onnx");
        }

        // behaviors 节里写着 max_steps: 500000，别的节里另有一个 max_steps: 7：只读到 behaviors 里那个 "500000"。
        // 节里被 # 注释掉的那一行不算。environment_parameters 的读法照旧。
        [Test]
        public void MaxSteps_IsReadOnlyFromTheBehaviorsSection()
        {
            const string yaml = "behaviors:\n  TradingAgent:\n    # max_steps: 1\n    max_steps: 500000  # round five\n" +
                                "environment_parameters:\n  max_steps: 7\n  obs_set: 3\n";
            Assert.AreEqual("500000", BuildScript.SectionValueIn(yaml, BuildScript.BehaviorsSection, ModelTrainingConfig.MaxStepsKey));
            Assert.AreEqual("7", BuildScript.EnvironmentParameterIn(yaml, ModelTrainingConfig.MaxStepsKey));
            Assert.AreEqual("3", BuildScript.ObsSetValueIn(yaml));
        }

        // config-used.yaml 写 max_steps: 500000 → 训练设置里是 500,000 步；没写 → 空，开场写横线。
        [Test]
        public void TheTrainingSettings_CarryTheMaxSteps()
        {
            string model = ModelNextTo("behaviors:\n  TradingAgent:\n    max_steps: 500000\nenvironment_parameters:\n  drawdown_penalty: 0.5\n");
            ModelTrainingConfig config = ModelTrainingConfig.Read(model);
            Assert.AreEqual(500000L, config.Reward.TrainingSteps);
            Assert.AreEqual(0.5, config.Reward.DrawdownPenalty);

            model = ModelNextTo("behaviors:\n  TradingAgent:\n    trainer_type: ppo\nenvironment_parameters:\n  obs_set: 3\n");
            Assert.IsNull(ModelTrainingConfig.Read(model).Reward.TrainingSteps);
        }

        // 写了却不是整数（5e5）：读的时候就报错，写明文件和原文，不猜。
        [Test]
        public void MaxStepsThatIsNotAWholeNumber_IsRefused()
        {
            string model = ModelNextTo("behaviors:\n  TradingAgent:\n    max_steps: 5e5\n");
            var e = Assert.Throws<FormatException>(() => ModelTrainingConfig.Read(model));
            StringAssert.Contains("max_steps '5e5'", e.Message);
        }
    }
}
