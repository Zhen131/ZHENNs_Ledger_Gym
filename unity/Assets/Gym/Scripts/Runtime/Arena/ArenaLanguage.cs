// 这个文件只回答一件事：观战和试玩画面现在用哪种语言。
// 别的代码都问它，不自己判断；画面上的字仍在文字表 ArenaText 里。
// 一条决定：默认只显示英文，菜单 Gym/Arena/English Only 可切回中英同时显示。
// 2026-12-09 产品负责人定：答辩老师不懂中文。
// 选择存在 PlayerPrefs，进入播放后还读得到；没存过就是英文。

using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>画面用哪种语言：只有英文，或中文大字加英文小字。</summary>
    public enum ArenaLanguageMode
    {
        /// <summary>只有英文，默认就是它。</summary>
        English = 0,
        /// <summary>中文大字加英文小字，和 2026-12-09 以前的画面一样。</summary>
        ChineseAndEnglish = 1,
    }

    /// <summary>这个类是「现在用哪种语言」唯一的定义处（single source of truth）。</summary>
    public static class ArenaLanguage
    {
        /// <summary>PlayerPrefs 里存语言的键；存 0 是英文，存 1 是中英。</summary>
        public const string PrefsKey = "Gym.Arena.Language";

        // 这个字段记下这一次播放用的语言；null 表示还没从 PlayerPrefs 读。
        static ArenaLanguageMode? current;

        /// <summary>
        /// 这个属性回答画面现在用哪种语言。
        /// 第一次问时读 PlayerPrefs，之后整次播放不变；测试可以直接设，不写进 PlayerPrefs。
        /// </summary>
        public static ArenaLanguageMode Current
        {
            get
            {
                if (!current.HasValue) current = Saved;
                return current.Value;
            }
            set => current = value;
        }

        /// <summary>这个属性回答现在是不是只显示英文。</summary>
        public static bool EnglishOnly => Current == ArenaLanguageMode.English;

        /// <summary>这个属性读 PlayerPrefs 里存的语言；没存过或存了怪值都当英文。</summary>
        public static ArenaLanguageMode Saved =>
            PlayerPrefs.GetInt(PrefsKey, (int)ArenaLanguageMode.English) == (int)ArenaLanguageMode.ChineseAndEnglish
                ? ArenaLanguageMode.ChineseAndEnglish
                : ArenaLanguageMode.English;

        /// <summary>
        /// 这个函数把语言存进 PlayerPrefs，菜单用它。
        /// 正在播放的画面不变，下次进入播放才换，因为标签是建页面时一次建好的。
        /// </summary>
        public static void Save(ArenaLanguageMode mode)
        {
            PlayerPrefs.SetInt(PrefsKey, (int)mode);
            PlayerPrefs.Save();
        }

        // 这个函数在每次进入播放时清掉记下的语言，让新的一次重读 PlayerPrefs。
        // 关掉 domain reload 时静态字段不会自己清，所以要它。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetOnPlay() => current = null;
    }
}
