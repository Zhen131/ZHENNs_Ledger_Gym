# ZHENN Ledger Gym

*中文说明见 [README.zh.md](README.zh.md)。*

## What this is

A Unity ML-Agents environment: a reinforcement-learning agent (trained with PPO, a common reinforcement-learning method) steps through historical 1-hour BTC/USDT candles one by one, and every trade pays a fee. From round three on, the agent only turns a "dial" once a day: a target share of its equity in coin of 30 %, 50 % or 70 %, and a rule buys or sells whenever the position drifts more than 5 points from the target. Its opponent, "always 50 %", keeps its position in the middle.

This is a university course project (Introduction to Reinforcement Learning, University of Debrecen, Fall 2026). It is **not** a trading strategy and **not** financial advice, and it promises no returns. The question it asks is how fees change what an agent learns to do, not whether it can make money.

## What it looks like

The picture below is the main watch screen: the agent (blue) and the opponent (orange) move through the 2022 bear market day by day, and the right-hand column says what the agent saw and chose that day.

![The main watch screen: day 167 of the 2022 bear market](docs/images/arena-watch.png)

The next three are the other pages of the same watch: the intro of a round, the result of a round, and the total of the three rounds.

| Round intro | Round result | Total of three rounds |
| --- | --- | --- |
| ![Round intro](docs/images/arena-intro.png) | ![Round result](docs/images/arena-round-result.png) | ![Total of three rounds](docs/images/arena-final-score.png) |

The text on the screens is shown in Chinese and English together; the English has not been reviewed by a native speaker. The pictures were taken with the snapshot tool in this repository (the commands are in `docs/development.md`) and round five's model `dd-0.5-s4-20261203`.

## How to play

The screens run only inside the Unity editor, not in a build. Three steps:

1. Open the `unity/` folder of this repository with Unity **6000.0.84f1**. Looking at the screens does not need the Python environment.
2. Watch: use the menu **Gym > Arena > Watch a Model...** and pick an `.onnx` model file trained in round three to five (the repository keeps them under `models/round3` to `models/round5`, for example `models/round5/vs50-dd-0.5-s1-20261203/TradingAgent.onnx`; the models of rounds one and two are order-mode models, which the watch screen does not take). To train your own, see [docs/pc-training.md](docs/pc-training.md).
3. Play: use the menu **Gym > Arena > Play**. With a model remembered you race the agent and the opponent; without one, only you and the opponent.

The three rounds are the 2022 bear market, the recovery of 2023-01 to 2024-08 and the bull market of 2024-09 to 2025-08. The entries **Round 1 · Bear**, **Round 2 · Recovery** and **Round 3 · Bull** under **Gym > Arena** choose the round to start with; the choice lasts until Unity is closed. The keys:

| Key | Watch | Play |
| --- | --- | --- |
| `Space` | intro page: start; result page: next round | result page: play again |
| `P` | pause and resume | pause and resume |
| `[` and `]` | slower and faster | slower and faster |
| `R` | back to the first day of the round | start a new run |
| `N` | one day forward while paused | one day forward while paused |
| `1`, `2`, `3` | not used | choose 30 %, 50 % or 70 % |

## Five rounds of training

All five rounds train with PPO. Below, a "threshold" is a result of the opponent "always 50 %": threshold one, the maximum drawdown (the largest fall from a peak) on the 2022 segment is at most 41.32 %; threshold two, the return on the 2024-09 to 2025-08 segment is at least 39.01 %. Every number is read from the evaluation log; how, and where each number comes from, is in [docs/rounds.md](docs/rounds.md).

