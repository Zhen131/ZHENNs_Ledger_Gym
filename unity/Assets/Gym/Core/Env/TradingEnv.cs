// 这个文件管一局交易怎么走：怎么开局、每小时怎么成交和得分、什么时候结束。
// 它是纯 C#，不碰 Unity；TradingAgent.cs 只是包在外面的一层壳。
// 它不管记账细节（Account.cs）、模型看到哪些数（ObservationBuilder.cs）。
// 得分公式在 RewardFunction.cs，旋钮模式的调仓规则在 Rebalancer.cs。
// 第五轮的对手账户在 OpponentAccount.cs，它和模型共用这里的定单和成交两段。
// 一条决定：看完第 t 根收盘才下单，按第 t + 1 根开盘价成交，不偷看后面。
// 2026-10-01 定（RL 课程方案第 4 节 F-13）。

using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Market;

namespace Gym.Core.Env
{
    /// <summary>
    /// 这个类是一局交易的环境，在第 First～Last 根小时 K 线上走。
    /// 在决策下标 t，模型只看到第 t 根收盘为止的 K 线。
    /// 订单按第 t + 1 根的开盘价成交。
    /// 得分比较第 t 根收盘时和第 t + 1 根收盘时的总资产。
    /// 随机只来自传给 <see cref="ResetForTraining"/> 的种子 seed。
    /// 下单模式（默认，没给 <see cref="DialSettings"/>）每小时走一个 <see cref="Step"/>。
    /// 旋钮模式 dial 一次 <see cref="StepDial"/> 选一档目标仓位，再连走若干小时。
    /// 这几小时每根按 <see cref="Rebalancer"/> 定单子，交给同一个 Step 执行。
    /// 所以记账、成交、得分、截断都只写一份。
    /// </summary>
    public sealed class TradingEnv
    {
        /// <summary>
        /// 开局现金的默认值：10,000 USDT。
        /// 为什么是这个数：2026-10-01 定（RL 课程方案第 4 节 F-05）。
        /// 方案没写理由。（这是猜的，日志里没写，要核。）整数好算账。
        /// </summary>
        public const double DefaultInitialCash = 10_000;
        /// <summary>
        /// 下单模式一局训练的小时数：720，也就是 30 天。
        /// 为什么是 720：2026-10-01 定（RL 课程方案第 4 节 F-05）。
        /// 方案没写理由。（这是猜的，日志里没写，要核。）一个月够看出涨跌。
        /// </summary>
        public const int TrainingEpisodeLength = 720;
        /// <summary>
        /// 训练开局先带一部分币的概率：0.5，一半的局全是现金、一半先带币。
        /// 为什么：2026-10-01 定（RL 课程方案第 4 节 F-05）。
        /// 随机开局仓位也是为了争取加分项 4「随机部件」（同一方案第 6 节）。
        /// </summary>
        public const double DefaultRandomInitialPositionShare = 0.5;

        readonly List<double> equityCurve = new List<double>();
        readonly List<TradeRecord> trades = new List<TradeRecord>();

        /// <summary>
        /// 这个构造函数建一局的环境，先把参数查一遍。
        /// 出错：分段太短或下标越界时抛 ArgumentOutOfRangeException。
        /// </summary>
        /// <param name="episodeLength">一局训练走几小时；为 0 时一直走到分段结束。</param>
        /// <param name="observationSet">模型看哪一档观测；它的历史长度决定最早能决策的下标。默认 base。</param>
        /// <param name="dial">旋钮模式的档位、每次决策走几根和带宽；为 null（默认）时是下单模式。</param>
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

