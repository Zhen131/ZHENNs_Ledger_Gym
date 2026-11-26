using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Market;

namespace Gym.Core.Env
{
    /// <summary>
    /// 在 candle [First, Last] 上走的一个交易 episode，纯 C#。Unity 里的 Agent 只是包在这个类外面的一层壳。
    ///
    /// 在决策下标 t，Agent 看到的 candle 截止到第 t 根的 close；订单在第 t + 1 根的 open 成交；
    /// reward 比较第 t 根 close 时和第 t + 1 根 close 时的 equity。随机性只来自传给
    /// <see cref="ResetForTraining"/> 的 seed。
    ///
    /// 两种动作模式（<see cref="ActionMode"/>）：下单模式（默认，没给 <see cref="DialSettings"/>）每小时一个 <see cref="Step"/>；
    /// 旋钮模式一次 <see cref="StepDial"/> 选一个目标档位，然后连走 <see cref="DialSettings.DecisionHours"/> 根，每根按
    /// <see cref="Rebalancer"/> 定单子、交给同一个 <see cref="Step"/> 执行（记账、成交、得分、截断都不另写）。
    /// </summary>
    public sealed class TradingEnv
    {
        public const double DefaultInitialCash = 10_000;
        public const int TrainingEpisodeLength = 720;
        public const double DefaultRandomInitialPositionShare = 0.5;

        readonly List<double> equityCurve = new List<double>();
        readonly List<TradeRecord> trades = new List<TradeRecord>();

        /// <param name="episodeLength">每个训练 episode 的小时数（step 数）；为 0 时一直运行到分段结束。</param>
        /// <param name="observationSet">Agent 看到哪一档观测；它的历史长度决定最早能决策的下标。默认 base。</param>
        /// <param name="dial">旋钮模式的档位、决策根数和带宽；为 null（默认）时是下单模式。</param>
        /// <param name="onChain">BTC 链上日数据，只有 long-chain 用。这一档没给数据时抛 ArgumentException。
        /// 段里任何一个决策下标要用的日子缺数据，也抛它，消息写明缺什么。
        /// 在建环境时就查，不等到写观测。别的档给不给都一样。</param>
        public TradingEnv(CandleSeries series, SymbolRules rules, int first, int last,
            double initialCash = DefaultInitialCash, int episodeLength = TrainingEpisodeLength,
            double randomInitialPositionShare = DefaultRandomInitialPositionShare,
            ObservationSet observationSet = ObservationSet.Base, DialSettings dial = null, OnChainDaily onChain = null)
        {
            Series = series ?? throw new ArgumentNullException(nameof(series));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            int history = observationSet.HistoryLength(); // 不是已知的观测集时在这里就抛异常
            if (first < 0 || last >= series.Count || first >= last)
                throw new ArgumentOutOfRangeException(nameof(first), $"Need 0 <= first < last < {series.Count}, got [{first}, {last}].");
            if (Math.Max(first, history) >= last)
                throw new ArgumentOutOfRangeException(nameof(last), $"Segment [{first}, {last}] has no step after index {history}.");
            if (!(initialCash > 0) || double.IsInfinity(initialCash))
                throw new ArgumentOutOfRangeException(nameof(initialCash), initialCash, "Must be a finite value > 0.");
            if (episodeLength < 0) throw new ArgumentOutOfRangeException(nameof(episodeLength), episodeLength, "Must be >= 0.");
            if (!(randomInitialPositionShare >= 0 && randomInitialPositionShare <= 1))
                throw new ArgumentOutOfRangeException(nameof(randomInitialPositionShare), randomInitialPositionShare, "Must be in [0, 1].");

            First = first;
            Last = last;
            ObservationSet = observationSet;
            InitialCash = initialCash;
            EpisodeLength = episodeLength;
            RandomInitialPositionShare = randomInitialPositionShare;
            Dial = dial;
            if (observationSet == ObservationSet.LongChain)
            {
                List<string> problems = OnChainProblems(series, FirstDecisionIndex, last, onChain);
                if (problems.Count > 0) throw new ArgumentException(string.Join("; ", problems), nameof(onChain));
            }
            OnChain = onChain;
        }

