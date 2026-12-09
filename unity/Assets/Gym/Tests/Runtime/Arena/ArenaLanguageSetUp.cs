// 这个文件让这个文件夹里的观战测试都在「中文 + English」下跑。
// 老测试断言的是中英同时显示的字，画面默认却是只有英文。
// 只测英文画面的那几条自己切到英文，用完切回来。
// 全部跑完把语言还原成开跑前的样子，不写进 PlayerPrefs。

using Gym.Runtime.Arena;
using NUnit.Framework;

namespace Gym.Tests.Runtime.Arena
{
    /// <summary>这个类在这个命名空间的测试开跑前切到中英，跑完还原。</summary>
    [SetUpFixture]
    public class ArenaLanguageSetUp
    {
        ArenaLanguageMode before;

        /// <summary>这个函数记下原来的语言，再切到中英。</summary>
        [OneTimeSetUp]
        public void UseChineseAndEnglish()
        {
            before = ArenaLanguage.Current;
            ArenaLanguage.Current = ArenaLanguageMode.ChineseAndEnglish;
        }

        /// <summary>这个函数把语言还原成开跑前的样子。</summary>
        [OneTimeTearDown]
        public void Restore() => ArenaLanguage.Current = before;
    }
}
