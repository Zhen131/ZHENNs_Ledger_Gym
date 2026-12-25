# Development

Commands that build, run, test and check the Unity project. Close the Unity editor first (the project cannot be open twice) and run from the repository root. The rules for changing the code are in [AGENTS.md](../AGENTS.md); where the code lives is in [architecture.md](architecture.md).

## Quick start (Mac)

Prerequisites: Unity Hub with Unity **6000.0.84f1**, and the `mlagents` conda environment from [setup.md](setup.md#python-environment). Close the Unity editor before running any command-line Unity step; the project cannot be open twice. Run every command from the root of the cloned repository (the folder that holds the README). The Windows commands are in [pc-training.md](pc-training.md).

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

## Watch and play in the editor

Open the project `unity/` in Unity 6000.0.84f1. The menu **Gym > Arena** has these entries:

- **Watch a Model...** asks for an `.onnx` file of a round-three-to-five dial model (training writes it to `results/<run-id>/TradingAgent.onnx`; the `config-used.yaml` next to it tells the arena which observation set the model was trained with), checks that it fits, remembers it, opens `Assets/Gym/Scenes/Arena.unity` and starts Play mode. A model that does not fit (an order-mode model, or an observation size the set does not have) is refused with a message.
- **Play** opens `Assets/Gym/Scenes/ArenaPlay.unity` and starts Play mode. With a model remembered, you race that model and the opponent "always 50 %"; without one, only you and the opponent.
- **Round 1 · Bear**, **Round 2 · Recovery**, **Round 3 · Bull** choose the round the next watch or play starts with (`validation-bear`, `validation-recovery`, `validation`). The choice lasts until Unity is closed; the default is the 2022 bear market.

Keys, as defined in `Scripts/Runtime/Arena/ArenaCommands.cs`, `ArenaFlow.cs` and `ArenaPlayRules.cs`:

| Key | Watch | Play |
| --- | --- | --- |
| `Space` | intro: start the round; result: next round (after round 3, the total) | result page: play again |
| `P` | pause and resume | pause and resume (also stops the 3-second countdown) |
| `[` and `]` | slower and faster | slower and faster |
| `R` | back to the first day of the round (on the total page: back to round 1's intro) | start again with a new run, after the countdown |
| `N` | one day forward, while paused | one day forward, while paused |
| `1`, `2`, `3` (also on the keypad) | not used | choose 30 %, 50 % or 70 % for the next decision day |

The watch plays the three rounds one after another: for each, an intro page, the days (the round moves on by itself after the last day), a result page; then the total page. The play shows one round.

## Regenerate scenes and snapshots

The generator rewrites the four scenes (`Training`, `Eval`, `Arena`, `ArenaPlay`). The snapshot commands need a model and must run with graphics: do not add `-nographics`. They write 1600 × 900 PNGs into `unity/Logs/` (ignored by Git).

```bash
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.GymSceneBuilder.BuildAll -quit -logFile "$PWD/unity/Logs/build-scenes.log"
# watch screen: arena-no-model, arena-intro, arena-shift, arena-day167, arena-end, arena-result
"$UNITY" -batchmode -projectPath "$PWD/unity" -executeMethod Gym.Editor.ArenaSnapshot.Render -gymModel "$PWD/results/<run-id>/TradingAgent.onnx" -logFile "$PWD/unity/Logs/arena-snapshot.log"
# add -gymArenaFlow yes to walk all three rounds (arena-intro-rN, arena-result-rN, arena-final); add -gymArenaRound <segment> to pick the round
# play screen: arena-play-two, arena-play-three, arena-play-result
"$UNITY" -batchmode -projectPath "$PWD/unity" -executeMethod Gym.Editor.ArenaSnapshot.RenderPlay -gymModel "$PWD/results/<run-id>/TradingAgent.onnx" -logFile "$PWD/unity/Logs/arena-play-snapshot.log"
```

The screenshots in the README and in [watch-and-play.md](watch-and-play.md) are `arena-day167.png`, `arena-intro.png`, `arena-result.png` and `arena-final.png` of the watch command with `-gymArenaFlow yes` and the model `results/round5/dd-0.5-s4-20261203/TradingAgent.onnx`, copied to `docs/images/`.

`GymSceneBuilder.BuildAll` rewrites all scenes; the Training scene usually comes back with the same content in a different order, which can be reverted with `git checkout`. The Arena and ArenaPlay scenes are not added to the build list (`EditorBuildSettings.asset` keeps its two scenes, `Training` and `Eval`); their agent is saved switched off and without a model, with the evaluation player's inference settings.

## Tests that need a trained model

Of the models under `models/`, the tests read one, `models/round2/ppo_v2-s3-20261020/TradingAgent.onnx`, and only `ModelActionsTests` reads it: it needs no variable and checks the model's action shape. The tests that import or attach a model take it from an environment variable and are reported as ignored without it. No `mlagents-learn` may be running: in the editor ML-Agents connects to a local trainer, and the test fails if it did.

| Variable | Value | Tests that use it |
| --- | --- | --- |
| `GYM_WATCH_MODEL` | full path of an `.onnx` file | EditMode: `WatchSetupTests` (remembering and attaching a model) and `ModelInputsTests` (the model's input size against the evaluation player and the arena) |
| `GYM_ARENA_MODEL` | full path of a dial model's `.onnx`, with its `config-used.yaml` next to it, for example `results/round5/dd-0.5-s4-20261203/TradingAgent.onnx` | PlayMode: the tests of the watch and play scenes (`ArenaSceneTests`, `ArenaPlaySceneTests`, `ArenaRoundsFlowTests`) and `ArenaRealModelTests` |
| `GYM_ARENA_EVAL_LOG` | full path of an evaluation `log.csv` that holds the same model's rows (BTCUSDT, the three validation segments, fee rate 0.001) | PlayMode: the tests that compare the arena's returns and drawdowns with those rows, digit for digit |

```bash
export GYM_WATCH_MODEL="$PWD/results/<run-id>/TradingAgent.onnx"
export GYM_ARENA_MODEL="$PWD/results/<run-id>/TradingAgent.onnx"
export GYM_ARENA_EVAL_LOG="$PWD/evaluations/log.csv"
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -runTests -testPlatform EditMode -testResults "$PWD/unity/Logs/editmode-results.xml" -logFile "$PWD/unity/Logs/editmode.log"
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -runTests -testPlatform PlayMode -testResults "$PWD/unity/Logs/playmode-results.xml" -logFile "$PWD/unity/Logs/playmode.log"
```

The tests import the model as `Assets/Gym/Models/Imported/Watch-<folder>.onnx` (ignored by Git) and keep their record of it in a temporary file.

## After any Unity run

After any Unity run, check `git status`. Unity writes `unity/Assets/ML-Agents/` (ML-Agents timers) and `unity/ProjectSettings/SceneTemplateSettings.json` by itself; Git ignores both. It may also flip the `SENTIS_ANALYTICS_ENABLED` define in `unity/ProjectSettings/ProjectSettings.asset`; see rule 10 in [AGENTS.md](../AGENTS.md).