        /// <summary>建在一个日期分段的 candle 上的环境。</summary>
        public static TradingEnv ForSegment(CandleSeries series, SymbolRules rules, SegmentSpec segment,
            double initialCash = DefaultInitialCash, int episodeLength = TrainingEpisodeLength,
            double randomInitialPositionShare = DefaultRandomInitialPositionShare,
            ObservationSet observationSet = ObservationSet.Base, DialSettings dial = null, OnChainDaily onChain = null)
        {
            int first = segment.FirstIndex(series);
            int last = segment.LastIndex(series);
            if (first < 0 || last < 0 || !segment.IsInside(series))
                throw new ArgumentException($"Segment {segment} is outside the data.", nameof(segment));
            return new TradingEnv(series, rules, first, last, initialCash, episodeLength, randomInitialPositionShare, observationSet, dial,
                onChain);
        }

        /// <summary>
        /// 这个函数查 long-chain 用到的链上数齐不齐。
        /// 范围是决策下标 <paramref name="firstDecision"/>～<paramref name="lastDecision"/>，含两头。
        /// 含局尾那一根，因为局尾也要写观测。
        /// 齐了返回空表；不齐返回每一条缺什么（英文）。
        /// 没有数据时返回一条「没有链上数据」。建环境前，配置载入和 Agent 也用它先查一遍。
        /// </summary>
        public static List<string> OnChainProblems(CandleSeries series, int firstDecision, int lastDecision, OnChainDaily onChain)
        {
            if (onChain == null)
                return new List<string> { $"the observation set {ObservationSet.LongChain.Name()} needs on-chain data, and there is none" };
            return onChain.ProblemsForRange(series, firstDecision, lastDecision);
        }

        /// <summary>BTC 链上日数据；只有 long-chain 用到，别的档可能是 null。两个对手新建环境时原样带过去。</summary>
        public OnChainDaily OnChain { get; }

        public CandleSeries Series { get; }
        public SymbolRules Rules { get; }
        public int First { get; }
        public int Last { get; }
        public double InitialCash { get; }
        /// <summary>每个训练 episode 的 step 数；为 0 时一直运行到分段结束。</summary>
        public int EpisodeLength { get; }
        public double RandomInitialPositionShare { get; }
        /// <summary>Agent 看到哪一档观测。</summary>
        public ObservationSet ObservationSet { get; }
        /// <summary>这一档每一步写几个数（<see cref="WriteObservation"/> 要的数组长度）。</summary>
        public int ObservationSize => ObservationSet.Size();
        /// <summary>这一档的历史长度：base 32，其余各档 2160。</summary>
        public int HistoryLength => ObservationSet.HistoryLength();
        /// <summary>最早能决策的下标：max(<see cref="First"/>, <see cref="HistoryLength"/>)。评估从这里开始，训练起点不早于它。</summary>
        public int FirstDecisionIndex => Math.Max(First, HistoryLength);

        /// <summary>旋钮模式的档位、决策根数和带宽；下单模式下为 null。</summary>
        public DialSettings Dial { get; }
        /// <summary>有 <see cref="Dial"/> 时是旋钮模式，否则是下单模式。</summary>
        public ActionMode ActionMode => Dial == null ? ActionMode.Orders : ActionMode.Dial;

        public Account Account { get; private set; }
        public CostModel Cost { get; private set; }
        /// <summary>本局的风险系数 λ（见 <see cref="RewardFunction"/>）：由三个 Reset* 设，默认 0（得分就是原得分）。</summary>
        public double RiskAversion { get; private set; }
        /// <summary>
        /// 本局的回撤系数（见 <see cref="RewardFunction.DrawdownPenalty"/>）：由三个 Reset* 设，默认 0。
        /// 它和风险系数 <see cref="RiskAversion"/> 是两个东西：这个罚本局最深回撤加深，那个罚亏钱的小时。
        /// </summary>
        public double DrawdownPenalty { get; private set; }
        public int Seed { get; private set; }
        public bool Evaluation { get; private set; }

