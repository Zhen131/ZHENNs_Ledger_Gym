// 这个文件管「得分怎么算的」那份说明：模型训练时的风险系数、回撤系数和第五轮开关，以及从哪读来的。
// 它不管怎么读 config-used.yaml（编辑器里的 ModelTrainingConfig.cs），也不管得分怎么算（TradingEnv.cs）。
// 一条决定：读不到训练设置就写明原因、三样都留空，不猜。
// 2026-12-03 定（W28 64A 追加节第一条）。

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类是一个模型训练时的奖励设置，观战按它算每天的得分。
    /// 画面拿它拼那行「得分怎么算的」小字；这里只给数和开关，不给拼好的句子。
    /// </summary>
    public sealed class ModelTrainingSettings
    {
        ModelTrainingSettings(bool known, string unknownReason, double? riskAversion, double? drawdownPenalty,
            bool? opponentReward, string sourceFile, long? trainingSteps)
        {
            Known = known;
            UnknownReason = unknownReason;
            RiskAversion = riskAversion;
            DrawdownPenalty = drawdownPenalty;
            OpponentReward = opponentReward;
            SourceFile = sourceFile;
            TrainingSteps = trainingSteps;
        }

        /// <summary>读没读到训练设置。没读到时每天的得分、累计得分都留空。</summary>
        public bool Known { get; }
        /// <summary>没读到的原因（英文一句，以 "training settings unknown" 开头）；读到了是 null。</summary>
        public string UnknownReason { get; }
        /// <summary>风险系数 λ；没读到是 null。</summary>
        public double? RiskAversion { get; }
        /// <summary>第四轮的回撤系数；没读到是 null。</summary>
        public double? DrawdownPenalty { get; }
        /// <summary>第五轮的开关开没开（开着时得分是比对手多赚了多少）；没读到是 null。</summary>
        public bool? OpponentReward { get; }
        /// <summary>设置是从哪个文件读的（config-used.yaml 的完整路径）；没读到是 null。</summary>
        public string SourceFile { get; }

        /// <summary>
        /// 训练时定的总步数（config-used.yaml 里 behaviors 下的 max_steps），开场写「训练 500,000 步」。
        /// 文件里没写、或者没读到训练设置时是 null。
        /// </summary>
        public long? TrainingSteps { get; }

        /// <summary>
        /// 这个函数记下读到的训练设置。
        /// 举例：dd-0.5-s4-20261203 的 config-used.yaml → 风险 0、回撤 0.5、开关关、500,000 步。
        /// </summary>
        public static ModelTrainingSettings FromConfig(string sourceFile, double riskAversion, double drawdownPenalty,
            bool opponentReward, long? trainingSteps = null) =>
            new ModelTrainingSettings(true, null, riskAversion, drawdownPenalty, opponentReward, sourceFile, trainingSteps);

        /// <summary>这个函数记下「没读到训练设置」和原因，原因前面自动加上 "training settings unknown: "。</summary>
        public static ModelTrainingSettings Unknown(string why) =>
            new ModelTrainingSettings(false, "training settings unknown: " + why, null, null, null, null, null);
    }
}
