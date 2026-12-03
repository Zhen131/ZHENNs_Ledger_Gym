using System;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Runtime.Agents;
using Gym.Runtime.Arena;
using Gym.Runtime.Configuration;
using Gym.Runtime.Watch;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEngine;

namespace Gym.Editor
{
    /// <summary>
    /// 在 editor 里把记住的模型挂到观战的 Agent 上。Gym.Runtime 看不见模型的类型，所以这一步放在 editor
    /// 程序集：editor 一加载（包括每次进入播放时重新加载脚本），就把自己登记到 <see cref="WatchController.ModelSource"/>。
    /// 推理设置（只推理、确定性、Burst）已经由场景生成器按评估包的那一份写进 Watch scene，这里只挂模型。
    /// 挂之前照 <see cref="WatchSetup.CheckModel"/> 查一遍：先看 asset 在不在，再按记录找到当初选的 .onnx 和旁边的
    /// config-used.yaml。记录不是这个 asset 时当作没有训练设置。查过了就照它设 Agent 的观测集、动作模式和奖励的三样，
    /// 训练设置另记在 Agent 身上的 <see cref="ModelTrainingSettingsRecord"/>；对不上就不挂，原因写进 problem。
    /// </summary>
    [InitializeOnLoad]
    public sealed class WatchModelAttacher : IWatchModelSource
    {
        static WatchModelAttacher() => WatchController.ModelSource = new WatchModelAttacher();

        /// <summary>
        /// 这个函数把 <paramref name="modelAsset"/> 查过以后挂到 <paramref name="agent"/> 上；挂上返回 true。
        /// 出错：asset 不在、记录的文件不在、训练设置读不懂或和要用的对不上时返回 false，原因写进 <paramref name="problem"/>，Agent 不动。
        /// </summary>
        public bool TryAttach(TradingAgent agent, string modelAsset, out string problem)
        {
            var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(modelAsset);
            if (model == null)
            {
                problem = $"the remembered watch model {modelAsset} is not in the project any more; choose one again with {WatchSetup.MenuPath}";
                return false;
            }
            WatchModelFit fit = null;
            try
            {
                WatchModelRecord record = WatchModelMemory.Read();
                bool ours = record != null && record.model_asset == modelAsset;
                string why = record == null ? "no remembered watch model" : $"the remembered watch model is {record.model_asset}, not {modelAsset}";
                problem = WatchSetup.CheckModel(modelAsset, ours ? record.source_file : null, ours ? null : why,
                    agent.ObservationSetOverride, agent.ActionModeOverride, GymConfigLoader.LoadForRuntime(), out fit);
            }
            catch (Exception e)
            {
                problem = $"could not check the watch model {modelAsset} against the observation set and the action mode: {e.Message}";
            }
            if (problem != null) return false;
            Apply(agent, fit);
            agent.GetComponent<BehaviorParameters>().Model = model;
            return true;
        }

        /// <summary>
        /// 这个函数照查过的结果设 Agent：config-used.yaml 记了观测集、动作模式就设上。
        /// 读到训练设置时三样奖励设置一律明着设上，免得命令行的系数混进来（W28 66B 第 2.2 节第 1 条）。
        /// 设之前先清掉上一个模型留下的三样。
        /// 这样同一个 Agent 换挂一个读不到设置的模型时，不带旧值。
        /// （2026-12-03 定，W28 66D 第三节建议第 7 条、67B「先做」第 3 条。）
        /// </summary>
        static void Apply(TradingAgent agent, WatchModelFit fit)
        {
            if (fit.ObservationSetFromConfig) agent.ObservationSetOverride = fit.ObservationSet;
            if (fit.ActionModeFromConfig) agent.ActionModeOverride = fit.ActionMode;
            agent.RiskAversionOverride = null;
            agent.DrawdownPenaltyOverride = null;
            agent.OpponentRewardOverride = null;
            ModelTrainingSettings training = fit.Training;
            if (training.Known)
            {
                agent.RiskAversionOverride = training.RiskAversion;
                agent.DrawdownPenaltyOverride = training.DrawdownPenalty;
                agent.OpponentRewardOverride = training.OpponentReward == true ? 1 : 0;
                Debug.Log($"[Gym] watch: training settings from {training.SourceFile}: observations {fit.ObservationSet.Name()}, " +
                          $"actions {fit.ActionMode.Name()}, risk aversion {training.RiskAversion}, drawdown penalty {training.DrawdownPenalty}, " +
                          $"opponent reward {(training.OpponentReward == true ? "on" : "off")}");
            }
            else
            {
                Debug.Log($"[Gym] watch: {training.UnknownReason}; observations {fit.ObservationSet.Name()}, actions {fit.ActionMode.Name()}");
            }
            ModelTrainingSettingsRecord.Write(agent, training);
        }
    }
}
