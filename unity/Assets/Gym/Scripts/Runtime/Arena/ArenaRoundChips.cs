// 这个文件管结算页底下那一排三个回合的进度牌：走完的写判定，没走的写门槛。
// 它不算数：判定取自底座的结算单，门槛取自开场前预跑的对手。
// 一条决定：走完的回合按判定上色（过关绿、出局红、只计分浅黄）；还没走或跳过的回合是白底，写它的门槛。
// 2026-12-03 定（W28 68B「做什么」第 3 条；样子照设计稿 WarmResult 底部）。

using System.Collections.Generic;
using Gym.Core.Arena;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是三块回合进度牌：建一次，每次结算重写。</summary>
    public sealed class ArenaRoundChips
    {
        readonly List<Chip> chips = new List<Chip>();

        /// <summary>这个构造函数在 <paramref name="page"/> 上沿 <paramref name="top"/> 处建一排三块，右边留出按键的地方。</summary>
        public ArenaRoundChips(VisualElement page, ArenaUi ui, float top, string name)
        {
            float room = ArenaLayout.PageWidth - ArenaLayout.Result.KeyWidth - ArenaLayout.Result.ChipGap;
            float width = (room - ArenaLayout.Result.ChipGap * (ArenaRounds.All.Count - 1)) / ArenaRounds.All.Count;
            for (int i = 0; i < ArenaRounds.All.Count; i++)
            {
                float x = ArenaLayout.PageMargin + i * (width + ArenaLayout.Result.ChipGap);
                chips.Add(new Chip(page, ui, x, top, width, $"{name}-{i}"));
            }
        }

        /// <summary>这个函数按这一场写三块：走完的写判定，没走的写门槛（取自预跑）。</summary>
        public void Show(ArenaSession session, ArenaMatch match)
        {
            for (int i = 0; i < chips.Count; i++)
                chips[i].Show(session, ArenaRounds.All[i], match.Report(i), match.Threshold(i));
        }

        /// <summary>一块进度牌：左边 R1 小牌，中间回合名，右边判定或门槛。</summary>
        sealed class Chip
        {
            readonly VisualElement card, tagBox;
            readonly Label tag, nameZh, nameEn, stateZh, stateEn;

            public Chip(VisualElement page, ArenaUi ui, float x, float top, float width, string name)
            {
                card = ui.Card(page, x, top, width, ArenaLayout.Result.ChipHeight, ArenaPalette.Panel, ArenaLayout.SmallShadow, name);
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                ArenaUi.Pad(card, ArenaLayout.Result.ChipPadV, ArenaLayout.Result.ChipPadH);
                tagBox = ArenaUi.Flow(card, FlexDirection.Row);
                ArenaUi.Border(tagBox, 2, ArenaPalette.Ink);
                ArenaUi.Pad(tagBox, ArenaLayout.Result.ChipTagPadV, ArenaLayout.Result.ChipTagPadH);
                tag = ui.Inline(tagBox, "", ArenaLayout.Result.ChipSize, ArenaPalette.Ink, ArenaFontKind.Mono, true);
                VisualElement words = ArenaUi.Flow(card, FlexDirection.Column);
                words.style.marginLeft = 12;
                nameZh = ui.Inline(words, "", ArenaLayout.Result.ChipSize, ArenaPalette.Ink, ArenaFontKind.Bold, true);
                nameEn = ui.Inline(words, "", ArenaLayout.Result.RowNameEnSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
                VisualElement state = ArenaUi.Flow(card, FlexDirection.Column);
                state.style.marginLeft = StyleKeyword.Auto;
                state.style.paddingLeft = ArenaLayout.Result.ChipPadV;
                state.style.alignItems = Align.FlexEnd;
                stateZh = ui.Inline(state, "", ArenaLayout.Result.GateEnSize, ArenaPalette.InkSoft, ArenaFontKind.Bold, true);
                stateZh.name = name + "-state";
                stateEn = ui.Inline(state, "", ArenaLayout.Result.RowNameEnSize, ArenaPalette.InkFaint, ArenaFontKind.SemiBold, false);
            }

            public void Show(ArenaSession session, ArenaRound round, ArenaRoundReport report, double? threshold)
            {
                tag.text = $"R{round.Order + 1}";
                ArenaWords kind = ArenaText.RoundKind(round);
                nameZh.text = $"{session.Period(round)} {kind.Main}";
                ArenaUi.ShowSub(nameEn, kind);
                if (report != null)
                {
                    ArenaVerdict verdict = report.Score.Verdict;
                    Color color = ArenaPages.VerdictColor(verdict);
                    ArenaWords words = ArenaPages.VerdictWords(verdict);
                    stateZh.text = words.Main;
                    ArenaUi.ShowSub(stateEn, words);
                    stateZh.style.color = color;
                    stateEn.style.color = color;
                    card.style.backgroundColor = ArenaPages.VerdictBack(verdict);
                    tagBox.style.backgroundColor = verdict == ArenaVerdict.NotApplicable ? ArenaPalette.Ink : color;
                    tag.style.color = ArenaPalette.Panel;
                    return;
                }
                ArenaWords gate = ArenaPages.GateShort(round.Threshold, threshold);
                stateZh.text = gate.Main;
                ArenaUi.ShowSub(stateEn, gate);
                stateZh.style.color = ArenaPalette.InkSoft;
                stateEn.style.color = ArenaPalette.InkFaint;
                card.style.backgroundColor = ArenaPalette.Panel;
                tagBox.style.backgroundColor = StyleKeyword.Null;
                tag.style.color = ArenaPalette.Ink;
            }
        }
    }
}
