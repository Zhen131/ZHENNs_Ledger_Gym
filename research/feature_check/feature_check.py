#!/usr/bin/env python3
"""Check three new pieces of information before any of them goes into training.

这个文件管：成交量、交易所净流入、全市场平均持仓成本比（MVRV）这三样信息，
各自单独拿出来，用第三轮同一把尺子（同样的时段、同样的两道门槛）考一遍。
这个文件不管：训练、测试段。测试段（2025-09 起）一个数都不读。

为什么这样验：直接训练分不清「信息没用」和「模型没学会」（第二轮的 MACD、RSI 就是这样）。
出处：2026-11-26 讨论。

Run from the repository root (after fetch_coinmetrics.py):

    research/.venv/Scripts/python.exe research/feature_check/feature_check.py
"""

from __future__ import annotations

import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

import numpy as np
import pandas as pd
from scipy.stats import spearmanr
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import roc_auc_score
from sklearn.preprocessing import StandardScaler

from dial_sim import (MAX_BEAR_DRAWDOWN, MIN_VALIDATION_RETURN, SEGMENTS, VALIDATION_SEGMENTS, Candles,
                      load_candles, run_dial)

ONCHAIN_CSV = Path(__file__).parent / "data" / "coinmetrics_btc_1d.csv"
# 链上数据按天出，当天的数要等当天结束才有。这里再多等一天：决策日 D 只用 D-2 及之前的数。
# 这是猜的，要核：Coin Metrics 社区版到底几点发布前一天的数。
ONCHAIN_LAG_DAYS = 2
LAST_ALLOWED_DAY = "2025-08-31"     # 验证段的最后一天；之后是测试段，不许读
NEW_FEATURES = ("volume_ratio", "exchange_netflow_7d", "mvrv")
PRICE_FEATURES = ("momentum_90d", "return_7d", "return_30d", "volatility_30d")


