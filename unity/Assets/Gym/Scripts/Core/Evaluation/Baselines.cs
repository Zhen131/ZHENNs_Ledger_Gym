// 这个文件管对照组和对手：买入持有、一直拿现金、随机、三条规则线、两个旋钮对手。
// 它们都按评估的方式走同一个 TradingEnv，成交和手续费和模型完全一样。
// 它不管指标怎么算（Metrics.cs），也不管评估流水怎么写（EvaluationLog.cs）。
// 一条决定：两个对手的参数写死在这里，不读配置，改模型的档位不会动到对手。
// 2026-10-21 定（W22 22A 第二节第 4 条）。
// 第五轮训练时的对手账户（OpponentAccount.cs）也读这里的中档和带宽。

using System;
using System.Collections.Generic;
using Gym.Core.Accounting;
using Gym.Core.Env;
using Gym.Core.Market;

namespace Gym.Core.Evaluation
{
    /// <summary>
    /// 这个类是评估时拿来和模型比的那些策略。
    /// 每个 Run 函数从段首走到段尾，交回这一段的指标（收益、最大回撤等）。
    /// 对照组和三条规则线：2026-10-01、2026-10-20 定（RL 课程方案第 4 节 F-11、第 3 节 D-29）。
    /// </summary>
    public static class Baselines
    {
        /// <summary>买入持有在评估流水里的名字：第一小时全买，之后不动。</summary>
        public const string BuyAndHoldName = "buy_and_hold";
        /// <summary>一直拿现金在评估流水里的名字。</summary>
        public const string CashName = "cash";
        /// <summary>随机策略在评估流水里的名字。</summary>
        public const string RandomName = "random";
        /// <summary>规则线「过去 90 天涨才持有」在评估流水里的名字。</summary>
        public const string MomentumName = "momentum_90d";
        /// <summary>规则线「1 周均线在 1 月均线之上才持有」在评估流水里的名字。</summary>
        public const string SmaCrossName = "sma_cross";
        /// <summary>规则线「按波动率调仓」在评估流水里的名字。</summary>
        public const string VolTargetName = "vol_target";
        /// <summary>第三轮的对手「永远 50%」在评估流水里的名字：旋钮永远拧在 50% 那档。</summary>
        public const string ConstantMix50Name = "constant_mix_50";
        /// <summary>第三轮的对手在评估流水里的名字：过去 90 天涨了拧到 70%、否则拧到 30%，每天一次。</summary>
        public const string DialMomentumName = "dial_momentum_90d";

        /// <summary>
        /// momentum_90d 往回比的距离：2160 根小时线，即 90 天。
        /// 为什么 90 天：2026-10-20 定（RL 课程方案第 3 节 D-29）。
        /// </summary>
        public const int MomentumLookback = 2160;
        /// <summary>sma_cross 的快线：过去 168 小时（1 周）的收盘均值。2026-10-20 定（RL 课程方案第 3 节 D-29）。</summary>
        public const int FastWindow = 168;
        /// <summary>sma_cross 的慢线：过去 720 小时（30 天）的收盘均值。2026-10-20 定（RL 课程方案第 3 节 D-29）。</summary>
        public const int SlowWindow = 720;
        /// <summary>vol_target 算波动率用的小时收益个数：720，即 30 天。</summary>
        public const int VolatilityWindow = 720;
        /// <summary>
        /// vol_target 的目标：每小时收益的标准差 0.45%。
        /// 为什么是这个数：2026-10-20 定（RL 课程方案第 3 节 D-29），方案没写理由。
        /// （这是猜的，日志里没写，要核。）
        /// </summary>
        public const double TargetHourlyVolatility = 0.0045;
        /// <summary>波动率的下限 1e-6：小于它时按它算，免得除以 0。</summary>
        public const double MinVolatility = 1e-6;
        /// <summary>
        /// 三条规则线的带宽 0.10：仓位离目标超过 10 个点才调仓。调仓规则本身在 <see cref="Rebalancer"/>。
        /// 第三轮沿用 10 个点不变：2026-10-21 定（W22 22A 第六节「规则」一行）。
        /// 当初为什么是 0.10：（这是猜的，日志里没写，要核。）
        /// </summary>
        public const double RebalanceBand = 0.10;

