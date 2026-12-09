// 这个文件是新观战的菜单：选一个第三到五轮的模型进入新画面，或者进入试玩。
// 它还管选看哪一个回合（观战和试玩共用）。
// 它不管画面和数（ArenaController、观战底座）；查模型、导入、记住、挂模型用 WatchSetup、WatchModelAttacher 那一套。
// 一条决定：选的回合只记在这一次打开的 Unity 里（关了 Unity 回到 2022 熊市），不写进任何文件。
// 2026-12-03 执行时定（W28 67C 裁决账；67B「做什么」第 1 条说怎么换回合由执行者定）。
// 它还管 English Only 那一项：打勾只显示英文，去勾中英同时显示。
// 语言存在哪里见 ArenaLanguage。
// 2026-12-09 产品负责人定：答辩老师不懂中文，默认打勾。

using System;
using System.IO;
using Gym.Core.Arena;
using Gym.Runtime.Arena;
using Gym.Runtime.Configuration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Gym.Editor
{
    /// <summary>
    /// 这个类是 Unity 菜单 Gym &gt; Arena 下的几项：选模型并进入新观战；选第 1、2、3 回合。
    /// editor 一加载就把挂模型的办法和选好的回合交给 <see cref="ArenaController"/>。
    /// </summary>
    [InitializeOnLoad]
    public static class ArenaSetup
    {
        const string RoundKey = "Gym.Arena.Round";
        const string RoundMenu = "Gym/Arena/Round ";
        const string EnglishMenu = "Gym/Arena/English Only";

        static ArenaSetup()
        {
            ArenaController.ModelSource = new WatchModelAttacher();
            string chosen = SessionState.GetString(RoundKey, "");
            ArenaController.RoundChoice = chosen.Length > 0 ? chosen : null;
        }

        [MenuItem(ArenaController.MenuPath, true)]
        static bool CanChooseModel() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(ArenaController.MenuPath, false, 0)]
        static void ChooseModel()
        {
            WatchModelRecord last = WatchModelMemory.Read();
            string startFolder = last != null && File.Exists(last.source_file) ? Path.GetDirectoryName(last.source_file) : "";
            string modelPath = EditorUtility.OpenFilePanel("Choose a round 3-5 model to watch", startFolder, "onnx");
            if (string.IsNullOrEmpty(modelPath)) return;
            Watch(modelPath);
        }

        [MenuItem(ArenaPlayRules.MenuPath, true)]
        static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary>
        /// 这个函数打开试玩场景并进入播放。
        /// 记住了模型就三方比（智能体先走完这一回合），没有就只有人和对手。
        /// 回合用下面 Round 1/2/3 选的那一个。
        /// </summary>
        [MenuItem(ArenaPlayRules.MenuPath, false, 1)]
        public static void Play()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(GymSceneBuilder.ArenaPlayScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem(RoundMenu + "1 · Bear", false, 20)]
        static void ChooseBear() => ChooseRound(ArenaRounds.Bear);

        [MenuItem(RoundMenu + "2 · Recovery", false, 21)]
        static void ChooseRecovery() => ChooseRound(ArenaRounds.Recovery);

        [MenuItem(RoundMenu + "3 · Bull", false, 22)]
        static void ChooseBull() => ChooseRound(ArenaRounds.Bull);

        /// <summary>这个函数在菜单打开时按存着的语言画对勾；它总是可以点。</summary>
        [MenuItem(EnglishMenu, true)]
        static bool ShowEnglishCheck()
        {
            Menu.SetChecked(EnglishMenu, ArenaLanguage.Saved == ArenaLanguageMode.English);
            return true;
        }

        /// <summary>
        /// 这个函数在两种语言之间切换，存进 PlayerPrefs。
        /// 正在播放时也能点，下次进入播放才换，因为画面的字是建页面时一次写好的。
        /// </summary>
        [MenuItem(EnglishMenu, false, 40)]
        static void ToggleEnglish()
        {
            ArenaLanguageMode next = ArenaLanguage.Saved == ArenaLanguageMode.English
                ? ArenaLanguageMode.ChineseAndEnglish
                : ArenaLanguageMode.English;
            ArenaLanguage.Save(next);
            Menu.SetChecked(EnglishMenu, next == ArenaLanguageMode.English);
            Debug.Log($"[Gym] arena language: {next}" +
                      (EditorApplication.isPlaying ? "; stop Play mode and start it again to switch" : ""));
        }

        /// <summary>
        /// 这个函数导入 <paramref name="modelPath"/>，查它和观战对不对得上，记住它，打开新观战场景并进入播放。
        /// 对不上时报错：日志一条错误，非命令行再弹一个框。
        /// 报错后把原来记住的模型放回去，不进播放。
        /// </summary>
        public static void Watch(string modelPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning($"[Gym] stop Play mode first, then use {ArenaController.MenuPath} again");
                return;
            }
            WatchModelRecord before = WatchModelMemory.Read();
            string asset = WatchSetup.Remember(modelPath);
            string problem = WatchSetup.CheckModel(asset, Path.GetFullPath(modelPath), null, null, null, GymConfigLoader.LoadForRuntime(), out _);
            if (problem != null)
            {
                if (before != null) WatchModelMemory.Write(before);
                else File.Delete(WatchModelMemory.Location);
                Debug.LogError("[Gym] " + problem);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("This model does not fit the arena", problem, "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(GymSceneBuilder.ArenaScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>这个函数记下要看的回合，下次进入新观战就看它；正在播放时提示先停下。</summary>
        public static void ChooseRound(ArenaRound round)
        {
            if (round == null) throw new ArgumentNullException(nameof(round));
            SessionState.SetString(RoundKey, round.Name);
            ArenaController.RoundChoice = round.Name;
            Debug.Log($"[Gym] arena: the next watch plays {round.Name}" +
                      (EditorApplication.isPlaying ? "; stop Play mode and start it again to switch" : ""));
        }
    }
}
