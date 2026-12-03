// 这个文件管观战从模型旁的 config-used.yaml 读出训练设置：观测集、动作模式、旋钮的两样、奖励的三样。
// 它不管拿这些设置去核模型、挂模型（WatchSetup.cs、WatchModelAttacher.cs）。
// 读 yaml 只用 BuildScript 那一份：观测集用 ReadModelObservationSet，别的键用 EnvironmentParameterIn。
// 一条决定：文件在、奖励的某个键没写时，按训练时的缺省值 0 明着填上，不留空。
// 2026-12-03 定（W28 66B 第 2.2 节第 1 条、第 6 节已裁决第 8 条）。

using System;
using System.Globalization;
using System.IO;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Runtime.Agents;

namespace Gym.Editor
{
    /// <summary>
    /// 这个类是一个模型训练时的设置，从模型所在文件夹（或上一级）的 config-used.yaml 读来。
    /// 没有这份文件时 <see cref="ConfigPath"/> 是 null，别的都是 null，观战走原来的路。
    /// </summary>
    public sealed class ModelTrainingConfig
    {
        /// <summary>读的那份 config-used.yaml 的完整路径；没找到时是 null。</summary>
        public string ConfigPath { get; private set; }
        /// <summary>训练时的观测集（obs_set）；没写时是 null。</summary>
        public ObservationSet? ObservationSet { get; private set; }
        /// <summary>训练时的动作模式（action_mode）；没写时是 null。</summary>
        public ActionMode? ActionMode { get; private set; }
        /// <summary>训练时旋钮每次走几根（decision_hours）；没写时是 null。</summary>
        public double? DecisionHours { get; private set; }
        /// <summary>训练时旋钮的调仓带宽（rebalance_band）；没写时是 null。</summary>
        public double? RebalanceBand { get; private set; }
        /// <summary>奖励的三样设置；没有 config-used.yaml 时是「不知道」。</summary>
        public ModelTrainingSettings Reward { get; private set; }

        /// <summary>
        /// 这个函数读 <paramref name="modelFile"/> 旁边的训练设置。
        /// 举例：results/round5/dd-0.5-s4-20261203/TradingAgent.onnx → 观测集 long-dd、旋钮模式、回撤系数 0.5、风险 0、开关关。
        /// 出错：任何一个值读不懂时抛 FormatException 或 ArgumentException，消息写明文件和键，调用方原话转给人看。
        /// </summary>
        public static ModelTrainingConfig Read(string modelFile)
        {
            string path = BuildScript.FindConfigUsed(modelFile);
            if (path == null)
                return new ModelTrainingConfig { Reward = ModelTrainingSettings.Unknown($"no {BuildScript.ConfigUsedFile} next to {modelFile}") };
            string yaml = File.ReadAllText(path);
            var config = new ModelTrainingConfig { ConfigPath = path };
            string set = BuildScript.ReadModelObservationSet(Array.Empty<string>(), modelFile, out _);
            if (set != null && ObservationSets.TryParse(set, out ObservationSet parsed)) config.ObservationSet = parsed;
            double? mode = Number(yaml, path, TradingAgent.ActionModeKey);
            if (mode.HasValue)
            {
                if (!ActionModes.TryFromParameter(mode.Value, out ActionMode chosen))
                    throw new FormatException($"{path}: {TradingAgent.ActionModeKey} '{mode.Value.ToString(CultureInfo.InvariantCulture)}' " +
                                              $"is not {ActionModes.ParameterValuesText}");
                config.ActionMode = chosen;
            }
            config.DecisionHours = Number(yaml, path, TradingAgent.DecisionHoursKey);
            config.RebalanceBand = Number(yaml, path, TradingAgent.RebalanceBandKey);
            config.Reward = ReadReward(yaml, path);
            return config;
        }

