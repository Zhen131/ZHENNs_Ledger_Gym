# Training

One smoke training run is step 3 of the README's [quick start](../README.md#quick-start-mac). This page covers a series of runs on the Mac, the two optional environment parameters `obs_set` and `risk_aversion`, training on several coins at once, and what the `Trading/*` curves mean.

Long runs happen on a Windows PC: see [pc-training.md](pc-training.md) (English) or [pc-training.zh.md](pc-training.zh.md) (Chinese). In short: same Unity and Python versions, `BuildWindowsTraining`, 100k-step speed tests on the CPU (`config/smoke-100k.yaml`) and on the graphics card (`config/smoke-100k-cuda.yaml`), then the comparison series with `scripts/train/run_series.ps1` on whichever was faster (`-Device cpu|cuda`). Round two (configs in `config/v2/`, the coins given with `-EnvArgs`) and round three (configs in `config/v3/`, several series side by side with `-BasePort`) have their own sections there, with the smoke checks the Mac cannot run.

## A series on the Mac

`scripts/train/run_series.sh` runs every config × every seed, one `mlagents-learn` run each; `--help` lists its options. With the training build from the quick start and the `mlagents` environment active, from the repository root:

```bash
scripts/train/run_series.sh --env unity/Builds/mac/Gym.app --seeds 1 --smoke config/ppo_base.yaml config/variants/fee-0.003.yaml
```

`--base-port <n>` gives a series its own ports (environment k uses n + k), so that several series can run side by side, one terminal each and at least `--num-envs` apart; without it nothing is passed and `mlagents-learn` uses its default 5005. Split side-by-side series by seeds, not by `--prefix` (the prefix names a line of training, such as `mix`); the rules are in the header of the script and in [pc-training.md](pc-training.md) section 14.

What each config changes, and how to check the configs after editing them: [config/README.md](../config/README.md). Round two's configs are in `config/v2/`: `ppo_v2.yaml` (the base, `normalize: true`), `long.yaml` and `long-ta.yaml` (`obs_set` 1 and 2), three `long-risk-*.yaml` (`risk_aversion`) and `smoke-long.yaml`. Round three's are in `config/v3/`: `dial.yaml` (`v2/long.yaml` with `action_mode` 1, the dial mode, the main line; the four-coin line trains the same file with `--prefix mix` and the coins in `--env-args`), `dial-base.yaml` (`obs_set` 0, the control group) and `smoke-dial.yaml`. Round four's are in `config/v4/`: `chain-0.yaml` (`v3/dial-500k.yaml` with `obs_set` 4, `long-chain`), `chain-dd-0.5/1/2.yaml` (with `drawdown_penalty`), `dd-0.5/1/2.yaml` (`obs_set` 3, `long-dd`) and `smoke-chain-dd-1.yaml`. Before building a player for round four, download the on-chain file once on that machine: `python scripts/data/fetch_coinmetrics.py` (see [data.md](data.md)).

Words for the player go in `--env-args`, as one quoted string; this is how a series trains on several coins:

```bash
scripts/train/run_series.sh --env unity/Builds/mac/Gym.app --seeds 1 --dry-run --env-args "-gymTrainSymbols BTCUSDT,ETHUSDT,ADAUSDT,XRPUSDT" config/v2/smoke-long.yaml
```

The script splits the string at spaces and puts the words last on the `mlagents-learn` command line, after its `--env-args`: `mlagents-learn` hands every word after that option to the player, one argument each, so any option after it would go to the player too, and a name with its value in one word (`"-gymObs long"`) would be ignored by the player without an error. `--dry-run` prints the command and shows a word with a space in it in double quotes. Keep the observation set and the risk coefficient in the config (`obs_set`, `risk_aversion`, recorded in `config-used.yaml`); when both are given, the environment parameter wins over `-gymObs` and `-gymRiskAversion`. Do not pass `-gymSegment` (training only takes `train`) or `-logFile` (the clock check reads the player logs ML-Agents writes). Every run also writes `results/<run-id>/env-args.txt` (the words on one line, or an empty file) and copies the training build's `build-info.json` to `results/<run-id>/build-info.json`. `BuildMacTraining` writes that file into the app, `Gym.app/Contents/Resources/Data/StreamingAssets/Gym/build-info.json` (build time, Unity version and the SHA-256 of the build's `gym-config.json`), and signs the app again; a build made before has none, and the script says so at the start. The training player also logs one line `training player: observations …, current symbol …, training symbols …, segment …, gym-config.json sha256 …` with the set its agents really use and the SHA-256 of the `gym-config.json` it read.

