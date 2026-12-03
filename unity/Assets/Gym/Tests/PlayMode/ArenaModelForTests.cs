// 这个文件是观战底座那几条真模型测试共用的帮手：从环境变量拿模型和评估流水，没给就报告为忽略。
// 两个变量名只在这里定义一次；老的 GYM_WATCH_MODEL 归老测试，这里不读。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;

namespace Gym.Tests.PlayMode
{
    static class ArenaModelForTests
    {
        /// <summary>真模型 .onnx 的完整路径，例如 results/round5/dd-0.5-s4-20261203/TradingAgent.onnx（旁边要有它的 config-used.yaml）。</summary>
        public const string ModelVariable = "GYM_ARENA_MODEL";
        /// <summary>评估流水 evaluations/log.csv 的完整路径，拿来和底座算出的数逐字比。</summary>
        public const string EvalLogVariable = "GYM_ARENA_EVAL_LOG";

        /// <summary>这个函数取模型的路径；没设变量时把测试报告为忽略，设了却找不到文件时判失败。</summary>
        public static string ModelOrIgnore() => PathOrIgnore(ModelVariable, "a trained dial model with its config-used.yaml");

        /// <summary>这个函数取评估流水的路径；规矩同上。</summary>
        public static string EvalLogOrIgnore() => PathOrIgnore(EvalLogVariable, "the evaluation log");

        /// <summary>
        /// 这个帮手找评估流水里符合条件的最新一行，交回整行的各列。
        /// 最新是时间最大，一样时取文件里靠后的。
        /// </summary>
        public static Dictionary<string, string> LatestRow(string logPath, Func<Dictionary<string, string>, bool> wanted)
        {
            string[] lines = File.ReadAllLines(logPath);
            string[] header = lines[0].Split(',');
            Dictionary<string, string> best = null;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                string[] cells = lines[i].Split(',');
                var row = new Dictionary<string, string>();
                for (int c = 0; c < header.Length && c < cells.Length; c++) row[header[c]] = cells[c];
                if (!wanted(row)) continue;
                if (best != null && string.CompareOrdinal(row["timestamp_utc"], best["timestamp_utc"]) < 0) continue;
                best = row;
            }
            Assert.IsNotNull(best, $"{logPath} has no matching row");
            return best;
        }

        /// <summary>这个帮手回答一行是不是 BTCUSDT、这个段、费率 0.001。</summary>
        public static bool Btc0001(Dictionary<string, string> row, string segment) =>
            row["symbol"] == "BTCUSDT" && row["segment"] == segment &&
            double.Parse(row["fee_rate"], CultureInfo.InvariantCulture) == 0.001;

        static string PathOrIgnore(string variable, string what)
        {
            string path = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrEmpty(path)) Assert.Ignore($"needs {what}: set {variable} to its full path");
            path = Path.GetFullPath(path);
            Assert.IsTrue(File.Exists(path), $"{variable} points to {path}, which does not exist");
            return path;
        }
    }
}