        /// <summary>Agent 刚刚看到 close 的那根 candle 的下标。</summary>
        public int CurrentIndex { get; private set; }
        public int StartIndex { get; private set; }
        public int StepCount { get; private set; }
        public int StepsSinceTrade { get; private set; }
        public bool StartedWithCoin { get; private set; }
        public bool Done { get; private set; }
        public EndReason EndReason { get; private set; }

        /// <summary>起始 candle close 时的 equity，然后是每个 step 之后的 equity。</summary>
        public IReadOnlyList<double> EquityCurve => equityCurve;
        public IReadOnlyList<TradeRecord> Trades => trades;
        /// <summary>走完之后账户仍然持有 coin 的 step 个数。</summary>
        public int HoldingSteps { get; private set; }
        public int ClippedRewards { get; private set; }
        /// <summary>本局得分之和（每一步原得分减罚款）。</summary>
        public double RewardSum { get; private set; }
        /// <summary>本局罚款累计：Σ λ × min(r, 0)²。λ = 0 时为 0。</summary>
        public double RiskPenaltySum { get; private set; }
        /// <summary>本局罚款大于 0 的步数（λ = 0 时为 0，亏损但 λ = 0 的步不算）。</summary>
        public int RiskPenaltySteps { get; private set; }
        /// <summary>
        /// 本局回撤罚分之和：Σ 回撤系数 × 100 × 每小时最深回撤加深的量。
        /// 它恒等于回撤系数 × 100 × 本局最深回撤。
        /// 举例：系数 0.5，本局最深回撤 15% → 7.5。系数 0 时为 0。
        /// </summary>
        public double DrawdownPenaltySum { get; private set; }
        /// <summary>现在离本局最高总资产跌了多少，[0, 1]。和 long 档 40 号（价格离 90 天最高收盘价多远）不是一回事。</summary>
        public double EpisodeDrawdownNow => episodeDrawdown.Current;
        /// <summary>本局到目前为止最深的总资产回撤，[0, 1]，只升不降；和 Metrics.MaxDrawdown(EquityCurve) 相同。</summary>
        public double EpisodeMaxDrawdown => episodeDrawdown.Max;

        readonly EpisodeDrawdown episodeDrawdown = new EpisodeDrawdown();
        int dialDecisions;
        int lastDecisionHours;

        /// <summary>本局决策了几次：旋钮模式是 <see cref="StepDial"/> 的次数；下单模式每小时一次，等于 <see cref="StepCount"/>。</summary>
        public int Decisions => Dial == null ? StepCount : dialDecisions;
        /// <summary>最后一次决策走了几根：旋钮模式通常是决策根数，段尾或局尾不足时是剩下的根数；下单模式是 1（还没走时 0）。</summary>
        public int LastDecisionHours => Dial == null ? (StepCount > 0 ? 1 : 0) : lastDecisionHours;
        /// <summary>本局换档的次数：这一步的目标和上一步不同的次数，第一步不算。下单模式下为 0。</summary>
        public int DialChanges { get; private set; }
        /// <summary>旋钮模式下最近一次选的档位；还没决策时（和下单模式下）为 −1。</summary>
        public int CurrentLevel { get; private set; } = -1;

        public double CurrentClose => Series.CloseAt(CurrentIndex);
        public double CurrentEquity => Account.Equity(Series.CloseAt(CurrentIndex));

        public bool BuyEnabled => ActionCodec.BuyEnabled(RequireAccount(), Series.CloseAt(CurrentIndex));
        public bool SellEnabled => ActionCodec.SellEnabled(RequireAccount(), Series.CloseAt(CurrentIndex));