        /// <summary>
        /// 这个函数读奖励的三样，没写的键填训练时的缺省值（现在都是 0，开关是关）。
        /// 缺省值从哪来：风险系数取预制体的 defaultRiskAversion，另两样取 TradingAgent 的缺省常量（W28 66B 第 1 节最后一条）。
        /// 出错：值不合规矩（风险系数为负、回撤系数不在 [0, 5]、开关不是 0 或 1）时抛 FormatException。
        /// </summary>
        static ModelTrainingSettings ReadReward(string yaml, string path)
        {
            double risk = Number(yaml, path, TradingAgent.RiskAversionKey) ?? PrefabRiskAversion();
            double drawdown = Number(yaml, path, TradingAgent.DrawdownPenaltyKey) ?? TradingAgent.DefaultDrawdownPenalty;
            double opponent = Number(yaml, path, TradingAgent.OpponentRewardKey) ?? TradingAgent.DefaultOpponentReward;
            if (!RewardFunction.IsValidRiskAversion(risk))
                throw new FormatException($"{path}: {TradingAgent.RiskAversionKey} {Text(risk)} is not a finite value >= 0");
            if (!RewardFunction.IsValidDrawdownPenalty(drawdown))
                throw new FormatException($"{path}: {TradingAgent.DrawdownPenaltyKey} {Text(drawdown)} is not in " +
                                          $"[0, {Text(RewardFunction.MaxDrawdownPenalty)}]");
            if (!RewardFunction.IsValidOpponentRewardSwitch(opponent))
                throw new FormatException($"{path}: {TradingAgent.OpponentRewardKey} {Text(opponent)} is not 0 or 1");
            return ModelTrainingSettings.FromConfig(path, risk, drawdown, opponent == 1, MaxSteps(yaml, path));
        }

        /// <summary>训练器设置里总步数那个键的名字。</summary>
        public const string MaxStepsKey = "max_steps";

        /// <summary>
        /// 这个函数读 behaviors 下的 max_steps，开场写「训练多少步」；没写时返回 null。
        /// 举例：dd-0.5-s4-20261203 的 config-used.yaml 写 500000 → 答 500,000。
        /// 为什么不取最后一个存档的步数：同一份配置的模型都一样，也和设计稿一致。
        /// （2026-12-03 执行时定，W28 68C。）
        /// 出错：写了却不是整数时抛 FormatException，写明文件和原文。
        /// </summary>
        static long? MaxSteps(string yaml, string path)
        {
            string text = BuildScript.SectionValueIn(yaml, BuildScript.BehaviorsSection, MaxStepsKey);
            if (text == null) return null;
            if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long steps) || steps < 0)
                throw new FormatException($"{path}: {MaxStepsKey} '{text}' is not a whole number of steps");
            return steps;
        }

        /// <summary>
        /// 这个函数读 environment_parameters 下一个键的数；没写时返回 null。
        /// 出错：写了却不是数时抛 FormatException，写明文件、键和原文。
        /// </summary>
        static double? Number(string yaml, string path, string key)
        {
            string text = BuildScript.EnvironmentParameterIn(yaml, key);
            if (text == null) return null;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                throw new FormatException($"{path}: {key} '{text}' is not a number");
            return value;
        }

        /// <summary>
        /// 这个函数取训练时风险系数的缺省值：训练用的预制体 TradingAgent.prefab 上的 defaultRiskAversion（现在是 0）。
        /// 出错：预制体或它上面的 TradingAgent 找不到时抛 InvalidOperationException。
        /// </summary>
        static double PrefabRiskAversion()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(GymSceneBuilder.PrefabPath);
            TradingAgent agent = prefab != null ? prefab.GetComponent<TradingAgent>() : null;
            if (agent == null) throw new InvalidOperationException($"{GymSceneBuilder.PrefabPath} has no TradingAgent");
            return agent.DefaultRiskAversion;
        }

        /// <summary>这个函数把数写成能原样读回的文字，报错里用。</summary>
        static string Text(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    }
}
