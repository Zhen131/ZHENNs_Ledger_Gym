using System;

namespace Gym.Runtime.Configuration
{
    /// <summary>
    /// gym-config.json 里 symbols 的一项：一只币、它的小时线文件，以及它是不是只考不训。
    /// 下单规则不在这里，按 symbol 去 symbols.json 里找。
    /// </summary>
    [Serializable]
    public class SymbolDataEntry
    {
        public string symbol;
        /// <summary>和顶层的 dataFile 一样：相对路径先找配置文件旁边，再找 StreamingAssets/Gym。</summary>
        public string dataFile;
        /// <summary>
        /// true：这只币只用来评估（没见过的卷子）。训练用的币（trainSymbols、-gymTrainSymbols）不许有它；
        /// -gymSymbol 选了它时，训练模式的 Agent 也拒绝开工（见 GymConfigLoader.ProblemsWithTraining）。
        /// </summary>
        public bool evalOnly;
        /// <summary>
        /// 这只币的链上日数据文件（第四轮 long-chain 用，现在只有 BTCUSDT 有），路径找法和 dataFile 一样。
        /// 空或没有：这只币没有链上数据，用 long-chain 时报错。不用 long-chain 时这个文件存不存在都没关系。
        /// 文件由 scripts/data/fetch_coinmetrics.py 下载，不进 Git。
        /// </summary>
        public string onChainFile;
    }
}
