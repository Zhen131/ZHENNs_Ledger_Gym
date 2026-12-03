# The five rounds

What each training round changed in the reward, the action and what the model sees, why, and what the model learned. Chinese version: [rounds.zh.md](rounds.zh.md).

Every round trains with PPO: every training config in `config/` says `trainer_type: ppo`. The one exception is round one's comparison variant `config/variants/sac-base.yaml` (`trainer_type: sac`), which tried SAC once next to the PPO base. No round used tabular Q-learning.

## Where the numbers come from

Every result below is read from the evaluation log `evaluations/log.csv`, with these commands from the repository root (BTCUSDT, fee 0.1 %):

```bash
python scripts/eval/summarize.py                                    # round one: returns per segment
python scripts/eval/score_round3.py --runs ppo_v2-,long-,mix-ppo_v2-   # round two
python scripts/eval/score_round3.py --runs dial-,mix-dial-            # round three
python scripts/eval/score_round3.py --runs chain-,dd-                 # round four
```

`score_round3.py` is round three's ruler: threshold one is a maximum drawdown of at most 41.32 % on `validation-bear` (2022), threshold two a return of at least 39.01 % on `validation` (2024-09 to 2025-08), both the results of the opponent "always 50 %" (`constant_mix_50`); the score is the mean over the three validation segments of return ÷ max(drawdown, 0.01). Rounds one and two were run before this ruler existed; the round-two line below applies it afterwards. Where a reason is not written in the round's decision documents, this page says "no record".

## Round one: orders on the base view (2026-10-01 to 10-19)

- **Reward:** every hour scores clamp(100 × ln(E₁ ÷ E₀), −1, 1), E the equity; fees are already out of the equity.
- **Action:** order mode, each hour hold / buy / sell plus a fraction of the cash or coin.
- **Observations:** `base`, 35 numbers (32 scaled past closes and three about the account).
- **Why:** the project plan's main question is how fees change the agent's behaviour, not making money; the defaults follow earlier open-source work (course project plan, 2026-10-01, section 0 and D-13). The comparison variants change one hyperparameter or the fee each (`config/README.md`).
- **What it learned:** to buy and hold. On `validation` (then the only validation segment) the three `ppo_base` seeds returned 84.03 %, 83.88 % and 86.02 % with a drawdown near 30.9 % and coin held 100 % of the time, against buy and hold's 83.50 % and 30.94 %. Most variants look the same; a few seeds stayed in cash (0.00 %), and `sac-base-s1` traded 1,163 times and lost 2.85 %. The test segment's first exam (2026-10-20, `normalize-on-s3-20261019`): −29.81 %, buy and hold −27.46 %.

## Round two: three validation segments, longer view, risk coefficient (2026-10-20)

- **Reward:** optional risk coefficient λ: an hour scores r − λ × min(r, 0)² (`long-risk-0.005/0.01/0.02`).
- **Action:** unchanged (order mode). One line trains on four coins at once (`mix-ppo_v2`).
- **Observations:** `long` (41 numbers: six long-range numbers added) and `long-ta` (43: MACD and RSI added, as a control group).
- **Why:** round one's validation segment only went up, so any model that avoided risk lost the selection; three segments, one falling, were added (plan D-25). Only losses are punished because round one showed that a return-only reward is solved by buy and hold and the data said volatility predicts drawdown, not return (plan D-27). Why the six long-range numbers in particular: no record beyond the question in `config/README.md`, "does a longer view stop the agent from simply holding?".
- **What it learned:** still mostly to hold. The round-three ruler, applied afterwards to the 23 models: 1 passes both thresholds (`long-ta-s2-20261021`, score 2.3931); configuration scores range from 0.8864 (`mix-ppo_v2`) to 2.5991 (`ppo_v2`). The next round's decision document sums it up: the champions of both rounds held a full position (W22 22A, section one). The test segment's second exam (2026-10-21, `ppo_v2-s3-20261020`): −26.95 %, buy and hold −27.46 %.