        /// <summary>
        /// 开始一个训练 episode：起点在 [max(First, 历史长度), Last − EpisodeLength] 里随机取
        /// （EpisodeLength 为 0 时上限是 Last − 1）；并且以 <see cref="RandomInitialPositionShare"/> 的概率，
        /// 让 equity 里随机的一部分一开始就是 coin（不收 fee）。<paramref name="riskAversion"/> 是本局的风险系数，默认 0。
        /// <paramref name="drawdownPenalty"/> 是本局的回撤系数（[0, 5]），默认 0；它不碰随机数。
        /// </summary>
        public void ResetForTraining(int seed, CostModel cost, double riskAversion = 0, double drawdownPenalty = 0)
        {
            RewardFunction.CheckRiskAversion(riskAversion);
            RewardFunction.CheckDrawdownPenalty(drawdownPenalty);
            Cost = cost ?? throw new ArgumentNullException(nameof(cost));
            RiskAversion = riskAversion;
            DrawdownPenalty = drawdownPenalty;
            Seed = seed;
            Evaluation = false;

            int lo = FirstDecisionIndex;
            double cash = InitialCash;
            long units = 0;
            double avgCost = 0;

            int hi = EpisodeLength > 0 ? Last - EpisodeLength : Last - 1;
            if (hi < lo)
                throw new InvalidOperationException(
                    $"Segment [{First}, {Last}] is too short for a {EpisodeLength}-step episode.");
            // 先打散：System.Random 用相近的 seed，会给出同一个序列平移后的副本。
            var random = new Random(SeedMixer.Mix(seed));
            int start = random.Next(lo, hi + 1);
            bool holdCoin = random.NextDouble() < RandomInitialPositionShare;
            double share = random.NextDouble();
            if (holdCoin)
            {
                // 旋钮模式：用第三次抽到的数选一档，按那一档的比例带币（下单模式取数的次序和次数不变）
                if (Dial != null) share = Dial.Levels[Math.Min((int)(share * Dial.Levels.Count), Dial.Levels.Count - 1)];
                double price = Series.CloseAt(start);
                units = (long)decimal.Floor((decimal)(share * InitialCash) / (decimal)price / Rules.StepSize);
                if (units > 0)
                {
                    cash = InitialCash - (double)(units * Rules.StepSize * (decimal)price);
                    if (cash < 0) cash = 0;
                    avgCost = price;
                }
            }

            StartEpisode(start, cash, units, avgCost);
        }

        /// <summary>
        /// 开始一个评估 episode：从 max(First, 历史长度) 开始（base 是 32，其余各档是 2160），全是现金，一直运行到 Last。
        /// 没有任何随机；seed 只记在 <see cref="Seed"/> 里。<paramref name="riskAversion"/> 是本局的风险系数，默认 0。
        /// <paramref name="drawdownPenalty"/> 是本局的回撤系数（[0, 5]），默认 0。
        /// </summary>
        public void ResetForEvaluation(int seed, CostModel cost, double riskAversion = 0, double drawdownPenalty = 0)
        {
            RewardFunction.CheckRiskAversion(riskAversion);
            RewardFunction.CheckDrawdownPenalty(drawdownPenalty);
            Cost = cost ?? throw new ArgumentNullException(nameof(cost));
            RiskAversion = riskAversion;
            DrawdownPenalty = drawdownPenalty;
            Seed = seed;
            Evaluation = true;
            StartEpisode(FirstDecisionIndex, InitialCash, 0, 0);
        }

        /// <summary>
        /// 按评估的方式从选定的 candle 开始：全是现金，没有随机，一直运行到 <see cref="Last"/>。
        /// Play scene 用它。<paramref name="riskAversion"/> 是本局的风险系数，默认 0。
        /// <paramref name="drawdownPenalty"/> 是本局的回撤系数（[0, 5]），默认 0。
        /// </summary>
        public void Reset(CostModel cost, int startIndex, double riskAversion = 0, double drawdownPenalty = 0)
        {
            int lo = FirstDecisionIndex;
            if (startIndex < lo || startIndex >= Last)
                throw new ArgumentOutOfRangeException(nameof(startIndex), startIndex, $"Must be in [{lo}, {Last - 1}].");
            RewardFunction.CheckRiskAversion(riskAversion);
            RewardFunction.CheckDrawdownPenalty(drawdownPenalty);
            Cost = cost ?? throw new ArgumentNullException(nameof(cost));
            RiskAversion = riskAversion;
            DrawdownPenalty = drawdownPenalty;
            Seed = 0;
            Evaluation = true;
            StartEpisode(startIndex, InitialCash, 0, 0);
        }

