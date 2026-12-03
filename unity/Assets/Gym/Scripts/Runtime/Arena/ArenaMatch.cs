// 这个文件管一场观战三个回合的账。
// 账上有开场前先跑好的对手，和每个走完的回合的结算单。
// 它不算数：门槛、得分、谁赢都取自观战底座（ArenaRoundFeed、ArenaRoundReport、ArenaTrio）。
// 一条决定：三个回合都走完才有总分；没走的回合留空，总分页写横线。
// 2026-12-03 定（W28 68B「做什么」第 1、4、5 条）。

using System;
using Gym.Core.Arena;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是一场观战的账：三个回合的预跑和结算，按 ArenaRounds.All 的顺序放。</summary>
    public sealed class ArenaMatch
    {
        readonly ArenaRoundFeed[] previews = new ArenaRoundFeed[ArenaRounds.All.Count];
        readonly ArenaRoundReport[] reports = new ArenaRoundReport[ArenaRounds.All.Count];

        /// <summary>三个回合的对手都先跑好了。</summary>
        public bool Previewed => previews[previews.Length - 1] != null;

        /// <summary>
        /// 这个函数记下三个回合的预跑（只跑了对手），开场和任务栏拿它写门槛和首尾价格。
        /// 出错：不是正好三个、或者顺序和回合名单对不上时抛 ArgumentException。
        /// </summary>
        public void UsePreviews(ArenaRoundFeed[] feeds)
        {
            if (feeds == null || feeds.Length != previews.Length)
                throw new ArgumentException($"need {previews.Length} previews in the order {ArenaRounds.NamesText}", nameof(feeds));
            for (int i = 0; i < feeds.Length; i++)
            {
                if (feeds[i].Round != ArenaRounds.All[i]) throw new ArgumentException($"preview {i} is {feeds[i].Round}, expected {ArenaRounds.All[i]}");
                previews[i] = feeds[i];
            }
        }

        /// <summary>第 <paramref name="round"/> 个回合（从 0 数）的预跑；还没跑时是 null。</summary>
        public ArenaRoundFeed Preview(int round) => previews[round];

        /// <summary>第 <paramref name="round"/> 个回合的门槛数值；回暖回合或还没预跑时是 null。</summary>
        public double? Threshold(int round) => previews[round]?.ThresholdValue;

        /// <summary>这个函数记下一个走完的回合的结算单；同一个回合再走一遍就换成新的。</summary>
        public void Finished(ArenaRoundReport report)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            reports[report.Round.Order] = report;
        }

        /// <summary>第 <paramref name="round"/> 个回合的结算单；没走完时是 null。</summary>
        public ArenaRoundReport Report(int round) => reports[round];

        /// <summary>这个函数清掉三个回合的结算单（总分页按 R 重来时），预跑的对手留着。</summary>
        public void ClearReports() => Array.Clear(reports, 0, reports.Length);

        /// <summary>三个回合都走完了，才有总分。</summary>
        public bool Complete => Array.TrueForAll(reports, r => r != null);

        /// <summary>
        /// 这个函数交出三回合的总账（总分、谁赢）；有回合没走时答 null。
        /// 总账由底座 ArenaTrio 按三张成绩单算，这里只把它们交过去。
        /// </summary>
        public ArenaTrio Trio()
        {
            if (!Complete) return null;
            return ArenaTrio.From(Array.ConvertAll(reports, r => r.Score));
        }
    }
}