- **Round one** (orders, base observations): the agent picks buy, sell or hold every hour and learned to buy and hold; on the rising segment three seeds returned 84.03 %, 83.88 % and 86.02 %, buy-and-hold 83.50 %.
- **Round two** (three validation segments, a longer view, a risk coefficient): most models still just held; 1 of 23 models passed both thresholds.
- **Round three** (the dial): none of 13 models passed threshold one.
- **Round four** (penalise drawdown, add on-chain numbers): the penalty made the maximum drawdown on the falling segment smaller and the return on the rising segment smaller; 2 of 21 models passed both thresholds, with scores 1.7360 and 1.6619, both below the opponent's 2.6351.
- **Round five** (the reward minus the opponent's return over the same hour): 12 models. Of the group without a drawdown penalty, 5 models, none passed threshold one; of the group with it, 5 models, all passed both. Among the models past both thresholds the highest score, 2.8073 against the opponent's 2.6351, belongs to a control model trained with the new reward switched off; the highest with it on is 2.3333.
- **Overall:** few models passed both thresholds, and the only one among them that scored above the opponent is that round-five control model; one configuration (`dd-0.5`), trained to 5 seeds, had only 2 pass both, so seeds differ a lot. This does not show that the agent learned market timing, still less that it beat the market. The test segment was not evaluated in rounds four and five.

## What is in the repository

| Path | What is there |
| --- | --- |
| `unity/` | The Unity project; open this folder in Unity |
| `config/` | Training configs, one folder per round |
| `scripts/` | Scripts to download data, train in series, evaluate and score |
| `evaluations/` | The evaluation log `log.csv` (append-only) and the details of each evaluation |
| `models/` | The final model of every real training run of the five rounds (102 models), one folder per round |
| `docs/` | The documents; `docs/images/` holds the screenshots in this README |
| `curves/` | TensorBoard curves of the 104 real training runs of the five rounds (`tensorboard --logdir curves`) |
| `results/`, `data/raw/` | Training output and raw data of one machine, ignored by Git |

The finer layout is the "Repository layout" section of [docs/architecture.md](docs/architecture.md).

## Documents

Only the five-round summary and the PC training guide have a Chinese version.

- [docs/rounds.md](docs/rounds.md) ([Chinese](docs/rounds.zh.md)): what each of the five rounds changed, why, what the model learned, and how to re-read each number
- [docs/development.md](docs/development.md): the Mac quick start (tests, builds, smoke training, evaluation), the menu and keys of the watch and play screens, regenerating scenes and screenshots, the tests that need a trained model
- [docs/architecture.md](docs/architecture.md): an overview of the environment, the three layers, where to start reading the code of the watch and play screens, one step, the observation sets, the action modes, the reward, seeds, the folder table
- [docs/setup.md](docs/setup.md): pinned versions, the Python environment, reading the code in VS Code
- [docs/data.md](docs/data.md): the data, its licence, how to rebuild it, the dates of the training and validation segments
- [docs/evaluation.md](docs/evaluation.md): the evaluation log, its metrics, the baselines, the scores and thresholds of rounds three to five
- [docs/training.md](docs/training.md): a training series on the Mac, the environment parameters, training on several coins, the `Trading/*` curves
- [docs/pc-training.md](docs/pc-training.md) ([Chinese](docs/pc-training.zh.md)): training on the Windows PC
- [config/README.md](config/README.md): what each training config changes
- [AGENTS.md](AGENTS.md): the rules for anyone, human or AI, who changes the code

## Data and licence

The environment replays spot 1-hour candles from [Binance Vision](https://data.binance.vision) of BTC/USDT (the main symbol) and of ETH, ADA, DOGE and XRP against USDT (picked with `-gymSymbol`). Training uses the current symbol, the one `-gymSymbol` picks (BTC without it); to mix BTC, ETH, ADA and XRP, one coin per episode, see the training list (`-gymTrainSymbols`, or `trainSymbols` in `gym-config.json`) in [docs/training.md](docs/training.md); DOGE is only ever evaluated. The data is licensed [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/); see [`DATA-LICENSE.md`](unity/Assets/StreamingAssets/Gym/data/DATA-LICENSE.md) for the attribution and the list of changes. This project is not affiliated with, sponsored or endorsed by Binance. The code has no licence file yet. Round four's `long-chain` set also reads BTC's daily on-chain numbers from the Coin Metrics community API; that file is downloaded on each machine with `scripts/data/fetch_coinmetrics.py` and never committed, and its licence has not been checked yet. Source, terms, rebuilding and gap filling: [docs/data.md](docs/data.md).

The two fonts of the screens are in `unity/Assets/Gym/Art/Fonts/`: Chakra Petch and JetBrains Mono, both under the SIL Open Font License 1.1; the licence files are the `OFL.txt` in each folder.
