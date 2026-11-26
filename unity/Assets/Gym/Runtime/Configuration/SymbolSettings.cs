using Gym.Core.Market;

namespace Gym.Runtime.Configuration
{
    /// <summary>
    /// 一只币载入并检查过的东西：下单规则、数据，以及按它的数据起点裁过的训练段。
    /// 验证段、测试段和额外的评估段所有币共用，在 <see cref="GymSettings"/> 里。
    /// </summary>
    public sealed class SymbolSettings
    {
        public string Symbol;
        /// <summary>配置里的写法（相对路径原样），写进评估记录用。</summary>
        public string DataFile;
        /// <summary>解析后的完整路径。</summary>
        public string DataPath;
        /// <summary>只考不训的币（配置里的 evalOnly）。</summary>
        public bool EvalOnly;
        public SymbolRules Rules;
        public CandleSeries Series;
        /// <summary>
        /// 这只币的训练段：配置里的训练段早于它的第一根 candle 时，起点裁到第一根 candle 那天，
        /// 终点不变；否则就是配置里的训练段。
        /// </summary>
        public SegmentSpec Train;
        /// <summary>训练段的起点被裁过时为 true。</summary>
        public bool TrainClipped;
        /// <summary>配置里 onChainFile 的写法；为 null 或空时这只币没有链上数据。</summary>
        public string OnChainFile;
        /// <summary>链上数据文件解析后的完整路径（只算路径，不读文件）。</summary>
        public string OnChainPath;
        /// <summary>读进来的链上数据；第一次用 long-chain 时才读（GymConfigLoader.OnChainFor），之前是 null。</summary>
        public OnChainDaily OnChain;
        /// <summary>读链上数据文件时出的错（找不到、格式不对）；没读过或读成功时为 null。</summary>
        public string OnChainLoadError;
        /// <summary>已经读过一次链上数据文件（成功或失败），不再重读。</summary>
        public bool OnChainLoaded;

        public override string ToString() => Symbol;
    }
}
