using Gym.Core.Env;
using Gym.Runtime.Evaluation;
using NUnit.Framework;

namespace Gym.Tests.Runtime.Evaluation
{
    /// <summary>
    /// 43 个数撞车（W26 91B 第 1 节、复审后修订）：long-ta 和 long-dd 都是 43 个数，评估包另比 build-info.json 记的观测集名字。
    /// 第一～三轮的老包按老观测集照旧能评；按 long-dd、long-chain 评估必须有记了名字的包。
    /// </summary>
    public class ModelObservationSetCheckTests
    {
        static EvalBuildInfo Info(int size, string set) =>
            new EvalBuildInfo { run_id = "run", vector_observation_size = size, observation_set = set };

        [Test]
        public void ALongTaModel_WithoutARecordedName_IsRefusedOnLongDd()
        {
            string problem = EvalRunner.CheckModelInput(Info(43, ""), ObservationSet.LongDd, out string notChecked);
            Assert.IsNull(notChecked);
            StringAssert.Contains("does not record the model's observation set", problem);
            StringAssert.EndsWith("Nothing was written.", problem);
            Assert.IsNotNull(EvalRunner.CheckModelInput(Info(43, null), ObservationSet.LongDd, out _));
        }

        [Test]
        public void ALongTaModel_RecordedAsLongTa_IsRefusedOnLongDd()
        {
            string problem = EvalRunner.CheckModelInput(Info(43, "long-ta"), ObservationSet.LongDd, out _);
            StringAssert.StartsWith("the model was trained with the observation set long-ta but this evaluation uses long-dd", problem);
            StringAssert.EndsWith("Nothing was written.", problem);
        }

        [Test]
        public void ALongDdModel_RecordedAsLongDd_PassesOnLongDd_AndLongChainPassesOnLongChain()
        {
            Assert.IsNull(EvalRunner.CheckModelInput(Info(43, "long-dd"), ObservationSet.LongDd, out string notChecked));
            Assert.IsNull(notChecked);
            Assert.IsNull(EvalRunner.CheckModelInput(Info(43, "LONG-DD"), ObservationSet.LongDd, out _), "names compare without case");
            Assert.IsNull(EvalRunner.CheckModelInput(Info(45, "long-chain"), ObservationSet.LongChain, out _));
            StringAssert.Contains("has 45", EvalRunner.CheckModelInput(Info(43, "long-dd"), ObservationSet.LongChain, out _));
        }

        [Test]
        public void AnOldPlayerWithoutAName_StillEvaluatesOnItsOldSet()
        {
            Assert.IsNull(EvalRunner.CheckModelInput(Info(43, ""), ObservationSet.LongTa, out string notChecked));
            Assert.IsNull(notChecked);
            Assert.IsNull(EvalRunner.CheckModelInput(Info(41, ""), ObservationSet.Long, out _));
            Assert.IsNull(EvalRunner.CheckModelInput(Info(35, null), ObservationSet.Base, out _));
            // 记了名字的老档也要对得上
            StringAssert.Contains("trained with the observation set long-dd but this evaluation uses long-ta",
                EvalRunner.CheckModelInput(Info(43, "long-dd"), ObservationSet.LongTa, out _));
        }

        [Test]
        public void NoBuildInfo_OrNoInputSize_PassesTheOldSetsButNotTheNewOnes()
        {
            Assert.IsNull(EvalRunner.CheckModelInput(null, ObservationSet.LongTa, out string noFile));
            StringAssert.StartsWith("no build-info.json", noFile);
            StringAssert.Contains("rebuild", EvalRunner.CheckModelInput(null, ObservationSet.LongDd, out _));
            StringAssert.Contains("rebuild", EvalRunner.CheckModelInput(null, ObservationSet.LongChain, out _));

            var noSize = new EvalBuildInfo { run_id = "round-1" };
            Assert.IsNull(EvalRunner.CheckModelInput(noSize, ObservationSet.Long, out string oldBuild));
            StringAssert.StartsWith("build-info.json does not record the model's input size", oldBuild);
            StringAssert.Contains("rebuild", EvalRunner.CheckModelInput(noSize, ObservationSet.LongDd, out _));
            StringAssert.Contains("rebuild", EvalRunner.CheckModelInput(noSize, ObservationSet.LongChain, out _));
        }

        [Test]
        public void AnUnknownRecordedName_IsRefused()
        {
            StringAssert.Contains("records the observation set 'long-xyz'",
                EvalRunner.CheckModelInput(Info(43, "long-xyz"), ObservationSet.LongTa, out _));
        }
    }
}
