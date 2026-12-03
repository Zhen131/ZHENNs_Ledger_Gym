// 这个文件管观战一个回合的「每天一份数据」：开局先把对手整段跑完，智能体每走一天记一份，走完出成绩单。
// 它不管智能体怎么走（TradingAgent 和 TradingEnv），也不管对手怎么走（Baselines.RunConstantMix50）。
// 收益、最深回撤、当前回撤、仓位、得分都调已有的那一份算法，这里不另写。
// 一条决定：对手按天的数只从 Baselines 跑对手的那个环境里取，环境里第五轮用来算奖励的对手账户不碰。
// 2026-12-03 定（W28 66B 第 2.2 节第 6 条、第 2.4 节）。

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Gym.Core.Accounting;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;

// 不核日期的那个构造函数只给 Core 的测试用：测试拿手造的 K 线，没有回合的日期可核。
[assembly: InternalsVisibleTo("Gym.Tests.Core")]

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类陪智能体走一个回合，按天记下两边的数。
    /// 用法：智能体按评估方式开局后 new 一个；每做完一次旋钮决策调 <see cref="RecordDay"/>；走完调 <see cref="Finish"/>。
    /// 画面上的对手曲线只用这里跑出来的那一个；第五轮开关开着时，环境里另有一个算奖励的对手账户，那个只通过得分间接出现。
    /// </summary>
    public sealed class ArenaRoundFeed
    {
        readonly TradingEnv agentEnv;
        readonly TradingEnv opponentEnv;
        readonly List<ArenaSideDay> opponentDays = new List<ArenaSideDay>();
        readonly List<(int stepEnd, int hours, double position)> opponentSteps = new List<(int, int, double)>();
        readonly List<ArenaDay> days = new List<ArenaDay>();
        readonly CurvePeak agentPeak = new CurvePeak();

        /// <summary>
        /// 这个构造函数在智能体开局后马上调。
        /// 它先核环境走的是不是这个回合的日期，再照下一个构造函数开工。
        /// <paramref name="segment"/> 是这个回合在 gym-config.json 里的那一段（调用方按段名查来）。
        /// 举例：回合 validation-bear、段是 2022-01-01～2022-12-31、环境首尾正好是这一段 → 开工。
        /// 为什么要核：免得有人把测试段的环境挂上熊市的名字（2026-12-03 定，W28 67B「先做」第 2 条）。
        /// 出错：段名和回合名不同、环境首尾和这一段不同时抛 ArgumentException，写明两边；其余同下。
        /// </summary>
        public ArenaRoundFeed(ArenaRound round, SegmentSpec segment, TradingEnv agentEnv, ModelTrainingSettings training)
            : this(round, CheckDates(round, segment, agentEnv), training)
        {
        }

        /// <summary>
        /// 这个构造函数不核日期，只给上一个构造函数和 Core 的测试用。
        /// 它先查条件，再在同一个环境上把对手「永远 50%」整段跑完。
        /// 对手用智能体环境的币、分段、开局现金、观测档和手续费（Baselines.RunConstantMix50 的做法）。
        /// 出错：不是旋钮模式、一天的根数或档位和对手不同、手续费不是观战那一份、环境不在段首时，
        /// 抛 ArgumentException，写明两边的数，不开始走。
        /// 读到训练设置而环境的三样设置和它对不上时，也抛 ArgumentException。
        /// </summary>
        internal ArenaRoundFeed(ArenaRound round, TradingEnv agentEnv, ModelTrainingSettings training)
        {
            Round = round ?? throw new ArgumentNullException(nameof(round));
            this.agentEnv = agentEnv ?? throw new ArgumentNullException(nameof(agentEnv));
            Training = training ?? throw new ArgumentNullException(nameof(training));
            List<string> problems = StartProblems(agentEnv, training);
            if (problems.Count > 0)
                throw new ArgumentException($"the arena cannot start the round {round}: {string.Join("; ", problems)}");

            // 对手每走完一天，趁账户还停在那一天收盘时记下仓位；别的数走完后从曲线和成交里取
            OpponentMetrics = Baselines.RunConstantMix50(agentEnv, agentEnv.Cost, out opponentEnv,
                (env, step) => opponentSteps.Add((env.StepCount, step.Hours, env.Account.PositionRatio(env.CurrentClose))));
            var peak = new CurvePeak();
            foreach ((int stepEnd, int hours, double position) in opponentSteps)
                opponentDays.Add(SideDay(opponentEnv, stepEnd, hours, peak, position));
            ThresholdValue = ArenaScore.ThresholdValue(round.Threshold, OpponentMetrics.TotalReturn, OpponentMetrics.MaxDrawdown);
        }

        /// <summary>
        /// 观战用的手续费：费率 0.001、固定费 0、滑点 0，和评估流水里拿来比的那几行同一个费率。
        /// 为什么只认这一份：观战要和评估比得上（W28 66B 第 4 节「观战用的手续费」）。
        /// </summary>
        public static CostModel Cost() => new CostModel(CostModel.DefaultFeeRate, 0, 0);

        /// <summary>这一回合是哪一个。</summary>
        public ArenaRound Round { get; }
        /// <summary>模型训练时的奖励设置，也就是「得分怎么算的」说明。</summary>
        public ModelTrainingSettings Training { get; }
        /// <summary>对手这一回合整段的成绩，和直接调 Baselines.RunConstantMix50 逐位相同。</summary>
        public EpisodeMetrics OpponentMetrics { get; }
        /// <summary>对手每小时的总资产曲线（开局一个值，之后每小时一个）。</summary>
        public IReadOnlyList<double> OpponentCurve => opponentEnv.EquityCurve;
        /// <summary>这一回合的门槛数值，开局就知道：回撤线是对手的最深回撤，收益线是对手的收益，回暖是 null。</summary>
        public double? ThresholdValue { get; }
        /// <summary>对手一共走了几天；智能体走完时天数必须和它一样。</summary>
        public int OpponentDayCount => opponentDays.Count;
        /// <summary>
        /// 这一回合第一天第一根小时 K 线的开盘价，开局就知道（取自对手走过的 K 线）。
        /// 第一天从 2022-01-01 01:00 那根开始：00:00 那根收盘时做决定，从下一根起成交。
        /// 举例：2022 熊市 → 约 46,656（不是 00:00 那根的开盘 46,217）。
        /// </summary>
        public double FirstOpen
        {
            get
            {
                (int stepEnd, int hours, _) = opponentSteps[0];
                return opponentEnv.Series[CandlesOf(opponentEnv, stepEnd, hours).first].Open;
            }
        }

        /// <summary>
        /// 这一回合最后一天最后一根小时 K 线的收盘价，开局就知道。
        /// 举例：2022 熊市 → 约 16,542。
        /// </summary>
        public double LastClose
        {
            get
            {
                (int stepEnd, int hours, _) = opponentSteps[opponentSteps.Count - 1];
                return opponentEnv.Series[CandlesOf(opponentEnv, stepEnd, hours).last].Close;
            }
        }

        /// <summary>这个函数回答这一局是不是陪 <paramref name="env"/> 这个环境走的。</summary>
        public bool Walks(TradingEnv env) => ReferenceEquals(env, agentEnv);
        /// <summary>智能体已经走过的天，按顺序。</summary>
        public IReadOnlyList<ArenaDay> Days => days;

        /// <summary>
        /// 这个函数在智能体做完一次旋钮决策后调，记下这一天。
        /// <paramref name="observation"/> 是模型这一步做决定时看到的那串数，这里拷贝一份。
        /// 每天得分 = 这一步的 Reward，累计得分 = 环境的 RewardSum；读不到训练设置时两样都留空。
        /// 出错：天数多于对手、这一天的 K 线范围和对手的不一样、观测长度不对时抛 InvalidOperationException。
        /// </summary>
        public ArenaDay RecordDay(IReadOnlyList<float> observation, DialStepResult step)
        {
            int number = days.Count;
            if (number >= opponentDays.Count)
                throw new InvalidOperationException($"the agent walked day {number + 1}, but the opponent has only {opponentDays.Count} days");
            if (observation == null || observation.Count != agentEnv.ObservationSize)
                throw new InvalidOperationException($"day {number + 1}: the observation has {observation?.Count ?? 0} numbers, " +
                                                    $"the observation set {agentEnv.ObservationSet.Name()} has {agentEnv.ObservationSize}");
            int stepEnd = agentEnv.StepCount;
            (int firstCandle, int lastCandle) = CandlesOf(agentEnv, stepEnd, step.Hours);
            (int opponentEnd, int opponentHours, _) = opponentSteps[number];
            (int opponentFirst, int opponentLast) = CandlesOf(opponentEnv, opponentEnd, opponentHours);
            if (firstCandle != opponentFirst || lastCandle != opponentLast)
                throw new InvalidOperationException($"day {number + 1}: the agent walked candles {firstCandle}..{lastCandle}, " +
                                                    $"the opponent {opponentFirst}..{opponentLast}");

            ArenaSideDay agent = SideDay(agentEnv, stepEnd, step.Hours, agentPeak, agentEnv.Account.PositionRatio(agentEnv.CurrentClose));
            var day = new ArenaDay
            {
                Number = number,
                Date = agentEnv.Series.OpenTimeUtc(firstCandle).Date,
                FirstCandle = firstCandle,
                LastCandle = lastCandle,
                Agent = agent,
                Opponent = opponentDays[number],
                Level = step.Level,
                Target = step.Target,
                Changed = step.Changed,
                PreviousLevel = number == 0 ? -1 : days[number - 1].Level,
                Reward = Training.Known ? step.Reward : (double?)null,
                RewardSum = Training.Known ? agentEnv.RewardSum : (double?)null,
                VerdictSoFar = ArenaScore.Judge(Round.Threshold, agent.Return, agent.MaxDrawdown,
                    OpponentMetrics.TotalReturn, OpponentMetrics.MaxDrawdown),
                Observation = Array.AsReadOnly(Copy(observation)),
            };
            SetPrices(day, agentEnv);
            day.Overtook = number > 0 && day.AgentAhead != days[number - 1].AgentAhead;
            days.Add(day);
            return day;
        }

        /// <summary>
        /// 这个函数在智能体走完这一回合后调，交出成绩单：两边的收益和最深回撤就是最后一天那两个数。
        /// 出错：智能体还没走完、或天数和对手不同时抛 InvalidOperationException，不悄悄截齐。
        /// </summary>
        public ArenaRoundScore Finish()
        {
            if (!agentEnv.Done) throw new InvalidOperationException($"the round {Round} is not over yet ({days.Count} days so far)");
            if (days.Count != opponentDays.Count)
                throw new InvalidOperationException($"the agent walked {days.Count} days, the opponent {opponentDays.Count}");
            ArenaDay last = days[days.Count - 1];
            return new ArenaRoundScore(Round, last.Agent.Return, last.Agent.MaxDrawdown, last.Opponent.Return, last.Opponent.MaxDrawdown);
        }

        /// <summary>
        /// 这个函数在智能体走完这一回合后调，交出结算页要的整张单子。
        /// 成绩单同 <see cref="Finish"/>；两边的年底资产、买卖笔数、手续费取 Metrics.From，和评估流水同一份。
        /// 换档次数取各自环境的 DialChanges。
        /// 出错：同 <see cref="Finish"/>。
        /// </summary>
        public ArenaRoundReport Report()
        {
            ArenaRoundScore score = Finish();
            var agent = new ArenaSideResult(Metrics.From(agentEnv), agentEnv.DialChanges, score.AgentScore);
            var opponent = new ArenaSideResult(OpponentMetrics, opponentEnv.DialChanges, score.OpponentScore);
            return new ArenaRoundReport(score, agent, opponent);
        }

        /// <summary>
        /// 这个函数在智能体还没走这一回合时，先把对手跑完。
        /// 它交出门槛、天数和首尾价格。
        /// 新环境照 <paramref name="template"/>（智能体某一回合的环境）的币、K 线、开局现金。
        /// 观测档、旋钮和链上数据也照它；日子用 <paramref name="segment"/> 那一段。
        /// 新环境按评估方式开局，再照常开一份数据。
        /// 对手只看这些，所以门槛和这一回合真开局时跑出来的逐位相同（有测试）。
        /// 为什么要先跑：开场和任务栏一开始就要写三个回合的门槛（2026-12-03 定，W28 67C 派活会话裁决第 2 条）。
        /// 出错：段和回合对不上、条件不对时抛 ArgumentException，同构造函数。
        /// </summary>
        public static ArenaRoundFeed Preview(ArenaRound round, SegmentSpec segment, TradingEnv template)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            TradingEnv env = TradingEnv.ForSegment(template.Series, template.Rules, segment, template.InitialCash, 0, 0,
                template.ObservationSet, template.Dial, template.OnChain);
            env.ResetForEvaluation(0, Cost());
            return new ArenaRoundFeed(round, segment, env, ModelTrainingSettings.Unknown("a preview walks only the rival"));
        }

        /// <summary>
        /// 这个函数列出不能开工的原因（英文，写明两边的数）；没有问题时返回空表。
        /// 为什么要求和对手一样的根数和档位：第三到五轮都是 24 根、30/50/70%，不同就不是这一轮的模型（W28 66B 第 7 节第 8 条）。
        /// </summary>
        static List<string> StartProblems(TradingEnv env, ModelTrainingSettings training)
        {
            var problems = new List<string>();
            if (env.Dial == null)
            {
                problems.Add($"the agent uses the action mode {env.ActionMode.Name()}, the arena needs {ActionMode.Dial.Name()}");
                return problems;
            }
            if (env.Dial.DecisionHours != Baselines.OpponentDecisionHours)
                problems.Add($"the agent decides every {env.Dial.DecisionHours} candles, the opponent every {Baselines.OpponentDecisionHours}");
            if (!SameLevels(env.Dial.Levels, Baselines.OpponentLevels))
                problems.Add($"the agent's levels are {LevelsText(env.Dial.Levels)}, the opponent's {LevelsText(Baselines.OpponentLevels)}");
            CostModel cost = Cost();
            if (env.Cost == null || env.Cost.FeeRate != cost.FeeRate || env.Cost.FixedFee != cost.FixedFee || env.Cost.Slippage != cost.Slippage)
                problems.Add($"the agent's costs are {env.Cost?.ToString() ?? "not set"}, the arena uses {cost}");
            if (env.Account == null || env.StepCount != 0 || !env.Evaluation || env.StartIndex != env.FirstDecisionIndex)
                problems.Add("the agent's environment must be reset for evaluation and not stepped yet");
            if (training.Known && (env.RiskAversion != training.RiskAversion || env.DrawdownPenalty != training.DrawdownPenalty ||
                                   env.OpponentReward != training.OpponentReward))
                problems.Add($"the environment runs with risk {env.RiskAversion}, drawdown {env.DrawdownPenalty}, opponent reward " +
                             $"{env.OpponentReward}; the model was trained with risk {training.RiskAversion}, drawdown " +
                             $"{training.DrawdownPenalty}, opponent reward {training.OpponentReward}");
            return problems;
        }

        /// <summary>
        /// 这个函数核环境的首尾 K 线是不是这个回合那一段的首尾，对得上就原样交回环境。
        /// 出错：回合或环境为空、段名不是回合名、首尾不同时抛异常，写明两边。
        /// </summary>
        static TradingEnv CheckDates(ArenaRound round, SegmentSpec segment, TradingEnv env)
        {
            if (round == null) throw new ArgumentNullException(nameof(round));
            if (env == null) throw new ArgumentNullException(nameof(env));
            if (segment.Name != round.Name)
                throw new ArgumentException($"the segment {segment} is not the round {round}");
            int first = segment.FirstIndex(env.Series), last = segment.LastIndex(env.Series);
            if (env.First != first || env.Last != last)
                throw new ArgumentException($"the agent's environment walks candles {env.First}..{env.Last}, " +
                                            $"the round {segment} is candles {first}..{last}");
            return env;
        }

        /// <summary>
        /// 这个函数算一边到第 <paramref name="stepEnd"/> 小时为止的账。
        /// 收益和最深回撤交给 Metrics 对这一段曲线算，当前回撤交给 EpisodeDrawdown.Of。
        /// 举例：曲线 10,000、11,000、10,450 → 收益 0.045，最深回撤 0.05，当前回撤 0.05。
        /// </summary>
        static ArenaSideDay SideDay(TradingEnv env, int stepEnd, int hours, CurvePeak peak, double position)
        {
            IReadOnlyList<double> curve = env.EquityCurve;
            var upToToday = new CurvePrefix(curve, stepEnd + 1);
            double equity = curve[stepEnd];
            var trades = new List<TradeRecord>();
            foreach (TradeRecord trade in env.Trades)
                if (trade.Step >= stepEnd - hours && trade.Step < stepEnd) trades.Add(trade);
            return new ArenaSideDay(equity, Metrics.TotalReturn(upToToday), Metrics.MaxDrawdown(upToToday),
                EpisodeDrawdown.Of(peak.Through(curve, stepEnd), equity), position, trades.AsReadOnly());
        }

        /// <summary>这个函数回答走到第 <paramref name="stepEnd"/> 小时的这一步走过的第一根和最后一根 K 线下标。</summary>
        static (int first, int last) CandlesOf(TradingEnv env, int stepEnd, int hours) =>
            (env.StartIndex + stepEnd - hours + 1, env.StartIndex + stepEnd);

        /// <summary>这个函数把这一天走过的几根小时 K 线合成开高低收。</summary>
        static void SetPrices(ArenaDay day, TradingEnv env)
        {
            day.Open = env.Series[day.FirstCandle].Open;
            day.Close = env.Series[day.LastCandle].Close;
            double high = double.MinValue, low = double.MaxValue;
            for (int i = day.FirstCandle; i <= day.LastCandle; i++)
            {
                high = Math.Max(high, env.Series[i].High);
                low = Math.Min(low, env.Series[i].Low);
            }
            day.High = high;
            day.Low = low;
        }

        /// <summary>这个函数拷贝一份观测，免得调用方后来改了原数组。</summary>
        static float[] Copy(IReadOnlyList<float> source)
        {
            var copy = new float[source.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = source[i];
            return copy;
        }

        /// <summary>这个函数回答两组档位是不是逐个相同。</summary>
        static bool SameLevels(IReadOnlyList<double> a, IReadOnlyList<double> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>这个函数把档位写成一行，例如 "0.3, 0.5, 0.7"。</summary>
        static string LevelsText(IReadOnlyList<double> levels)
        {
            var parts = new List<string>();
            foreach (double level in levels) parts.Add(level.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(", ", parts);
        }
    }
}