        // ---- 两个对手的固定参数，2026-10-21 定（W22 22A 第二节第 4 条）。
        //      它们是对手自己的，不读配置、不读环境参数；
        //      模型的档位、带宽、决策根数在配置里，那边怎么改都不影响这里。

        /// <summary>
        /// 两个对手的调仓带宽：5 个点。2026-10-21 定（W22 22A 第二节第 4 条，固定）。
        /// 第五轮训练时减去的对手（OpponentAccount）也用它，不另写 0.05（W28 75A 第四节第 5 条）。
        /// </summary>
        public const double OpponentBand = 0.05;
        /// <summary>两个对手每次决策走几根小时 K 线：24，即每天一次。2026-10-21 定（W22 22A 第二节第 4 条，固定）。</summary>
        public const int OpponentDecisionHours = 24;
        /// <summary>两个对手的低档：币占总资产 30%。2026-10-21 定（W22 22A 第二节第 4 条，固定）。</summary>
        public const double OpponentLowLevel = 0.3;
        /// <summary>
        /// 两个对手的中档：50%。2026-10-21 定（W22 22A 第二节第 4 条，固定）。
        /// 第五轮训练时减去的对手「永远 50%」就拧在这一档（W28 75A 第四节第 5 条）。
        /// </summary>
        public const double OpponentMiddleLevel = 0.5;
        /// <summary>两个对手的高档：70%。2026-10-21 定（W22 22A 第二节第 4 条，固定）。</summary>
        public const double OpponentHighLevel = 0.7;
        /// <summary>dial_momentum_90d 往回比的距离：2160 根小时线，即 90 天。2026-10-21 定（W22 22A 第二节第 4 条，固定）。</summary>
        public const int DialMomentumLookback = 2160;

        /// <summary>两个对手的档位：0.3、0.5、0.7（下标 0、1、2）。</summary>
        public static IReadOnlyList<double> OpponentLevels { get; } =
            Array.AsReadOnly(new[] { OpponentLowLevel, OpponentMiddleLevel, OpponentHighLevel });

        /// <summary>
        /// 这个函数跑买入持有：第一小时用全部现金买入，然后一直不动到段尾。
        /// 举例：现金 10,000、开盘 20,000、手续费 0.1% → 第一小时买到约 0.4995 个币，之后不动。
        /// </summary>
        public static EpisodeMetrics RunBuyAndHold(TradingEnv env, CostModel cost)
        {
            env.ResetForEvaluation(0, cost);
            env.Step(TradeAction.Buy, ActionCodec.FromFraction(1));
            while (!env.Done) env.Step(TradeAction.Hold, 0f);
            return Metrics.From(env);
        }

        /// <summary>这个函数跑一直拿现金：整段都不动，总资产始终是开局的数。</summary>
        public static EpisodeMetrics RunCash(TradingEnv env, CostModel cost)
        {
            env.ResetForEvaluation(0, cost);
            while (!env.Done) env.Step(TradeAction.Hold, 0f);
            return Metrics.From(env);
        }

        /// <summary>
        /// 这个函数跑随机策略：每小时在遮罩此刻允许的选择里均匀地挑一个。
        /// 再在 [0, 1] 里均匀地取一个比例。
        /// 随机数来自 <c>System.Random(SeedMixer.Mix(seed))</c>，每小时正好取两个数：先取选择，再取比例。
        /// 举例：空仓、现金够 → 在不动和买之间二选一。
        /// 为什么跑很多个种子：随机策略一次说明不了什么，方案定跑 100 个种子。
        /// 2026-10-01 定（RL 课程方案第 4 节 F-11）。
        /// </summary>
        public static EpisodeMetrics RunRandom(TradingEnv env, CostModel cost, int seed)
        {
            // 先打散：System.Random 用 seed 0、1、2 …，会给出同一个序列平移后的副本。
            var random = new Random(SeedMixer.Mix(seed));
            var choices = new List<TradeAction>(ActionCodec.BranchSize);
            env.ResetForEvaluation(seed, cost);
            while (!env.Done)
            {
                choices.Clear();
                choices.Add(TradeAction.Hold);
                if (env.BuyEnabled) choices.Add(TradeAction.Buy);
                if (env.SellEnabled) choices.Add(TradeAction.Sell);
                TradeAction branch = choices[random.Next(choices.Count)];
                double fraction = random.NextDouble();
                env.Step(branch, ActionCodec.FromFraction(fraction));
            }
            return Metrics.From(env);
        }

