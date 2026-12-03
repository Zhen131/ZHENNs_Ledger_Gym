"""这个文件测观战底座和 score_round3.py 的回合得分、总分、门槛是不是同一套算法。

它存在是为了防两份代码各改各的：C# 的观战底座和 Python 的算分脚本共用 arena-score-cases.json，
两边各自拿样例核一遍，哪边算法变了哪边就红。Run from the repository root:

    python -m unittest discover -s scripts/eval
"""

from __future__ import annotations

import json
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import score_round3 as score  # noqa: E402

CASES_FILE = Path(__file__).resolve().parent / "arena-score-cases.json"
# 样例里的门槛种类，对应脚本里管那一段的判定函数
THRESHOLD_OF_SEGMENT = {score.BEAR: "drawdown", score.RECOVERY: "none", score.VALIDATION: "return"}


def load_cases() -> dict:
    with CASES_FILE.open(encoding="utf-8") as handle:
        return json.load(handle)


def entry(case: dict, side: str) -> score.Entry:
    """把一组样例里某一边（agent 或 opponent）的三个回合拼成脚本认的三行。"""
    rows = {r["round"]: {"total_return": r[side + "_return"], "max_drawdown": r[side + "_max_drawdown"], "notes": ""}
            for r in case["rounds"]}
    return score.Entry(side, rows)


class RoundListTests(unittest.TestCase):
    def test_the_rounds_and_their_threshold_kinds_match_the_script(self):
        """样例里的三个回合名单、顺序和门槛种类，应和脚本的 SEGMENTS 与两个门槛函数一致。"""
        rounds = load_cases()["rounds"]
        self.assertEqual([r["name"] for r in rounds], list(score.SEGMENTS))
        self.assertEqual({r["name"]: r["threshold"] for r in rounds}, THRESHOLD_OF_SEGMENT)


class CaseTests(unittest.TestCase):
    def test_every_case_is_what_score_round3_computes(self):
        """每组样例的回合得分、总分、四位小数、门槛和输赢，都应等于脚本自己算出的。"""
        cases = load_cases()["cases"]
        self.assertGreaterEqual(len(cases), 7)
        for case in cases:
            with self.subTest(case=case["name"]):
                self.assertEqual([r["round"] for r in case["rounds"]], list(score.SEGMENTS))
                agent, opponent = entry(case, "agent"), entry(case, "opponent")
                for r in case["rounds"]:
                    self.assertEqual(repr(score.segment_score(r["agent_return"], r["agent_max_drawdown"])),
                                     r["expected_agent_score"])
                    self.assertEqual(repr(score.segment_score(r["opponent_return"], r["opponent_max_drawdown"])),
                                     r["expected_opponent_score"])
                verdicts = {r["round"]: r["expected_verdict"] for r in case["rounds"]}
                self.assertEqual(verdicts[score.BEAR], "pass" if agent.pass_bear else "fail")
                self.assertEqual(verdicts[score.RECOVERY], "not-applicable")
                self.assertEqual(verdicts[score.VALIDATION], "pass" if agent.pass_validation else "fail")
                self.assertEqual(repr(agent.score), case["expected_agent_total"])
                self.assertEqual(repr(opponent.score), case["expected_opponent_total"])
                self.assertEqual(str(agent.rounded_score), case["expected_agent_total_4dp"])
                self.assertEqual(str(opponent.rounded_score), case["expected_opponent_total_4dp"])
                self.assertEqual(agent.passed, case["expected_both_thresholds_passed"])
                winner = ("agent" if agent.rounded_score > opponent.rounded_score
                          else "opponent" if agent.rounded_score < opponent.rounded_score else "tie")
                self.assertEqual(winner, case["expected_winner"])

    def test_the_opponent_in_every_case_rounds_to_the_scripts_two_lines(self):
        """每组里对手的熊市最深回撤、牛市收益，四舍五入后应等于脚本的两个门槛常量。"""
        for case in load_cases()["cases"]:
            with self.subTest(case=case["name"]):
                rounds = {r["round"]: r for r in case["rounds"]}
                self.assertEqual(score.round4(rounds[score.BEAR]["opponent_max_drawdown"]), score.MAX_BEAR_DRAWDOWN)
                self.assertEqual(score.round4(rounds[score.VALIDATION]["opponent_return"]), score.MIN_VALIDATION_RETURN)

    def test_the_cases_hold_numbers_where_the_two_ways_of_rounding_differ(self):
        """样例里要有正好一半的数：回撤 0.41325、收益 0.39005、一个负的总分，银行家舍入会得到别的结果。"""
        cases = load_cases()["cases"]
        texts = [r[k] for c in cases for r in c["rounds"] for k in ("agent_return", "agent_max_drawdown")]
        self.assertIn("0.41325", texts)
        self.assertIn("0.39005", texts)
        self.assertTrue(any(c["expected_agent_total"].startswith("-") and c["expected_agent_total"].endswith("5")
                            for c in cases), "a negative total exactly half way at four decimals")


if __name__ == "__main__":
    unittest.main()