        /// <summary>用 <see cref="Cost"/> 开户，并把每个按 episode 计数的计数器清零。</summary>
        void StartEpisode(int startIndex, double cash, long coinUnits, double avgCost)
        {
            Account = new Account(Rules, Cost, cash, coinUnits, avgCost);
            StartIndex = startIndex;
            CurrentIndex = startIndex;
            StepCount = 0;
            StepsSinceTrade = 0;
            StartedWithCoin = coinUnits > 0;
            Done = false;
            EndReason = EndReason.None;
            HoldingSteps = 0;
            ClippedRewards = 0;
            RewardSum = 0;
            RiskPenaltySum = 0;
            RiskPenaltySteps = 0;
            DrawdownPenaltySum = 0;
            dialDecisions = 0;
            lastDecisionHours = 0;
            DialChanges = 0;
            CurrentLevel = -1;
            trades.Clear();
            equityCurve.Clear();
            equityCurve.Add(CurrentEquity);
            episodeDrawdown.Reset(equityCurve[0]);
        }

        /// <summary>
        /// 按 <see cref="ObservationSet"/> 写 <see cref="ObservationSize"/> 个数。本局回撤取决策时刻（第 t 根收盘）的值，
        /// long-dd、long-chain 用到；链上数只有 long-chain 用到。
        /// </summary>
        public void WriteObservation(float[] dst, int offset = 0) =>
            ObservationBuilder.Write(ObservationSet, Series, CurrentIndex, RequireAccount(), StepsSinceTrade,
                episodeDrawdown.Current, episodeDrawdown.Max, OnChain, dst, offset);

        /// <summary>
        /// 执行一个 action。被 action mask 挡掉、却仍然发过来的选择（例如来自键盘），记为一笔被拒绝的订单。
        /// </summary>
        public StepResult Step(TradeAction action, float continuousAction)
        {
            Account account = RequireAccount();
            if (Done) throw new InvalidOperationException("The episode is over; call Reset.");
            if ((int)action < 0 || (int)action >= ActionCodec.BranchSize)
                throw new ArgumentOutOfRangeException(nameof(action), (int)action, "Must be 0, 1 or 2.");

            double closeNow = Series.CloseAt(CurrentIndex);
            double equityBefore = account.Equity(closeNow);
            double fillBase = Series.OpenAt(CurrentIndex + 1);
            double fraction = ActionCodec.Fraction(continuousAction);
            bool traded = PlaceOrder(account, action, fraction, closeNow, fillBase, out bool rejected, out Fill fill);

            if (traded)
            {
                trades.Add(new TradeRecord(StepCount, CurrentIndex + 1, action, fraction, fill));
                StepsSinceTrade = 0;
            }
            else
            {
                StepsSinceTrade++;
            }

            CurrentIndex++;
            StepCount++;
            if (account.CoinUnits > 0) HoldingSteps++;

            double equityAfter = account.Equity(Series.CloseAt(CurrentIndex));
            double reward = RewardFunction.Compute(equityBefore, equityAfter, RiskAversion, out bool clipped, out double penalty);
            if (clipped) ClippedRewards++;
            // 回撤罚分在上面的得分之外再减，不截断，也不算进「被截」（W26 91B 第 1 节）。
            // 系数 0 时罚分是 0，减 0 不改变任何一位，得分和改动前逐位相同。
            double maxBefore = episodeDrawdown.Max;
            episodeDrawdown.Update(equityAfter);
            double drawdownPenalty = RewardFunction.DrawdownPenalty(maxBefore, episodeDrawdown.Max, DrawdownPenalty);
            reward -= drawdownPenalty;
            RewardSum += reward;
            RiskPenaltySum += penalty;
            if (penalty > 0) RiskPenaltySteps++;
            DrawdownPenaltySum += drawdownPenalty;
            equityCurve.Add(equityAfter);

            EndReason reason = EndReasonAfterStep();
            Done = reason != EndReason.None;
            EndReason = reason;
            return new StepResult(reward, clipped, Done, reason, traded, rejected);
        }

