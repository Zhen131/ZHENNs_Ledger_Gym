// 这个文件管试玩的一局：人一天天走，智能体已经走完的那一回合跟着同一天放出来。
// 播放（暂停、快慢、重来）推的就是它。
// 它不算数：人每天的数在 ArenaPlayer 和底座里，智能体每天的数是观战底座跑出来的那一份。
// 一条决定：智能体先在这一回合整段走完，再按天放；没选模型时只有人和对手两方。
// 两份底座里的对手必须一样，不一样就不开局。
// 2026-12-03 定（W28 69B「做什么」第 4 条）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Runtime.Watch;

namespace Gym.Runtime.Arena
{
    /// <summary>这个类是试玩的一局：建一次，重来时换一个新的人。</summary>
    public sealed class ArenaPlayGame : IWatchTarget
    {
        readonly Func<ArenaPlayer> newPlayer;

        /// <summary>
        /// 这个构造函数开一局。<paramref name="newPlayer"/> 每次调都给一个新开局的人（重来时再调）。
        /// <paramref name="agentRound"/> 是智能体在这一回合走完的那一份底座；没选模型时是 null。
        /// 出错：两份底座的回合、天数或对手的成绩不一样时抛 InvalidOperationException。
        /// </summary>
        public ArenaPlayGame(Func<ArenaPlayer> newPlayer, ArenaRoundFeed agentRound, ArenaRoundReport agentReport)
        {
            this.newPlayer = newPlayer ?? throw new ArgumentNullException(nameof(newPlayer));
            Player = newPlayer();
            AgentRound = agentRound;
            AgentReport = agentReport;
            if (agentRound != null) CheckSameRival(Player.Feed, agentRound);
        }

        /// <summary>正在走的人。</summary>
        public ArenaPlayer Player { get; private set; }
        /// <summary>智能体这一回合每天的数（观战底座）；没选模型时是 null。</summary>
        public ArenaRoundFeed AgentRound { get; }
        /// <summary>智能体这一回合的结算单；没选模型时是 null。</summary>
        public ArenaRoundReport AgentReport { get; }
        /// <summary>有智能体（选了模型）。</summary>
        public bool HasAgent => AgentRound != null;
        /// <summary>人走到第几天（从 0 数）；还没走是 −1。</summary>
        public int DayIndex => Player.Feed.Days.Count - 1;
        /// <summary>人这一局走完了。</summary>
        public bool Over => Player.Done;
        /// <summary>智能体每天的数；没选模型时是 null。</summary>
        public IReadOnlyList<ArenaDay> AgentDays => AgentRound?.Days;

        /// <summary>人走完最后一天时触发。</summary>
        public event Action Finished;
        /// <summary>人每走一天触发一次。</summary>
        public event Action<ArenaDay> DayWalked;
        /// <summary>重来、换了一个新的人时触发。</summary>
        public event Action Restarted;

        /// <summary>这个函数让人走一天；走完了就不动。</summary>
        public void Step()
        {
            if (Player.Done) return;
            ArenaDay day = Player.Step();
            DayWalked?.Invoke(day);
            if (Player.Done) Finished?.Invoke();
        }

        /// <summary>这个函数让人回到回合第一天、从 50% 重新开始；智能体那一份不重跑。</summary>
        public void Restart()
        {
            Player = newPlayer();
            Restarted?.Invoke();
        }

        /// <summary>这个函数记下人按的档，从下一个决策日起生效。</summary>
        public void Choose(int level) => Player.Choose(level);

        /// <summary>
        /// 这个函数回答第 <paramref name="day"/> 天（从 0 数）三方或两方的资产，按名次排好。
        /// 还没走时人和对手都是开局现金，排人在前。
        /// </summary>
        public List<(ArenaSide side, double equity)> Standings(int day)
        {
            var sides = new List<(ArenaSide side, double equity)>();
            if (day < 0)
            {
                double cash = Player.Env.InitialCash;
                sides.Add((ArenaSide.Player, cash));
                if (HasAgent) sides.Add((ArenaSide.Agent, cash));
                sides.Add((ArenaSide.Rival, cash));
                return sides;
            }
            ArenaDay mine = Player.Feed.Days[day];
            sides.Add((ArenaSide.Player, mine.Agent.Equity));
            if (HasAgent) sides.Add((ArenaSide.Agent, AgentRound.Days[day].Agent.Equity));
            sides.Add((ArenaSide.Rival, mine.Opponent.Equity));
            return ArenaPlayRules.Standings(sides);
        }

        /// <summary>
        /// 这个函数核两份底座里的对手是同一个。
        /// 要同一个回合、一样多天，门槛和三个成绩逐位相同。
        /// 为什么要核：人和智能体要跟同一个对手比，开局时就对不上说明环境不一样。
        /// </summary>
        static void CheckSameRival(ArenaRoundFeed mine, ArenaRoundFeed agent)
        {
            bool same = mine.Round == agent.Round && mine.OpponentDayCount == agent.OpponentDayCount &&
                        mine.ThresholdValue == agent.ThresholdValue &&
                        mine.OpponentMetrics.TotalReturn == agent.OpponentMetrics.TotalReturn &&
                        mine.OpponentMetrics.MaxDrawdown == agent.OpponentMetrics.MaxDrawdown &&
                        mine.OpponentMetrics.FeesPaid == agent.OpponentMetrics.FeesPaid;
            if (!same)
                throw new InvalidOperationException($"the rival of the person ({mine.Round}, {mine.OpponentDayCount} days, return " +
                                                    $"{mine.OpponentMetrics.TotalReturn}) is not the rival of the agent ({agent.Round}, " +
                                                    $"{agent.OpponentDayCount} days, return {agent.OpponentMetrics.TotalReturn})");
        }
    }
}
