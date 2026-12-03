// 这个文件测观战底座的回合得分、总分、门槛和输赢，和 score_round3.py 算出来是不是逐位相同。
// 它存在是为了防 C# 和 Python 两份打分各改各的：两边共用 scripts/eval/arena-score-cases.json，
// Python 那边由 test_arena_score_cases.py 核，这边核 C#。期望值是 Python 算的，这里不许改样例去凑。

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Gym.Core.Arena;
using NUnit.Framework;
using UnityEngine;

namespace Gym.Tests.Core.Arena
{
    public class ArenaScoreCasesTests
    {
        const string CasesFile = "scripts/eval/arena-score-cases.json";

        [Serializable]
        class CasesData
        {
            public RoundData[] rounds;
            public CaseData[] cases;
        }

        [Serializable]
        class RoundData
        {
            public string name;
            public string threshold;
        }

        [Serializable]
        class CaseData
        {
            public string name;
            public CaseRound[] rounds;
            public string expected_agent_total;
            public string expected_opponent_total;
            public string expected_agent_total_4dp;
            public string expected_opponent_total_4dp;
            public bool expected_both_thresholds_passed;
            public string expected_winner;
        }

        [Serializable]
        class CaseRound
        {
            public string round;
            public string agent_return;
            public string agent_max_drawdown;
            public string opponent_return;
            public string opponent_max_drawdown;
            public string expected_agent_score;
            public string expected_opponent_score;
            public string expected_verdict;
        }

        /// <summary>这个帮手从 Application.dataPath（&lt;仓库&gt;/unity/Assets）往上找到样例文件并读进来。</summary>
        static CasesData Load()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", CasesFile));
            Assert.IsTrue(File.Exists(path), $"{path} is tracked in the repository and must exist");
            return JsonUtility.FromJson<CasesData>(File.ReadAllText(path));
        }

        static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        static void AssertSameBits(string expected, double actual, string what) =>
            Assert.AreEqual(BitConverter.DoubleToInt64Bits(Number(expected)), BitConverter.DoubleToInt64Bits(actual),
                $"{what}: expected {expected}, got {actual.ToString("R", CultureInfo.InvariantCulture)}");

        static string KindText(ArenaThresholdKind kind) =>
            kind == ArenaThresholdKind.Drawdown ? "drawdown" : kind == ArenaThresholdKind.Return ? "return" : "none";

        static string VerdictText(ArenaVerdict verdict) =>
            verdict == ArenaVerdict.Pass ? "pass" : verdict == ArenaVerdict.Fail ? "fail" : "not-applicable";

        static string WinnerText(ArenaWinner winner) =>
            winner == ArenaWinner.Agent ? "agent" : winner == ArenaWinner.Opponent ? "opponent" : "tie";

        // 样例里的回合名单、顺序和门槛种类，应和 C# 的名单完全一样：熊市回撤线、回暖没有、牛市收益线。
        [Test]
        public void TheRoundsAndTheirThresholdKinds_AreTheOnesInTheSharedCases()
        {
            CasesData data = Load();
            Assert.AreEqual(ArenaRounds.All.Count, data.rounds.Length);
            for (int i = 0; i < data.rounds.Length; i++)
            {
                Assert.AreEqual(data.rounds[i].name, ArenaRounds.All[i].Name);
                Assert.AreEqual(data.rounds[i].threshold, KindText(ArenaRounds.All[i].Threshold));
            }
        }

        // 每组样例（含 dd-0.5-s4-20261203 的真数、回撤小于 0.01、收益为负、正好一半的数）：
        // C# 算的回合得分、总分逐位等于 Python；四位小数、门槛、两道门槛都过、谁赢也一样。
        [Test]
        public void EveryCase_GivesTheScoresThatScoreRound3Gives()
        {
            CasesData data = Load();
            Assert.GreaterOrEqual(data.cases.Length, 7);
            foreach (CaseData c in data.cases)
            {
                var scores = new List<ArenaRoundScore>();
                foreach (CaseRound r in c.rounds)
                {
                    var score = new ArenaRoundScore(ArenaRounds.Get(r.round), Number(r.agent_return), Number(r.agent_max_drawdown),
                        Number(r.opponent_return), Number(r.opponent_max_drawdown));
                    AssertSameBits(r.expected_agent_score, score.AgentScore, $"{c.name} / {r.round} agent score");
                    AssertSameBits(r.expected_opponent_score, score.OpponentScore, $"{c.name} / {r.round} opponent score");
                    Assert.AreEqual(r.expected_verdict, VerdictText(score.Verdict), $"{c.name} / {r.round} verdict");
                    scores.Add(score);
                }
                ArenaTrio trio = ArenaTrio.From(scores);
                AssertSameBits(c.expected_agent_total, trio.AgentTotal, $"{c.name} agent total");
                AssertSameBits(c.expected_opponent_total, trio.OpponentTotal, $"{c.name} opponent total");
                Assert.AreEqual(decimal.Parse(c.expected_agent_total_4dp, CultureInfo.InvariantCulture), trio.AgentTotalRounded,
                    $"{c.name} agent total at four decimals");
                Assert.AreEqual(decimal.Parse(c.expected_opponent_total_4dp, CultureInfo.InvariantCulture), trio.OpponentTotalRounded,
                    $"{c.name} opponent total at four decimals");
                Assert.AreEqual(c.expected_both_thresholds_passed, trio.BothThresholdsPassed, $"{c.name} both thresholds");
                Assert.AreEqual(c.expected_winner, WinnerText(trio.Winner), $"{c.name} winner");
            }
        }
    }
}
