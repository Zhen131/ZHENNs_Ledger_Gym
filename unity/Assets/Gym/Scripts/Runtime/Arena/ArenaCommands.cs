// 这个文件管新观战的按键：哪个键发哪个命令，每个命令对播放做什么。
// 它不管画面（ArenaView 的按钮也发同样的命令），也不管怎么一天天走（旧观战的 WatchPlayback）。
// 一条决定：P 暂停和继续，[ 调慢，] 调快，R 回到开头，暂停时 N 走一天；没有 L 键。
// 2026-12-03 定（W28 67B「做什么」第 6 条；64A 第三节第 8 条）。

using System.Collections.Generic;
using Gym.Runtime.Watch;
using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是新观战的键位表和命令做的事，只在这里写一次。</summary>
    public static class ArenaCommands
    {
        /// <summary>键和命令的对照。</summary>
        public static readonly IReadOnlyList<(KeyCode key, ArenaCommand command)> Keys = new[]
        {
            (KeyCode.P, ArenaCommand.Pause),
            (KeyCode.LeftBracket, ArenaCommand.Slower),
            (KeyCode.RightBracket, ArenaCommand.Faster),
            (KeyCode.R, ArenaCommand.Restart),
            (KeyCode.N, ArenaCommand.StepOne),
        };

        /// <summary>
        /// 这个函数对播放做一个命令。
        /// 举例：每秒 2 天时按 ] → 变成每秒 4 天；暂停时按 N → 走一天，没暂停时按 N 什么都不做。
        /// </summary>
        public static void Apply(WatchPlayback playback, ArenaCommand command)
        {
            switch (command)
            {
                case ArenaCommand.Pause: playback.TogglePause(); break;
                case ArenaCommand.Slower: playback.Slower(); break;
                case ArenaCommand.Faster: playback.Faster(); break;
                case ArenaCommand.Restart: playback.Restart(); break;
                case ArenaCommand.StepOne: playback.StepOnce(); break;
            }
        }
    }
}
