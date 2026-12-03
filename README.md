# ZHENN Ledger Gym

A Unity ML-Agents environment in which a reinforcement-learning agent steps through historical 1-hour BTC/USDT candles and decides at every hour whether to buy, sell or hold, and how much, while trading fees eat into every order (the order mode of rounds one and two, still the default). In round three's dial mode it only turns a dial once a day (every 24 candles): a target share of its equity in coin of 30 %, 50 % or 70 %, and a rebalancing rule buys or sells whenever the position drifts more than 5 points from that target. Four more coins (ETH, ADA, DOGE, XRP) are there to evaluate on. What the agent sees is one of five observation sets: `base`, the first round's 35 numbers (the last 32 closes, its position, its open profit and the time since its last trade; the default), `long`, which adds six long-horizon numbers (returns over a day, a week, 30 and 90 days scaled by volatility, the 30-day volatility and the drawdown from the 90-day high), `long-ta`, which adds daily MACD and RSI to `long` as a control group, and round four's `long-dd`, which adds the episode's own current and deepest drawdown to `long`, and `long-chain`, which adds two BTC on-chain numbers from Coin Metrics (the 7-day exchange net inflow and MVRV, both used two days late) to `long-dd`. Every hour the agent scores the log return of its equity (× 100, clipped to ±1); an optional risk coefficient (the environment parameter `risk_aversion`, default 0, which leaves the score unchanged) takes an extra penalty on the squared loss from every losing hour, and round four's drawdown coefficient (`drawdown_penalty`, 0 to 5, default 0) takes coefficient × 100 × how much deeper the episode's deepest drawdown got that hour. In round five's switch (`opponent_reward`, 0 or 1, default 0, dial mode only) the hour instead scores its log return minus that of the opponent "always 50 %", an account inside the environment, before clipping; what each round changed and why is in [docs/rounds.md](docs/rounds.md).

This is a university course project (Introduction to Reinforcement Learning, University of Debrecen, Fall 2026). It is **not** a trading strategy and **not** financial advice, and it promises no returns. The question it asks is how fees change what an agent learns to do, not whether it can make money.

*中文说明见 [README.zh.md](README.zh.md)。*

## Status

Working on macOS: the environment and its tests, the keyboard Play scene, the Watch scene for a trained model, the training build, short smoke training runs, the evaluation pipeline with baselines, the comparison configs and the series scripts. Next: the full training runs on the Windows PC ([docs/pc-training.md](docs/pc-training.md)). The Windows builds and `run_series.ps1` have not been run on a PC yet.

