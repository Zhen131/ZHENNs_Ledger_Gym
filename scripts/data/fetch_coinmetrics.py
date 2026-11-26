#!/usr/bin/env python3
"""Download BTC daily on-chain metrics from the Coin Metrics community API.

Standard library only; no account and no API key. Typical use, from the
repository root (on Windows set PYTHONUTF8=1 first):

    python scripts/data/fetch_coinmetrics.py

The long-chain observation set reads the file this writes. It is NOT committed
(.gitignore keeps the CSV, its manifest and their Unity .meta files out of Git),
so every machine runs this script once before building a player for round four.

What it does:

1. Asks https://community-api.coinmetrics.io/v4/timeseries/asset-metrics for
   assets=btc, frequency=1d and the four metrics CapMVRVCur, FlowInExNtv,
   FlowOutExNtv and SplyCur, from --start (default 2016-01-01) on, 10,000 rows
   per page, following next_page_url until there is none. HTTP 429 and
   network errors are retried a few times with a pause.
2. Writes unity/Assets/StreamingAssets/Gym/data/BTC-onchain-1d.csv with the
   header "date,CapMVRVCur,FlowInExNtv,FlowOutExNtv,SplyCur". The date is the
   first ten characters of the API's "time" (yyyy-MM-dd, UTC). Every number is
   the API's own text; a metric the API leaves out for a day is an empty cell.
3. Writes BTC-onchain-1d.manifest.json next to it: source URL, metrics, row
   count, first and last date, and the download time.

Unity reads the CSV through Gym.Core.Market.OnChainDaily, which refuses empty
cells and missing days instead of filling them with 0.
"""

from __future__ import annotations

import argparse
import csv
import datetime as dt
import json
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

URL = "https://community-api.coinmetrics.io/v4/timeseries/asset-metrics"
ASSET = "btc"
METRICS = ("CapMVRVCur", "FlowInExNtv", "FlowOutExNtv", "SplyCur")
DEFAULT_START = "2016-01-01"  # well before the first training decision day (2017-08-17) minus 8 days
PAGE_SIZE = 10000
RETRIES = 5
RETRY_PAUSE_SECONDS = 5
REPO = Path(__file__).resolve().parents[2]
OUT_DIR = REPO / "unity" / "Assets" / "StreamingAssets" / "Gym" / "data"
CSV_NAME = "BTC-onchain-1d.csv"
MANIFEST_NAME = "BTC-onchain-1d.manifest.json"


def get_json(url: str) -> dict:
    """Fetch one page and parse it; retry on HTTP 429/5xx and network errors."""
    last_error: Exception | None = None
    for attempt in range(1, RETRIES + 1):
        request = urllib.request.Request(url, headers={"User-Agent": "gym-fetch-coinmetrics"})
        try:
            with urllib.request.urlopen(request, timeout=60) as response:
                return json.loads(response.read().decode("utf-8"))
        except urllib.error.HTTPError as error:
            if error.code != 429 and error.code < 500:
                body = error.read().decode("utf-8", errors="replace")[:300]
                raise RuntimeError(f"HTTP {error.code} from {url}: {body}") from error
            last_error = error
        except (urllib.error.URLError, TimeoutError) as error:
            last_error = error
        print(f"  attempt {attempt}/{RETRIES} failed ({last_error}); waiting {RETRY_PAUSE_SECONDS} s", file=sys.stderr)
        time.sleep(RETRY_PAUSE_SECONDS)
    raise RuntimeError(f"giving up on {url}: {last_error}")


def fetch(start: str) -> list[dict]:
    """Return every row the API gives for the four metrics, page by page."""
    query = urllib.parse.urlencode({
        "assets": ASSET,
        "metrics": ",".join(METRICS),
        "frequency": "1d",
        "start_time": start,
        "page_size": PAGE_SIZE,
    })
    url: str | None = f"{URL}?{query}"
    rows: list[dict] = []
    pages = 0
    while url:
        body = get_json(url)
        pages += 1
        rows.extend(body.get("data", []))
        url = body.get("next_page_url")
    print(f"{pages} page(s), {len(rows)} rows")
    return rows


def write(rows: list[dict], start: str) -> int:
    """Write the CSV and the manifest; return the number of data rows."""
    by_day: dict[str, dict] = {}
    for row in rows:
        day = str(row["time"])[:10]
        if day in by_day:
            raise RuntimeError(f"the API returned {day} twice")
        by_day[day] = row
    days = sorted(by_day)
    if not days:
        raise RuntimeError("the API returned no rows")
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    csv_path = OUT_DIR / CSV_NAME
    with csv_path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle, lineterminator="\n")
        writer.writerow(["date", *METRICS])
        for day in days:
            row = by_day[day]
            writer.writerow([day, *[("" if row.get(m) is None else str(row[m])) for m in METRICS]])
    empty = {m: sum(1 for d in days if by_day[d].get(m) is None) for m in METRICS}
    manifest = {
        "source": URL,
        "asset": ASSET,
        "frequency": "1d",
        "metrics": list(METRICS),
        "start_time": start,
        "rows": len(days),
        "first_date": days[0],
        "last_date": days[-1],
        "empty_cells": empty,
        "downloaded_at_utc": dt.datetime.now(dt.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    }
    (OUT_DIR / MANIFEST_NAME).write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"wrote {csv_path} ({len(days)} rows, {days[0]} .. {days[-1]}; empty cells {empty})")
    return len(days)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--start", default=DEFAULT_START, help="first day to ask for (yyyy-MM-dd)")
    args = parser.parse_args()
    try:
        write(fetch(args.start), args.start)
    except RuntimeError as error:
        print(f"error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