        // ---- 三条简单规则。每小时决策一次，目标仓位只看决策下标 t 及之前的收盘价（不前视）。

        /// <summary>这个函数跑 momentum_90d：过去 90 天涨了就满仓，否则空仓。目标见 <see cref="MomentumTarget"/>。</summary>
        public static EpisodeMetrics RunMomentum(TradingEnv env, CostModel cost) => RunRule(env, cost, MomentumTarget);

        /// <summary>这个函数跑 sma_cross：1 周均线在 1 月均线之上就满仓，否则空仓。</summary>
        public static EpisodeMetrics RunSmaCross(TradingEnv env, CostModel cost) => RunRule(env, cost, SmaCrossTarget);

        /// <summary>这个函数跑 vol_target：目标仓位 = min(1, 0.0045 ÷ 过去 720 根小时收益的标准差)。</summary>
        public static EpisodeMetrics RunVolTarget(TradingEnv env, CostModel cost) => RunRule(env, cost, VolTargetTarget);

        /// <summary>
        /// 这个函数回答 momentum_90d 在决策下标 t 的目标仓位：c[t] 大于 c[t − 2160] 时为 1，否则为 0。
        /// t − 2160 不在数据里时为 0。
        /// 举例：c[t] = 30,000、c[t − 2160] = 25,000 → 答 1。
        /// </summary>
        public static double MomentumTarget(CandleSeries series, int t)
        {
            if (t - MomentumLookback < 0) return 0;
            return series.CloseAt(t) > series.CloseAt(t - MomentumLookback) ? 1 : 0;
        }

        /// <summary>
        /// 这个函数回答 sma_cross 在决策下标 t 的目标仓位。
        /// c[t − 167 … t] 的均值大于 c[t − 719 … t] 的均值时为 1，否则为 0；不够 720 根收盘价时为 0。
        /// 举例：1 周均值 20,500、1 月均值 20,000 → 答 1。
        /// </summary>
        public static double SmaCrossTarget(CandleSeries series, int t)
        {
            if (t - (SlowWindow - 1) < 0) return 0;
            return MeanClose(series, t, FastWindow) > MeanClose(series, t, SlowWindow) ? 1 : 0;
        }

        /// <summary>
        /// 这个函数回答 vol_target 在决策下标 t 的目标仓位：min(1, 0.0045 ÷ σ)。
        /// σ 是 <see cref="HourlyVolatility"/>，小于 1e-6 时按 1e-6 算。
        /// 不够 720 个小时收益（要 c[t − 720 … t]）时为 0。
        /// 举例：σ = 0.009 → 答 0.5；σ = 0.003 → 1.5 封顶，答 1。
        /// </summary>
        public static double VolTargetTarget(CandleSeries series, int t)
        {
            if (t - VolatilityWindow < 0) return 0;
            double sigma = Math.Max(MinVolatility, HourlyVolatility(series, t, VolatilityWindow));
            return Math.Min(1, TargetHourlyVolatility / sigma);
        }

        /// <summary>
        /// 这个函数算小时收益 ln(c[i] ÷ c[i − 1]) 的总体标准差（除以 n），i = t − n + 1 … t，共 n 个。
        /// 举例：n 个收益一半是 +0.01、一半是 −0.01 → 答 0.01。
        /// 出错：t − n 小于 0 或 n 小于 1 时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double HourlyVolatility(CandleSeries series, int t, int n)
        {
            if (n < 1 || t - n < 0) throw new ArgumentOutOfRangeException(nameof(t), t, $"Need t - n >= 0 and n >= 1 (n = {n}).");
            double sum = 0;
            for (int i = t - n + 1; i <= t; i++) sum += Math.Log(series.CloseAt(i) / series.CloseAt(i - 1));
            double mean = sum / n;
            double squares = 0;
            for (int i = t - n + 1; i <= t; i++)
            {
                double d = Math.Log(series.CloseAt(i) / series.CloseAt(i - 1)) - mean;
                squares += d * d;
            }
            return Math.Sqrt(squares / n);
        }

