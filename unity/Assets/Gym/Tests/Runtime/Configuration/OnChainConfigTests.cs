using System;
using System.Globalization;
using System.IO;
using System.Text;
using Gym.Core.Env;
using Gym.Core.Market;
using Gym.Runtime.Configuration;
using NUnit.Framework;
using UnityEngine;

namespace Gym.Tests.Runtime.Configuration
{
    /// <summary>
    /// 配置一侧的链上数据（W26 91B 第 1 节「缺数据一律报错」、第 4 步）：每一种缺法都报写明原因的英文错，
    /// 不是 long-chain 时文件存不存在都不影响。全部用临时文件夹里编出来的 CSV，不读真的链上文件。
    /// </summary>
    public class OnChainConfigTests
    {
        string tempDir;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "gym-onchain-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }

        /// <summary>2016-01-01 到 2026-12-31 每天一行；<paramref name="skip"/> 那天整行不要。</summary>
        string WriteFakeCsv(DateTime? skip = null)
        {
            var text = new StringBuilder(OnChainDaily.Header).Append('\n');
            for (var d = new DateTime(2016, 1, 1); d <= new DateTime(2026, 12, 31); d = d.AddDays(1))
            {
                if (skip.HasValue && d == skip.Value) continue;
                text.Append(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(",1.7,1200,1100,16000000\n");
            }
            string path = Path.Combine(tempDir, "fake-onchain.csv");
            File.WriteAllText(path, text.ToString());
            return path;
        }

        /// <summary>默认配置，BTC 那一项的 onChainFile 换成 <paramref name="onChainPath"/>（null 表示不写）。</summary>
        string WriteConfig(string onChainPath)
        {
            GymConfig config = JsonUtility.FromJson<GymConfig>(File.ReadAllText(GymConfigLoader.DefaultConfigPath));
            config.dataFile = Path.Combine(GymConfigLoader.DefaultDirectory, "data", "BTCUSDT-1h.csv");
            foreach (SymbolDataEntry entry in config.symbols)
            {
                entry.dataFile = Path.Combine(GymConfigLoader.DefaultDirectory, "data", entry.symbol + "-1h.csv");
                entry.onChainFile = entry.symbol == "BTCUSDT" ? onChainPath : null;
            }
            string path = Path.Combine(tempDir, "gym-config.json");
            File.WriteAllText(path, JsonUtility.ToJson(config, true));
            return path;
        }

        static GymSettings Load(string configPath, params string[] args) =>
            GymConfigLoader.Load(configPath, GymConfigLoader.DefaultSymbolsPath, args);

        [Test]
        public void TheDefaultConfig_PointsBtcAtTheDownloadedFile_AndNoOtherSymbol()
        {
            GymSettings s = GymConfigLoader.Load(GymConfigLoader.DefaultConfigPath, GymConfigLoader.DefaultSymbolsPath);
            Assert.IsTrue(s.TryGetSymbol("BTCUSDT", out SymbolSettings btc));
            Assert.AreEqual("data/BTC-onchain-1d.csv", btc.OnChainFile);
            foreach (SymbolSettings symbol in s.Symbols)
                if (symbol.Symbol != "BTCUSDT") Assert.IsTrue(string.IsNullOrEmpty(symbol.OnChainFile), symbol.Symbol);
            Assert.IsNull(btc.OnChain, "nothing is read until long-chain is used");
        }

        [Test]
        public void WithAFakeFile_LongChainLoadsForTrainingAndForEvaluation()
        {
            string config = WriteConfig(WriteFakeCsv());
            GymSettings train = Load(config, "x", "-gymObs", "long-chain");
            Assert.AreEqual(ObservationSet.LongChain, train.ObservationSet);
            Assert.IsNotNull(GymConfigLoader.OnChainFor(train.Current));
            GymSettings eval = Load(config, "x", "-gymMode", "eval", "-gymSegment", "validation-bear", "-gymObs", "long-chain");
            CollectionAssert.IsEmpty(GymConfigLoader.ProblemsWithOnChain(eval, ObservationSet.LongChain, new[] { eval.Current }, eval.EvalSegment));
        }

        [Test]
        public void NotBtc_IsAnError()
        {
            string config = WriteConfig(WriteFakeCsv());
            var e = Assert.Throws<GymConfigException>(() =>
                Load(config, "x", "-gymMode", "eval", "-gymSegment", "validation-bear", "-gymObs", "long-chain", "-gymSymbol", "ETHUSDT"));
            StringAssert.Contains("ETHUSDT has no on-chain data", e.Message);
            // 训练时混几只币：每只都要有
            var mixed = Assert.Throws<GymConfigException>(() =>
                Load(config, "x", "-gymObs", "long-chain", "-gymTrainSymbols", "BTCUSDT,ADAUSDT"));
            StringAssert.Contains("ADAUSDT has no on-chain data", mixed.Message);
            StringAssert.DoesNotContain("BTCUSDT has no", mixed.Message);
        }

        [Test]
        public void NoFile_IsAnError_ThatNamesThePath()
        {
            string missing = Path.Combine(tempDir, "not-downloaded.csv");
            var e = Assert.Throws<GymConfigException>(() => Load(WriteConfig(missing), "x", "-gymObs", "long-chain"));
            StringAssert.Contains("on-chain data file not found", e.Message);
            StringAssert.Contains("not-downloaded.csv", e.Message);
        }

        [Test]
        public void AMissingDayInTheTrainingSegment_IsAnError_ButNotForAnEvaluationThatDoesNotUseIt()
        {
            string config = WriteConfig(WriteFakeCsv(new DateTime(2019, 6, 1)));
            var e = Assert.Throws<GymConfigException>(() => Load(config, "x", "-gymObs", "long-chain"));
            StringAssert.Contains("no row for 2019-06-01", e.Message);
            Assert.DoesNotThrow(() => Load(config, "x", "-gymMode", "eval", "-gymSegment", "validation-bear", "-gymObs", "long-chain"),
                "a gap in the training years does not stop an evaluation of 2022");
        }

        [Test]
        public void AnEmptyCellOrNoSupply_IsAnError()
        {
            string path = WriteFakeCsv();
            string text = File.ReadAllText(path)
                .Replace("2022-03-10,1.7,1200,1100,16000000", "2022-03-10,1.7,,1100,16000000")
                .Replace("2022-05-10,1.7,1200,1100,16000000", "2022-05-10,1.7,1200,1100,-1");
            File.WriteAllText(path, text);
            var e = Assert.Throws<GymConfigException>(() =>
                Load(WriteConfig(path), "x", "-gymMode", "eval", "-gymSegment", "validation-bear", "-gymObs", "long-chain"));
            StringAssert.Contains("FlowInExNtv on 2022-03-10 is empty or not a number", e.Message);
            StringAssert.Contains("SplyCur on 2022-05-10 is empty or not a number > 0", e.Message);
        }

        [Test]
        public void OtherSets_DoNotCareWhetherTheFileExists()
        {
            string config = WriteConfig(Path.Combine(tempDir, "not-downloaded.csv"));
            foreach (string set in new[] { "base", "long", "long-ta", "long-dd" })
                Assert.DoesNotThrow(() => Load(config, "x", "-gymObs", set), set);
            GymSettings s = Load(config, "x", "-gymObs", "long-dd");
            CollectionAssert.IsEmpty(GymConfigLoader.ProblemsWithOnChain(s, ObservationSet.LongDd, s.Symbols, null));
        }

        // ---- -gymDrawdownPenalty

        [Test]
        public void TheDrawdownArgument_IsReadAndChecked()
        {
            Assert.IsNull(GymConfigLoader.Load(GymConfigLoader.DefaultConfigPath, GymConfigLoader.DefaultSymbolsPath).DrawdownPenaltyArg);
            Assert.AreEqual(1.0, Load(GymConfigLoader.DefaultConfigPath, "x", "-gymDrawdownPenalty", "1").DrawdownPenaltyArg);
            Assert.AreEqual(5.0, Load(GymConfigLoader.DefaultConfigPath, "x", "-gymDrawdownPenalty", "5").DrawdownPenaltyArg);
            Assert.AreEqual(0.0, Load(GymConfigLoader.DefaultConfigPath, "x", "-gymDrawdownPenalty", "0").DrawdownPenaltyArg);
            foreach (string bad in new[] { "-0.1", "5.0001" })
            {
                var e = Assert.Throws<GymConfigException>(() => Load(GymConfigLoader.DefaultConfigPath, "x", "-gymDrawdownPenalty", bad));
                Assert.AreEqual($"-gymDrawdownPenalty {bad} is out of range: must be a finite value in [0, 5]", e.Errors[0]);
            }
            foreach (string bad in new[] { "NaN", "Infinity", "abc" })
            {
                var e = Assert.Throws<GymConfigException>(() => Load(GymConfigLoader.DefaultConfigPath, "x", "-gymDrawdownPenalty", bad));
                StringAssert.Contains("-gymDrawdownPenalty", e.Errors[0]);
            }
        }
    }
}