## Round three: the dial (2026-10-21)

- **Reward:** unchanged; one decision scores the sum of its 24 hourly scores.
- **Action:** dial mode. Once a day the model picks a target position of 30 %, 50 % or 70 % coin; a rule buys and sells when the position drifts more than 5 points from it.
- **Observations:** `long` (41); `base` as a control group.
- **Why:** in the first two rounds the model held the order power and learned "do nothing"; the dial keeps at least 30 % cash, and the opponent "always 50 %" sets the two thresholds, so beating it means the model learned something (W22 22A, section one and section two, items 1 to 4).
- **What it learned:** none of the 13 models passes threshold one (`validation-bear` drawdown 42.34 % to 55.89 %); configuration scores 2.5846 (`dial-500k`), 2.3411 (`mix-dial-500k`), 2.6623 (`dial-base-500k`), against `constant_mix_50`'s 2.6351. The highest-scoring models sit close to "always 70 %" (W26 90A, section two, item 1).

## Round four: punish drawdown, on-chain numbers (2026-11-26)

- **Reward:** a drawdown penalty on top: every hour also loses μ × 100 × how much deeper the episode's deepest drawdown got (μ 0.5, 1, 2).
- **Action:** unchanged (dial mode).
- **Observations:** `long-dd` (43: the episode's current and deepest drawdown added to `long`) and `long-chain` (45: two BTC on-chain numbers added, two days late).
- **Why:** threshold one tests losing little in the falling segment while the reward only counted money made, so the two tested different things; the model was given "more eyes" (W26 90A, section one and section two, items 1 and 2). Three lines, so each change gets its own credit (item 4).
- **What it learned:** the penalty makes the falling segment's drawdown smaller and the rising segment's return smaller too. 2 of 21 models pass both thresholds: `dd-0.5-s2-20261126` (score 1.7360) and `chain-dd-0.5-s1-20261126` (1.6619), both below `constant_mix_50`'s 2.6351. Configuration scores: `dd-0.5` 1.7194, `dd-1` 1.7367, `dd-2` 2.0845, `chain-0` 2.6171, `chain-dd-0.5` 2.1680, `chain-dd-1` 2.2872, `chain-dd-2` 2.2556. With 3 seeds per line, the on-chain numbers show no effect beyond the spread between seeds (W26 92C, section one). The test segment was not taken.

## Round five: score against "always 50 %" (designed 2026-12-02)

- **Reward:** with `opponent_reward` 1, every hour scores clamp(100 × (ln(E₁ ÷ E₀) − ln(O₁ ÷ O₀)), −1, 1) minus round four's drawdown penalty, where O is the equity of an opponent account inside the environment: it starts exactly like the model's, then always rebalances to 50 % with a 5-point band, with the same fees and order rules, whatever the model picks. Subtract first, then clip. Example: the model goes from 10,000 to 10,140 and the opponent from 10,000 to 10,100: the hour scores about 0.3953. A model that always picks 50 % scores exactly 0 every hour.
- **Action and observations:** unchanged. Two lines, each one setting away from an existing result: `config/v5/vs50-plain.yaml` (`v3/dial-500k` plus the switch) and `config/v5/vs50-dd-0.5.yaml` (`v4/dd-0.5` plus the switch).
- **Why:** the opponent the thresholds come from becomes the reference of the reward, so the reward and the exam compare against the same thing (W28 75A, section two, item 1). The product owner's own reason: no record yet (75A leaves it to be filled in).
- **Expectations written down before training** (75A, section three): the subtraction should not change which policy is best, because the opponent does not depend on the model; line one will most likely end near "always 70 %" again and fail threshold one; line two will most likely look like round four's `dd-0.5`; the one thing that may improve is how close the seeds of one configuration are, judged by the number of seeds past both thresholds and the spread of the three segment scores.
- **What it learned:** waiting for batch 77.