Round four (2026-11-26, on the PC): 21 dial models on BTC in three lines (drawdown penalty only, on-chain numbers only, both; three seeds per setting), evaluated on the three validation segments. Two passed both thresholds: `dd-0.5-s2-20261126` (bear drawdown 31.45 %, validation return 41.17 %) and `chain-dd-0.5-s1-20261126` (28.99 %, 42.38 %); `constant_mix_50` has 41.32 % and 39.01 %. The test segment was not run. Numbers and scores: [docs/evaluation.md](docs/evaluation.md#round-four-results-2026-11-26).

Round five (2026-12-03, on the PC): the hour's score minus that of "always 50 %", in two lines of five seeds (`vs50-plain`, no drawdown penalty; `vs50-dd-0.5`, coefficient 0.5) plus two more control seeds of round four's `dd-0.5`; 12 dial models on BTC, evaluated on the three validation segments. No `vs50-plain` model passed threshold one; all five `vs50-dd-0.5` models passed both (bear drawdown 28.82 % to 38.50 %, validation return 39.58 % to 49.21 %). The highest score past both thresholds belongs to a control model trained without the new reward, `dd-0.5-s4-20261203` (30.46 %, 42.82 %). The test segment was not run. Numbers and scores: [docs/evaluation.md](docs/evaluation.md#round-five-results-2026-12-03); the five rounds: [docs/rounds.md](docs/rounds.md).

## Quick start (Mac)

Prerequisites: Unity Hub with Unity **6000.0.84f1**, and the `mlagents` conda environment from [docs/setup.md](docs/setup.md#python-environment). Close the Unity editor before running any command-line Unity step; the project cannot be open twice. Run every command from the root of the cloned repository (the folder that holds this README). The Windows commands are in [docs/pc-training.md](docs/pc-training.md).

```bash
UNITY=/Applications/Unity/Hub/Editor/6000.0.84f1/Unity.app/Contents/MacOS/Unity

# 1. Tests (exit code 0 means all passed)
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -runTests -testPlatform EditMode -testResults "$PWD/unity/Logs/editmode-results.xml" -logFile "$PWD/unity/Logs/editmode.log"
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -runTests -testPlatform PlayMode -testResults "$PWD/unity/Logs/playmode-results.xml" -logFile "$PWD/unity/Logs/playmode.log"

# 2. Training build: unity/Builds/mac/Gym.app
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.BuildScript.BuildMacTraining -quit -logFile "$PWD/unity/Logs/build-mac.log"

# 3. A 30k-step smoke training run (about 15 seconds on an M5)
conda activate mlagents
RUN=smoke-$(date +%Y%m%d-%H%M%S)
mlagents-learn config/smoke.yaml --env unity/Builds/mac/Gym.app --run-id $RUN --no-graphics
python scripts/train/read_scalars.py results/$RUN

# 4. Evaluate that model on the validation segment (results go to the git-ignored evaluations/smoke/)
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.BuildScript.BuildMacEval -gymModel "$PWD/results/$RUN/TradingAgent.onnx" -quit -logFile "$PWD/unity/Logs/build-eval.log"
unity/Builds/mac/GymEval.app/Contents/MacOS/ZHENN_Ledger_Gym -batchmode -nographics -gymMode eval -gymSegment validation -gymFeeRate 0.001 -gymOut "$PWD/evaluations/smoke"
python scripts/eval/summarize.py evaluations/smoke/log.csv
```

To play by hand, use the Unity menu **Gym > Arena > Play** (it opens `Assets/Gym/Scenes/ArenaPlay.unity`): `1`, `2`, `3` pick 30 / 50 / 70 %, and you race the remembered model and the rival "always 50%". The old keyboard Play scene was removed in batch 69; the full description comes with the README rewrite.

To watch a trained model trade, use the Unity menu **Gym > Arena > Watch a Model...** and pick an `.onnx` file (training writes it to `results/<run-id>/TradingAgent.onnx`); it opens `Assets/Gym/Scenes/Arena.unity`. The old Watch scene was removed in batch 69.


## Repository layout

| Path | What is there |
| --- | --- |
| `unity/` | The Unity project; open this folder in Unity |
| `unity/Assets/Gym/Scripts/Core/` | `Gym.Core`: the trading environment in plain C# (no UnityEngine), one folder and namespace per concept: `Market/` (candles, symbol rules, splits: `CandleSeries`, `SymbolRules`, `SegmentSpec`, `SplitValidator`), `Accounting/` (account and fees: `Account`, `CostModel`), `Env/` (actions and mask, the two action modes and the rebalancing rule, observation sets, reward, episode, seeds, the coin of a mixed-training episode: `TradingEnv`, `TradeAction`, `ActionCodec`, `ActionMode`, `DialSettings`, `Rebalancer`, `ActionShape`, `ObservationSet`, `ObservationBuilder`, `RewardFunction`, `SeedMixer`, `SymbolPicker`), `Evaluation/` (metrics, baselines, evaluation log: `Metrics`, `Baselines`, `EvaluationLog`, `ActionRecord`, `JsonWriter`) |
| `unity/Assets/Gym/Scripts/Runtime/` | `Gym.Runtime`: `Agents/` (`TradingAgent`, the ML-Agents agent around `TradingEnv`, and `EpisodeStats`), `Configuration/` (config loading: `GymConfigLoader`, `GymDataCache`), `Evaluation/` (the evaluation runner `EvalRunner`), `Arena/` (the watch and play screens: `ArenaController`, `ArenaPlayController`, their views, the playback `WatchPlayback` and the remembered model `WatchModelMemory`) |
| `unity/Assets/Gym/Scripts/Editor/` | `BuildScript` (training and evaluation players), `EvalTools` (baseline evaluation), `GymSceneBuilder` (scene builder), `ArenaSetup` (the **Gym > Arena** menu), `WatchSetup` (imports and checks a model), `WatchModelAttacher` (puts the remembered model on the agent), `ArenaSnapshot` (watch and play snapshots) |
| `unity/Assets/Gym/Scenes/` | `Training` (16 agents), `Arena` (watch a model) and `ArenaPlay` (play against it; both editor only, not in the build list), `Eval` (one agent plus the runner) |
| `unity/Assets/Gym/Prefabs/` | `TradingAgent.prefab` (it declares the 35 `base` observations and the order mode's actions; the agent switches to the size of its observation set, and in the dial mode to the dial's action shape, when it starts); its observations and actions are in [docs/architecture.md](docs/architecture.md) |
| `unity/Assets/Gym/Art/Materials/` | the two stage materials of the arena screens (`ArenaSolid.mat`, `ArenaSeeThrough.mat`) |
| `unity/Assets/Gym/Models/` | Models imported by an evaluation build or by **Gym > Arena > Watch a Model...** go to `Imported/`, which Git ignores ([Models/README.md](unity/Assets/Gym/Models/README.md)) |
| `unity/Assets/Gym/Tests/` | EditMode tests in `Core/` (the core, in the same four folders), `Runtime/` and `Editor/` (the agent prefab, the scenes and the baseline tool `EvalTools`); PlayMode tests in `PlayMode/` |
| `unity/Assets/StreamingAssets/Gym/` | `gym-config.json`, `symbols.json` and the data (`data/<SYMBOL>-1h.csv` for BTCUSDT, ETHUSDT, ADAUSDT, DOGEUSDT and XRPUSDT, a manifest next to each, and `DATA-LICENSE.md`); shipped inside every build |
| `unity/Packages/` | `manifest.json` and `packages-lock.json`: the Unity packages and their versions |
| `unity/ProjectSettings/` | Unity's project settings, including the editor version (`ProjectVersion.txt`) |
| `config/` | Training configs (`ppo_base.yaml`, the smoke configs), the comparison variants (`variants/`), round two's configs (`v2/`) and round three's dial-mode configs (`v3/`); see [config/README.md](config/README.md) |
| `scripts/data/` | The Binance Vision fetcher (`fetch_binance_klines.py`), the Coin Metrics on-chain fetcher (`fetch_coinmetrics.py`, its file is not committed) and the correlation of returns between coins (`correlation.py`) |
| `scripts/train/` | Series runners (`run_series.sh`, `run_series.ps1`), the config checker (`check_configs.py`) and the TensorBoard scalar reader (`read_scalars.py`) |
| `scripts/eval/` | `summarize.py` for evaluation logs; `score_round3.py`, round three's ruler (two thresholds on BTC's falling and rising validation segments, then the mean over the three validation segments of return ÷ drawdown), with its tests `test_score_round3.py` |
| `evaluations/` | The append-only evaluation log (`log.csv`) and its per-run details (`runs/*.json`), tracked |
| `models/` | Models kept in the repository, one folder per round: `round2/ppo_v2-s3-20261020/` is round two's final model (`TradingAgent.onnx` with its `build-info.json`, `config-used.yaml` and `env-args.txt`); an EditMode test reads its action shape |
| `docs/` | The pages listed below |
| `results/`, `data/raw/`, `unity/Builds/`, `evaluations/smoke/`, `unity/UserSettings/` | Local output (finished training runs are sorted into `results/round1` to `results/round5`) and this machine's settings (including the remembered Watch model), ignored by Git |

## Documentation

- [docs/setup.md](docs/setup.md): pinned versions, the Python environment (macOS and Windows), reading the code in VS Code
- [docs/architecture.md](docs/architecture.md): the three layers, one step, the three observation sets and their formulas, the two action modes (orders and dial) and the rebalancing rule, the reward and its risk coefficient, seeds, where to start reading
- [docs/data.md](docs/data.md): the data of the five coins, its licence, how to rebuild it, gaps, the coins' correlation with BTC and the segments (training 2017-08-17 to 2021-12-31; validation-bear 2022, validation-recovery 2023-01 to 2024-08, validation 2024-09 to 2025-08; test 2025-09 to 2026-08)
- [docs/evaluation.md](docs/evaluation.md): the evaluation log, its metrics, the evaluation segments, choosing a coin with `-gymSymbol` and an observation set with `-gymObs`, the action mode with `-gymActionMode`, the checks of a model's input size and action shape, the six baselines (buy-and-hold, cash, random, and three simple rules: `momentum_90d`, `sma_cross`, `vol_target`) and round three's two dial opponents (`constant_mix_50`, `dial_momentum_90d`), and round three's scores with `score_round3.py`
- [docs/rounds.md](docs/rounds.md): what each of the five training rounds changed in the reward, the action and the observations, why, and what the model learned
- [docs/training.md](docs/training.md): a training series on the Mac, the observation set `obs_set`, the risk coefficient `risk_aversion`, the drawdown coefficient `drawdown_penalty`, the action mode `action_mode` with `decision_hours` and `rebalance_band`, training on several coins (`trainSymbols`, `-gymTrainSymbols`) and the `Trading/*` curves
- [docs/development.md](docs/development.md): regenerating scenes, the Play checklist and snapshots, the tests that need a trained model; what Unity writes by itself
- [docs/pc-training.md](docs/pc-training.md) ([Chinese](docs/pc-training.zh.md)): training on the Windows PC
- [config/README.md](config/README.md): the training configs and comparison variants
- [AGENTS.md](AGENTS.md): the rules for anyone, human or AI, who changes the code

## Data and licence

The environment replays spot 1-hour candles from [Binance Vision](https://data.binance.vision) of BTC/USDT (the main symbol) and of ETH, ADA, DOGE and XRP against USDT (picked with `-gymSymbol`). Training uses the current symbol, the one `-gymSymbol` picks (BTC without it); to mix BTC, ETH, ADA and XRP, one coin per episode, see the training list (`-gymTrainSymbols`, or `trainSymbols` in `gym-config.json`) in [docs/training.md](docs/training.md); DOGE is only ever evaluated. The data is licensed [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/); see [`DATA-LICENSE.md`](unity/Assets/StreamingAssets/Gym/data/DATA-LICENSE.md) for the attribution and the list of changes. This project is not affiliated with, sponsored or endorsed by Binance. The code has no licence file yet. Round four's `long-chain` set also reads BTC's daily on-chain numbers from the Coin Metrics community API; that file is downloaded on each machine with `scripts/data/fetch_coinmetrics.py` and never committed, and its licence has not been checked yet. Source, terms, rebuilding and gap filling: [docs/data.md](docs/data.md).