        /// <summary>
        /// 这个函数在一个日期分段上建环境：先把分段的日期换成 K 线下标，再交给构造函数。
        /// 出错：分段超出数据时抛 ArgumentException。
        /// </summary>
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
        /// 没有数据时返回一条「没有链上数据」。
        /// 建环境前，配置载入 GymConfigLoader 也用它先查一遍。
        /// </summary>
        public static List<string> OnChainProblems(CandleSeries series, int firstDecision, int lastDecision, OnChainDaily onChain)
        {
            if (onChain == null)
                return new List<string> { $"the observation set {ObservationSet.LongChain.Name()} needs on-chain data, and there is none" };
            return onChain.ProblemsForRange(series, firstDecision, lastDecision);
        }

        /// <summary>BTC 链上日数据；只有 long-chain 用到，别的档可能是 null。两个对手新建环境时原样带过去。</summary>
        public OnChainDaily OnChain { get; }

        /// <summary>这一局走的小时 K 线。</summary>
        public CandleSeries Series { get; }
        /// <summary>这只币的下单规则：最小单金额、币数最小单位。</summary>
        public SymbolRules Rules { get; }
        /// <summary>分段第一根 K 线的下标。</summary>
        public int First { get; }
        /// <summary>分段最后一根 K 线的下标；走到它就结束。</summary>
        public int Last { get; }
        /// <summary>每局开局的总资产（USDT），默认 10,000。</summary>
        public double InitialCash { get; }
        /// <summary>一局训练走几小时；为 0 时一直走到分段结束。旋钮模式下也按小时数算。</summary>
        public int EpisodeLength { get; }
        /// <summary>训练开局先带币的概率，默认 0.5。评估开局不看它。</summary>
        public double RandomInitialPositionShare { get; }
        /// <summary>模型看哪一档观测 observation。</summary>
        public ObservationSet ObservationSet { get; }
        /// <summary>这一档每一步写几个数（<see cref="WriteObservation"/> 要的数组长度）。</summary>
        public int ObservationSize => ObservationSet.Size();
        /// <summary>这一档的历史长度：base 32，其余各档 2160。</summary>
        public int HistoryLength => ObservationSet.HistoryLength();
        /// <summary>
        /// 最早能决策的下标：<see cref="First"/> 和 <see cref="HistoryLength"/> 里大的那个。
        /// 举例：分段从 100 开始、long 档 → 答 2160。评估从这里开始，训练起点不早于它。
        /// </summary>
        public int FirstDecisionIndex => Math.Max(First, HistoryLength);

        /// <summary>旋钮模式的档位、每次决策走几根和带宽；下单模式下为 null。</summary>
        public DialSettings Dial { get; }
        /// <summary>有 <see cref="Dial"/> 时是旋钮模式，否则是下单模式。</summary>
        public ActionMode ActionMode => Dial == null ? ActionMode.Orders : ActionMode.Dial;

        /// <summary>这一局的账户：现金和持币。每次开局新开一个。</summary>
        public Account Account { get; private set; }
        /// <summary>这一局的手续费和滑点，开局时定下，一局里不变。</summary>
        public CostModel Cost { get; private set; }
        /// <summary>本局的风险系数 λ（见 <see cref="RewardFunction"/>）：由三个 Reset* 设，默认 0（得分就是原得分）。</summary>
        public double RiskAversion { get; private set; }
        /// <summary>
        /// 本局的回撤系数（见 <see cref="RewardFunction.DrawdownPenalty"/>）：由三个 Reset* 设，默认 0。
        /// 它和风险系数 <see cref="RiskAversion"/> 是两个东西：这个罚本局最深回撤加深，那个罚亏钱的小时。
        /// </summary>
        public double DrawdownPenalty { get; private set; }
        /// <summary>
        /// 本局第五轮的开关开没开：开着时每小时的原得分换成比对手多赚了多少。
        /// 由三个 Reset* 设，默认关；关着时得分和第四轮逐位相同。
        /// </summary>
        public bool OpponentReward { get; private set; }
        /// <summary>本局对手「永远 50%」的账户；开关关着时是 null。</summary>
        public OpponentAccount Opponent { get; private set; }
        /// <summary>这一局的种子 seed；评估局和试玩局记 0 或传进来的数，不拿来抽随机数。</summary>
        public int Seed { get; private set; }
        /// <summary>这一局是不是评估局（试玩局也算）：评估局不看局长，走到段尾。</summary>
        public bool Evaluation { get; private set; }