        /// <summary>
        /// 这个函数是三条规则线共用的下单规则：转给 <see cref="Rebalancer.Order"/>，带宽 0.10。
        /// p = 币值 ÷ 总资产。目标 − p 大于 0.10 时买，比例（占现金）= min(1, (目标 − p) × 总资产 ÷ 现金)。
        /// p − 目标大于 0.10 时卖，比例（占持币）= min(1, (p − 目标) ÷ p)；其余不动，比例 0。
        /// 举例：目标 1、现金 10,000、没有币 → 答买，比例 1。
        /// </summary>
        public static (TradeAction action, double fraction) RuleOrder(double target, double cash, double coinValue) =>
            Rebalancer.Order(target, cash, coinValue, RebalanceBand);

        /// <summary>
        /// 这个函数按一条规则从段首走到段尾：每小时用目标仓位和 <see cref="RuleOrder"/> 定下单。
        /// 被遮罩挡住的买或卖改成不动；比例经 <see cref="ActionCodec.FromFraction"/> 交给环境。
        /// 出错：<paramref name="target"/> 为 null 时抛 ArgumentNullException。
        /// </summary>
        public static EpisodeMetrics RunRule(TradingEnv env, CostModel cost, Func<CandleSeries, int, double> target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            env.ResetForEvaluation(0, cost);
            while (!env.Done)
            {
                int t = env.CurrentIndex;
                double close = env.Series.CloseAt(t);
                Account account = env.Account;
                (TradeAction action, double fraction) =
                    RuleOrder(target(env.Series, t), account.Cash, account.Quantity * close);
                if ((action == TradeAction.Buy && !env.BuyEnabled) || (action == TradeAction.Sell && !env.SellEnabled))
                    action = TradeAction.Hold;
                env.Step(action, action == TradeAction.Hold ? 0f : ActionCodec.FromFraction(fraction));
            }
            return Metrics.From(env);
        }

        // ---- 两个对手。都在旋钮模式的机制上跑（每 24 根决策一次、调仓规则带宽 5 个点），费率由调用方给。

        /// <summary>
        /// 这个函数跑对手 constant_mix_50：每次决策都选 50% 那一档。
        /// 它用对手自己的固定参数新建一个旋钮环境来跑。
        /// 新环境沿用 <paramref name="env"/> 的币、K 线、分段、开局现金和观测档。
        /// <paramref name="env"/> 本身不动，它的动作模式、档位和带宽都不看。
        /// 为什么要这个对手：两道及格线就是它在真实环境里的成绩，赢了它才算学会。
        /// 2026-10-21 定（W22 22A 第一节、追加节追-1）。
        /// </summary>
        public static EpisodeMetrics RunConstantMix50(TradingEnv env, CostModel cost) => RunConstantMix50(env, cost, out _);

        /// <summary>这个函数同上，另交出跑过的那个旋钮环境（成交、总资产曲线、换档次数都在里面）。</summary>
        public static EpisodeMetrics RunConstantMix50(TradingEnv env, CostModel cost, out TradingEnv dialEnv) =>
            RunOpponent(env, cost, ConstantMix50Level, out dialEnv, null);

        /// <summary>
        /// 这个函数同上，另在对手每走完一天（一次决策）后叫一次 <paramref name="afterDecision"/>。
        /// 交给它的是跑对手的那个环境和这一步的结果，观战按天取对手的仓位、换档、成交。
        /// 为什么不另写一遍对手的走法：观战和评估要是同一段代码（W28 66B 第 2.4 节）。
        /// 带不带它，对手的成绩逐位相同；它只能读，不该改环境。
        /// </summary>
        public static EpisodeMetrics RunConstantMix50(TradingEnv env, CostModel cost, out TradingEnv dialEnv,
            Action<TradingEnv, DialStepResult> afterDecision) =>
            RunOpponent(env, cost, ConstantMix50Level, out dialEnv, afterDecision);

