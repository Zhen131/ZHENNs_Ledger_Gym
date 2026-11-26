#!/usr/bin/env python3
"""Fetch daily BTC on-chain metrics from the Coin Metrics community API (no key).

Usage, from the repository root:

    research/.venv/Scripts/python.exe research/feature_check/fetch_coinmetrics.py

Writes research/feature_check/data/coinmetrics_btc_1d.csv (Git ignores that folder:
the community data is licensed CC BY-NC 4.0 and stays out of the public repository).
"""

from __future__ import annotations

import csv
import sys
from pathlib import Path

import requests

URL = "https://community-api.coinmetrics.io/v4/timeseries/asset-metrics"
# 这个脚本要的四个数：全市场平均持仓成本比（MVRV）、转进交易所、转出交易所、流通量。
METRICS = ["CapMVRVCur", "FlowInExNtv", "FlowOutExNtv", "SplyCur"]
OUT = Path(__file__).parent / "data" / "coinmetrics_btc_1d.csv"


def fetch_metric(metric: str) -> dict[str, str]:
    """这个函数取回一个指标的全部日数据，返回 {日期: 数值文本}。接口不给这个指标时抛异常。"""
    params = {"assets": "btc", "metrics": metric, "frequency": "1d",
              "start_time": "2016-01-01", "page_size": 10000}
    values: dict[str, str] = {}
    url, query = URL, params
    while url:
        response = requests.get(url, params=query, timeout=60)
        response.raise_for_status()
        body = response.json()
        for row in body["data"]:
            if row.get(metric) is not None:
                values[row["time"][:10]] = row[metric]
        url, query = body.get("next_page_url"), None
    return values


def main() -> int:
    columns: dict[str, dict[str, str]] = {}
    for metric in METRICS:
        try:
            columns[metric] = fetch_metric(metric)
        except requests.HTTPError as error:
            print(f"{metric}: NOT AVAILABLE ({error.response.status_code} {error.response.text[:200]})")
            continue
        days = sorted(columns[metric])
        print(f"{metric}: {len(days)} days, {days[0]} .. {days[-1]}")
    if not columns:
        return 1
    all_days = sorted(set().union(*[set(c) for c in columns.values()]))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with OUT.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(["date", *columns])
        for day in all_days:
            writer.writerow([day, *[columns[m].get(day, "") for m in columns]])
    print(f"wrote {OUT} ({len(all_days)} rows)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