        /// <summary>模型刚刚看到收盘的那根 K 线的下标，也就是决策下标 t。</summary>
        public int CurrentIndex { get; private set; }
        /// <summary>这一局开局那根 K 线的下标。</summary>
        public int StartIndex { get; private set; }
        /// <summary>这一局已经走了几小时。</summary>
        public int StepCount { get; private set; }
        /// <summary>离上一笔成交过了几小时；成交那一小时清零。</summary>
        public int StepsSinceTrade { get; private set; }
        /// <summary>这一局开局时手里有没有币。</summary>
        public bool StartedWithCoin { get; private set; }
        /// <summary>这一局结束了没有。结束后再走会抛异常。</summary>
        public bool Done { get; private set; }
        /// <summary>这一局为什么结束：走满局长、走到段尾，或还没结束。</summary>
        public EndReason EndReason { get; private set; }

        /// <summary>总资产曲线：开局那根收盘时的总资产，然后每走一小时一个值。</summary>
        public IReadOnlyList<double> EquityCurve => equityCurve;
        /// <summary>这一局成交的每一笔买卖，按时间排。</summary>
        public IReadOnlyList<TradeRecord> Trades => trades;
        /// <summary>走完一小时后手里还有币的小时数。</summary>
        public int HoldingSteps { get; private set; }
        /// <summary>原得分（开关开着时是相对得分）被截在 ±1 的小时数。</summary>
        public int ClippedRewards { get; private set; }
        /// <summary>本局得分之和（每一步原得分或相对得分，减罚款）。</summary>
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
        /// <summary>
        /// 最后一次决策走了几根：旋钮模式通常是每次决策的根数。
        /// 段尾或局尾不足时，是剩下的根数。
        /// 下单模式是 1，还没走时是 0。
        /// </summary>
        public int LastDecisionHours => Dial == null ? (StepCount > 0 ? 1 : 0) : lastDecisionHours;
        /// <summary>本局换档的次数：这一步的目标和上一步不同的次数，第一步不算。下单模式下为 0。</summary>
        public int DialChanges { get; private set; }
        /// <summary>旋钮模式下最近一次选的档位；还没决策时（和下单模式下）为 −1。</summary>
        public int CurrentLevel { get; private set; } = -1;

        /// <summary>决策下标 t 那根的收盘价。</summary>
        public double CurrentClose => Series.CloseAt(CurrentIndex);
        /// <summary>按决策下标 t 那根收盘价算的总资产：现金加持币市值。</summary>
        public double CurrentEquity => Account.Equity(Series.CloseAt(CurrentIndex));

        /// <summary>此刻能不能买：规矩见 <see cref="ActionCodec.BuyEnabled"/>。还没开局时抛 InvalidOperationException。</summary>
        public bool BuyEnabled => ActionCodec.BuyEnabled(RequireAccount(), Series.CloseAt(CurrentIndex));
        /// <summary>此刻能不能卖：规矩见 <see cref="ActionCodec.SellEnabled"/>。还没开局时抛 InvalidOperationException。</summary>
        public bool SellEnabled => ActionCodec.SellEnabled(RequireAccount(), Series.CloseAt(CurrentIndex));

