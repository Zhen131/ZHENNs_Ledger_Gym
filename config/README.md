# Training configs

All configs train the behavior `TradingAgent` on the CPU (the one exception is `smoke-100k-cuda.yaml`, below) and pass the costs to the environment as `environment_parameters` (`fee_rate`, `fixed_fee`, `slippage`); the two `obs-*` variants also pass the observation set (`obs_set`), and the three `risk-*` variants the reward's risk coefficient (`risk_aversion`); so do round two's files in `v2/`. Round three's dial mode adds three optional environment parameters: `action_mode` (0 orders, 1 dial), `decision_hours` (candles per decision) and `rebalance_band` (the rebalancing rule's band); only the files in `v3/` set `action_mode` 1 (and leave the other two to `gym-config.json`); every other file trains the order mode (see [docs/training.md](../docs/training.md#action-mode-action_mode-decision_hours-rebalance_band)). The first line of every file says how it differs from its base: `ppo_base.yaml`, unless the line declares another one, as every file in `v2/` does, for example `# base: config/v2/ppo_v2.yaml — Differs from ppo_v2.yaml only in …`.

What the `Trading/*` curves in TensorBoard mean is in the [Training curves](../docs/training.md#training-curves-trading-in-tensorboard) table of `docs/training.md`. Note that `Trading/Turnover` divides the traded value by the **starting** equity of the episode, while `turnover` in the evaluation log divides by the **average** equity.

## Base and smoke runs

| File | What it is |
| --- | --- |
| `ppo_base.yaml` | PPO with the hyperparameters of ML-Agents' hybrid-action example FoodCollector (Release 23): batch 1024, buffer 10240, learning rate 3e-4 (linear), beta 0.005, epsilon 0.2, lambda 0.95, 3 epochs, 1 × 256 network without normalisation, gamma 0.99, time horizon 64, 2M steps, fee 0.1 % |
| `ppo_base-curve.yaml` | Base with `checkpoint_interval` 200000 and `keep_checkpoints` 11: the same 2M-step training keeps the ten 200k-step checkpoints (200k, 400k, … 2M steps) plus the one written at the end, so each can be evaluated on the validation segment for the learning curve (steps → return) |
| `smoke.yaml` | Base with 30k steps (`summary_freq` 5000, `checkpoint_interval` 30000) |
| `smoke-fee0003.yaml` | `smoke.yaml` with `fee_rate` 0.003 and 15k steps: the first episodes end at 16 agents × 720 steps = 11,520 steps, and only then do the `Trading/*` tags (including `Trading/FeeRate`) appear |
| `smoke-100k.yaml` | Base with 100k steps, to measure the speed of a new machine |
| `smoke-100k-cuda.yaml` | `smoke-100k.yaml` on the graphics card (`torch_settings.device: cuda`). The PC runs both speed tests and trains on whichever is faster; the series scripts then take `--device cuda` / `-Device cuda`, which changes only their copy of each config |

## Comparison variants (`variants/`)

Each variant changes one thing, so a difference in the results can be traced to it. The two marked *multiple* change several settings on purpose.

| File | Changed from the base | Why compare |
| --- | --- | --- |
| `beta-1e-3.yaml` | `beta` 0.001 | Weaker push to explore; watch `Policy/Entropy` |
| `beta-1e-2.yaml` | `beta` 0.01 | Stronger push to explore; watch `Policy/Entropy` |
| `gamma-0.9.yaml` | `gamma` 0.9 | Short-sighted versus far-sighted |
| `normalize-on.yaml` | `normalize: true` | Does automatic observation scaling help? |
| `width-64.yaml` | `hidden_units` 64 | Network size |
| `fee-0.yaml` | `fee_rate` 0 | **The central comparison**: how fees change the number of trades and the turnover |
| `fee-0.003.yaml` | `fee_rate` 0.003 | **The central comparison**, with triple fees |
| `sac-base.yaml` | *multiple*: SAC with FoodCollector's SAC hyperparameters (learning rate 3e-4 constant, batch 256, buffer 2048, `buffer_init_steps` 0, `tau` 0.005, `steps_per_update` 10, `init_entcoef` 0.05, `reward_signal_steps_per_update` 10); network and environment as the base | Algorithm comparison |
| `teacher-style.yaml` | *multiple*: `normalize: true`, 3 × 256 network, `gamma` 0.9, learning rate 1e-4, batch 512, buffer 10000 | The course example's defaults |
| `obs-long.yaml` | `obs_set` 1: the `long` observation set (41 numbers: the base 35 plus 1-day, 1-week, 30-day and 90-day returns scaled by volatility, the 30-day volatility and the drawdown from the 90-day high) | Does a longer view stop the agent from simply holding? |
| `obs-long-ta.yaml` | `obs_set` 2: the `long-ta` observation set (43 numbers: `long` plus daily MACD and RSI(14)) | Control group for `long`: do the classic indicators add anything? |
| `risk-0.005.yaml` | `risk_aversion` 0.005: every hour scores r − 0.005 × min(r, 0)², a penalty on the squared loss only | Does a small penalty on losses make the agent cut them instead of simply holding? |
| `risk-0.01.yaml` | `risk_aversion` 0.01 | The same, twice as strong |
| `risk-0.02.yaml` | `risk_aversion` 0.02 | The same, four times as strong |

## Round two (`v2/`)

Round two builds on the setting that won round one (`normalize: true`) and then on the `long` observation set. Each file changes one thing from the base its first line declares, so the files form a chain: `ppo_base.yaml` → `ppo_v2.yaml` → `long.yaml` → `long-risk-*.yaml`.

| File | Base (first line) | Changed from its base | Why compare |
| --- | --- | --- | --- |
| `ppo_v2.yaml` | `config/ppo_base.yaml` | `normalize: true` (as `variants/normalize-on.yaml`) | Round two's base: the setting that won round one |
| `long.yaml` | `config/v2/ppo_v2.yaml` | `obs_set` 1: the `long` observation set (41 numbers) | The main line: does a longer view stop the agent from simply holding? |
| `long-ta.yaml` | `config/v2/ppo_v2.yaml` | `obs_set` 2: the `long-ta` observation set (43 numbers) | Control group for `long.yaml` |
| `long-risk-0.005.yaml` | `config/v2/long.yaml` | `risk_aversion` 0.005 | Does a small penalty on the squared loss make the agent cut losses? |
| `long-risk-0.01.yaml` | `config/v2/long.yaml` | `risk_aversion` 0.01 | The same, twice as strong |
| `long-risk-0.02.yaml` | `config/v2/long.yaml` | `risk_aversion` 0.02 | The same, four times as strong |
| `smoke-long.yaml` | `config/v2/long.yaml` (not compared: a smoke config) | `max_steps` 15000, `checkpoint_interval` 15000, `summary_freq` 1000 | The PC's smoke run of round two: `Trading/*` appears from 12,000 steps, after the first episodes end at 11,520. Check that `obs_set` and the costs arrived (see [docs/pc-training.md](../docs/pc-training.md)) |

The coins are not in these files: training on several coins is given on the player's command line, `--env-args "-gymTrainSymbols BTCUSDT,ETHUSDT,ADAUSDT,XRPUSDT"` (Windows: `-EnvArgs "…"`) for the series scripts, which record it in `results/<run-id>/env-args.txt`. The observation set comes from `obs_set` in the file, which `config-used.yaml` keeps with every run; do not also pass `-gymObs` (the environment parameter wins over it, so the two could disagree without an error).

`check_configs.py` checks the optional environment parameters wherever they appear: `obs_set` 0 to 4; `risk_aversion` in [0, 100]; `action_mode` 0 or 1; `decision_hours` only 24 and `rebalance_band` in [0.02, 0.10], narrower than what the player accepts, because round three's decision document fixes one decision a day and lets the band be tried between 2 and 10 points.

Check the variants after editing any of them:

```bash
python scripts/train/check_configs.py
```

It reads every `*.yaml` in `variants/`, `v2/`, `v3/`, `v4/` and `v5/`, and `config/smoke*.yaml`. A file whose name starts with `smoke` is a smoke config wherever it is: it is not compared with any base, only checked as below. It fails unless every single-change variant differs from its base (`ppo_base.yaml`, or the one its first line declares, which must exist) in exactly one setting, every file (smoke configs included) has the `TradingAgent` behavior, the three cost parameters inside the ranges the environment accepts (`fee_rate` in [0, 1), `slippage` in [0, 0.1), `fixed_fee` ≥ 0), `obs_set` (optional) 0 to 4, `risk_aversion` (optional) a number in [0, 100], `drawdown_penalty` (optional) a number in [0, 5], and the CPU device (cuda in `smoke-100k-cuda.yaml`), and ML-Agents itself accepts the file. Adding `obs_set` or `risk_aversion` counts as the one setting a variant changes; `ppo_base.yaml` has neither, which means the observation set of `gym-config.json` (`base`) and λ = 0. The range [0, 100] for `risk_aversion` is stricter on purpose than the player, which accepts any finite value ≥ 0: above 100 the penalty dwarfs the return, so it is almost certainly a typo. What the numbers of each set are and how the risk coefficient enters the reward: [docs/architecture.md](../docs/architecture.md#observation-action-reward).

## Round three (`v3/`)

Round three gives the model only a dial: a target position of 30 %, 50 % or 70 %, chosen once a day, with a rule doing the buying and selling. The files build on round two's main line, `ppo_base.yaml` → `v2/ppo_v2.yaml` → `v2/long.yaml` → `v3/dial.yaml` → `v3/dial-base.yaml`, one setting at a time. `decision_hours` and `rebalance_band` are in none of them: the player then takes `decisionHours` 24 and `rebalanceBand` 0.05 from `gym-config.json`, and each training episode is `dialEpisodeLength` 2160 candles, that is 90 decisions.

| File | Base (first line) | Changed from its base | Why compare |
| --- | --- | --- | --- |
| `dial.yaml` | `config/v2/long.yaml` | `action_mode` 1: the dial mode | The main line, on two lines of training: BTC only (5 seeds), and the four coins BTC, ETH, ADA and XRP (5 seeds) |
| `dial-base.yaml` | `config/v3/dial.yaml` | `obs_set` 0: the `base` observation set (35 numbers) | Control group for `dial.yaml`, 3 seeds on the BTC-only line: does the agent need the six long-range numbers to turn the dial? |
| `dial-500k.yaml` | `config/v3/dial.yaml` | `max_steps` 500000 | Round three's training length (decided on the PC in batch 27): 500,000 decisions, about 313 passes over the training segment's 1,598 days. Both lines of training use it: BTC only, and the four coins with `-Prefix mix` |
| `dial-base-500k.yaml` | `config/v3/dial-500k.yaml` | `obs_set` 0: the `base` observation set (35 numbers) | The `base` control group at 500,000 steps, 3 seeds on the BTC-only line |
| `smoke-dial.yaml` | `config/v3/dial.yaml` (not compared: a smoke config) | `max_steps` 15000, `checkpoint_interval` 15000, `summary_freq` 1000 (as `v2/smoke-long.yaml`) | The PC's smoke run of round three. One step is one decision of 24 candles, so the first episodes end at 16 agents × 90 decisions = 1,440 steps and `Trading/*` appears from 2,000 steps. Check that `action_mode` arrived (see [docs/pc-training.md](../docs/pc-training.md)) |

There is no `dial-mix.yaml`: the four-coin line trains `dial.yaml` itself, with the coins on the player's command line and the prefix `mix`, as round two did (`run_series.ps1 -Prefix mix -EnvArgs "-gymTrainSymbols BTCUSDT,ETHUSDT,ADAUSDT,XRPUSDT" config\v3\dial.yaml`), so its run ids are `mix-dial-s<seed>-<date>` and both lines use exactly the same settings. A file differing from its base in nothing would fail the one-change rule above.

## Round four (`v4/`)

Round four (W26 90A) tries two things on round three's dial mode at 500,000 steps, in three lines so that each change gets its own credit: punish drawdown in the reward (`drawdown_penalty`), add two BTC on-chain numbers to what the model sees (`obs_set` 4, `long-chain`), and both. Every file is `v3/dial-500k.yaml` plus at most these two settings; none sets `risk_aversion` (round two's risk coefficient stays 0). The one-change rule decides the chain of bases: `v3/dial-500k.yaml` → `chain-0.yaml` → `chain-dd-*.yaml` → `dd-*.yaml`, because a `dd-*` file differs from `dial-500k.yaml` in two settings (`obs_set` and `drawdown_penalty`) but from the `chain-dd-*` file with the same coefficient only in `obs_set`.

| File | Base (first line) | Changed from its base | Line |
| --- | --- | --- | --- |
| `chain-0.yaml` | `config/v3/dial-500k.yaml` | `obs_set` 4: `long-chain` (45 numbers: `long`'s 41, the episode's current and deepest drawdown, the 7-day exchange net inflow and MVRV, both two days late) | Information only: does the model use the on-chain numbers? |
| `chain-dd-0.5.yaml`, `chain-dd-1.yaml`, `chain-dd-2.yaml` | `config/v4/chain-0.yaml` | `drawdown_penalty` 0.5, 1 or 2 | Both: on-chain numbers and the drawdown penalty |
| `dd-0.5.yaml`, `dd-1.yaml`, `dd-2.yaml` | `config/v4/chain-dd-<same coefficient>.yaml` | `obs_set` 3: `long-dd` (43 numbers: `long`'s 41 and the episode's two drawdowns, no on-chain numbers) | Reward only: the penalty, with the drawdown in view but no new information |
| `smoke-chain-dd-1.yaml` | `config/v4/chain-dd-1.yaml` (not compared: a smoke config) | `max_steps` 15000, `checkpoint_interval` 15000, `summary_freq` 1000 (as `v3/smoke-dial.yaml`) | The PC's smoke run of round four: the player log must show `observations long-chain (45 numbers, history 2160)` and `drawdown penalty 1`, and `Trading/DrawdownPenalty` must read 1 |

The file names are the run ids' prefixes and, without `-s<seed>-<date>`, the configuration names of `score_round3.py`. None is the start of another, so `--runs` can pick one line: `--runs dd-` (reward only), `--runs chain-0` (information only), `--runs chain-dd-` (both). The on-chain file is not in the repository: run `scripts/data/fetch_coinmetrics.py` once on the machine before building the player (see [docs/data.md](../docs/data.md)). `check_configs.py` reads `v4/` too and holds `drawdown_penalty` to [0, 5] (W26 90A section two, item 1) and `obs_set` to 0–4.

The runs of round four (W26 92, 2026-11-26, on the PC, seeds 1, 2 and 3, no `-Prefix`, `-NumEnvs` 1): `dd-0.5-s1-20261126` … `dd-0.5-s3-20261126`, `dd-1-s1-20261126` … `dd-1-s3-20261126`, `dd-2-s1-20261126` … `dd-2-s3-20261126`, `chain-0-s1-20261126` … `chain-0-s3-20261126`, `chain-dd-0.5-s1-20261126` … `chain-dd-0.5-s3-20261126`, `chain-dd-1-s1-20261126` … `chain-dd-1-s3-20261126`, `chain-dd-2-s1-20261126` … `chain-dd-2-s3-20261126` (21 in all). Their results: [docs/evaluation.md](../docs/evaluation.md#round-four-results-2026-11-26).

## Round five (`v5/`)

Round five (W28 75A) changes only the reward: with the environment parameter `opponent_reward` 1, every hour scores clamp(100 × (ln of the model's equity ratio − ln of the opponent's), −1, 1), minus round four's drawdown penalty. The opponent is "always 50 %": an account inside the environment that starts exactly like the model's and rebalances to 50 % with a 5-point band, whatever the model picks. Without the setting, or with 0, the reward is bit for bit round four's. The player only accepts 0 and 1, and refuses 1 in the order mode or with a `risk_aversion` other than 0; `check_configs.py` checks the same, and with 1 also wants `action_mode` 1 and no `risk_aversion` in the file. There is no command-line switch: the evaluation player never turns it on. Details: [docs/training.md](../docs/training.md#opponent-reward-opponent_reward); what the five rounds changed and why: [docs/rounds.md](../docs/rounds.md).

| File | Base (first line) | Changed from its base | Line |
| --- | --- | --- | --- |
| `vs50-plain.yaml` | `config/v3/dial-500k.yaml` | `opponent_reward` 1 | Line one: the new reward, no drawdown penalty, `long` (41 numbers); compared with round three's `dial-500k` |
| `vs50-dd-0.5.yaml` | `config/v4/dd-0.5.yaml` | `opponent_reward` 1 | Line two: the new reward with drawdown coefficient 0.5, `long-dd` (43 numbers); compared with round four's `dd-0.5` |
| `smoke-vs50-dd-0.5.yaml` | `config/v5/vs50-dd-0.5.yaml` (not compared: a smoke config) | `max_steps` 15000, `checkpoint_interval` 15000, `summary_freq` 1000 (as `v4/smoke-chain-dd-1.yaml`) | The PC's smoke run of round five: the player log must show `observations long-dd (43 numbers, history 2160)`, `drawdown penalty 0.5` and `opponent reward on`, and `Trading/OpponentReward` must read 1 |

The run-id prefixes `vs50-plain` and `vs50-dd-` pick the two lines in `score_round3.py --runs`; neither is the start of the other or of a round-four prefix.

Trained on the PC on 2026-12-03 (batch 77, W28 77C): `vs50-plain-s1-20261203` to `vs50-plain-s5-20261203`, `vs50-dd-0.5-s1-20261203` to `vs50-dd-0.5-s5-20261203`, and line two's two extra control seeds from the unchanged `v4/dd-0.5.yaml`, `dd-0.5-s4-20261203` and `dd-0.5-s5-20261203`. Five series at once on the CPU (ports 5005 to 5405); each run took 2.5 to 3 minutes (151 to 172 s to step 500,000 in the trainer's log), all 12 from start to end about 8 minutes. Results: [docs/evaluation.md](../docs/evaluation.md#round-five-results-2026-12-03).

Run a series (every config × every seed) with `scripts/train/run_series.sh` on macOS or `scripts/train/run_series.ps1` on Windows; see [docs/training.md](../docs/training.md) and [docs/pc-training.md](../docs/pc-training.md).
