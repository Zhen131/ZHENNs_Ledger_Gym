// 这个文件测观战挂模型之前怎么读模型旁的 config-used.yaml、怎么照它设 Agent、什么时候拒。
// 它存在是为了防三种错：读到了别处同名的键或被注释掉的键；该拒的（观测集、动作模式、旋钮设置对不上）悄悄挂上；
// 读不懂的值被当成缺省。模型用仓库里提交的第二轮模型（35 个数、下单模式）复制到临时文件夹，配上手写的 yaml，不靠环境变量。

using System;
using System.IO;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Editor;
using Gym.Runtime.Agents;
using Gym.Runtime.Arena;
using Gym.Runtime.Watch;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gym.Tests.Editor
{
    public class WatchTrainingSettingsTests
    {
        const string TrackedModel = "models/round2/ppo_v2-s3-20261020/TradingAgent.onnx";

        string folder;
        GameObject agentObject;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "gym-watch-training-settings-" + Guid.NewGuid().ToString("N"));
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

        /// <summary>这个帮手把仓库里的第二轮模型复制到临时的 run 文件夹，旁边写上 <paramref name="yaml"/>（为 null 时不写）。</summary>
        string ModelWith(string run, string yaml)
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", TrackedModel));
            Assert.IsTrue(File.Exists(source), $"{source} is tracked in the repository and must exist");
            string runFolder = Path.Combine(folder, "arena-test-" + run);
            Directory.CreateDirectory(runFolder);
            string model = Path.Combine(runFolder, "TradingAgent.onnx");
            File.Copy(source, model);
            if (yaml != null) File.WriteAllText(Path.Combine(runFolder, BuildScript.ConfigUsedFile), yaml);
            return model;
        }

        /// <summary>这个帮手造一份训练配置的文字，environment_parameters 里放 <paramref name="parameters"/> 这几行。</summary>
        static string Yaml(string parameters) =>
            "# base: config/v4/hand-made.yaml\nbehaviors:\n  TradingAgent:\n    trainer_type: ppo\n" +
            "environment_parameters:\n  fee_rate: 0.001\n" + parameters + "torch_settings:\n  device: cpu\n";

        TradingAgent NewAgent()
        {
            agentObject = new GameObject("Agent under test");
            return agentObject.AddComponent<TradingAgent>();
        }

        /// <summary>这个帮手导入并记住模型，再挂到一个新 Agent 上；返回挂没挂上和原因。</summary>
        bool Attach(string model, out string problem, out TradingAgent agent, Action<TradingAgent> before = null)
        {
            string asset = WatchSetup.Remember(model);
            agent = NewAgent();
            before?.Invoke(agent);
            return WatchController.ModelSource.TryAttach(agent, asset, out problem);
        }

        // 一份 yaml：behaviors 下有同名的 drawdown_penalty，节内有被 # 注释掉的 drawdown_penalty: 2，节内真正写的是 0.5。
        // 按键名读应只读到 0.5；obs_set 的老读法照旧。
        [Test]
        public void AKey_IsReadOnlyFromTheEnvironmentParameters_AndNotFromAComment()
        {
            string yaml = "behaviors:\n  drawdown_penalty: 9\n  TradingAgent:\n    trainer_type: ppo\n" +
                          "environment_parameters:\n  # drawdown_penalty: 2\n  obs_set: 3 # long-dd\n  drawdown_penalty: 0.5\n" +
                          "torch_settings:\n  drawdown_penalty: 7\n";
            Assert.AreEqual("0.5", BuildScript.EnvironmentParameterIn(yaml, TradingAgent.DrawdownPenaltyKey));
            Assert.AreEqual("3", BuildScript.EnvironmentParameterIn(yaml, TradingAgent.ObservationSetKey));
            Assert.AreEqual("3", BuildScript.ObsSetValueIn(yaml));
            Assert.IsNull(BuildScript.EnvironmentParameterIn(yaml, TradingAgent.OpponentRewardKey));
            Assert.IsNull(BuildScript.EnvironmentParameterIn("environment_parameters:\n  # opponent_reward: 1\n", TradingAgent.OpponentRewardKey));
        }

        // 观测集的判断（纯函数），五档逐格：模型旁记了哪一档就只认那一档；没记时照旧，long-dd、long-chain 叫人把 yaml 放到模型旁边。
        [Test]
        public void TheObservationCheck_ForEverySetAndEveryModelSize()
        {
            foreach (ObservationSet wanted in ObservationSets.All)
            foreach (ObservationSet model in ObservationSets.All)
            {
                int size = model.Size();
                string label = $"model of {model.Name()} ({size}), set {wanted.Name()}";

                // 记了观测集：用记的那一档，个数对上才挂
                string recorded = WatchSetup.ObservationFitProblem(size, wanted, null, ObservationSet.Base, out ObservationSet use);
                Assert.AreEqual(wanted, use, label);
                Assert.AreEqual(size == wanted.Size(), recorded == null, $"recorded: {label}: {recorded}");

                // 记了观测集、Agent 又要另一档：拒
                foreach (ObservationSet forced in ObservationSets.All)
                {
                    string both = WatchSetup.ObservationFitProblem(size, wanted, forced, ObservationSet.Base, out _);
                    if (forced != wanted) StringAssert.Contains($"trained with the observation set {wanted.Name()}", both, label);
                    else Assert.AreEqual(recorded, both, label);
                }

                // 没记：用配置的那一档，long-dd、long-chain 个数对上也拒
                string plain = WatchSetup.ObservationFitProblem(size, null, null, wanted, out use);
                Assert.AreEqual(wanted, use);
                bool needsName = wanted == ObservationSet.LongDd || wanted == ObservationSet.LongChain;
                Assert.AreEqual(size == wanted.Size() && !needsName, plain == null, $"not recorded: {label}: {plain}");
                if (size == wanted.Size() && needsName) StringAssert.Contains("config-used.yaml from training next to the model", plain);
            }
        }

        // 第二轮模型旁写 obs_set 0、action_mode 0：挂上，Agent 用 base、下单模式；奖励三样明着设成 0，说明里写着读的文件。
        [Test]
        public void AModelWithItsConfig_IsAttachedWithTheRecordedSettings()
        {
            string model = ModelWith("base-orders", Yaml("  obs_set: 0\n  action_mode: 0\n"));
            Assert.IsTrue(Attach(model, out string problem, out TradingAgent agent), problem);
            Assert.AreEqual(ObservationSet.Base, agent.ObservationSetOverride);
            Assert.AreEqual(ActionMode.Orders, agent.ActionModeOverride);
            Assert.AreEqual(0.0, agent.RiskAversionOverride);
            Assert.AreEqual(0.0, agent.DrawdownPenaltyOverride);
            Assert.AreEqual(0.0, agent.OpponentRewardOverride);
            ModelTrainingSettings training = ModelTrainingSettingsRecord.Of(agent);
            Assert.IsTrue(training.Known);
            Assert.AreEqual(Path.Combine(Path.GetDirectoryName(model), BuildScript.ConfigUsedFile), training.SourceFile);
        }

        // yaml 写回撤系数 0.5、开关 1（节内另有一行被注释掉的回撤系数 2）：读到 0.5 和「开」。
        [Test]
        public void TheRewardSettings_AreReadFromTheConfig()
        {
            string model = ModelWith("reward", Yaml("  # drawdown_penalty: 2\n  drawdown_penalty: 0.5\n  opponent_reward: 1\n"));
            ModelTrainingConfig config = ModelTrainingConfig.Read(model);
            Assert.AreEqual(0.5, config.Reward.DrawdownPenalty);
            Assert.AreEqual(true, config.Reward.OpponentReward);
            Assert.AreEqual(0.0, config.Reward.RiskAversion);
            Assert.IsNull(config.ObservationSet);
            Assert.IsNull(config.ActionMode);
        }

        // 记了 base、Agent 却要 long：拒，写明模型用 base 训、这里要 long。
        [Test]
        public void ARecordedSetThatDiffersFromTheAgentsSet_IsRefused()
        {
            string model = ModelWith("base-vs-long", Yaml("  obs_set: 0\n"));
            Assert.IsFalse(Attach(model, out string problem, out _, a => a.ObservationSetOverride = ObservationSet.Long));
            StringAssert.Contains("trained with the observation set base", problem);
            StringAssert.Contains("this watch wants long", problem);
        }

        // 记了 long（41 个数）、模型却是 35 个数：拒，写明两个数。
        [Test]
        public void ARecordedSetOfAnotherSize_IsRefused()
        {
            string model = ModelWith("long-size", Yaml("  obs_set: 1\n"));
            Assert.IsFalse(Attach(model, out string problem, out _));
            StringAssert.Contains("takes 35 observations but the observation set long has 41", problem);
        }

        // 记了 action_mode 1（旋钮）、模型是下单模式的形状：照旧核动作形状，拒。Agent 要下单模式而 yaml 记旋钮：拒。
        [Test]
        public void TheRecordedActionMode_IsUsed_AndChecked()
        {
            string dial = ModelWith("dial", Yaml("  action_mode: 1\n"));
            Assert.IsFalse(Attach(dial, out string problem, out _));
            StringAssert.Contains("0 continuous + [", problem);

            string orders = ModelWith("orders", Yaml("  action_mode: 0\n"));
            Assert.IsFalse(Attach(orders, out problem, out _, a => a.ActionModeOverride = ActionMode.Dial));
            StringAssert.Contains("trained with the action mode orders", problem);
        }

        // decision_hours 12、rebalance_band 0.1 和配置的 24、0.05 不同：拒，写明两个数；值相同（24、0.05）照常挂。
        [Test]
        public void DialSettingsThatDifferFromTheConfig_AreRefused_AndEqualOnesAreFine()
        {
            Assert.IsFalse(Attach(ModelWith("hours", Yaml("  decision_hours: 12\n")), out string problem, out _));
            StringAssert.Contains("decision_hours 12", problem);
            StringAssert.Contains("says 24", problem);
            Assert.IsFalse(Attach(ModelWith("band", Yaml("  rebalance_band: 0.1\n")), out problem, out _));
            StringAssert.Contains("rebalance_band 0.1", problem);
            StringAssert.Contains("says 0.05", problem);
            Assert.IsTrue(Attach(ModelWith("same", Yaml("  decision_hours: 24\n  rebalance_band: 0.05\n")), out problem, out _), problem);
        }

        // 读不懂的值（risk_aversion: abc）：拒，带上读的函数的原话。
        [Test]
        public void AValueThatCannotBeRead_IsRefusedWithTheReadersWords()
        {
            Assert.IsFalse(Attach(ModelWith("bad", Yaml("  risk_aversion: abc\n")), out string problem, out _));
            StringAssert.Contains("risk_aversion 'abc' is not a number", problem);
        }

        // 模型旁没有 config-used.yaml：照原来的路挂上（第二轮模型是 base），训练设置记成「不知道」，奖励三样不设。
        [Test]
        public void WithoutAConfig_TheOldWayIsTaken_AndTheTrainingSettingsAreUnknown()
        {
            Assert.IsTrue(Attach(ModelWith("no-config", null), out string problem, out TradingAgent agent), problem);
            Assert.IsNull(agent.ObservationSetOverride);
            Assert.IsNull(agent.DrawdownPenaltyOverride);
            ModelTrainingSettings training = ModelTrainingSettingsRecord.Of(agent);
            Assert.IsFalse(training.Known);
            StringAssert.Contains("no config-used.yaml next to", training.UnknownReason);
        }

        // 记录记的是另一个模型：当作没有 config-used.yaml，走原来的路，训练设置「不知道」。
        // 记录的 .onnx 已经被删掉：拒，叫人从菜单重新选一次。
        [Test]
        public void ARecordForAnotherModel_TakesTheOldWay_AndAMissingFileIsRefused()
        {
            string other = ModelWith("other", Yaml("  obs_set: 1\n"));
            string otherAsset = WatchSetup.Remember(other);
            string mine = ModelWith("mine", Yaml("  obs_set: 0\n"));
            WatchSetup.Remember(mine);
            TradingAgent agent = NewAgent();
            Assert.IsTrue(WatchController.ModelSource.TryAttach(agent, otherAsset, out string problem), problem);
            StringAssert.Contains("the remembered watch model is", ModelTrainingSettingsRecord.Of(agent).UnknownReason);

            File.Delete(mine);
            Assert.IsFalse(Attach_NoRemember(WatchModelMemory.Read().model_asset, out problem));
            StringAssert.Contains("is not there any more", problem);
            StringAssert.Contains(WatchSetup.MenuPath, problem);
        }

        // 同一个 Agent 先挂回撤系数 0.5、开关开的模型，再挂一个旁边没有 yaml 的模型：
        // 第二次挂上后三样奖励设置都清空，训练设置记成「不知道」，不带上一个模型的 0.5。
        [Test]
        public void ReattachingTheSameAgent_ClearsThePreviousModelsRewardSettings()
        {
            string first = ModelWith("first", Yaml("  obs_set: 0\n  drawdown_penalty: 0.5\n"));
            Assert.IsTrue(Attach(first, out string problem, out TradingAgent agent), problem);
            Assert.AreEqual(0.5, agent.DrawdownPenaltyOverride);

            string second = WatchSetup.Remember(ModelWith("second", null));
            Assert.IsTrue(WatchController.ModelSource.TryAttach(agent, second, out problem), problem);
            Assert.IsNull(agent.RiskAversionOverride);
            Assert.IsNull(agent.DrawdownPenaltyOverride);
            Assert.IsNull(agent.OpponentRewardOverride);
            Assert.IsFalse(ModelTrainingSettingsRecord.Of(agent).Known);
        }

        /// <summary>这个帮手不重新导入，直接把已在工程里的 asset 挂到新 Agent 上。</summary>
        bool Attach_NoRemember(string asset, out string problem)
        {
            Object.DestroyImmediate(agentObject);
            TradingAgent agent = NewAgent();
            return WatchController.ModelSource.TryAttach(agent, asset, out problem);
        }
    }
}
