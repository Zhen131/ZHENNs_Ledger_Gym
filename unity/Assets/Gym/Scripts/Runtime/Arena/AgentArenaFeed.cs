// 这个文件把一个 TradingAgent 接到观战的底座上：选回合、定手续费，Agent 每走一天就记一份。
// 它不算任何数，算法都在 Gym.Core.Arena（ArenaRoundFeed、ArenaScore）；画面是第 67 批的事。
// 一条决定：观战的手续费只认 ArenaRoundFeed.Cost 那一份，不读旧画面存在场景里的 feeRate。
// 2026-12-03 定（W28 66B 第 2.5 节、第 4 节「观战用的手续费」）。

using System;
using System.Collections.Generic;
using Gym.Core.Arena;
using Gym.Core.Evaluation;
using Gym.Core.Market;
using Gym.Runtime.Agents;

namespace Gym.Runtime.Arena
{
    /// <summary>
    /// 这个类陪一个 Agent 走观战的回合，每一局开局时新开一份 <see cref="ArenaRoundFeed"/>。
    /// 要在 Agent 启用之前建好：它会设 Agent 的段名和手续费，并接上 Agent 的四个事件。
    /// 读训练设置靠 Agent 身上的 <see cref="ModelTrainingSettingsRecord"/>，没有就当「不知道」，得分留空。
    /// </summary>
    public sealed class AgentArenaFeed : IDisposable
    {
        readonly TradingAgent agent;
        IReadOnlyList<float> pendingObservation;

        /// <summary>
        /// 这个构造函数按段名选回合，设好 Agent 的段名和手续费，接上事件。
        /// 出错：段名不在三个回合里（例如 test）时抛 ArgumentException，列出能用的名字；
        /// Agent 已经启用过时抛 InvalidOperationException。
        /// </summary>
        public AgentArenaFeed(TradingAgent agent, string roundName)
        {
            this.agent = agent ?? throw new ArgumentNullException(nameof(agent));
            Round = ArenaRounds.Get(roundName);
            if (agent.Env != null)
                throw new InvalidOperationException("set up the arena feed before the agent is switched on; it has already started");
            agent.SegmentOverride = Round.Name;
            agent.CostOverride = ArenaRoundFeed.Cost();
            agent.EpisodeStarted += OnEpisodeStarted;
            agent.ObservationCollected += OnObservationCollected;
            agent.Stepped += OnStepped;
            agent.EpisodeFinished += OnEpisodeFinished;
        }

        /// <summary>这个底座走的是哪一个回合。</summary>
        public ArenaRound Round { get; }
        /// <summary>正在走的这一局；Agent 还没开局时是 null。</summary>
        public ArenaRoundFeed Current { get; private set; }
        /// <summary>上一次走完的那一局（每天的数都在里面）；Agent 走完会马上开新的一局，所以另存一份。还没走完过时是 null。</summary>
        public ArenaRoundFeed LastRound { get; private set; }
        /// <summary>上一次走完的那一局的成绩单；还没走完过时是 null。</summary>
        public ArenaRoundScore LastScore { get; private set; }
        /// <summary>上一次走完的那一局的结算单（年底资产、买卖笔数、手续费等）；还没走完过时是 null。</summary>
        public ArenaRoundReport LastReport { get; private set; }

        /// <summary>每开一局触发一次，这时对手已经整段跑完，门槛数值已经知道。</summary>
        public event Action<ArenaRoundFeed> RoundStarted;
        /// <summary>智能体每走完一天触发一次。</summary>
        public event Action<ArenaDay> DayRecorded;
        /// <summary>走完一局触发一次，交出成绩单。</summary>
        public event Action<ArenaRoundScore> RoundFinished;

        /// <summary>这个函数断开和 Agent 的四个事件。</summary>
        public void Dispose()
        {
            agent.EpisodeStarted -= OnEpisodeStarted;
            agent.ObservationCollected -= OnObservationCollected;
            agent.Stepped -= OnStepped;
            agent.EpisodeFinished -= OnEpisodeFinished;
        }

        /// <summary>
        /// 这个函数在 Agent 开局时新开一份数据：按段名查出这个回合的日期，先查条件，再跑对手。
        /// 同一个环境还没走一天就又报一次开局时，不重开，也不再发 <see cref="RoundStarted"/>。
        /// 为什么：按评估方式开局时，初始化报一次，ML-Agents 走第一步前又报一次。
        /// 两次中间一步没走。（2026-12-03 定，W28 66D 第三节建议第 1 条、67B「先做」第 1 条。）
        /// </summary>
        void OnEpisodeStarted(TradingAgent source)
        {
            pendingObservation = null;
            if (Current != null && Current.Days.Count == 0 && Current.Walks(source.Env) && source.Env.StepCount == 0) return;
            if (!source.Settings.TryGetEvaluationSegment(Round.Name, out SegmentSpec segment))
                throw new InvalidOperationException($"the round {Round} is not an evaluation segment of gym-config.json");
            Current = new ArenaRoundFeed(Round, segment, source.Env, ModelTrainingSettingsRecord.Of(source));
            RoundStarted?.Invoke(Current);
        }

        /// <summary>这个函数记下模型这一步看到的那串数，等这一步走完再交给 <see cref="ArenaRoundFeed.RecordDay"/> 拷贝。</summary>
        void OnObservationCollected(TradingAgent source, IReadOnlyList<float> observation) => pendingObservation = observation;

        /// <summary>这个函数在 Agent 走完一天后记下这一天。</summary>
        void OnStepped(TradingAgent source)
        {
            ArenaDay day = Current.RecordDay(pendingObservation, source.LastDialResult);
            pendingObservation = null;
            DayRecorded?.Invoke(day);
        }

        /// <summary>这个函数在一局走完时出成绩单。</summary>
        void OnEpisodeFinished(TradingAgent source, EpisodeMetrics metrics)
        {
            LastReport = Current.Report();
            LastScore = LastReport.Score;
            LastRound = Current;
            RoundFinished?.Invoke(LastScore);
        }
    }
}