def build_table(candles: Candles, lag_days: int) -> pd.DataFrame:
    """这个函数给每个决策日（每天 0 点那根 K 线）算一行信息。每个数只用当时已经知道的数据。

    例：决策日 2022-06-15、lag 2 天 → 链上数据最晚用 2022-06-13 那一天的。
    """
    close, volume = candles.close, candles.volume
    notional = close * volume                                   # 每小时成交额（USDT）
    cum_notional = np.concatenate([[0.0], np.cumsum(notional)])
    log_close = np.log(close)
    hourly_return = np.diff(log_close, prepend=log_close[0])
    cum_r = np.concatenate([[0.0], np.cumsum(hourly_return)])
    cum_r2 = np.concatenate([[0.0], np.cumsum(hourly_return ** 2)])

    onchain = pd.read_csv(ONCHAIN_CSV, parse_dates=["date"]).set_index("date").sort_index()
    netflow_share = (onchain["FlowInExNtv"] - onchain["FlowOutExNtv"]) / onchain["SplyCur"]
    netflow_7d = netflow_share.rolling(7).sum()

    rows = []
    times = pd.to_datetime(candles.time_ms, unit="ms")
    for t in np.nonzero((candles.time_ms // 3_600_000) % 24 == 0)[0]:
        day = times[t].normalize()
        known = day - pd.Timedelta(days=lag_days)
        row = {"index": int(t), "day": day}

        def mean_between(cumulative, hours):
            return (cumulative[t + 1] - cumulative[t + 1 - hours]) / hours

        if t + 1 >= 2160:
            row["volume_ratio"] = np.log(mean_between(cum_notional, 168) / mean_between(cum_notional, 2160))
        if t >= 2160:
            row["momentum_90d"] = close[t] / close[t - 2160] - 1
        if t >= 720:
            row["return_7d"] = close[t] / close[t - 168] - 1
            row["return_30d"] = close[t] / close[t - 720] - 1
            mean = mean_between(cum_r, 720)
            row["volatility_30d"] = np.sqrt(max(mean_between(cum_r2, 720) - mean ** 2, 0.0))
        if known in netflow_7d.index:
            row["exchange_netflow_7d"] = netflow_7d.loc[known]
            row["mvrv"] = onchain.loc[known, "CapMVRVCur"]
        for days in (1, 7, 30):                                  # 以后 N 天的涨跌，只当「答案」用，不当信息
            if t + 24 * days < len(close):
                row[f"forward_{days}d"] = np.log(close[t + 24 * days] / close[t])
        rows.append(row)
    table = pd.DataFrame(rows).set_index("day")
    for days in (1, 7, 30):                                      # 答案伸进测试段的那几天不要
        beyond = table.index + pd.Timedelta(days=days) > pd.Timestamp(LAST_ALLOWED_DAY) + pd.Timedelta(days=1)
        table.loc[beyond, f"forward_{days}d"] = np.nan
    return table[table.index <= LAST_ALLOWED_DAY]


def segment_mask(table: pd.DataFrame, name: str) -> pd.Series:
    start, end = SEGMENTS[name]
    return (table.index >= start) & (table.index <= end)


def levels_fixed(table: pd.DataFrame, feature: str, direction: int) -> pd.Series:
    """这个函数按训练段的三等分线切档。direction=+1：数越大仓位越高；-1 反过来。没有数时选 50 %。"""
    train = table.loc[segment_mask(table, "train"), feature].dropna()
    low, high = np.percentile(train, [100 / 3, 200 / 3])
    bucket = pd.Series(1, index=table.index)
    bucket[table[feature] <= low] = 0
    bucket[table[feature] > high] = 2
    bucket[table[feature].isna()] = 1
    return bucket if direction > 0 else bucket.where(table[feature].isna(), 2 - bucket)


def levels_rolling(table: pd.DataFrame, feature: str, direction: int, window: int = 365) -> pd.Series:
    """这个函数按「今天的数在过去 365 天里排第几」切档，不用训练段的固定分界线。"""
    rank = table[feature].rolling(window, min_periods=180).apply(lambda w: (w <= w[-1]).mean(), raw=True)
    bucket = pd.Series(1, index=table.index)
    bucket[rank <= 1 / 3] = 0
    bucket[rank > 2 / 3] = 2
    bucket[rank.isna()] = 1
    return bucket if direction > 0 else bucket.where(rank.isna(), 2 - bucket)


def evaluate(candles: Candles, table: pd.DataFrame, levels: pd.Series) -> dict:
    """这个函数把一条选档规则放到训练段和三个验证段上各走一遍。"""
    by_index = dict(zip(table["index"], levels))
    choose = lambda t: int(by_index.get(t, 1))
    results = {}
    for name in ("train", *VALIDATION_SEGMENTS):
        first, last = candles.segment(name)
        start = int(table.loc[segment_mask(table, name), "index"].iloc[0])   # 训练段从第一个 0 点开始
        results[name] = run_dial(candles, first, last, choose, start=start)
    return results


def summary_cells(results: dict) -> str:
    bear, recovery, validation = (results[s] for s in VALIDATION_SEGMENTS)
    gate_one = round(bear.max_drawdown, 4) <= MAX_BEAR_DRAWDOWN
    gate_two = round(validation.total_return, 4) >= MIN_VALIDATION_RETURN
    score = (bear.score + recovery.score + validation.score) / 3
    changes = bear.changes + recovery.changes + validation.changes
    return (f"{results['train'].score:>7.2f} | {bear.total_return:>7.2%} {bear.max_drawdown:>7.2%} | "
            f"{recovery.total_return:>8.2%} {recovery.max_drawdown:>7.2%} | {validation.total_return:>7.2%} "
            f"{validation.max_drawdown:>7.2%} | {'pass' if gate_one else 'FAIL':>4} {'pass' if gate_two else 'FAIL':>4} | "
            f"{score:>7.4f} | {changes:>4d}")


def rule_tests(candles: Candles, table: pd.DataFrame) -> None:
    head = (f"{'rule':<44} | {'train':>7} | {'bear ret':>7} {'bear dd':>7} | {'recov ret':>8} {'rec dd':>7} | "
            f"{'val ret':>7} {'val dd':>7} | {'g1':>4} {'g2':>4} | {'score':>7} | {'chg':>4}")
    print(head)
    print("-" * len(head))
    for label, level in (("always 30%", 0), ("always 50% (= constant_mix_50)", 1), ("always 70%", 2)):
        print(f"{label:<44} | {summary_cells(evaluate(candles, table, pd.Series(level, index=table.index)))}")
    print(f"{'momentum_90d, 70/30 (= dial_momentum_90d)':<44} | "
          f"{summary_cells(evaluate(candles, table, (table['momentum_90d'] > 0).astype(int) * 2))}")
    for feature in NEW_FEATURES:
        for kind, maker in (("fixed cuts from train", levels_fixed), ("rank in last 365 days", levels_rolling)):
            both = {d: evaluate(candles, table, maker(table, feature, d)) for d in (+1, -1)}
            chosen = max(both, key=lambda d: both[d]["train"].score)     # 方向只看训练段来定
            for direction in (chosen, -chosen):
                mark = "chosen on train" if direction == chosen else "the other way"
                arrow = "high->70%" if direction > 0 else "high->30%"
                print(f"{feature + ', ' + kind:<44} | {summary_cells(both[direction])}  {arrow}, {mark}")


def rank_correlations(table: pd.DataFrame) -> None:
    print(f"\n{'Spearman rank correlation with the later return':<34} | "
          + " | ".join(f"{s + ' ' + str(d) + 'd':>24}" for s in ("train", "validation (all three)") for d in (7, 30)))
    validation_all = segment_mask(table, "validation-bear") | segment_mask(table, "validation-recovery") | segment_mask(table, "validation")
    for feature in (*PRICE_FEATURES, *NEW_FEATURES):
        cells = []
        for mask in (segment_mask(table, "train"), validation_all):
            for days in (7, 30):
                pair = table.loc[mask, [feature, f"forward_{days}d"]].dropna()
                cells.append(f"{spearmanr(pair.iloc[:, 0], pair.iloc[:, 1])[0]:>+24.3f}")
        print(f"{feature:<34} | " + " | ".join(cells))
    print("per validation segment, 30d:")
    for feature in (*PRICE_FEATURES, *NEW_FEATURES):
        cells = []
        for name in VALIDATION_SEGMENTS:
            pair = table.loc[segment_mask(table, name), [feature, "forward_30d"]].dropna()
            cells.append(f"{name} {spearmanr(pair.iloc[:, 0], pair.iloc[:, 1])[0]:+.3f}")
        print(f"  {feature:<32} " + "   ".join(cells))


def simple_model(table: pd.DataFrame) -> None:
    """这个函数用最简单的分类模型问：加了新信息，猜「以后 N 天涨还是跌」有没有变准。

    AUC 是猜对程度的打分：0.5 等于瞎猜，1.0 等于全对。
    """
    validation_all = segment_mask(table, "validation-bear") | segment_mask(table, "validation-recovery") | segment_mask(table, "validation")
    sets = {"price only": list(PRICE_FEATURES)}
    for feature in NEW_FEATURES:
        sets[f"price + {feature}"] = [*PRICE_FEATURES, feature]
    sets["price + all three"] = [*PRICE_FEATURES, *NEW_FEATURES]
    for feature in NEW_FEATURES:
        sets[f"{feature} alone"] = [feature]
    print(f"\n{'logistic regression, AUC on validation':<40} | {'up in 1d':>9} | {'up in 7d':>9} | {'up in 30d':>9}   (0.5 = guessing)")
    for label, columns in sets.items():
        cells = []
        for days in (1, 7, 30):
            target = f"forward_{days}d"
            train = table.loc[segment_mask(table, "train"), [*columns, target]].dropna()
            valid = table.loc[validation_all, [*columns, target]].dropna()
            scaler = StandardScaler().fit(train[columns])
            model = LogisticRegression(max_iter=1000).fit(scaler.transform(train[columns]), train[target] > 0)
            cells.append(f"{roc_auc_score(valid[target] > 0, model.predict_proba(scaler.transform(valid[columns]))[:, 1]):>9.3f}")
        print(f"{label:<40} | " + " | ".join(cells))
    train_n = int(segment_mask(table, "train").sum())
    print(f"decision days: train {train_n}, validation {int(validation_all.sum())}")


def main() -> int:
    candles = load_candles()
    lags = [int(a) for a in sys.argv[1:]] or [ONCHAIN_LAG_DAYS]
    for lag in lags:
        print(f"\n===== on-chain data used with a {lag}-day delay =====")
        table = build_table(candles, lag)
        rule_tests(candles, table)
        rank_correlations(table)
        simple_model(table)
    return 0


if __name__ == "__main__":
    sys.exit(main())