        /// <summary>
        /// 这个函数跑对手 dial_momentum_90d：c[t] 大于 c[t − 2160] 时选 70% 那档，否则选 30% 那档。
        /// t − 2160 不在数据里时选 30%。环境的建法同 <see cref="RunConstantMix50(TradingEnv, CostModel)"/>。
        /// 为什么要这个对手：它用的信号正是模型看到的一个数。
        /// 模型连它都赢不了，就说明没从那个数里学到东西。
        /// 2026-10-21 定（W22 22A 第二节第 4 条）。
        /// </summary>
        public static EpisodeMetrics RunDialMomentum(TradingEnv env, CostModel cost) => RunDialMomentum(env, cost, out _);

        /// <summary>这个函数同上，另交出跑过的那个旋钮环境。</summary>
        public static EpisodeMetrics RunDialMomentum(TradingEnv env, CostModel cost, out TradingEnv dialEnv) =>
            RunOpponent(env, cost, DialMomentumLevel, out dialEnv, null);

        /// <summary>这个函数回答 constant_mix_50 在任何下标选的档：50% 那一档，下标 1。</summary>
        public static int ConstantMix50Level(CandleSeries series, int t) => 1;

        /// <summary>
        /// 这个函数回答 dial_momentum_90d 在决策下标 t 选的档，只读 t 及之前。
        /// 涨了选 70%（下标 2）；没涨或没有 2160 根历史时选 30%（下标 0）。
        /// 举例：c[t] = 30,000、c[t − 2160] = 25,000 → 答 2。
        /// </summary>
        public static int DialMomentumLevel(CandleSeries series, int t)
        {
            if (t - DialMomentumLookback < 0) return 0;
            return series.CloseAt(t) > series.CloseAt(t - DialMomentumLookback) ? 2 : 0;
        }

        /// <summary>
        /// 这个函数是两个对手共用的那一段：用对手的固定参数新建旋钮环境。
        /// 新环境建在 <paramref name="env"/> 的数据和分段上。
        /// 按评估方式开局（全现金、从段首），每次决策按 <paramref name="chooseLevel"/> 选档，走到段尾。
        /// <paramref name="chooseLevel"/> 只拿到决策下标 t，看不到后面。
        /// <paramref name="afterDecision"/> 不为 null 时，每次决策走完后叫它一次。
        /// 出错：<paramref name="env"/> 为 null 时抛 ArgumentNullException。
        /// </summary>
        static EpisodeMetrics RunOpponent(TradingEnv env, CostModel cost, Func<CandleSeries, int, int> chooseLevel, out TradingEnv dialEnv,
            Action<TradingEnv, DialStepResult> afterDecision)
        {
            if (env == null) throw new ArgumentNullException(nameof(env));
            var dial = new DialSettings(OpponentLevels, OpponentDecisionHours, OpponentBand);
            dialEnv = new TradingEnv(env.Series, env.Rules, env.First, env.Last, env.InitialCash, 0, 0, env.ObservationSet, dial,
                env.OnChain); // long-chain 时把链上数据一起带过去；对手不看观测，只看历史长度
            dialEnv.ResetForEvaluation(0, cost);
            while (!dialEnv.Done)
            {
                DialStepResult step = dialEnv.StepDial(chooseLevel(dialEnv.Series, dialEnv.CurrentIndex));
                afterDecision?.Invoke(dialEnv, step);
            }
            return Metrics.From(dialEnv);
        }

        /// <summary>这个函数算 c[t − n + 1 … t] 的均值。</summary>
        static double MeanClose(CandleSeries series, int t, int n)
        {
            double sum = 0;
            for (int i = t - n + 1; i <= t; i++) sum += series.CloseAt(i);
            return sum / n;
        }
    }
}
