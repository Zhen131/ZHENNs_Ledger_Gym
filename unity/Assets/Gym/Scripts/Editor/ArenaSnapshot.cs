// 这个文件是新观战和试玩的截图工具：一条命令进入播放，截出 1600 × 900 的几张图放在 Logs/。
// 它不改画面，只按菜单同一条路挂模型、暂停、一天天单步。
// 然后把整块画面画进一张图读出来。
// 一条决定：截图要图形设备，所以命令里不加 -nographics；截完自己退出（成功 0，失败 1）。
// 2026-12-03 定（W28 67B「做什么」第 8 条；69B 第 7 条加试玩的三张）。

using System;
using System.Collections.Generic;
using System.IO;
using Gym.Core.Arena;
using Gym.Runtime.Arena;
using Gym.Runtime.Configuration;
using Gym.Runtime.Watch;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gym.Editor
{
    /// <summary>
    /// 这个类截新观战主画面的图，写进 Logs/。
    ///
    ///   arena-no-model.png   没选模型时的提示。
    ///   arena-intro.png      这一回合的开场（动效停在终点）。
    ///   arena-shift.png      从第 60 天起第一次换档的那一天：新插的旗子、小人头上的话。
    ///   arena-day167.png     走到第 167 天，和设计稿那张同一天。
    ///   arena-end.png        走完整个回合，停在最后一天（把结算页先藏一下再拍）。
    ///   arena-result.png     这一回合的结算页。
    ///
    /// 再加 -gymArenaFlow yes，就接着按空格走完后面的回合：
    /// 每个回合拍 arena-intro-rN.png、arena-result-rN.png，最后拍 arena-final.png。
    ///
    ///   Unity -batchmode -projectPath "$PWD/unity" -executeMethod Gym.Editor.ArenaSnapshot.Render
    ///         -gymModel "$PWD/results/round5/&lt;run-id&gt;/TradingAgent.onnx" -logFile "$PWD/unity/Logs/arena-snapshot.log"
    ///
    /// 加 -gymArenaRound 段名，就截那一个回合。
    ///
    /// 进入播放会重新加载脚本，所以要做的事记在 SessionState 里，重新加载后接着做。记住的模型写在 Temp/ 下的临时记录里。
    /// </summary>
    [InitializeOnLoad]
    public static class ArenaSnapshot
    {
        const string RecordKey = "Gym.ArenaSnapshot.Record";
        const string ModelKey = "Gym.ArenaSnapshot.Model";
        const string RoundKey = "Gym.ArenaSnapshot.Round";
        /// <summary>命令行参数：截哪一个回合（段名），不给就是场景里写的 2022 熊市。</summary>
        public const string RoundArg = "-gymArenaRound";
        /// <summary>命令行参数：给 yes 时接着走完后面的回合，拍开场、结算和总分。</summary>
        public const string FlowArg = "-gymArenaFlow";
        const string FlowKey = "Gym.ArenaSnapshot.Flow";
        const string PlayKey = "Gym.ArenaSnapshot.Play";
        /// <summary>试玩截图里人按键的几天（从 0 数）和按的档：第 12 天 70%、第 35 天 30%、第 75 天 50%、第 90 天 70%。</summary>
        static readonly (int day, int level)[] PlayerKeys = { (12, 2), (35, 0), (75, 1), (90, 2) };
        /// <summary>试玩截图拍第 101 天，和设计稿那张同一天。</summary>
        const int PlayDay = 100;
        /// <summary>和设计稿那张图同一天：第 167 天（下标 166）。</summary>
        const int DesignDay = 166;
        /// <summary>找换档那一天从第 60 天起，舞台上已经有一排柱子。</summary>
        const int ShiftFrom = 59;
        /// <summary>改了画面以后等几帧再读图，UI Toolkit 和相机都画完了。</summary>
        const int FramesToSettle = 4;
        /// <summary>进入播放后最多等几秒让画面建好。</summary>
        const double SecondsToStart = 90;

        static readonly Queue<Action> Steps = new Queue<Action>();
        static int wait;
        static double startedAt;

        static ArenaSnapshot()
        {
            string record = SessionState.GetString(RecordKey, "");
            if (record.Length == 0) return;
            WatchModelMemory.Location = record;
            string round = SessionState.GetString(RoundKey, "");
            if (round.Length > 0) ArenaController.RoundChoice = round;
            EditorApplication.update += WhilePlaying;
        }

        /// <summary>
        /// 这个函数是试玩截图的命令行入口。
        /// 先不带模型拍只有两方的，再挂上模型拍三方对战中和结算。
        ///
        ///   arena-play-two.png     没选模型：只有人和对手，第 101 天。
        ///   arena-play-three.png   选了模型：三方对战中，第 101 天。
        ///   arena-play-result.png  人走完这一回合的结算页。
        /// </summary>
        public static void RenderPlay()
        {
            SessionState.SetString(PlayKey, "yes");
            Open(GymSceneBuilder.ArenaPlayScenePath);
        }

        /// <summary>这个函数是命令行的入口：不带记录地打开新观战场景并进入播放。
        /// 后面的事在播放里接着做。</summary>
        public static void Render()
        {
            SessionState.EraseString(PlayKey);
            Open(GymSceneBuilder.ArenaScenePath);
        }

        /// <summary>这个函数不带记录地打开 <paramref name="scenePath"/> 并进入播放，后面的事在播放里接着做。</summary>
        static void Open(string scenePath)
        {
            try
            {
                string model = CommandLineArgs.ValueOf(Environment.GetCommandLineArgs(), BuildScript.ModelArg)
                    ?? throw new ArgumentException($"{BuildScript.ModelArg} <path to .onnx> is required");
                string record = Path.GetFullPath(Path.Combine("Temp", "gym-arena-snapshot", WatchModelMemory.FileName));
                if (File.Exists(record)) File.Delete(record);
                SessionState.SetString(RecordKey, record);
                SessionState.SetString(ModelKey, Path.GetFullPath(model));
                string round = CommandLineArgs.ValueOf(Environment.GetCommandLineArgs(), RoundArg);
                if (round != null) ArenaRounds.Get(round);
                SessionState.SetString(RoundKey, round ?? "");
                SessionState.SetString(FlowKey, CommandLineArgs.ValueOf(Environment.GetCommandLineArgs(), FlowArg) ?? "");
                WatchModelMemory.Location = record;
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception e)
            {
                Finish(1, $"arena snapshot failed: {e.Message}\n{e}");
            }
        }

        /// <summary>这个函数在播放里每帧调一次。
        /// 画面建好以后，它按顺序做截图的每一步，每步之间等几帧。</summary>
        static void WhilePlaying()
        {
            if (!EditorApplication.isPlaying) return;
            if (startedAt == 0) startedAt = EditorApplication.timeSinceStartup;
            try
            {
                if (SessionState.GetString(PlayKey, "") == "yes")
                {
                    WhilePlayingPlay();
                    return;
                }
                var controller = Object.FindFirstObjectByType<ArenaController>();
                if (controller == null || controller.View == null)
                {
                    if (EditorApplication.timeSinceStartup - startedAt > SecondsToStart) Finish(1, "the Arena scene did not start");
                    return;
                }
                if (Steps.Count == 0 && wait == 0) Plan(controller);
                if (wait > 0)
                {
                    wait--;
                    return;
                }
                if (Steps.Count > 0) Steps.Dequeue()();
            }
            catch (Exception e)
            {
                Finish(1, $"arena snapshot failed: {e.Message}\n{e}");
            }
        }

        /// <summary>这个函数排好截图的每一步。</summary>
        static void Plan(ArenaController controller)
        {
            ArenaShot shot = null;
            Steps.Enqueue(() =>
            {
                if (controller.IsWatching) throw new InvalidOperationException("premise: no model is remembered yet");
                shot = new ArenaShot(controller.RenderInto, () => $"model {controller.ModelAsset}, round {controller.Session?.Round}, " +
                    $"day {controller.ShownDay + 1} of {controller.ShownFeed?.OpponentDayCount ?? 0}, flags {string.Join(",", controller.View.Overlay.FlagDays)}, " +
                    $"agent lane {controller.View.Overlay.AgentLane}");
                Settle();
            });
            Steps.Enqueue(() =>
            {
                shot.Save("arena-no-model.png", "no model");
                WatchSetup.Remember(SessionState.GetString(ModelKey, ""));
                controller.TryWatch();
                if (!controller.IsWatching) throw new InvalidOperationException("the arena did not start watching the model; see the warnings above");
                controller.ManualClock = true;
                Settle(controller);
            });
            Steps.Enqueue(() =>
            {
                shot.Save("arena-intro.png", $"intro of {controller.Stop}");
                controller.Press(ArenaCommand.Pause);
                StepUntil(controller, d => d.Number == DesignDay || d.Number >= ShiftFrom && d.Changed);
                Settle(controller);
            });
            bool shiftShot = false;
            Steps.Enqueue(() =>
            {
                shiftShot = controller.ShownDay != DesignDay;
                shot.Save(shiftShot ? "arena-shift.png" : "arena-day167.png", $"day {controller.ShownDay + 1}");
                if (shiftShot) StepUntil(controller, d => d.Number == DesignDay);
                else StepUntil(controller, d => d.Changed);
                Settle(controller);
            });
            Steps.Enqueue(() =>
            {
                shot.Save(shiftShot ? "arena-day167.png" : "arena-shift.png", $"day {controller.ShownDay + 1}");
                while (!controller.Playback.Finished) controller.Press(ArenaCommand.StepOne);
                // 走完就进结算页；先藏起结算页拍一张最后一天的主画面
                controller.View.ShowPhase(ArenaPhase.Watch);
                Settle(controller);
            });
            Steps.Enqueue(() =>
            {
                shot.Save("arena-end.png", $"end of the round, day {controller.ShownDay + 1}");
                controller.View.Result.Page.style.display = UnityEngine.UIElements.DisplayStyle.Flex;
                Settle(controller);
            });
            Steps.Enqueue(() =>
            {
                shot.Save("arena-result.png", $"result of {controller.Stop}");
                if (SessionState.GetString(FlowKey, "") != "yes")
                {
                    shot.Dispose();
                    Finish(0, "arena snapshots done");
                    return;
                }
                NextRound(controller, shot);
            });
        }

        /// <summary>
        /// 这个函数按空格往下走一站，拍下来；开场就再一天天走完这一回合、拍结算，总分拍完就收工。
        /// </summary>
        static void NextRound(ArenaController controller, ArenaShot shot)
        {
            controller.Next();
            Settle(controller);
            Steps.Enqueue(() =>
            {
                ArenaStop stop = controller.Stop;
                if (stop.Phase == ArenaPhase.Final)
                {
                    shot.Save("arena-final.png", "final score");
                    shot.Dispose();
                    Finish(0, "arena snapshots done");
                    return;
                }
                shot.Save($"arena-intro-r{stop.Round + 1}.png", $"intro of {stop}");
                controller.Press(ArenaCommand.Pause);
                while (!controller.Playback.Finished) controller.Press(ArenaCommand.StepOne);
                Settle(controller);
                Steps.Enqueue(() =>
                {
                    shot.Save($"arena-result-r{controller.Stop.Round + 1}.png", $"result of {controller.Stop}");
                    NextRound(controller, shot);
                });
            });
        }

        /// <summary>
        /// 这个函数一天天单步，停在第一个让 <paramref name="stop"/> 说是的那一天。
        /// 出错：走完整个回合都没碰到时抛 InvalidOperationException。
        /// </summary>
        static void StepUntil(ArenaController controller, Func<ArenaDay, bool> stop)
        {
            while (!controller.Playback.Finished)
            {
                controller.Press(ArenaCommand.StepOne);
                if (stop(controller.ShownFeed.Days[controller.ShownDay])) return;
            }
            throw new InvalidOperationException("the round ended before the day to shoot");
        }

        /// <summary>这个函数让小人落地，再等几帧让画面画完。</summary>
        static void Settle(ArenaController controller = null)
        {
            controller?.View.FinishMotion();
            wait = FramesToSettle;
        }

        /// <summary>这个函数结束截图：清掉记录，命令行下退出。</summary>
        static void Finish(int exitCode, string message)
        {
            EditorApplication.update -= WhilePlaying;
            SessionState.EraseString(RecordKey);
            SessionState.EraseString(ModelKey);
            SessionState.EraseString(RoundKey);
            SessionState.EraseString(FlowKey);
            SessionState.EraseString(PlayKey);
            WatchModelMemory.Location = null;
            if (exitCode == 0) Debug.Log("[Gym] " + message);
            else Debug.LogError("[Gym] " + message);
            if (Application.isBatchMode) EditorApplication.Exit(exitCode);
        }

        /// <summary>这个函数在试玩里每帧调一次：画面建好以后按顺序做每一步，每步之间等几帧。</summary>
        static void WhilePlayingPlay()
        {
            var controller = Object.FindFirstObjectByType<ArenaPlayController>();
            if (controller == null || controller.View == null || controller.Game == null)
            {
                if (EditorApplication.timeSinceStartup - startedAt > SecondsToStart) Finish(1, "the ArenaPlay scene did not start");
                return;
            }
            if (Steps.Count == 0 && wait == 0) PlanPlay(controller);
            if (wait > 0)
            {
                wait--;
                return;
            }
            if (Steps.Count > 0) Steps.Dequeue()();
        }

        /// <summary>这个函数排好试玩截图的每一步：两方、换上模型后三方、走完的结算。</summary>
        static void PlanPlay(ArenaPlayController controller)
        {
            ArenaShot shot = null;
            Steps.Enqueue(() =>
            {
                if (controller.Game.HasAgent) throw new InvalidOperationException("premise: no model is remembered yet");
                shot = new ArenaShot(controller.RenderInto, () => Describe(controller));
                controller.ManualClock = true;
                PlayTo(controller, PlayDay);
                SettlePlay(controller);
            });
            Steps.Enqueue(() =>
            {
                shot.Save("arena-play-two.png", "just the person and the rival");
                WatchSetup.Remember(SessionState.GetString(ModelKey, ""));
                controller.Begin();
                if (!controller.Game.HasAgent) throw new InvalidOperationException("the play did not take the model; see the warnings above");
                PlayTo(controller, PlayDay);
                SettlePlay(controller);
            });
            Steps.Enqueue(() =>
            {
                shot.Save("arena-play-three.png", "three sides");
                while (controller.Phase != ArenaPlayPhase.Result) controller.Press(ArenaCommand.StepOne);
                SettlePlay(controller);
            });
            Steps.Enqueue(() =>
            {
                shot.Save("arena-play-result.png", "result");
                shot.Dispose();
                Finish(0, "arena play snapshots done");
            });
        }

        /// <summary>这个函数走完倒数、暂停，再一天天单步到第 <paramref name="day"/> 天（从 0 数），路上照表按键。</summary>
        static void PlayTo(ArenaPlayController controller, int day)
        {
            controller.Tick(ArenaPlayRules.CountdownSeconds + 0.1f);
            if (!controller.Playback.Paused) controller.Press(ArenaCommand.Pause);
            while (controller.Game.DayIndex < day)
            {
                foreach ((int at, int level) in PlayerKeys)
                    if (controller.Game.DayIndex + 1 == at) controller.Choose(level);
                controller.Press(ArenaCommand.StepOne);
            }
        }

        /// <summary>这个函数让动效停在终点，再等几帧让画面画完。</summary>
        static void SettlePlay(ArenaPlayController controller)
        {
            controller.View.FinishMotion();
            wait = FramesToSettle;
        }

        /// <summary>这个函数把试玩这一刻写成一行，进日志。</summary>
        static string Describe(ArenaPlayController controller) =>
            $"model {controller.ModelAsset}, round {controller.Session?.Round}, day {controller.Game.DayIndex + 1}, phase {controller.Phase}, " +
            $"person lane {controller.View.Overlay.LaneOf(0)}, agent lane {controller.View.Overlay.LaneOf(1)}";

        /// <summary>这个类把整块画面画进一张 1600 × 900 的图，读出来存成 PNG。</summary>
        sealed class ArenaShot : IDisposable
        {
            readonly Action<RenderTexture> renderInto;
            readonly Func<string> describe;
            readonly RenderTexture target;

            /// <summary>这个构造函数让画面从现在起画进这张图；<paramref name="describe"/> 交出写进日志的那一行。</summary>
            public ArenaShot(Action<RenderTexture> renderInto, Func<string> describe)
            {
                this.renderInto = renderInto;
                this.describe = describe;
                target = new RenderTexture(ArenaLayout.ScreenWidth, ArenaLayout.ScreenHeight, 24, RenderTextureFormat.ARGB32);
                renderInto(target);
            }

            /// <summary>这个函数把这一刻的画面存成 Logs/ 下的 PNG。</summary>
            public void Save(string fileName, string what)
            {
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                Directory.CreateDirectory("Logs");
                string path = Path.Combine("Logs", fileName);
                File.WriteAllBytes(path, image.EncodeToPNG());
                Object.DestroyImmediate(image);
                Debug.Log($"[Gym] wrote {path} ({what}): {describe()}, graphics {SystemInfo.graphicsDeviceType}");
            }

            /// <summary>这个函数让画面回到画在屏幕上，丢掉那张图。</summary>
            public void Dispose()
            {
                renderInto(null);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
