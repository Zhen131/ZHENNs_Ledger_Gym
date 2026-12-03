using System;
using System.IO;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Runtime.Agents;
using Gym.Runtime.Configuration;
using Gym.Runtime.Watch;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gym.Editor
{
    /// <summary>
    /// Unity 菜单 Gym &gt; Watch a Model...：选一个训练好的 .onnx，导入工程（和打评估包同一份导入），记住它，
    /// 打开 Watch scene 并进入播放，模型就开始交易。下次直接打开 Watch scene 点播放，看的还是它。
    /// 「选文件」和后面那一段分开：文件对话框在命令行下弹不出来，后一段（<see cref="Watch"/>、<see cref="Remember"/>）
    /// 能被测试和截图工具直接调用。
    /// 选好的模型要和观战用的观测集、动作模式对得上，查法见 <see cref="CheckModel"/>：模型旁有训练时的 config-used.yaml
    /// 就照它记的观测集、动作模式和奖励设置；没有就用 gym-config.json（或 -gymObs、-gymActionMode）。
    /// 对不上时在菜单这一步就报错，不记住、不进播放。
    /// </summary>
    public static class WatchSetup
    {
        public const string MenuPath = "Gym/Watch a Model...";

        /// <summary>导入的模型叫 Watch-&lt;它所在文件夹的名字&gt;.onnx，和打评估包导入的 &lt;run-id&gt;.onnx 分开。</summary>
        public const string ImportedPrefix = "Watch-";

        [MenuItem(MenuPath, true)]
        static bool CanChooseModel() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(MenuPath)]
        public static void ChooseModel()
        {
            WatchModelRecord last = WatchModelMemory.Read();
            string startFolder = last != null && File.Exists(last.source_file) ? Path.GetDirectoryName(last.source_file) : "";
            string modelPath = EditorUtility.OpenFilePanel("Choose a trained model to watch", startFolder, "onnx");
            if (string.IsNullOrEmpty(modelPath)) return;
            Watch(modelPath);
        }

        /// <summary>
        /// 导入 <paramref name="modelPath"/>，核对它和观战用的观测集对得上，记住它，打开 Watch scene，进入播放。
        /// 对不上时报错（日志里一条错误，非命令行时再弹一个对话框），不记住、不进播放。
        /// </summary>
        public static void Watch(string modelPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning($"[Gym] stop Play mode first, then use {MenuPath} again");
                return;
            }
            modelPath = Path.GetFullPath(modelPath);
            string asset = Import(modelPath);
            GymSettings watched = GymConfigLoader.LoadForRuntime();
            string problem = CheckModel(asset, modelPath, null, null, null, watched, out _);
            if (problem != null)
            {
                Debug.LogError("[Gym] " + problem);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("This model does not fit the observation set", problem, "OK");
                return;
            }
            Record(asset, modelPath);
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(GymSceneBuilder.WatchScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// 把 <paramref name="modelPath"/> 导入成 Models/Imported/Watch-&lt;文件夹名&gt;.onnx，写进
        /// <see cref="WatchModelMemory"/> 的记录；返回导入后的 asset 路径。文件不在或不是能用的模型时抛异常。
        /// </summary>
        public static string Remember(string modelPath)
        {
            modelPath = Path.GetFullPath(modelPath);
            string asset = Import(modelPath);
            Record(asset, modelPath);
            return asset;
        }

        /// <summary>把 <paramref name="modelPath"/> 导入成 Models/Imported/Watch-&lt;文件夹名&gt;.onnx，返回 asset 路径；不记住。</summary>
        static string Import(string modelPath)
        {
            if (!File.Exists(modelPath)) throw new FileNotFoundException($"model not found: {modelPath}");
            string name = ImportedName(modelPath);
            BuildScript.ImportModel(modelPath, name);
            return $"{BuildScript.ImportedModelsFolder}/{name}.onnx";
        }

        static void Record(string asset, string modelPath)
        {
            WatchModelMemory.Write(new WatchModelRecord { model_asset = asset, source_file = modelPath });
            Debug.Log($"[Gym] imported {modelPath} as {asset} for the Watch scene; remembered in {WatchModelMemory.Location}");
        }

        /// <summary>
        /// 导入过的模型 <paramref name="modelAsset"/> 和观测集 <paramref name="set"/> 对得上时返回 null，对不上时返回写明
        /// 两个数的报错（和评估包用同一个比较）。
        /// 它不知道模型旁边记没记观测集，所以个数对得上时，第四轮的 long-dd、long-chain 仍一律报错。
        /// 为什么：43 个数的模型分不出是 long-ta 还是 long-dd，宁可不挂也不悄悄挂错（W26 91B 第 1 节）。
        /// </summary>
        public static string FitProblem(string modelAsset, ObservationSet set) =>
            ObservationFitProblem(ModelInputs.VectorObservationSizeAt(modelAsset), null, set, set, out _);

        /// <summary>
        /// 这个函数判模型的输入和观战要用的观测集对不对得上，对得上返回 null 并在 <paramref name="use"/> 交出要用的那一档。
        /// 模型旁记了观测集（<paramref name="recorded"/>）：就用它，核个数；Agent 已经要了另一档（<paramref name="forced"/>）就拒。
        /// 没记：用 <paramref name="forced"/>，再没有用配置的 <paramref name="configured"/>；long-dd、long-chain 照旧拒。
        /// 举例：模型 43 个数、记了 long-dd、没强制 → 答 null，用 long-dd。
        /// 举例：模型 43 个数、没记、配置是 long-dd → 拒，叫人把训练时的 config-used.yaml 放到模型旁边。
        /// 规矩和评估包的 EvalRunner.CheckModelInput 同一个意思（W28 66B 第 2.1 节第 3 条）。
        /// </summary>
        public static string ObservationFitProblem(int modelInputSize, ObservationSet? recorded, ObservationSet? forced,
            ObservationSet configured, out ObservationSet use)
        {
            if (recorded.HasValue)
            {
                use = recorded.Value;
                if (forced.HasValue && forced.Value != recorded.Value)
                    return $"the model was trained with the observation set {recorded.Value.Name()} ({BuildScript.ConfigUsedFile} next to it), " +
                           $"but this watch wants {forced.Value.Name()}";
                string recordedProblem = ObservationSets.ModelInputProblem(modelInputSize, recorded.Value);
                return recordedProblem == null ? null
                    : $"{recordedProblem}. The {BuildScript.ConfigUsedFile} next to the model says {recorded.Value.Name()}; choose the model it belongs to";
            }
            use = forced ?? configured;
            string problem = ObservationSets.ModelInputProblem(modelInputSize, use);
            if (problem != null)
                return $"{problem}. The Watch scene uses the observationSet of gym-config.json (or -gymObs); change it, or choose another model with {MenuPath}";
            if (use == ObservationSet.LongDd || use == ObservationSet.LongChain)
                return $"the Watch scene cannot use the observation set {use.Name()} yet: it only reads the .onnx file, which does not say " +
                       $"which observation set the model was trained with ({ObservationSet.LongTa.Name()} and {ObservationSet.LongDd.Name()} " +
                       $"both take 43 numbers). Put the {BuildScript.ConfigUsedFile} from training next to the model and choose it again " +
                       $"with {MenuPath}, or evaluate the model with the evaluation player";
            return null;
        }

        /// <summary>
        /// 这个函数把挂模型之前要查的都查一遍，菜单和 <see cref="WatchModelAttacher"/> 都用它，查法一样。
        /// <paramref name="modelFile"/> 是当初选的 .onnx（为 null 时当作没有训练设置，原因写在 <paramref name="noFileReason"/>）。
        /// 顺序：文件还在不在；读旁边的 config-used.yaml；观测集；动作模式；旋钮的根数和带宽；动作形状。
        /// 全过返回 null，并在 <paramref name="fit"/> 交出要用的观测集、动作模式和训练设置；任何一样不过就返回英文报错。
        /// 为什么根数、带宽和配置不同就拒：评估用的是配置里的值，观战要和评估一致（W28 66B 第 2.1 节第 3 条）。
        /// </summary>
        public static string CheckModel(string modelAsset, string modelFile, string noFileReason, ObservationSet? forcedSet,
            ActionMode? forcedMode, GymSettings settings, out WatchModelFit fit)
        {
            fit = null;
            if (modelFile != null && !File.Exists(modelFile))
                return $"the model file {modelFile} chosen for watching is not there any more; choose it again with {MenuPath}";
            ModelTrainingConfig config;
            try
            {
                config = modelFile != null ? ModelTrainingConfig.Read(modelFile) : null;
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is IOException || e is InvalidOperationException)
            {
                return $"could not read the training settings of {modelFile}: {e.Message}";
            }

            string problem = ObservationFitProblem(ModelInputs.VectorObservationSizeAt(modelAsset), config?.ObservationSet, forcedSet,
                settings.ObservationSet, out ObservationSet set);
            if (problem != null) return problem;

            ActionMode mode = forcedMode ?? settings.ActionMode;
            if (config?.ActionMode != null)
            {
                if (forcedMode.HasValue && forcedMode.Value != config.ActionMode.Value)
                    return $"the model was trained with the action mode {config.ActionMode.Value.Name()} ({config.ConfigPath}), " +
                           $"but this watch wants {forcedMode.Value.Name()}";
                mode = config.ActionMode.Value;
            }
            if (config?.DecisionHours != null && config.DecisionHours.Value != settings.DecisionHours)
                return $"the model was trained with {TradingAgent.DecisionHoursKey} {Text(config.DecisionHours.Value)} ({config.ConfigPath}), " +
                       $"but gym-config.json says {settings.DecisionHours}; the evaluation uses the config's value, so the watch does too";
            if (config?.RebalanceBand != null && config.RebalanceBand.Value != settings.RebalanceBand)
                return $"the model was trained with {TradingAgent.RebalanceBandKey} {Text(config.RebalanceBand.Value)} ({config.ConfigPath}), " +
                       $"but gym-config.json says {Text(settings.RebalanceBand)}; the evaluation uses the config's value, so the watch does too";

            int levels = mode == ActionMode.Dial ? settings.DialLevels.Count : 0;
            string actions = ActionShape.ModelActionProblem(ModelActions.ActionShapeAt(modelAsset), mode, levels);
            if (actions != null)
                return $"{actions}. The Watch scene uses the actionMode of gym-config.json (or -gymActionMode); change it, or choose another model with {MenuPath}";

            fit = new WatchModelFit(set, config?.ObservationSet != null, mode, config?.ActionMode != null,
                config?.Reward ?? ModelTrainingSettings.Unknown(noFileReason ?? "no model file was given"));
            return null;
        }

        /// <summary>这个函数把数写成能原样读回的文字，报错里用。</summary>
        static string Text(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// 观测集之外再核对动作形状：模型读出来的动作形状（<see cref="ModelActions"/>）和动作模式 <paramref name="mode"/>
        /// （旋钮模式有 <paramref name="levelCount"/> 档）要的形状比，和评估包用同一个比较（<see cref="ActionShape.ModelActionProblem"/>）。
        /// 先查观测集，对得上再查动作形状；都对得上返回 null。两个参数的那个重载不变，只查观测集。
        /// </summary>
        public static string FitProblem(string modelAsset, ObservationSet set, ActionMode mode, int levelCount)
        {
            string problem = FitProblem(modelAsset, set);
            if (problem != null) return problem;
            string actions = ActionShape.ModelActionProblem(ModelActions.ActionShapeAt(modelAsset), mode, levelCount);
            return actions == null ? null
                : $"{actions}. The Watch scene uses the actionMode of gym-config.json (or -gymActionMode); change it, or choose another model with {MenuPath}";
        }

        /// <summary>Watch- 加上模型所在文件夹的名字（训练的输出是 results/&lt;run-id&gt;/TradingAgent.onnx）。</summary>
        public static string ImportedName(string modelPath)
        {
            string folder = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(modelPath)));
            bool usable = !string.IsNullOrEmpty(folder) && folder.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
            return ImportedPrefix + (usable ? folder : "model");
        }
    }
}
