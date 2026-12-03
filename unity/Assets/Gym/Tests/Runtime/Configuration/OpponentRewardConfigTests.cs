// 这个文件测默认配置 gym-config.json 和第五轮的对手对不对得上。
// 它存在是为了让「模型每次选 50% 恰好得 0」在真训练的配置上也成立：
// 配置里模型的带宽、50% 那一档要和对手的常量逐位相同，改了配置这里就红。

using System;
using System.Linq;
using Gym.Core.Evaluation;
using Gym.Runtime.Configuration;
using NUnit.Framework;

namespace Gym.Tests.Runtime.Configuration
{
    public class OpponentRewardConfigTests
    {
        // 读默认配置：模型的带宽和对手的 0.05 逐位相同，档位里有一档和对手的 0.5 逐位相同。
        [Test]
        public void TheDefaultConfig_HasTheOpponentsBandAndMiddleLevel_BitForBit()
        {
            GymSettings s = GymConfigLoader.Load(GymConfigLoader.DefaultConfigPath, GymConfigLoader.DefaultSymbolsPath);
            Assert.AreEqual(BitConverter.DoubleToInt64Bits(Baselines.OpponentBand), BitConverter.DoubleToInt64Bits(s.RebalanceBand),
                "rebalanceBand");
            long middle = BitConverter.DoubleToInt64Bits(Baselines.OpponentMiddleLevel);
            Assert.IsTrue(s.DialLevels.Any(level => BitConverter.DoubleToInt64Bits(level) == middle),
                $"dialLevels [{string.Join(", ", s.DialLevels)}] contain the opponent's middle level");
        }
    }
}