        /// <summary>
        /// 这个函数开一局训练：起点在 [最早决策下标, Last − 局长] 里随机取（局长为 0 时上限 Last − 1）。
        /// 再按 <see cref="RandomInitialPositionShare"/> 的概率让总资产里随机一部分一开始就是币，不收手续费。
        /// 旋钮模式下带币的局随机选一档仓位开局。
        /// 举例：段 100～1000、base 档、局长 720 → 起点在 100～280 里随机。
        /// 举例：带币比例抽到 0.3、开局收盘价 20,000 → 带 0.15 个币，现金剩 7,000。
        /// 为什么随机开局：2026-10-01 定（RL 课程方案第 4 节 F-05）。
        /// 旋钮模式随机选一档：2026-10-21 定（W22 22A 第三节第 4 条）。
        /// 开关 <paramref name="opponentReward"/> 开着时，对手带一样多的币开局，抽随机数的次序和次数不变。
        /// 出错：分段太短放不下一局时抛 InvalidOperationException；系数不合规矩时抛 ArgumentOutOfRangeException。
        /// 开关的出错见 <see cref="SetEpisodeTerms"/>。
        /// </summary>
        public void ResetForTraining(int seed, CostModel cost, double riskAversion = 0, double drawdownPenalty = 0,
            bool opponentReward = false)
        {
            SetEpisodeTerms(cost, riskAversion, drawdownPenalty, opponentReward, seed, evaluation: false);

            int lo = FirstDecisionIndex;
            double cash = InitialCash;
            long units = 0;
            double avgCost = 0;

            int hi = EpisodeLength > 0 ? Last - EpisodeLength : Last - 1;
            if (hi < lo)
                throw new InvalidOperationException(
                    $"Segment [{First}, {Last}] is too short for a {EpisodeLength}-step episode.");
            // 先打散：System.Random 用相近的种子，会给出同一个序列平移后的副本。
            // 2026-10-01 定（RL 课程方案第 5 节 N-02）。
            var random = new Random(SeedMixer.Mix(seed));
            int start = random.Next(lo, hi + 1);
            bool holdCoin = random.NextDouble() < RandomInitialPositionShare;
            double share = random.NextDouble();
            if (holdCoin)
            {
                // 旋钮模式：用第三次抽到的数选一档，按那一档的比例带币。
                // 下单模式抽数的次序和次数不变，老的训练局照样能重现。
                // 举例：三档、抽到 0.6 → 选第 1 档，带 50% 的币。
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
        /// 这个函数开一局评估：从最早决策下标开始，全是现金，一直走到 Last。
        /// 最早决策下标：base 档至少 32，其余各档至少 2160。
        /// 没有任何随机；seed 只记在 <see cref="Seed"/> 里。
        /// 为什么全现金、从段首走到段尾：2026-10-01 定（RL 课程方案第 4 节 F-05）。
        /// 出错：系数不合规矩时抛 ArgumentOutOfRangeException，cost 为 null 时抛 ArgumentNullException。
        /// </summary>
        public void ResetForEvaluation(int seed, CostModel cost, double riskAversion = 0, double drawdownPenalty = 0,
            bool opponentReward = false)
        {
            SetEpisodeTerms(cost, riskAversion, drawdownPenalty, opponentReward, seed, evaluation: true);
            StartEpisode(FirstDecisionIndex, InitialCash, 0, 0);
        }

        /// <summary>
        /// 这个函数按评估的方式从选定的那根 K 线开局：全是现金，没有随机，一直走到 <see cref="Last"/>。
        /// 试玩场景 Play 和编辑器里的试玩工具用它。
        /// 出错：起点不在 [最早决策下标, Last − 1] 里时抛 ArgumentOutOfRangeException。
        /// </summary>
        public void Reset(CostModel cost, int startIndex, double riskAversion = 0, double drawdownPenalty = 0,
            bool opponentReward = false)
        {
            int lo = FirstDecisionIndex;
            if (startIndex < lo || startIndex >= Last)
                throw new ArgumentOutOfRangeException(nameof(startIndex), startIndex, $"Must be in [{lo}, {Last - 1}].");
            SetEpisodeTerms(cost, riskAversion, drawdownPenalty, opponentReward, seed: 0, evaluation: true);
            StartEpisode(startIndex, InitialCash, 0, 0);
        }

        /// <summary>
        /// 这个函数给三种开局共用：先查两个系数和第五轮的开关，再记下本局的条件。
        /// 记下的有：成本、系数、开关、seed 和是不是评估。
        /// 为什么开关只在旋钮模式能开：2026-12-02 定（W28 75A 第四节第 6 条）。
        /// 为什么开着时风险系数要是 0：75A 第二节第 1 条只定了 λ 保持 0。
        /// 相对得分上怎么罚亏钱的小时没有定义，2026-12-03 定（W28 76B 第 1 节）。
        /// 出错：系数不合规矩、或开关开着而 λ 不是 0 时抛 ArgumentOutOfRangeException。
        /// 开关开着而不是旋钮模式时抛 InvalidOperationException；cost 为 null 时抛 ArgumentNullException。
        /// </summary>
        void SetEpisodeTerms(CostModel cost, double riskAversion, double drawdownPenalty, bool opponentReward, int seed,
            bool evaluation)
        {
            RewardFunction.CheckRiskAversion(riskAversion);
            RewardFunction.CheckDrawdownPenalty(drawdownPenalty);
            if (opponentReward && Dial == null)
                throw new InvalidOperationException("The opponent reward only works in the dial action mode.");
            if (opponentReward && riskAversion != 0)
                throw new ArgumentOutOfRangeException(nameof(riskAversion), riskAversion,
                    "Must be 0 when the opponent reward is on.");
            Cost = cost ?? throw new ArgumentNullException(nameof(cost));
            RiskAversion = riskAversion;
            DrawdownPenalty = drawdownPenalty;
            OpponentReward = opponentReward;
            Seed = seed;
            Evaluation = evaluation;
        }

        /// <summary>
        /// 这个函数用 <see cref="Cost"/> 开户，并把这一局的计数器全部清零。
        /// 开关开着时，再给对手开一个现金、持币、均价都一样的账户。
        /// </summary>
        void StartEpisode(int startIndex, double cash, long coinUnits, double avgCost)
        {
            Account = new Account(Rules, Cost, cash, coinUnits, avgCost);
            Opponent = OpponentReward
                ? new OpponentAccount(new Account(Rules, Cost, cash, coinUnits, avgCost), Series.CloseAt(startIndex))
                : null;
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
        /// 这个函数按 <see cref="ObservationSet"/> 写 <see cref="ObservationSize"/> 个数到 dst。
        /// 本局回撤取决策时刻（第 t 根收盘）的值，long-dd、long-chain 用到；链上数只有 long-chain 用到。
        /// </summary>
        public void WriteObservation(float[] dst, int offset = 0) =>
            ObservationBuilder.Write(ObservationSet, Series, CurrentIndex, RequireAccount(), StepsSinceTrade,
                episodeDrawdown.Current, episodeDrawdown.Max, OnChain, dst, offset);

        /// <summary>
        /// 这个函数走一小时：在第 t + 1 根开盘成交，按第 t + 1 根收盘算得分，再看这局结束没有。
        /// 被挡住却仍然发过来的买卖（例如键盘），记一笔被拒单，当作不动。
        /// 举例：现金 10,000、空仓、手续费 0.1%，选买、a = 0，也就是比例 0.5。
        /// 第 t + 1 根开盘 20,000：买到 0.24975 个币，花 4,995，手续费 4.995。
        /// 第 t + 1 根收盘 20,200：总资产约 10,044.96 → 答得分约 0.449。
        /// 为什么被拒单不扣分：2026-10-01 定（RL 课程方案第 4 节 F-02）。
        /// 第五轮开关开着时，对手也在同一根上走一小时，得分换成相对得分。
        /// 出错：这局已结束或还没开局时抛 InvalidOperationException；选择不是 0～2 时抛 ArgumentOutOfRangeException。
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
            // 对手只读到第 t 根收盘、按第 t + 1 根开盘成交，和模型一样不偷看
            (double opponentBefore, double opponentAfter) = Opponent?.StepHour(Series, CurrentIndex) ?? (0d, 0d);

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
            double penalty = 0;
            bool clipped;
            double reward = Opponent == null
                ? RewardFunction.Compute(equityBefore, equityAfter, RiskAversion, out clipped, out penalty)
                : RewardFunction.Relative(equityBefore, equityAfter, opponentBefore, opponentAfter, out clipped);
            if (clipped) ClippedRewards++;
            // 回撤罚分在上面的得分之外再减，不截断，也不算进「被截」。
            // 2026-11-26 定（W26 91B 第 1 节）。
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
        /// 这个函数是旋钮模式的一步：选第 <paramref name="level"/> 档为目标仓位，再连走若干小时。
        /// 走几小时看 <see cref="DialSettings.DecisionHours"/>，局或段剩下的不足时走完就结束。
        /// 每根在收盘时按 <see cref="Rebalancer"/> 定买、卖或不动，被挡住的改成不动，交给 <see cref="Step"/>。
        /// 得分是这些小时得分之和。
        /// 举例：选 50% 档、全是现金 10,000、带宽 0.05、每次 24 根。
        /// 第一小时买入现金的一半；之后仓位偏离不超过 5 个点就不动 → 答 24 小时得分相加。
        /// 为什么一天一次、得分求和：2026-10-21 定（W22 22A 第二节第 5、8 条）。
        /// 出错：不是旋钮模式或这局已结束时抛 InvalidOperationException；档位越界时抛 ArgumentOutOfRangeException。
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
                (TradeAction action, float continuous) =
                    RebalanceOrder(account, target, Dial.Band, Series.CloseAt(CurrentIndex));
                hour = Step(action, continuous);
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
        /// 这个函数按目标仓位给一个账户定这一小时的单：买、卖或不动，和交给 Step 的连续数。
        /// 先用 <see cref="Rebalancer.Order"/> 定，再把被遮罩挡住的买卖改成不动。
        /// 遮罩看的是这个账户自己，价格是第 t 根收盘。
        /// 模型的旋钮模式和第五轮的对手都走这一段，规矩只写一份。
        /// 举例：目标 50%、全现金 10,000、带宽 0.05 → 答买，比例 0.5 换成的连续数 0。
        /// </summary>
        internal static (TradeAction action, float continuous) RebalanceOrder(Account account, double target, double band,
            double close)
        {
            (TradeAction action, double fraction) = Rebalancer.Order(target, account.Cash, account.Quantity * close, band);
            if ((action == TradeAction.Buy && !ActionCodec.BuyEnabled(account, close)) ||
                (action == TradeAction.Sell && !ActionCodec.SellEnabled(account, close)))
                action = TradeAction.Hold;
            return (action, action == TradeAction.Hold ? 0f : ActionCodec.FromFraction(fraction));
        }

        /// <summary>
        /// 这个函数把买或卖交给账户，按 <paramref name="fillBase"/>（第 t + 1 根开盘价）成交。
        /// 按 <paramref name="closeNow"/> 判断被挡住的选择不到账户，记为被拒。
        /// 账户自己拒了（例如不够最小单）也算被拒。返回有没有成交。
        /// 模型和第五轮的对手都走这一段。
        /// </summary>
        internal static bool PlaceOrder(Account account, TradeAction action, double fraction, double closeNow, double fillBase,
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

        /// <summary>
        /// 这个函数说刚走完这一小时后这局为什么结束；不结束时为 <see cref="EndReason.None"/>。
        /// 训练局走满局长就结束；评估局不看局长，走到段尾才结束。
        /// </summary>
        EndReason EndReasonAfterStep()
        {
            if (!Evaluation && EpisodeLength > 0 && StepCount >= EpisodeLength) return EndReason.EpisodeLength;
            if (CurrentIndex >= Last) return EndReason.SegmentEnd;
            return EndReason.None;
        }

        /// <summary>这个函数取这一局的账户；还没开局时抛 InvalidOperationException。</summary>
        Account RequireAccount() =>
            Account ?? throw new InvalidOperationException("Call Reset before using the environment.");
    }
}
