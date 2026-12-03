// 这个文件测观测向量的分组表：五档观测各有一张，画面按它把模型看到的数分块显示。
// 它存在是为了防分组漏号、重号，或者 ObservationBuilder 加了号码而分组表没跟上。

using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Env;
using NUnit.Framework;

namespace Gym.Tests.Core.Arena
{
    public class ObservationGroupsTests
    {
        // 五档观测（35、41、43、43、45 个数）：每个号码恰好在一个组里，价格窗口那一组正好 32 个。
        [Test]
        public void EveryNumberIsInExactlyOneGroup_AndThePriceWindowHasThirtyTwo()
        {
            foreach (ObservationSet set in ObservationSets.All)
            {
                IReadOnlyList<ObservationGroup> groups = ObservationGroups.For(set);
                var owner = new int[set.Size()];
                foreach (ObservationGroup group in groups)
                    for (int i = group.First; i < group.First + group.Count; i++)
                    {
                        Assert.Less(i, set.Size(), $"{set.Name()}: {group.Name} reaches past the vector");
                        owner[i]++;
                    }
                for (int i = 0; i < owner.Length; i++) Assert.AreEqual(1, owner[i], $"{set.Name()}: number {i}");
                Assert.AreEqual("price-window", groups[0].Name);
                Assert.AreEqual(0, groups[0].First);
                Assert.AreEqual(32, groups[0].Count);
            }
        }

        // long-ta 的 41、42 号是 MACD、RSI，long-dd 和 long-chain 的 41、42 号是本局回撤，两样不会混。
        [Test]
        public void NumbersFortyOneAndFortyTwo_AreNamedByTheSet()
        {
            Assert.AreEqual("macd", ObservationGroups.For(ObservationSet.LongTa)[10].Name);
            Assert.AreEqual("episode-drawdown", ObservationGroups.For(ObservationSet.LongDd)[10].Name);
            Assert.AreEqual("on-chain-mvrv", ObservationGroups.For(ObservationSet.LongChain)[13].Name);
        }
    }
}
