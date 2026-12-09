// 这个文件测新观战画面的三张表：文字表、颜色表、键位表。
// 它存在是为了防三种错：画面上有一条字缺中文或英文；颜色和设计稿 README 列的不一样，或者有人在表外另写颜色和中文；
// 按键对错了命令（P 暂停、[ 调慢、] 调快、R 重来、N 走一天）。

using System;
using System.IO;
using System.Text.RegularExpressions;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Runtime.Arena;
using NUnit.Framework;
using UnityEngine;

namespace Gym.Tests.Runtime.Arena
{
    public class ArenaTablesTests
    {
        static string ArenaFolder => Path.Combine(Application.dataPath, "Gym", "Scripts", "Runtime", "Arena");

        // 文字表里每一条（枚举里的每个键都要有）中文和英文都不为空。
        [Test]
        public void EveryEntry_HasChineseAndEnglish()
        {
            foreach (ArenaTextKey key in Enum.GetValues(typeof(ArenaTextKey)))
            {
                ArenaWords words = ArenaText.Get(key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(words.Zh), $"{key} has no Chinese");
                Assert.IsFalse(string.IsNullOrWhiteSpace(words.En), $"{key} has no English");
            }
        }

        // 英文画面：每一条的主字都不空、不带中文，副字是空的，拼起来就是英文那一份。
        // 中英画面：主字就是中文、副字就是英文，和 2026-12-09 以前一样。
        [Test]
        public void InEnglishOnly_EveryEntryHasEnglishMainWords_AndNoSubWords()
        {
            ArenaLanguageMode before = ArenaLanguage.Current;
            try
            {
                ArenaLanguage.Current = ArenaLanguageMode.English;
                foreach (ArenaTextKey key in Enum.GetValues(typeof(ArenaTextKey)))
                {
                    ArenaWords words = ArenaText.Get(key, "1", "2", "3", "4");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(words.Main), $"{key} has no English-only words");
                    Assert.IsFalse(HasChinese(words.Main), $"{key}: Chinese in English-only mode: {words.Main}");
                    Assert.AreEqual("", words.Sub, $"{key}");
                    Assert.AreEqual(words.Solo, words.Join(" · "), $"{key}");
                    Assert.AreEqual(words.Solo, words.JoinEnFirst(" · "), $"{key}");
                }

                ArenaLanguage.Current = ArenaLanguageMode.ChineseAndEnglish;
                foreach (ArenaTextKey key in Enum.GetValues(typeof(ArenaTextKey)))
                {
                    ArenaWords words = ArenaText.Get(key, "1", "2", "3", "4");
                    Assert.AreEqual(words.Zh, words.Main, $"{key}");
                    Assert.AreEqual(words.En, words.Sub, $"{key}");
                    Assert.AreEqual(words.Zh + " · " + words.En, words.Join(" · "), $"{key}");
                }
            }
            finally
            {
                ArenaLanguage.Current = before;
            }
        }

        /// <summary>这个帮手回答一段字里有没有汉字或中文标点；英文画面的测试用。</summary>
        public static bool HasChinese(string text) => Regex.IsMatch(text ?? "", "[\u4e00-\u9fff\u3000-\u303f\uff0c\uff1a\uff08\uff09]");

        // 五档观测的每一组都有标签；三个回合在顶栏和任务栏都有名字。
        [Test]
        public void EveryObservationGroupAndEveryRound_HasWords()
        {
            foreach (ObservationSet set in ObservationSets.All)
            foreach (ObservationGroup group in ObservationGroups.For(set))
                Assert.DoesNotThrow(() => ArenaText.Group(group.Name), $"{set.Name()}: {group.Name}");
            Assert.AreEqual(ArenaRounds.All.Count, ArenaText.RoundTitleCount);
            foreach (ArenaRound round in ArenaRounds.All)
            {
                StringAssert.Contains("2022", ArenaText.RoundTitle(round, "2022").Zh);
                StringAssert.Contains("2022", ArenaText.MissionTitle(round, "2022").En);
            }
        }

