using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Gym.Core.Env;
using Gym.Runtime.Agents;
using Gym.Runtime.Configuration;
using Gym.Runtime.Evaluation;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Gym.Editor
{
    /// <summary>
    /// 打训练用的 player（只含 Training scene，Mono，不是 development 版）：
    ///
    ///   Unity -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.BuildScript.BuildMacTraining -quit -logFile "$PWD/unity/Logs/build-mac.log"
    ///   Unity -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.BuildScript.BuildWindowsTraining -quit -logFile "$PWD/unity/Logs/build-win.log"
    ///
    /// 打包失败时，batch mode 下的 editor 以退出码 1 退出。打完后在包里的 StreamingAssets/Gym/ 写一份 build-info.json
    /// （打包时间、Unity 版本、包里那份 gym-config.json 的 SHA-256），Mac 的 .app 写完后重新签名；成批训练脚本把它复制进
    /// results/&lt;run-id&gt;/。
    ///
    /// 打评估用的 player，把训练好的模型打进包里：
    ///
    ///   Unity -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.BuildScript.BuildMacEval
    ///         -gymModel "$PWD/results/&lt;run-id&gt;/TradingAgent.onnx" -quit -logFile "$PWD/unity/Logs/build-eval.log"
    ///
    /// BuildWindowsEval 对 Windows x64 做同样的事（Builds/win-eval/GymEval.exe）。
    /// </summary>
    public static class BuildScript
    {
        public const string TrainingScenePath = GymSceneBuilder.TrainingScenePath;
        public const string MacOutput = "Builds/mac/Gym.app";
        public const string WindowsOutput = "Builds/win/Gym.exe";
        public const string MacEvalOutput = "Builds/mac/GymEval.app";
        // 单独一个文件夹：Windows 的 player 会和放在它旁边的其他东西共用 UnityPlayer.dll 和
        // MonoBleedingEdge\，而 Gym.exe 训练时这些文件是锁住的。
        public const string WindowsEvalOutput = "Builds/win-eval/GymEval.exe";
        public const string ImportedModelsFolder = "Assets/Gym/Models/Imported";
        public const string ModelArg = "-gymModel";
        public const string RunIdArg = "-gymRunId";
        /// <summary>模型训练时用的观测集名字（例如 long-dd）；不给时读模型旁边的 config-used.yaml。写进 build-info.json。</summary>
        public const string ModelObservationSetArg = "-gymModelObs";
        /// <summary>成批训练脚本复制进 results/&lt;run-id&gt;/ 的那份训练配置。</summary>
        public const string ConfigUsedFile = "config-used.yaml";
        public const int WindowWidth = 640;
        public const int WindowHeight = 360;

        [MenuItem("Gym/Build/Mac Training Player")]
        public static void BuildMacTraining() => Build(BuildTarget.StandaloneOSX, MacOutput);

        [MenuItem("Gym/Build/Windows Training Player")]
        public static void BuildWindowsTraining() => Build(BuildTarget.StandaloneWindows64, WindowsOutput);

        /// <summary>
        /// 把 -gymModel 给的 ONNX 复制成 Assets/Gym/Models/Imported/&lt;run-id&gt;.onnx，
        /// 在同一个文件夹里复制一份 Eval scene，把模型挂到 Agent 上（Inference Only、确定性、CPU/Burst），
        /// 用这份副本打包出 Builds/mac/GymEval.app，再把 run id、模型的 SHA-256、模型的向量观测输入维数和动作形状（都用推理引擎从模型里读，
        /// 见 <see cref="ModelInputs"/>、<see cref="ModelActions"/>）写进包里的 StreamingAssets/Gym/build-info.json
        /// （continuous_actions、discrete_branches、action_shape_recorded = true）；评估包开工时拿维数和当前观测集的大小比、
        /// 拿动作形状和当前动作模式要的形状比。
        /// run id 取 -gymRunId；没给时取 ONNX 上一级文件夹的名字（results/&lt;run-id&gt;/）。
        /// </summary>
        [MenuItem("Gym/Build/Mac Evaluation Player (needs -gymModel)")]
        public static void BuildMacEval() => BuildEval(BuildTarget.StandaloneOSX, MacEvalOutput);

        /// <summary>和 <see cref="BuildMacEval"/> 一样，只是针对 Windows x64：Builds/win-eval/GymEval.exe。</summary>
        [MenuItem("Gym/Build/Windows Evaluation Player (needs -gymModel)")]
        public static void BuildWindowsEval() => BuildEval(BuildTarget.StandaloneWindows64, WindowsEvalOutput);

        static void BuildEval(BuildTarget target, string output)
        {
            try
            {
                RequireModule(target);
                string[] args = Environment.GetCommandLineArgs();
                (string modelPath, string runId) = ReadModelArguments(args);
                string modelSet = ReadModelObservationSet(args, modelPath, out string modelSetSource); // 名字不对就打包失败
                string sha = Sha256(modelPath);
                ModelAsset model = ImportModel(modelPath, runId);
                int inputSize = ModelInputs.VectorObservationSize(model); // 读不出来就打包失败
                ActionShape actions = ModelActions.ActionShapeOf(model); // 两个形状输出都没有就打包失败
                if (modelSet != null && ObservationSets.TryParse(modelSet, out ObservationSet parsed) && parsed.Size() != inputSize)
                    throw new InvalidOperationException($"the model takes {inputSize} observations, but {modelSetSource} says it was " +
                                                        $"trained with {modelSet}, which has {parsed.Size()}");
                string scenePath = MakeEvalScene(runId, model);
                BuildSummary summary = BuildPlayer(target, output, scenePath);
                string infoPath = WriteBuildInfo(target, output, runId, sha, modelPath, inputSize, actions, modelSet);
                if (target == BuildTarget.StandaloneOSX) ResignMacApp(output);
                Debug.Log($"[Gym] eval build: run id {runId}, model sha256 {sha}, {inputSize} observation inputs, " +
                          $"observation set {modelSet ?? "not recorded"} ({modelSetSource}), actions {actions}, " +
                          $"{summary.totalSize / 1048576.0:F1} MB -> {output}; wrote {infoPath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Gym] eval build failed: {e.Message}\n{e}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        /// <summary>-gymModel 文件的完整路径和 run id（-gymRunId，或者模型所在文件夹的名字）；任何一个用不了就抛异常。</summary>
        static (string modelPath, string runId) ReadModelArguments(string[] args)
        {
            string modelPath = CommandLineArgs.ValueOf(args, ModelArg)
                ?? throw new ArgumentException($"{ModelArg} <path to .onnx> is required");
            modelPath = Path.GetFullPath(modelPath);
            if (!File.Exists(modelPath)) throw new FileNotFoundException($"model not found: {modelPath}");
            string runId = CommandLineArgs.ValueOf(args, RunIdArg) ?? Path.GetFileName(Path.GetDirectoryName(modelPath));
            if (string.IsNullOrEmpty(runId) || runId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException($"cannot use '{runId}' as a run id; pass {RunIdArg}");
            return (modelPath, runId);
        }

        /// <summary>
        /// 这个函数回答模型训练时用的观测集名字。先看 -gymModelObs。
        /// 没给时读模型所在文件夹（或上一级）的 config-used.yaml 里的 obs_set。
        /// 两处都没有时返回 null（build-info.json 里留空，不猜）。<paramref name="source"/> 写明从哪拿的。
        /// 这三种情况抛异常，打包失败：-gymModelObs 的名字不对，obs_set 不是 0～4，两处说法不一样。
        /// </summary>
        public static string ReadModelObservationSet(string[] args, string modelPath, out string source)
        {
            string given = CommandLineArgs.ValueOf(args, ModelObservationSetArg);
            ObservationSet? fromArg = null;
            if (given != null)
            {
                if (!ObservationSets.TryParse(given, out ObservationSet set))
                    throw new ArgumentException($"{ModelObservationSetArg} {given} is not an observation set; use {ObservationSets.NamesText}");
                fromArg = set;
            }
            string configPath = FindConfigUsed(modelPath);
            ObservationSet? fromConfig = null;
            if (configPath != null)
            {
                string value = ObsSetValueIn(File.ReadAllText(configPath));
                if (value != null)
                {
                    if (!double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                            out double number) || !ObservationSets.TryFromParameter(number, out ObservationSet set))
                        throw new FormatException($"{configPath}: obs_set '{value}' is not {ObservationSets.ParameterValuesText}");
                    fromConfig = set;
                }
            }
            if (fromArg.HasValue && fromConfig.HasValue && fromArg.Value != fromConfig.Value)
                throw new ArgumentException($"{ModelObservationSetArg} {fromArg.Value.Name()} disagrees with {configPath} " +
                                            $"(obs_set {(int)fromConfig.Value}, {fromConfig.Value.Name()})");
            if (fromArg.HasValue)
            {
                source = ModelObservationSetArg;
                return fromArg.Value.Name();
            }
            if (fromConfig.HasValue)
            {
                source = configPath;
                return fromConfig.Value.Name();
            }
            source = configPath == null
                ? $"no {ModelObservationSetArg} and no {ConfigUsedFile} next to the model"
                : $"{configPath} has no obs_set";
            return null;
        }

        /// <summary>模型所在文件夹或上一级里的 config-used.yaml（results/&lt;run-id&gt;/ 下）；都没有时返回 null。打评估包和观战都用它。</summary>
        public static string FindConfigUsed(string modelPath)
        {
            string folder = Path.GetDirectoryName(modelPath);
            for (int up = 0; up < 2 && !string.IsNullOrEmpty(folder); up++)
            {
                string candidate = Path.Combine(folder, ConfigUsedFile);
                if (File.Exists(candidate)) return candidate;
                folder = Path.GetDirectoryName(folder);
            }
            return null;
        }

        /// <summary>
        /// 这个函数在训练配置的文字里找 environment_parameters 下面 obs_set 的值（原文，例如 "3"）；没有时返回 null。
        /// 只认 environment_parameters 这一节里缩进的那一行，不碰别处同名的键。
        /// </summary>
        public static string ObsSetValueIn(string yamlText) => EnvironmentParameterIn(yamlText, TradingAgent.ObservationSetKey);

        /// <summary>
        /// 这个函数在训练配置的文字里找 environment_parameters 下面某个键的值（原文）；没有时返回 null。
        /// 只认这一节里缩进的、没被 # 注释掉的那一行，不碰别处同名的键；同一个键写了两次时取第一次。
        /// 举例：键 drawdown_penalty，节里写着「  drawdown_penalty: 0.5  # 第四轮」→ 答 "0.5"。
        /// 读 config-used.yaml 只有这一份写法，观战读训练设置也用它（W28 66B 第 2.1 节第 1 条）。
        /// </summary>
        public static string EnvironmentParameterIn(string yamlText, string key) => SectionValueIn(yamlText, EnvironmentSection, key);

        /// <summary>训练配置里放环境参数的那一节的名字。</summary>
        public const string EnvironmentSection = "environment_parameters";

        /// <summary>训练配置里放训练器设置（例如 max_steps）的那一节的名字。</summary>
        public const string BehaviorsSection = "behaviors";

        /// <summary>
        /// 这个函数在训练配置的文字里找某一节（顶格写的那一行）下面某个键的值（原文）；没有时返回 null。
        /// 只认这一节里缩进的、没被 # 注释掉的行，不碰别的节里同名的键；同一个键写了两次时取第一次。
        /// 举例：节 behaviors、键 max_steps，节里写着「    max_steps: 500000」→ 答 "500000"。
        /// 读 config-used.yaml 只有这一份写法（W28 66B 第 2.1 节第 1 条；68B 开场要训练步数）。
        /// </summary>
        public static string SectionValueIn(string yamlText, string section, string key)
        {
            string prefix = key + ":";
            string header = section + ":";
            bool inEnvironment = false;
            foreach (string rawLine in (yamlText ?? "").Split('\n'))
            {
                string line = rawLine.TrimEnd('\r');
                string code = line.Split('#')[0];
                if (code.Trim().Length == 0) continue;
                bool indented = code.StartsWith(" ") || code.StartsWith("\t");
                if (!indented)
                {
                    inEnvironment = code.TrimEnd() == header;
                    continue;
                }
                if (!inEnvironment) continue;
                string trimmed = code.Trim();
                if (!trimmed.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string value = trimmed.Substring(prefix.Length).Trim();
                return value.Length > 0 ? value : null;
            }
            return null;
        }

        /// <summary>把 ONNX 复制成 Imported/&lt;run-id&gt;.onnx 并导入。打评估包和观战选模型都走这里。</summary>
        public static ModelAsset ImportModel(string modelPath, string runId)
        {
            AssetFolders.Ensure(ImportedModelsFolder);
            string modelAssetPath = $"{ImportedModelsFolder}/{runId}.onnx";
            File.Copy(modelPath, modelAssetPath, true);
            AssetDatabase.ImportAsset(modelAssetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<ModelAsset>(modelAssetPath)
                ?? throw new InvalidOperationException($"{modelAssetPath} did not import as a ModelAsset");
        }

        /// <summary>Eval scene 的一份副本 Imported/Eval-&lt;run-id&gt;.unity，里面的 Agent 运行这个模型（Inference Only、确定性、CPU/Burst）。</summary>
        static string MakeEvalScene(string runId, ModelAsset model)
        {
            string scenePath = $"{ImportedModelsFolder}/Eval-{runId}.unity";
            AssetDatabase.DeleteAsset(scenePath);
            if (!AssetDatabase.CopyAsset(GymSceneBuilder.EvalScenePath, scenePath))
                throw new InvalidOperationException($"could not copy {GymSceneBuilder.EvalScenePath} to {scenePath}");
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            TradingAgent[] agents = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TradingAgent>(true)).ToArray();
            if (agents.Length != 1) throw new InvalidOperationException($"{scenePath} has {agents.Length} agents, expected 1");
            var behavior = agents[0].GetComponent<BehaviorParameters>();
            behavior.Model = model;
            UseEvaluationInference(behavior);
            PrefabUtility.RecordPrefabInstancePropertyModifications(behavior);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException($"could not save {scenePath}");
            return scenePath;
        }

        /// <summary>评估包的推理设置：Inference Only、确定性、CPU/Burst。Watch scene 也用这一份，两边一样。</summary>
        public static void UseEvaluationInference(BehaviorParameters behavior)
        {
            behavior.BehaviorType = BehaviorType.InferenceOnly;
            behavior.DeterministicInference = true;
            behavior.InferenceDevice = InferenceDevice.Burst;
        }

        /// <summary>把 run id、模型的 SHA-256、输入维数和动作形状写进包里的 StreamingAssets/Gym/build-info.json；返回这个文件的路径。</summary>
        static string WriteBuildInfo(BuildTarget target, string output, string runId, string sha, string modelPath, int inputSize,
            ActionShape actions, string observationSet)
        {
            var info = new EvalBuildInfo
            {
                run_id = runId,
                model_sha256 = sha,
                model_file = modelPath,
                built_at_utc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
                unity_version = Application.unityVersion,
                vector_observation_size = inputSize,
                continuous_actions = actions.Continuous,
                discrete_branches = actions.Branches.ToArray(),
                action_shape_recorded = true,
                observation_set = observationSet ?? "",
            };
            string infoPath = Path.Combine(StreamingGymFolder(target, output), EvalRunner.BuildInfoFile);
            File.WriteAllText(infoPath, JsonUtility.ToJson(info, true));
            return infoPath;
        }

        /// <summary>
        /// build-info.json 是在 Unity 签名之后才写进 .app 的，这会破坏签名：在本机还能运行，
        /// 但复制到另一台 Mac 上就会被拒绝。所以再用 ad hoc 方式签一次。
        /// </summary>
        static void ResignMacApp(string app)
        {
            if (Application.platform != RuntimePlatform.OSXEditor)
            {
                Debug.LogWarning($"[Gym] {app} was not re-signed (codesign needs macOS); run: codesign --force --deep -s - {app}");
                return;
            }
            foreach (string[] arguments in new[]
                     {
                         new[] { "--force", "--deep", "--sign", "-", app },
                         new[] { "--verify", "--deep", "--strict", app },
                     })
            {
                var start = new System.Diagnostics.ProcessStartInfo("/usr/bin/codesign",
                    string.Join(" ", arguments.Select(a => "\"" + a.Replace("\"", "\\\"") + "\"")))
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                using (var process = System.Diagnostics.Process.Start(start))
                {
                    string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    if (process.ExitCode != 0)
                        throw new InvalidOperationException($"codesign {string.Join(" ", arguments)} failed ({process.ExitCode}): {output}");
                }
            }
            Debug.Log($"[Gym] re-signed {app} (ad hoc) and verified the signature");
        }

        /// <summary>训练包里 StreamingAssets/Gym/build-info.json 的内容。评估包那份是 <see cref="EvalBuildInfo"/>，多了模型的信息。</summary>
        [Serializable]
        public class TrainingBuildInfo
        {
            public string built_at_utc;
            public string unity_version;
            /// <summary>打进包里的那份 gym-config.json 的 SHA-256；训练玩家开工时在日志里也写一遍它实际读的那份。</summary>
            public string gym_config_sha256;
        }

        /// <summary>把打包时间、Unity 版本和包里 gym-config.json 的 SHA-256 写进训练包的 StreamingAssets/Gym/build-info.json；返回这个文件的路径。</summary>
        static string WriteTrainingBuildInfo(BuildTarget target, string output)
        {
            string folder = StreamingGymFolder(target, output);
            var info = new TrainingBuildInfo
            {
                built_at_utc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
                unity_version = Application.unityVersion,
                gym_config_sha256 = Sha256(Path.Combine(folder, "gym-config.json")), // 包里没有这个文件就打包失败
            };
            string infoPath = Path.Combine(folder, EvalRunner.BuildInfoFile);
            File.WriteAllText(infoPath, JsonUtility.ToJson(info, true));
            return infoPath;
        }

        /// <summary>打出来的 player 把 StreamingAssets/Gym 放在哪里。</summary>
        static string StreamingGymFolder(BuildTarget target, string output) =>
            target == BuildTarget.StandaloneOSX
                ? Path.Combine(output, "Contents", "Resources", "Data", "StreamingAssets", "Gym")
                : Path.Combine(Path.GetDirectoryName(output) ?? "", Path.GetFileNameWithoutExtension(output) + "_Data", "StreamingAssets", "Gym");

        static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>每个训练 player 都依赖的 Player 设置。会存进 ProjectSettings.asset。</summary>
        public static void ApplyPlayerSettings()
        {
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = WindowWidth;
            PlayerSettings.defaultScreenHeight = WindowHeight;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        }

        static void Build(BuildTarget target, string output)
        {
            try
            {
                BuildPlayer(target, output, TrainingScenePath);
                string infoPath = WriteTrainingBuildInfo(target, output);
                if (target == BuildTarget.StandaloneOSX) ResignMacApp(output); // 和评估包一样：写进 .app 的文件会破坏签名
                Debug.Log($"[Gym] training build: wrote {infoPath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Gym] build failed for {target}: {e.Message}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        /// <summary>为一个目标平台打包一个 scene；缺模块或打包失败时抛异常。</summary>
        static BuildSummary BuildPlayer(BuildTarget target, string output, string scenePath)
        {
            RequireModule(target);

            ApplyPlayerSettings();
#if UNITY_EDITOR_OSX
            if (target == BuildTarget.StandaloneOSX)
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.ARM64;
#endif
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                locationPathName = output,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[Gym] build {summary.result}: {target} -> {output} ({scenePath}), " +
                      $"{summary.totalSize / 1048576.0:F1} MB, {summary.totalTime.TotalSeconds:F0} s, " +
                      $"{summary.totalErrors} errors, {summary.totalWarnings} warnings");
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build {summary.result} with {summary.totalErrors} errors; see the log above.");
            return summary;
        }

        static void RequireModule(BuildTarget target)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new InvalidOperationException(
                    $"Build support for {target} is not installed in Unity {Application.unityVersion}. " +
                    $"Add the module \"{ModuleName(target)}\" in Unity Hub (Installs → {Application.unityVersion} → Add modules) and run again.");
        }

        static string ModuleName(BuildTarget target) =>
            target == BuildTarget.StandaloneWindows64 ? "Windows Build Support (Mono)" :
            target == BuildTarget.StandaloneOSX ? "Mac Build Support (Mono)" : target.ToString();
    }
}
