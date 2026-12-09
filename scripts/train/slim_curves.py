#!/usr/bin/env python3
"""Copy the TensorBoard curves of the real training runs into a small folder that is committed.

Usage, from the repository root, in an environment that has the tensorboard package:

    python scripts/train/slim_curves.py            # results/round*/  ->  curves/round*/
    tensorboard --logdir curves                    # look at the copies

`results/` is not committed: with every checkpoint it is about 450 MB. This script
writes, for each run under `results/round<n>/`, a copy of its event file without the
histograms (`Environment/Cumulative Reward_hist` is most of each file's size), next to
its `config-used.yaml` and `seed-used.txt`. Every scalar point and the hyperparameter
text are kept as they are. Trial runs are left out: run ids that start with `smoke-`
or `dverify-smoke-`.

The copies are written again from scratch on every call; the files under `results/`
are only read.
"""

from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path

from tensorboard.backend.event_processing.event_file_loader import RawEventFileLoader
from tensorboard.compat.proto import event_pb2
from tensorboard.summary.writer.record_writer import RecordWriter

TRIAL_PREFIXES = ("smoke-", "dverify-smoke-")
SIDE_FILES = ("config-used.yaml", "seed-used.txt")


def is_trial(run_id: str) -> bool:
    """run id 以 smoke- 或 dverify-smoke- 开头的是试跑，不是任何一轮的成绩。"""
    return run_id.startswith(TRIAL_PREFIXES)


def slim_event_file(source: Path, target: Path) -> tuple[int, int]:
    """把 source 抄到 target，去掉 histogram。返回（留下的 scalar 点数，去掉的 histogram 个数）。"""
    kept_scalars = 0
    dropped_histograms = 0
    target.parent.mkdir(parents=True, exist_ok=True)
    with target.open("wb") as handle:
        writer = RecordWriter(handle)
        for raw in RawEventFileLoader(str(source)).Load():
            event = event_pb2.Event.FromString(raw)
            if not event.HasField("summary"):
                writer.write(raw)
                continue
            values = [value for value in event.summary.value if not value.HasField("histo")]
            dropped_histograms += len(event.summary.value) - len(values)
            if not values:
                continue
            kept_scalars += sum(1 for value in values if value.HasField("simple_value"))
            del event.summary.value[:]
            event.summary.value.extend(values)
            writer.write(event.SerializeToString())
        writer.flush()
    return kept_scalars, dropped_histograms


def slim_run(run_dir: Path, target_dir: Path) -> tuple[int, int]:
    """抄一次训练：每个 event 文件一份精简版，加上 SIDE_FILES 里有的文件。"""
    kept_scalars = 0
    dropped_histograms = 0
    for source in sorted(run_dir.rglob("events.out.tfevents.*")):
        kept, dropped = slim_event_file(source, target_dir / source.relative_to(run_dir))
        kept_scalars += kept
        dropped_histograms += dropped
    for name in SIDE_FILES:
        if (run_dir / name).is_file():
            shutil.copyfile(run_dir / name, target_dir / name)
    return kept_scalars, dropped_histograms


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--results", default="results", help="folder with round<n>/<run-id>/ (default: results)")
    parser.add_argument("--out", default="curves", help="folder to write (default: curves)")
    args = parser.parse_args(argv)

    results = Path(args.results)
    out = Path(args.out)
    run_dirs = [
        run_dir
        for round_dir in sorted(results.glob("round*"))
        for run_dir in sorted(round_dir.iterdir())
        if run_dir.is_dir() and not is_trial(run_dir.name) and any(run_dir.rglob("events.out.tfevents.*"))
    ]
    if not run_dirs:
        print(f"error: no runs with event files under {results}/round*/", file=sys.stderr)
        return 1

    for round_dir in out.glob("round*"):
        shutil.rmtree(round_dir)
    total_scalars = 0
    total_histograms = 0
    for run_dir in run_dirs:
        kept, dropped = slim_run(run_dir, out / run_dir.relative_to(results))
        total_scalars += kept
        total_histograms += dropped
    size = sum(path.stat().st_size for path in out.rglob("*") if path.is_file())
    print(f"{len(run_dirs)} runs, {total_scalars} scalar points kept, {total_histograms} histograms dropped")
    print(f"{out}: {size / 1048576:.1f} MiB")
    return 0


if __name__ == "__main__":
    sys.exit(main())
