# Development

Maintenance commands that change or check the Unity project itself. Close the Unity editor first and run from the repository root, with `UNITY` set as in the README's [quick start](../README.md#quick-start-mac). The rules for changing the code are in [AGENTS.md](../AGENTS.md).

## Regenerate scenes and snapshots

```bash
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.GymSceneBuilder.BuildAll -quit -logFile "$PWD/unity/Logs/build-scenes.log"
"$UNITY" -batchmode -projectPath "$PWD/unity" -executeMethod Gym.Editor.ArenaSnapshot.Render -gymModel "$PWD/results/<run-id>/TradingAgent.onnx" -logFile "$PWD/unity/Logs/arena-snapshot.log"
"$UNITY" -batchmode -projectPath "$PWD/unity" -executeMethod Gym.Editor.ArenaSnapshot.RenderPlay -gymModel "$PWD/results/<run-id>/TradingAgent.onnx" -logFile "$PWD/unity/Logs/arena-play-snapshot.log"
```

`GymSceneBuilder.BuildAll` rewrites all scenes, the Arena and ArenaPlay scenes included; the Training scene usually comes back with the same content in a different order, which can be reverted with `git checkout`. The Arena and ArenaPlay scenes are not added to the build list (`EditorBuildSettings.asset` keeps its two scenes); their agent is saved switched off and without a model, with the evaluation player's inference settings.

## Tests that need a trained model

The repository keeps one model, round two's final `models/round2/ppo_v2-s3-20261020/TradingAgent.onnx`, which only `ModelActionsTests` reads (below); the tests that import or watch a model take it from a variable, so four tests are reported as ignored unless `GYM_WATCH_MODEL` gives the full path of an `.onnx` file: `WatchSetupTests.RememberingATrainedModel_…` and `ModelInputsTests.AnImportedModel_…` (EditMode; the second reads the model's input size, 35 for every round-one model, and checks that the evaluation player and the Watch scene accept it for its own observation set only) and the two `WatchModelTests` (PlayMode), which watch the model over the whole validation segment twice and check that both runs take the same steps bit for bit. With `GYM_WATCH_EVAL_LOG` set to the `log.csv` that the evaluation player wrote for the same model (validation segment, fee rate 0.001), the PlayMode test also checks that the watch gives that row (all columns but the time and the run id) and the final equity in the run's details file; since batch 24 the agent rows' notes end with the action mode, so only a log written by an evaluation build from batch 24 on matches (an older one differs in `notes` only). `ModelActionsTests` (EditMode) needs no variable: it reads the action shape of the tracked `models/round2/ppo_v2-s3-20261020/TradingAgent.onnx`. No `mlagents-learn` may be running: in the editor ML-Agents connects to a local trainer, and the test fails if it did.

```bash
export GYM_WATCH_MODEL="$PWD/results/<run-id>/TradingAgent.onnx"
export GYM_WATCH_EVAL_LOG="$PWD/evaluations/smoke/log.csv"   # optional
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -runTests -testPlatform EditMode -testResults "$PWD/unity/Logs/editmode-results.xml" -logFile "$PWD/unity/Logs/editmode.log"
"$UNITY" -batchmode -nographics -projectPath "$PWD/unity" -runTests -testPlatform PlayMode -testResults "$PWD/unity/Logs/playmode-results.xml" -logFile "$PWD/unity/Logs/playmode.log"
```

The tests import the model as `Assets/Gym/Models/Imported/Watch-<folder>.onnx` (ignored by Git) and keep their record of it in a temporary file.

## After any Unity run

After any Unity run, check `git status`. Unity writes `unity/Assets/ML-Agents/` (ML-Agents timers) and `unity/ProjectSettings/SceneTemplateSettings.json` by itself; Git ignores both. It may also flip the `SENTIS_ANALYTICS_ENABLED` define in `unity/ProjectSettings/ProjectSettings.asset`; see rule 10 in [AGENTS.md](../AGENTS.md).
