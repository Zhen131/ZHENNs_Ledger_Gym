using System;
using System.IO;
using Gym.Core.Env;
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
    /// 选好的模型要和观战用的观测集（gym-config.json 的 observationSet，或启动 editor 时的 -gymObs）对得上：
    /// 模型的输入维数不等于这一档的大小时，在菜单这一步就报错，不记住、不进播放。动作形状同样要和观战用的动作模式
    /// （gym-config.json 的 actionMode，或 -gymActionMode）对得上。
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
            string problem = FitProblem(asset, watched.ObservationSet, watched.ActionMode, watched.DialLevels.Count);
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

        /// <summary>观战的 Agent 用的观测集：和别处一样按 -gymObs、配置的 observationSet、base 的顺序（editor 里没有训练器）。</summary>
        public static ObservationSet WatchedObservationSet() => GymConfigLoader.LoadForRuntime().ObservationSet;

        /// <summary>
        /// 导入过的模型 <paramref name="modelAsset"/> 和观测集 <paramref name="set"/> 对得上时返回 null，对不上时返回写明
        /// 两个数的报错（和评估包用同一个比较）。
        /// 个数对得上时，第四轮的 long-dd、long-chain 仍一律报错。
        /// 观战只读 ONNX，没有 build-info.json 记的观测集名字。
        /// 它分不出 43 个数的模型是 long-ta 还是 long-dd，宁可不挂也不悄悄挂错（W26 91B 第 1 节）。
        /// </summary>
        public static string FitProblem(string modelAsset, ObservationSet set)
        {
            string problem = ObservationSets.ModelInputProblem(ModelInputs.VectorObservationSizeAt(modelAsset), set);
            if (problem != null)
                return $"{problem}. The Watch scene uses the observationSet of gym-config.json (or -gymObs); change it, or choose another model with {MenuPath}";
            if (set == ObservationSet.LongDd || set == ObservationSet.LongChain)
                return $"the Watch scene cannot use the observation set {set.Name()} yet: it only reads the .onnx file, which does not say " +
                       $"which observation set the model was trained with ({ObservationSet.LongTa.Name()} and {ObservationSet.LongDd.Name()} " +
                       "both take 43 numbers). Evaluate the model with the evaluation player instead, or watch with another observation set";
            return null;
        }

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