        /// <summary>
        /// 旋钮模式的一步：选第 <paramref name="level"/> 档为目标，然后连走 <see cref="DialSettings.DecisionHours"/> 根
        /// （局或段剩下的不足时走完剩下的就结束）。每根在它收盘时按 <see cref="Rebalancer"/> 定买、卖或不动，被 action mask
        /// 挡住的改成不动，交给 <see cref="Step"/> 执行。得分是这些小时得分之和。
        /// </summary>
        public DialStepResult StepDial(int level)
        {
            Account account = RequireAccount();
            if (Dial == null) throw new InvalidOperationException("StepDial needs an environment in dial mode.");
            if (Done) throw new InvalidOperationException("The episode is over; call Reset.");
            double target = ActionCodec.DialTarget(Dial.Levels, level);

            bool changed = dialDecisions > 0 && level != CurrentLevel;
            if (changed) DialChanges++;
            dialDecisions++;
            CurrentLevel = level;

            double reward = 0;
            int hours = 0, clipped = 0;
            bool traded = false, rejected = false;
            StepResult hour;
            do
            {
                double close = Series.CloseAt(CurrentIndex);
                (TradeAction action, double fraction) = Rebalancer.Order(target, account.Cash, account.Quantity * close, Dial.Band);
                if ((action == TradeAction.Buy && !BuyEnabled) || (action == TradeAction.Sell && !SellEnabled))
                    action = TradeAction.Hold;
                hour = Step(action, action == TradeAction.Hold ? 0f : ActionCodec.FromFraction(fraction));
                reward += hour.Reward;
                hours++;
                if (hour.RewardClipped) clipped++;
                traded |= hour.Traded;
                rejected |= hour.Rejected;
            } while (!hour.Done && hours < Dial.DecisionHours);

            lastDecisionHours = hours;
            return new DialStepResult(level, target, changed, hours, reward, clipped, traded, rejected, hour.Done, hour.Reason);
        }

        /// <summary>
        /// 把买入或卖出发给账户，以 <paramref name="fillBase"/> 为基准成交。按 <paramref name="closeNow"/>
        /// 被 action mask 禁止的选择不会到达账户，记为被拒绝。返回有没有订单成交。
        /// </summary>
        bool PlaceOrder(Account account, TradeAction action, double fraction, double closeNow, double fillBase,
            out bool rejected, out Fill fill)
        {
            fill = default;
            rejected = false;
            if (action == TradeAction.Hold) return false;
            if (!ActionCodec.IsEnabled(action, account, closeNow))
            {
                account.RecordRejection();
                rejected = true;
                return false;
            }
            bool traded = action == TradeAction.Buy
                ? account.TryBuy(fraction, fillBase, out fill)
                : account.TrySell(fraction, fillBase, out fill);
            rejected = !traded;
            return traded;
        }

        /// <summary>刚走完的这个 step 之后 episode 为什么结束；不结束时为 <see cref="EndReason.None"/>。</summary>
        EndReason EndReasonAfterStep()
        {
            if (!Evaluation && EpisodeLength > 0 && StepCount >= EpisodeLength) return EndReason.EpisodeLength;
            if (CurrentIndex >= Last) return EndReason.SegmentEnd;
            return EndReason.None;
        }

        Account RequireAccount() =>
            Account ?? throw new InvalidOperationException("Call Reset before using the environment.");
    }
}
