// 这个文件管新观战画面的字体：英文标签用 Chakra Petch，数字用 JetBrains Mono，中文用电脑自带的字体。
// 它不管字放在哪、写什么（ArenaView、ArenaText），字体文件从哪来由场景生成器交进来（GymSceneBuilder）。
// 一条决定：两种英文字体缺中文字时自动退到系统中文字体；数字的粗体用 Unity 自己的加粗。
// 2026-12-03 定（W28 64A 第二节第 6 行；67B「本批特有的红线」第 3 条）。

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>画面上用哪一种字：英文标签的三种粗细，或者数字。</summary>
    public enum ArenaFontKind
    {
        /// <summary>Chakra Petch 中等粗细：英文小字。</summary>
        Medium,
        /// <summary>Chakra Petch 半粗：一般标签。</summary>
        SemiBold,
        /// <summary>Chakra Petch 粗：标题。</summary>
        Bold,
        /// <summary>JetBrains Mono：数字。</summary>
        Mono,
    }

    /// <summary>
    /// 这个类把字体文件变成画面能用的字体，每种只造一次。
    /// 没给字体文件（测试里）时什么都不设，画面照样能建，只是用默认字体。
    /// </summary>
    public sealed class ArenaFonts
    {
        /// <summary>
        /// 依次试的系统中文字体：Windows 的微软雅黑、黑体，Mac 的苹方、冬青黑体，Linux 的思源黑体。
        /// 为什么用系统自带的：64A 第二节第 6 行只许两种英文字体进仓库。
        /// 中文用电脑自带的。
        /// </summary>
        public static readonly string[] ChineseFamilies = { "Microsoft YaHei", "SimHei", "PingFang SC", "Hiragino Sans GB", "Noto Sans CJK SC" };

        readonly Dictionary<ArenaFontKind, FontAsset> assets = new Dictionary<ArenaFontKind, FontAsset>();

        /// <summary>这个构造函数造好四种字体；某个文件没给就跳过那一种。</summary>
        public ArenaFonts(Font medium, Font semiBold, Font bold, Font mono)
        {
            FontAsset chinese = FindChinese();
            Make(ArenaFontKind.Medium, medium, chinese);
            Make(ArenaFontKind.SemiBold, semiBold, chinese);
            Make(ArenaFontKind.Bold, bold, chinese);
            Make(ArenaFontKind.Mono, mono, chinese);
            ChineseName = chinese != null ? chinese.faceInfo.familyName : null;
        }

        /// <summary>实际用上的系统中文字体名；一个都没找到时是 null（中文会显示成方框）。</summary>
        public string ChineseName { get; }

        /// <summary>这个函数给一个元素设字体；这一种没有时不动它。</summary>
        public void Apply(VisualElement element, ArenaFontKind kind)
        {
            if (assets.TryGetValue(kind, out FontAsset asset)) element.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
        }

        /// <summary>这个函数把一个字体文件造成画面用的字体，缺字时退到中文字体。</summary>
        void Make(ArenaFontKind kind, Font font, FontAsset chinese)
        {
            if (font == null) return;
            FontAsset asset = FontAsset.CreateFontAsset(font);
            if (asset == null) return;
            asset.hideFlags = HideFlags.DontSave;
            if (chinese != null) asset.fallbackFontAssetTable = new List<FontAsset> { chinese };
            assets[kind] = asset;
        }

        /// <summary>这个函数按 <see cref="ChineseFamilies"/> 的顺序找第一个装了的中文字体；都没有时打一条警告、返回 null。</summary>
        static FontAsset FindChinese()
        {
            foreach (string family in ChineseFamilies)
            {
                FontAsset asset = FontAsset.CreateFontAsset(family, "Regular");
                if (asset == null) continue;
                asset.hideFlags = HideFlags.DontSave;
                return asset;
            }
            Debug.LogWarning($"[Gym] none of the Chinese fonts {string.Join(", ", ChineseFamilies)} is installed; Chinese text may show as boxes");
            return null;
        }
    }
}
