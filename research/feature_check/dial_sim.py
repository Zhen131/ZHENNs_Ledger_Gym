#!/usr/bin/env python3
"""A Python copy of the dial-mode evaluation, used to try rules without Unity.

这个文件管：照 C# 内核（TradingEnv.StepDial、Rebalancer、Account、Metrics）的规则，
在 Python 里重走一遍「每天选一档仓位、规则代劳买卖」的评估。
这个文件不管：训练、观测、得分以外的指标。

为什么要有它：先用它验一条新信息有没有用，再决定要不要进 Unity 训练（2026-11-26 讨论）。
它对不对，用 calibrate() 证明：两个对手的成绩要和 evaluations/log.csv 里的一样。

Run the calibration from the repository root:

    research/.venv/Scripts/python.exe research/feature_check/dial_sim.py
"""

from __future__ import annotations

import csv
import math
import sys
from dataclasses import dataclass
from datetime import datetime, timezone
from decimal import ROUND_FLOOR, Decimal
from pathlib import Path
from typing import Callable

import numpy as np

REPO = Path(__file__).resolve().parents[2]
BTC_CSV = REPO / "unity/Assets/StreamingAssets/Gym/data/BTCUSDT-1h.csv"
LOG_CSV = REPO / "evaluations/log.csv"

HOUR_MS = 3_600_000
INITIAL_CASH = 10_000.0
MIN_NOTIONAL = 5.0                 # Binance 现货 BTCUSDT 的最小订单金额（SymbolRules.BtcUsdt）
STEP_SIZE = Decimal("0.00001")     # BTC 数量的最小增量（SymbolRules.BtcUsdt）
LEVELS = (0.3, 0.5, 0.7)           # 三档目标仓位（gym-config.json 的 dialLevels）
DECISION_HOURS = 24                # 每次决策走 24 根小时线
BAND = 0.05                        # 仓位偏离目标超过 5 个点才调仓
FEE_RATE = 0.001                   # 手续费 0.1 %

# 分段日期照 gym-config.json；测试段故意不放进来，这里不许碰测试段。
SEGMENTS = {
    "train": ("2017-08-17", "2021-12-31"),
    "validation-bear": ("2022-01-01", "2022-12-31"),
    "validation-recovery": ("2023-01-01", "2024-08-31"),
    "validation": ("2024-09-01", "2025-08-31"),
}
VALIDATION_SEGMENTS = ("validation-bear", "validation-recovery", "validation")

# 两道门槛照 scripts/eval/score_round3.py（对手 constant_mix_50 的真实成绩，四舍五入 4 位）。
MAX_BEAR_DRAWDOWN = 0.4132
MIN_VALIDATION_RETURN = 0.3901


@dataclass
class Candles:
    """一个币的小时线：开盘时间（毫秒）、开盘价、收盘价、成交量（按币的个数）。"""
    time_ms: np.ndarray
    open: np.ndarray
    close: np.ndarray
    volume: np.ndarray

    def index_of_day(self, day: str, hour: int) -> int:
        """这个函数返回某天某个整点那根 K 线的下标。例：2022-01-01 的 0 点。"""
        moment = datetime.strptime(day, "%Y-%m-%d").replace(hour=hour, tzinfo=timezone.utc)
        index = (int(moment.timestamp() * 1000) - int(self.time_ms[0])) // HOUR_MS
        if index < 0 or index >= len(self.time_ms):
            raise ValueError(f"{day} {hour}:00 is outside the data")
        return int(index)

    def segment(self, name: str) -> tuple[int, int]:
        """这个函数返回一个分段的首、末下标（首 = 开始日 0 点，末 = 结束日 23 点）。"""
        start, end = SEGMENTS[name]
        first = 0 if name == "train" else self.index_of_day(start, 0)
        return first, self.index_of_day(end, 23)


def load_candles(path: Path = BTC_CSV) -> Candles:
    """这个函数读仓库里的小时线文件。文件必须每小时一根、中间不断。"""
    rows = np.loadtxt(path, delimiter=",", skiprows=1, dtype=np.float64)
    time_ms = rows[:, 0].astype(np.int64)
    if not np.all(np.diff(time_ms) == HOUR_MS):
        raise ValueError("the candle file has a gap")
    return Candles(time_ms, rows[:, 1], rows[:, 4], rows[:, 5])


def to_decimal(value: float) -> Decimal:
    """这个函数照 C# 的 (decimal)double 转换：只留 15 位有效数字。"""
    return Decimal(format(value, ".15g"))


def through_float32(fraction: float) -> float:
    """这个函数照 ActionCodec：比例先变成 [-1, 1] 的 float，再变回来，会损失一点精度。"""
    action = np.float32(max(0.0, min(1.0, fraction)) * 2 - 1)
    return max(0.0, min(1.0, (float(action) + 1) / 2))


@dataclass
class Result:
    """一段评估的结果。例：收益 -0.3825 就是亏 38.25 %。"""
    total_return: float
    max_drawdown: float
    trades: int
    changes: int
    fees_paid: float
    mean_level: float

    @property
    def score(self) -> float:
        """单段得分 = 收益 ÷ max(回撤, 0.01)，照 score_round3.py。"""
        return self.total_return / max(self.max_drawdown, 0.01)