## Observation set (`obs_set`)

Which numbers the agent sees is chosen by the environment parameter `obs_set` in the config's `environment_parameters`: 0 is `base` (the first round's 35 numbers), 1 is `long` (41: six long-horizon numbers added), 2 is `long-ta` (43: daily MACD and RSI added to `long`), 3 is `long-dd` (43: the episode's current and deepest drawdown added to `long`), 4 is `long-chain` (45: two BTC on-chain numbers added to `long-dd`; BTC only, and the on-chain file must be there, or the player stops with exit code 1). The formulas are in [architecture.md](architecture.md#observation-action-reward). `config/variants/obs-long.yaml` and `config/variants/obs-long-ta.yaml` set it; `ppo_base.yaml` leaves it out, and then the player uses `-gymObs` or `observationSet` in `gym-config.json` (default `base`). Any other value stops the training player with exit code 1, and so does a set whose history length (2160 candles for every set but `base`) leaves the training segment too short or `playStart` too early. Every agent writes its set to the player log, for example `observations long (41 numbers, history 2160)`; check that line in a smoke run, because the Mac tests cannot send environment parameters. The configuration line (`config …, observations …`) is written before the trainer's `obs_set` is read and keeps the config's set. A model trained on one set only works with that set.

## Risk coefficient (`risk_aversion`)

The environment parameter `risk_aversion` is the reward's risk coefficient λ: every hour scores r − λ × min(r, 0)², so only losing hours pay the extra penalty (the formula is in [architecture.md](architecture.md#observation-action-reward)). `config/variants/risk-0.005.yaml`, `risk-0.01.yaml` and `risk-0.02.yaml` set it; `ppo_base.yaml` leaves it out, and then the player uses `-gymRiskAversion` or the agent's default 0, which is the first round's reward bit for bit. The agent reads it at the start of every episode, like the costs. A negative, NaN or infinite value stops the training player with exit code 1; `check_configs.py` is stricter and only accepts [0, 100] in a config. The Mac tests cannot send environment parameters, so check `Trading/RiskAversion` in a smoke run: it should be the config's value.

## Drawdown coefficient (`drawdown_penalty`)

Round four's environment parameter `drawdown_penalty` is the drawdown coefficient μ: every hour also loses μ × 100 × how much deeper the episode's deepest drawdown got that hour, so an episode pays μ × 100 × its final deepest drawdown (the formula is in [architecture.md](architecture.md#observation-action-reward)). It is not `risk_aversion`. `config/v4/chain-dd-*.yaml` and `dd-*.yaml` set 0.5, 1 or 2; without it the player uses `-gymDrawdownPenalty` or 0, which leaves the reward bit for bit as before. The agent reads it at the start of every episode, like the costs, and writes `drawdown penalty <μ> (from <where>)` to the player log at its first episode. A value outside [0, 5], NaN or infinite stops the training player with exit code 1; `check_configs.py` holds a config to the same [0, 5]. Check `Trading/DrawdownPenalty` and `Trading/DrawdownPenaltySum` in a smoke run.

## Action mode (`action_mode`, `decision_hours`, `rebalance_band`)

Round three's dial mode is chosen by the environment parameter `action_mode`: 0 is the order mode (rounds one and two, and what every file without it trains), 1 is the dial mode, where the agent picks a target position of 30 %, 50 % or 70 % once every `decision_hours` candles and the rebalancing rule trades towards it (details in [architecture.md](architecture.md#observation-action-reward)). Without it the player uses `-gymActionMode orders|dial` or `actionMode` in `gym-config.json` (`orders`). `decision_hours` (default `decisionHours` 24) and `rebalance_band` (default `rebalanceBand` 0.05) override `-gymDecisionHours`/`decisionHours` and `-gymBand`/`rebalanceBand`; the levels (`dialLevels`, 0.3, 0.5, 0.7) and the dial episode length (`dialEpisodeLength`, 2160 candles) only come from `gym-config.json`. The player accepts any `action_mode` of 0 or 1, any whole `decision_hours` ≥ 1 and any `rebalance_band` inside (0, 0.5), and stops with exit code 1 otherwise; `check_configs.py` is stricter and holds a config to round three's decisions: `decision_hours` only 24, `rebalance_band` in [0.02, 0.10]. Every agent writes its mode to the player log, for example `actions dial (levels 0.3, 0.5, 0.7, decision hours 24, band 0.05, episodes of 2160 candles)`; check that line and the `Trading/Decisions` curve in a smoke run, because the Mac tests cannot send environment parameters. A model trained in one mode only works in that mode.

## Training on several coins (`trainSymbols`, `-gymTrainSymbols`)

By default an agent trains on one coin: the current symbol, which is the main symbol BTCUSDT, or the one `-gymSymbol` picks. To mix coins, list them in `trainSymbols` in `gym-config.json` (empty by default), for example `"trainSymbols": ["BTCUSDT", "ETHUSDT", "ADAUSDT", "XRPUSDT"]`, or give them on the player's command line, which overrides the config: `-gymTrainSymbols BTCUSDT,ETHUSDT,ADAUSDT,XRPUSDT`. Every name must be one of the config's `symbols` (case does not matter, no repeats), and none may be `evalOnly`: DOGEUSDT is kept as a coin the agent has never seen, so listing it stops the player with exit code 1 and a list of the coins that can be trained on. The config's list is checked even when the command line overrides it. A training agent also refuses `-gymSymbol DOGEUSDT`; evaluation, Play and Watch still take it.

With a list, each agent builds one environment per coin, each on that coin's training segment (clipped to its first candle: ADA from 2018-04-17, XRP from 2018-05-04) with the agent's observation set, and at the start of every episode picks one from the episode's seed (`Core/Env/SymbolPicker.cs`, details in [architecture.md](architecture.md#seeds)). Over many episodes each coin gets about the same share, whatever its data length. The costs, the risk coefficient and the order rules work as before; each coin keeps its own order rules (`symbols.json`). Without a list, or with one coin, nothing changes: the same episode seeds and the same start candles as before. Every agent writes its list to the player log, for example `training symbols BTCUSDT (train 2017-08-17..2021-12-31), ADAUSDT (train 2018-04-17..2021-12-31); each episode picks one from its episode seed`; check that line and the `Trading/SymbolShare/*` curves below in a smoke run. Evaluation still runs one coin at a time (`-gymSymbol`).

## Training curves (`Trading/*` in TensorBoard)

During training every agent reports fifteen numbers at the end of each episode, plus one per coin it trains on; TensorBoard shows their average over the episodes that ended in each summary period. They describe training episodes (720 steps from a random start, possibly holding coin at the start; 2160 candles in the dial mode), so they are not the evaluation metrics of [evaluation.md](evaluation.md), even where the names match.

| Tag | Meaning |
| --- | --- |
| `Trading/Return` | Final equity ÷ starting equity − 1 |
| `Trading/Trades` | Filled orders |
| `Trading/Rejected` | Orders that were not filled: masked, too small (below the minimum order or one coin step), or eaten by the fixed fee |
| `Trading/FeesPaidPct` | Fees paid ÷ starting equity × 100 (a percentage) |
| `Trading/Exposure` | Share of steps that ended holding coin |
| `Trading/Turnover` | Traded value ÷ **starting** equity. The evaluation log's `turnover` divides by the **average** equity instead, so the two differ whenever equity moves |
| `Trading/RewardClips` | Steps whose r (the log-return part of the reward) was clipped to ±1; the risk penalty on top of it is not clipped |
| `Trading/FeeRate` | Fee rate the episode used, to check that the config's `fee_rate` arrived |
| `Trading/FixedFee` | Fixed fee per order the episode used |
| `Trading/RiskAversion` | Risk coefficient λ the episode used, to check that the config's `risk_aversion` arrived (0 when it is not set) |
| `Trading/RiskPenalty` | The episode's total risk penalty Σ λ × min(r, 0)², already taken out of `Environment/Cumulative Reward` (0 when λ = 0) |
| `Trading/DrawdownPenalty` | Drawdown coefficient μ the episode used, to check that the config's `drawdown_penalty` arrived (0 when it is not set) |
| `Trading/DrawdownPenaltySum` | The episode's total drawdown penalty, μ × 100 × the episode's deepest drawdown, already taken out of `Environment/Cumulative Reward` (0 when μ = 0) |
| `Trading/DialChanges` | Level changes in the episode: decisions whose target differs from the one before (the first is not a change); 0 in the order mode |
| `Trading/Decisions` | Decisions in the episode: 90 for a 2160-candle dial episode; in the order mode the number of steps |
| `Trading/SymbolShare/<symbol>` | One per coin the agent trains on: 1 when the episode used that coin, else 0, so the curve is that coin's share of the episodes (with four coins each should be near 0.25; with one coin a single curve at 1) |