        // 颜色表里 README 列的 16 种，值和设计稿一样（#FFF3DE 底色、#2F6BFF 智能体……）。
        [Test]
        public void ThePalette_MatchesTheDesignReadme()
        {
            (Color color, string hex)[] readme =
            {
                (ArenaPalette.Background, "FFF3DE"), (ArenaPalette.Panel, "FFFFFF"), (ArenaPalette.PanelWarm, "FFF9EC"),
                (ArenaPalette.Ink, "2A1A10"), (ArenaPalette.InkSoft, "5E4A3C"), (ArenaPalette.InkFaint, "7A6353"),
                (ArenaPalette.Agent, "2F6BFF"), (ArenaPalette.AgentText, "1F4FD8"), (ArenaPalette.Rival, "FF9A1F"),
                (ArenaPalette.RivalText, "A85200"), (ArenaPalette.Sun, "FFD45E"), (ArenaPalette.Gold, "FFC93C"),
                (ArenaPalette.Up, "23B26A"), (ArenaPalette.UpText, "177A43"), (ArenaPalette.Down, "EF5350"), (ArenaPalette.DownText, "C22F36"),
            };
            foreach ((Color color, string hex) in readme) Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(color));
        }

        // 新画面的代码里，颜色值只在颜色表里写，带中文的字只在文字表里写（注释不算）。
        [Test]
        public void TheArenaCode_WritesColoursAndChineseOnlyInItsTables()
        {
            var literal = new Regex("\"(?:[^\"\\\\]|\\\\.)*\"");
            var han = new Regex(@"\p{IsCJKUnifiedIdeographs}");
            var hex = new Regex("#[0-9A-Fa-f]{6}");
            string[] files = Directory.GetFiles(ArenaFolder, "*.cs");
            Assert.Greater(files.Length, 5, ArenaFolder);
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                foreach (string raw in File.ReadAllLines(file))
                {
                    string line = Regex.Replace(raw, @"^\s*//.*$", "");
                    foreach (Match m in literal.Matches(line))
                    {
                        if (name != nameof(ArenaText) + ".cs") Assert.IsFalse(han.IsMatch(m.Value), $"{name}: Chinese outside the text table: {m.Value}");
                        if (name != nameof(ArenaPalette) + ".cs") Assert.IsFalse(hex.IsMatch(m.Value), $"{name}: a colour outside the palette: {m.Value}");
                    }
                    if (name != nameof(ArenaPalette) + ".cs") Assert.IsFalse(line.Contains("new Color("), $"{name}: a colour outside the palette: {raw.Trim()}");
                }
            }
        }

        // 键位：P 暂停、[ 调慢、] 调快、R 重来、N 走一天，没有 L。
        [Test]
        public void TheKeys_AreTheOnesOnTheScreen()
        {
            CollectionAssert.AreEqual(
                new[] { (KeyCode.P, ArenaCommand.Pause), (KeyCode.LeftBracket, ArenaCommand.Slower), (KeyCode.RightBracket, ArenaCommand.Faster),
                    (KeyCode.R, ArenaCommand.Restart), (KeyCode.N, ArenaCommand.StepOne) },
                ArenaCommands.Keys);
        }

        // 按命令：开局每秒 2 天；] 变 4 天、[ 回到 2 天；P 暂停后 N 走一天、再按 P 继续；R 回到开头。
        [Test]
        public void EachCommand_DoesWhatItsKeySays()
        {
            var target = new ScriptedWatchTarget(finishAt: 100);
            var playback = new WatchPlayback(target, ArenaLayout.DaysPerSecond, ArenaLayout.StartSpeedIndex);
            Assert.AreEqual(2f, playback.StepsPerSecond);
            ArenaCommands.Apply(playback, ArenaCommand.Faster);
            Assert.AreEqual(4f, playback.StepsPerSecond);
            ArenaCommands.Apply(playback, ArenaCommand.Slower);
            Assert.AreEqual(2f, playback.StepsPerSecond);

            ArenaCommands.Apply(playback, ArenaCommand.StepOne);
            Assert.AreEqual(0, target.Steps, "N does nothing while playing");
            ArenaCommands.Apply(playback, ArenaCommand.Pause);
            Assert.IsTrue(playback.Paused);
            ArenaCommands.Apply(playback, ArenaCommand.StepOne);
            Assert.AreEqual(1, target.Steps, "N walks one day while paused");
            ArenaCommands.Apply(playback, ArenaCommand.Pause);
            Assert.IsFalse(playback.Paused);

            ArenaCommands.Apply(playback, ArenaCommand.Restart);
            Assert.AreEqual(1, target.Restarts);
            Assert.AreEqual(0, target.Position);
        }
    }
}