def run_dial(candles: Candles, first: int, last: int, choose_level: Callable[[int], int],
             fee_rate: float = FEE_RATE, start: int | None = None) -> Result:
    """这个函数从分段开头走到结尾，每 24 根问一次 choose_level(t) 选哪一档。

    choose_level 只许用下标 t 及之前的数据。成交价是下一根的开盘价，总资产按收盘价算。
    例：现金 10,000、目标 50 %、BTC 开盘 40,000 → 买约 0.12487 个，手续费约 5 USDT。
    """
    open_, close = candles.open, candles.close
    cash, units = INITIAL_CASH, 0
    index = first if start is None else start
    curve = [cash]
    trades = changes = decisions = 0
    fees = 0.0
    level_sum = 0
    current_level = -1
    min_buy_cash = MIN_NOTIONAL * (1 + fee_rate)

    while index < last:
        level = choose_level(index)
        if decisions > 0 and level != current_level:
            changes += 1
        decisions += 1
        level_sum += level
        current_level = level
        target = LEVELS[level]
        hours = 0
        while index < last and hours < DECISION_HOURS:
            price = close[index]
            quantity = float(units * STEP_SIZE)
            coin_value = quantity * price
            equity = cash + coin_value
            position = coin_value / equity if equity > 0 else 0.0
            fill_price = open_[index + 1]
            if equity > 0 and target - position > BAND and cash >= min_buy_cash:
                fraction = min(1.0, (target - position) * equity / cash) if cash > 0 else 1.0
                budget = cash * through_float32(fraction)
                if budget > 0:
                    exact = to_decimal(budget) / (to_decimal(fill_price) * (1 + to_decimal(fee_rate))) / STEP_SIZE
                    bought = int(exact.to_integral_value(rounding=ROUND_FLOOR))
                    notional = float(bought * STEP_SIZE * to_decimal(fill_price))
                    fee = notional * fee_rate
                    for _ in range(3):
                        if bought > 0 and cash - (notional + fee) < -1e-9:
                            bought -= 1
                            notional = float(bought * STEP_SIZE * to_decimal(fill_price))
                            fee = notional * fee_rate
                    if bought > 0 and notional >= MIN_NOTIONAL:
                        cash = max(0.0, cash - (notional + fee))
                        units += bought
                        trades += 1
                        fees += fee
            elif equity > 0 and position - target > BAND and units > 0 and quantity * price >= MIN_NOTIONAL:
                fraction = through_float32(min(1.0, (position - target) / position))
                sold = units if fraction >= 1 else int((units * to_decimal(fraction)).to_integral_value(rounding=ROUND_FLOOR))
                notional = float(sold * STEP_SIZE * to_decimal(fill_price))
                fee = notional * fee_rate
                if sold > 0 and notional >= MIN_NOTIONAL and notional - fee > 0:
                    cash += notional - fee
                    units -= sold
                    trades += 1
                    fees += fee
            index += 1
            hours += 1
            curve.append(cash + float(units * STEP_SIZE) * close[index])

    peak, worst = curve[0], 0.0
    for value in curve[1:]:
        if value > peak:
            peak = value
        elif peak > 0:
            worst = max(worst, (peak - value) / peak)
    return Result(curve[-1] / curve[0] - 1, worst, trades, changes, fees,
                  level_sum / decisions if decisions else math.nan)


def constant_mix_50(_candles: Candles) -> Callable[[int], int]:
    """对手：永远选 50 % 那一档。"""
    return lambda t: 1


def dial_momentum_90d(candles: Candles) -> Callable[[int], int]:
    """对手：现在的收盘价高于 2160 小时（90 天）前就选 70 %，否则选 30 %。"""
    close = candles.close
    return lambda t: 0 if t - 2160 < 0 else (2 if close[t] > close[t - 2160] else 0)


def read_log_baselines() -> dict[tuple[str, str], dict]:
    """这个函数读流水里两个对手在 BTC、费率 0.001 上的最新一行。"""
    found: dict[tuple[str, str], dict] = {}
    with LOG_CSV.open(newline="", encoding="utf-8") as handle:
        for row in csv.DictReader(handle):
            if row["symbol"] == "BTCUSDT" and row["kind"] == "baseline" and float(row["fee_rate"]) == FEE_RATE \
                    and row["policy"] in ("constant_mix_50", "dial_momentum_90d"):
                found[(row["policy"], row["segment"])] = row
    return found


def calibrate() -> bool:
    """这个函数拿两个对手重算一遍，和流水逐项比。全部对上返回 True。"""
    candles = load_candles()
    log = read_log_baselines()
    ok = True
    print(f"{'policy':<18} {'segment':<20} {'return here':>12} {'return log':>12} {'dd here':>9} {'dd log':>9} {'trades':>7} {'log':>4}")
    for name, factory in (("constant_mix_50", constant_mix_50), ("dial_momentum_90d", dial_momentum_90d)):
        for segment in VALIDATION_SEGMENTS:
            first, last = candles.segment(segment)
            result = run_dial(candles, first, last, factory(candles))
            row = log[(name, segment)]
            same = (abs(result.total_return - float(row["total_return"])) < 1e-9
                    and abs(result.max_drawdown - float(row["max_drawdown"])) < 1e-9
                    and result.trades == int(float(row["trades"])))
            ok &= same
            print(f"{name:<18} {segment:<20} {result.total_return:>12.6f} {float(row['total_return']):>12.6f} "
                  f"{result.max_drawdown:>9.6f} {float(row['max_drawdown']):>9.6f} {result.trades:>7d} "
                  f"{int(float(row['trades'])):>4d}  {'OK' if same else 'DIFFERENT'}")
    print("calibration:", "all six rows match the log" if ok else "MISMATCH")
    return ok


if __name__ == "__main__":
    sys.exit(0 if calibrate() else 1)
