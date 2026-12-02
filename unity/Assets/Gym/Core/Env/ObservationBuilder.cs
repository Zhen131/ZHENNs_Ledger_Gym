// 这个文件管模型每一步看到哪些数（观测 observation），以及每个数怎么算。
// 五档观测：base 35 个、long 41 个、long-ta 43 个、long-dd 43 个、long-chain 45 个。
// 它不管选哪一档（ObservationSet.cs、TradingAgent.cs），也不管链上数据怎么读（OnChainDaily.cs）。
// 一条决定：在决策下标 t 只读到第 t 根收盘为止，绝不读第 t + 1 根。
// 2026-10-01 定（RL 课程方案第 4 节 F-13）。

using System;
using Gym.Core.Accounting;
using Gym.Core.Market;

namespace Gym.Core.Env
{
    /// <summary>
    /// 这个类在决策下标 t 写出模型看到的数，c[i] 表示第 i 根的收盘价。
    /// 五档都以同样的前 35 个数开头：0～31 号是价格窗口，32～34 号是自己的仓位情况。
    /// long 档再加 35～40 号；long-ta 再加 MACD、RSI 当 41、42 号。
    /// long-dd 不要 MACD、RSI，改加本局回撤当 41、42 号；long-chain 再加两个链上数。
    /// 每个数的算法写在对应的常量和函数上。
    /// </summary>
    public static class ObservationBuilder
    {
        /// <summary>
        /// 价格窗口：0～31 号是最近 32 根的收盘价，五档都是 32。
        /// 第 i 个数 = tanh(10 × (c[t − i] ÷ c[t] − 1))，i = 1 … 32。
        /// 举例：c[t − 1] = 19,800、c[t] = 20,000 → 答 tanh(−0.1) ≈ −0.0997。
        /// 只给相对收盘价、不给原价：2026-10-01 定（RL 课程方案第 4 节 F-03）。
        /// 为什么乘 10：（这是猜的，日志里没写，要核。）小时涨跌只有百分之几，放大才看得出。
        /// </summary>
        public const int PriceWindow = 32;

        /// <summary>
        /// 32 号：仓位，币值 ÷ 总资产，在 0～1 之间。
        /// 举例：现金 5,000、币值 5,000 → 0.5。
        /// </summary>
        public const int PositionRatioIndex = PriceWindow;
        /// <summary>
        /// 33 号：假如现在全卖掉的收益率 r（扣卖出手续费），写成 tanh(10 × r)；空仓时为 0。
        /// 举例：r = 0.0479 → 答约 0.445。
        /// 为什么要它：模型看不到自己的持仓就不知道该怎么做。2026-10-01 定（RL 课程方案第 4 节 F-04）。
        /// </summary>
        public const int UnrealizedReturnIndex = PriceWindow + 1;
        /// <summary>
        /// 34 号：离上一笔成交过了几小时 ÷ 720，最多为 1。
        /// 举例：360 小时 → 0.5；1,000 小时 → 1。
        /// </summary>
        public const int StepsSinceTradeIndex = PriceWindow + 2;

        /// <summary>base 档的大小 35：价格窗口 32 个，加仓位、浮盈、距上次成交三个数。</summary>
        public const int Size = PriceWindow + 3;

        /// <summary>base 档的历史长度：最早能决策的下标 32（价格窗口要读到 c[t − 32]）。</summary>
        public const int Lookback = PriceWindow;

        /// <summary>
        /// 34 号的分母：720 小时，就是下单模式一局训练的长度。
        /// 为什么：方案写的是「步数 ÷ 一局最大步数，最多为 1」。
        /// 2026-10-01 定（RL 课程方案第 4 节 F-04）。
        /// </summary>
        public const int StepsSinceTradeCap = 720;

        // ---- long 档（35～40 号）：2026-10-20 定（RL 课程方案第 3 节 D-26）

        /// <summary>
        /// 35 号：过去 24 小时的涨跌，按波动率换算后压到 −1～1。算法见 <see cref="ScaledReturn"/>。
        /// 为什么要长周期的数：90 天趋势、离高点的回撤是数据里唯一有信息的信号。
        /// 2026-10-21 定（W22 22A 第二节第 7 条）。
        /// </summary>
        public const int Return1DayIndex = Size;
        /// <summary>36 号：过去 1 周（168 小时）的涨跌，算法同 35 号。</summary>
        public const int Return1WeekIndex = Size + 1;
        /// <summary>37 号：过去 30 天（720 小时）的涨跌，算法同 35 号。</summary>
        public const int Return30DayIndex = Size + 2;
        /// <summary>38 号：过去 90 天（2160 小时）的涨跌，算法同 35 号。</summary>
        public const int Return90DayIndex = Size + 3;
        /// <summary>
        /// 39 号：过去 30 天的小时波动率 σ 和尺子比，tanh(ln(σ ÷ 0.0065))。
        /// 举例：σ = 0.013，是尺子的两倍 → 答 tanh(ln 2) = 0.6。
        /// </summary>
        public const int VolatilityIndex = Size + 4;
        /// <summary>
        /// 40 号：价格离过去 90 天最高收盘价跌了多少，(最高 − c[t]) ÷ 最高，在 [0, 1) 里。
        /// 举例：90 天最高 25,000、c[t] = 20,000 → 答 0.2。
        /// 这是价格的回撤，不是账户的回撤；账户的在 41、42 号（long-dd）。
        /// </summary>
        public const int DrawdownIndex = Size + 5;
        /// <summary>long 档的大小：41。</summary>
        public const int LongSize = Size + 6;

        /// <summary>35 号看的时长：24 小时。</summary>
        public const int Hours1Day = 24;
        /// <summary>36 号看的时长：168 小时，即 1 周。</summary>
        public const int Hours1Week = 168;
        /// <summary>37 号看的时长：720 小时，即 30 天；σ 也用这么多根。</summary>
        public const int Hours30Days = 720;
        /// <summary>38 号看的时长：2160 小时，即 90 天；40 号也回看这么多根。</summary>
        public const int Hours90Days = 2160;

        /// <summary>long、long-ta、long-dd、long-chain 的历史长度：90 天。决策下标必须 ≥ 它（35～38 号最远读到 c[t − 2160]）。</summary>
        public const int LongHistory = Hours90Days;

        /// <summary>σ 用的小时收益个数：720，即 30 天。</summary>
        public const int VolatilityWindow = Hours30Days;

        /// <summary>σ 的下限 1e-6：一段完全不动的价格 σ 是 0，除以 0 之前先抬到这里。</summary>
        public const double MinVolatility = 1e-6;

        /// <summary>
        /// 39 号的尺子 0.0065，约 0.65%。
        /// 它是 BTC 小时收益按 720 根滚动算的标准差，在第一轮训练段 2017-08～2024-08 的中位数。
        /// 所有币共用这一把尺子，不随币、不随训练段变。
        /// long 档 2026-10-20 定（RL 课程方案第 3 节 D-26）。
        /// 0.0065 这个数：2026-12-02 用仓库里的 BTC 小时线重算过，中位数是 0.00650。
        /// 要留意：这段日子包含后来划出去的两个验证段（2022、2023-01～2024-08）。
        /// 只按现在的训练段（到 2021-12-31）算是 0.00725；尺子没有跟着改。
        /// </summary>
        public const double VolatilityScale = 0.0065;

        /// <summary>40 号回看的根数：2160，即 90 天，含第 t 根。</summary>
        public const int DrawdownWindow = Hours90Days;

        // ---- long-ta 档（41、42 号）：经典指标当对照组，2026-10-20 定（RL 课程方案第 3 节 D-26）

        /// <summary>
        /// long-ta 的 41 号：MACD，写成 tanh(20 × <see cref="Macd"/>)。
        /// 举例：MACD 算出 0.01 → 答 tanh(0.2) ≈ 0.197。
        /// 为什么乘 20：（这是猜的，日志里没写，要核。）
        /// </summary>
        public const int MacdIndex = LongSize;
        /// <summary>
        /// long-ta 的 42 号：RSI，写成 (RSI − 50) ÷ 50，落在 −1～1。
        /// 举例：RSI = 75 → 答 0.5。
        /// </summary>
        public const int RsiIndex = LongSize + 1;
        /// <summary>long-ta 档的大小：43。</summary>
        public const int LongTaSize = LongSize + 2;

        /// <summary>按天取样：每 24 根取一根，d[0] = c[t]，d[89] = c[t − 2136]。</summary>
        public const int HoursPerDay = 24;
        /// <summary>按天取样取几个：90 个，即 90 天。</summary>
        public const int DailySamples = 90;
        /// <summary>MACD 快线的天数：12，行业惯例。</summary>
        public const int MacdFast = 12;
        /// <summary>MACD 慢线的天数：26，行业惯例。</summary>
        public const int MacdSlow = 26;
        /// <summary>RSI 看的天数：14，行业惯例。</summary>
        public const int RsiPeriod = 14;

        // ---- long-dd 档（41、42 号）：本局总资产的回撤，接在 long 的 0～40 号后面

        /// <summary>
        /// long-dd 的 41 号：决策时刻（第 t 根收盘）本局总资产离本局最高点跌了多少，[0, 1]，原样放。
        /// 举例：本局最高 11,000、现在 9,900 → 0.1。
        /// 这和 40 号（价格离 90 天最高收盘价多远）不是一回事。
        /// 为什么给模型看：奖励罚的是回撤，看不到自己的回撤就学不会躲。
        /// 2026-11-26 定（W26 90A 第三节第 2、3 条）。
        /// </summary>
        public const int EpisodeDrawdownIndex = LongSize;
        /// <summary>
        /// long-dd 的 42 号：本局到决策时刻为止最深的总资产回撤，[0, 1]，原样放，只升不降。
        /// 举例：曾经跌过 15%、现在回到 10% → 还是 0.15。
        /// </summary>
        public const int EpisodeMaxDrawdownIndex = LongSize + 1;
        /// <summary>long-dd 档的大小：43。</summary>
        public const int LongDdSize = LongSize + 2;

        // ---- long-chain 档（43、44 号）：BTC 链上信息，接在 long-dd 的 0～42 号后面，只用决策日 D−2 及更早的数

        /// <summary>
        /// 43 号：交易所 7 天净流入占流通量（D−8～D−2），tanh(值 ÷ <see cref="NetFlowScale"/>)。
        /// long-chain 档在 long-dd 的 0～42 号后面接 43、44 号，只有 BTC 有。
        /// 决策日 D 是第 t 根开盘时刻的 UTC 日期，只读 D−2 及更早的链上数。
        /// 为什么加这两样链上数：2026-11-26 定（W26 90A 第二节第 2 条）。
        /// </summary>
        public const int NetFlowIndex = LongDdSize;
        /// <summary>44 号：全市场平均持仓成本比 MVRV（D−2 那天），tanh(ln(MVRV))。</summary>
        public const int MvrvIndex = LongDdSize + 1;
        /// <summary>long-chain 档的大小：45。</summary>
        public const int LongChainSize = LongDdSize + 2;

        /// <summary>
        /// 43 号的尺子：0.003。
        /// 为什么是这个数：决策日在训练段里（2017-08-17～2021-12-31，1,598 天）。
        /// 这些天的 7 天净流入占比，总体标准差是 0.00144。
        /// 取它的两倍、留一位有效数字，就是 0.003。
        /// 往回读的 D−8～D−2 最早到 2017-08-09，都是决策时已知的数。
        /// 没用验证段、测试段的数。训练段的值落在约 −0.86～0.98，不会大片贴在 ±1。
        /// 2026-11-26 算（W26 91C「这次替你定了什么」）。
        /// </summary>
        public const double NetFlowScale = 0.003;

        /// <summary>这个函数只写 base 档：和 <see cref="Write(ObservationSet, CandleSeries, int, Account, int, float[], int)"/> 传 base 一样。</summary>
        public static void Write(CandleSeries series, int decisionIndex, Account account, int stepsSinceTrade, float[] dst, int offset = 0) =>
            Write(ObservationSet.Base, series, decisionIndex, account, stepsSinceTrade, dst, offset);

        /// <summary>
        /// 这个函数按 <paramref name="set"/> 写 <see cref="ObservationSets.Size"/> 个数到 dst[offset …]，只管前三档。
        /// 第四轮的档要本局回撤，用另一个 Write；这里传进来时抛 ArgumentException，不悄悄填 0。
        /// </summary>
        public static void Write(ObservationSet set, CandleSeries series, int decisionIndex, Account account, int stepsSinceTrade,
            float[] dst, int offset = 0)
        {
            if (set == ObservationSet.LongDd || set == ObservationSet.LongChain)
                throw new ArgumentException($"The observation set {set.Name()} needs the episode drawdown; " +
                                            "use the Write overload that takes it.", nameof(set));
            WriteAny(set, series, decisionIndex, account, stepsSinceTrade, 0, 0, null, dst, offset);
        }

        /// <summary>
        /// 这个函数按 <paramref name="set"/> 写数，各档都能用。
        /// <paramref name="episodeDrawdown"/>、<paramref name="episodeMaxDrawdown"/> 是决策时刻本局的当前回撤和最深回撤。
        /// 它们只有 long-dd、long-chain 用到；不在 [0, 1] 里时抛 ArgumentOutOfRangeException。
        /// <paramref name="onChain"/> 是 BTC 链上日数据，只有 long-chain 用到。
        /// 这一档它为 null 时抛 ArgumentException；要用的日子缺数据时抛 InvalidOperationException，不填 0。
        /// </summary>
        public static void Write(ObservationSet set, CandleSeries series, int decisionIndex, Account account, int stepsSinceTrade,
            double episodeDrawdown, double episodeMaxDrawdown, OnChainDaily onChain, float[] dst, int offset = 0)
        {
            if (!(episodeDrawdown >= 0 && episodeDrawdown <= 1))
                throw new ArgumentOutOfRangeException(nameof(episodeDrawdown), episodeDrawdown, "Must be in [0, 1].");
            if (!(episodeMaxDrawdown >= 0 && episodeMaxDrawdown <= 1))
                throw new ArgumentOutOfRangeException(nameof(episodeMaxDrawdown), episodeMaxDrawdown, "Must be in [0, 1].");
            if (set == ObservationSet.LongChain && onChain == null)
                throw new ArgumentException($"The observation set {set.Name()} needs the on-chain data.", nameof(onChain));
            WriteAny(set, series, decisionIndex, account, stepsSinceTrade, episodeDrawdown, episodeMaxDrawdown, onChain, dst, offset);
        }

        /// <summary>
        /// 这个函数是两个 Write 共用的那一段：先查参数，再按档一段段往后写。
        /// 出错：决策下标早于历史长度、数组放不下、距上次成交为负时抛异常。
        /// </summary>
        static void WriteAny(ObservationSet set, CandleSeries series, int decisionIndex, Account account, int stepsSinceTrade,
            double episodeDrawdown, double episodeMaxDrawdown, OnChainDaily onChain, float[] dst, int offset)
        {
            if (series == null) throw new ArgumentNullException(nameof(series));
            if (account == null) throw new ArgumentNullException(nameof(account));
            if (dst == null) throw new ArgumentNullException(nameof(dst));
            int history = set.HistoryLength();
            int size = set.Size();
            if (decisionIndex < history || decisionIndex >= series.Count)
                throw new ArgumentOutOfRangeException(nameof(decisionIndex), decisionIndex, $"Must be in [{history}, {series.Count - 1}].");
            if (offset < 0 || dst.Length - offset < size)
                throw new ArgumentException($"Need {size} floats from offset {offset}.", nameof(dst));
            if (stepsSinceTrade < 0) throw new ArgumentOutOfRangeException(nameof(stepsSinceTrade));

            double now = series.CloseAt(decisionIndex);
            for (int i = 1; i <= PriceWindow; i++)
                dst[offset + i - 1] = (float)Math.Tanh(10 * (series.CloseAt(decisionIndex - i) / now - 1));
            dst[offset + PositionRatioIndex] = (float)account.PositionRatio(now);
            dst[offset + UnrealizedReturnIndex] = (float)Math.Tanh(10 * account.UnrealizedReturn(now));
            dst[offset + StepsSinceTradeIndex] = (float)Math.Min((double)stepsSinceTrade / StepsSinceTradeCap, 1.0);

            if (set == ObservationSet.Base) return;
            WriteLong(series, decisionIndex, dst, offset);
            if (set == ObservationSet.Long) return;
            if (set == ObservationSet.LongTa)
            {
                dst[offset + MacdIndex] = (float)Math.Tanh(20 * Macd(series, decisionIndex));
                dst[offset + RsiIndex] = (float)((Rsi(series, decisionIndex) - 50) / 50);
                return;
            }
            // long-dd：41、42 号直接放回撤比例，已在 [0, 1] 里，不再压缩。
            // 2026-11-26 定（W26 91B 第 1 节）。
            dst[offset + EpisodeDrawdownIndex] = (float)episodeDrawdown;
            dst[offset + EpisodeMaxDrawdownIndex] = (float)episodeMaxDrawdown;
            if (set == ObservationSet.LongDd) return;
            WriteChain(series, decisionIndex, onChain, dst, offset);
        }

        /// <summary>
        /// 这个函数写 43、44 号。决策日 D 是第 t 根开盘时刻的 UTC 日期，只读 D−8～D−2 的链上数。
        /// 举例：7 天净流入占流通量合计 0.0007 → 43 号 tanh(0.0007 ÷ 0.003) ≈ 0.229。
        /// 举例：D−2 的 MVRV 是 2 → 44 号 tanh(ln 2) = 0.6。
        /// 为什么 44 号不用数据定的尺子：ln(MVRV) 在训练段落在 −0.37～1.55，直接 tanh 不会贴边。
        /// 2026-11-26 定（W26 91C「这次替你定了什么」）。
        /// 为什么晚两天：改成晚一天，检验里净流入那条规则就不及格。
        /// 2026-11-26 定（W26 90A 第二节第 2 条、第六节）。
        /// </summary>
        static void WriteChain(CandleSeries series, int t, OnChainDaily onChain, float[] dst, int offset)
        {
            DateTime day = OnChainDaily.DecisionDay(series, t);
            dst[offset + NetFlowIndex] = (float)Math.Tanh(onChain.NetFlowShare(day) / NetFlowScale);
            dst[offset + MvrvIndex] = (float)Math.Tanh(Math.Log(onChain.Mvrv(day)));
        }

        /// <summary>
        /// 这个函数写 long 档的 35～40 号：四个时长的涨跌、波动率、价格离 90 天最高点的回撤。
        /// σ 小于 1e-6 时按 1e-6 算。
        /// </summary>
        static void WriteLong(CandleSeries series, int t, float[] dst, int offset)
        {
            double sigma = Math.Max(Volatility(series, t), MinVolatility);
            double now = series.CloseAt(t);
            dst[offset + Return1DayIndex] = (float)ScaledReturn(series, t, Hours1Day, sigma);
            dst[offset + Return1WeekIndex] = (float)ScaledReturn(series, t, Hours1Week, sigma);
            dst[offset + Return30DayIndex] = (float)ScaledReturn(series, t, Hours30Days, sigma);
            dst[offset + Return90DayIndex] = (float)ScaledReturn(series, t, Hours90Days, sigma);
            dst[offset + VolatilityIndex] = (float)Math.Tanh(Math.Log(sigma / VolatilityScale));
            double high = now;
            for (int i = t - DrawdownWindow + 1; i < t; i++)
                high = Math.Max(high, series.CloseAt(i));
            dst[offset + DrawdownIndex] = (float)((high - now) / high);
        }

        /// <summary>
        /// 这个函数算 35～38 号的一个数：tanh(z ÷ 3)，z = ln(c[t] ÷ c[t − h]) ÷ (σ × √h)。
        /// 意思是「这 h 小时的涨跌，相当于几个正常波动」。
        /// 举例：h = 24，ln(c[t] ÷ c[t − 24]) = 0.02，σ = 0.0065 → z ≈ 0.628，答约 0.206。
        /// 为什么除以 3：（这是猜的，日志里没写，要核。）让 3 个正常波动以内的涨跌不贴边。
        /// </summary>
        static double ScaledReturn(CandleSeries series, int t, int hours, double sigma)
        {
            double z = Math.Log(series.CloseAt(t) / series.CloseAt(t - hours)) / (sigma * Math.Sqrt(hours));
            return Math.Tanh(z / 3);
        }

        /// <summary>
        /// 这个函数算波动率 σ：过去 720 根小时对数收益 ln(c[i] ÷ c[i − 1]) 的总体标准差。
        /// i = t − 719 … t，除以 720，不是 719；这里不抬到下限，读 c[t − 720 … t]。
        /// 举例：720 个收益一半是 +0.01、一半是 −0.01 → 答 0.01。
        /// 出错：t 小于 720 或超出数据时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double Volatility(CandleSeries series, int t)
        {
            if (series == null) throw new ArgumentNullException(nameof(series));
            if (t < VolatilityWindow || t >= series.Count)
                throw new ArgumentOutOfRangeException(nameof(t), t, $"Must be in [{VolatilityWindow}, {series.Count - 1}].");
            // 先求平均再求离差平方和（两遍），比「平方的平均减平均的平方」准；收益只算一次，放在栈上，不产生垃圾。
            Span<double> returns = stackalloc double[VolatilityWindow];
            double sum = 0;
            for (int k = 0; k < VolatilityWindow; k++)
            {
                int i = t - VolatilityWindow + 1 + k;
                returns[k] = Math.Log(series.CloseAt(i) / series.CloseAt(i - 1));
                sum += returns[k];
            }
            double mean = sum / VolatilityWindow;
            double squares = 0;
            for (int k = 0; k < VolatilityWindow; k++)
            {
                double deviation = returns[k] - mean;
                squares += deviation * deviation;
            }
            return Math.Sqrt(squares / VolatilityWindow);
        }

        /// <summary>这个函数取按天取样的第 k 个样本 d[k] = c[t − 24k]。</summary>
        static double Daily(CandleSeries series, int t, int k) => series.CloseAt(t - HoursPerDay * k);

        /// <summary>
        /// 这个函数算 MACD 再除以现价：(EMA12 − EMA26) ÷ c[t]。
        /// EMA 从最旧的 d[89] 一路算到最新的 d[0]，两条线都从 d[89] 起步，平滑系数 2 ÷ (N + 1)。
        /// 举例：EMA12 = 20,200、EMA26 = 20,000、c[t] = 20,000 → 答 0.01。
        /// 出错：t 早于 2136 或超出数据时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double Macd(CandleSeries series, int t)
        {
            if (series == null) throw new ArgumentNullException(nameof(series));
            int oldest = DailySamples - 1;
            if (t - HoursPerDay * oldest < 0 || t >= series.Count)
                throw new ArgumentOutOfRangeException(nameof(t), t, $"Must be in [{HoursPerDay * oldest}, {series.Count - 1}].");
            double fastAlpha = 2.0 / (MacdFast + 1), slowAlpha = 2.0 / (MacdSlow + 1);
            double fast = Daily(series, t, oldest), slow = fast;
            for (int k = oldest - 1; k >= 0; k--)
            {
                double x = Daily(series, t, k);
                fast = fastAlpha * x + (1 - fastAlpha) * fast;
                slow = slowAlpha * x + (1 - slowAlpha) * slow;
            }
            return (fast - slow) / series.CloseAt(t);
        }

        /// <summary>
        /// 这个函数算 RSI(14)，0～100，看最近 14 个日变化 d[k] − d[k + 1]（k = 0 … 13），读 c[t − 336 … t]。
        /// G 是涨幅的简单平均，L 是跌幅绝对值的简单平均；RSI = 100 − 100 ÷ (1 + G ÷ L)。
        /// L = 0 且 G 大于 0 时为 100，G、L 都是 0 时为 50。
        /// 举例：G = 300、L = 100 → 答 75。
        /// 出错：t 早于 336 或超出数据时抛 ArgumentOutOfRangeException。
        /// </summary>
        public static double Rsi(CandleSeries series, int t)
        {
            if (series == null) throw new ArgumentNullException(nameof(series));
            if (t - HoursPerDay * RsiPeriod < 0 || t >= series.Count)
                throw new ArgumentOutOfRangeException(nameof(t), t, $"Must be in [{HoursPerDay * RsiPeriod}, {series.Count - 1}].");
            double gains = 0, losses = 0;
            for (int k = 0; k < RsiPeriod; k++)
            {
                double change = Daily(series, t, k) - Daily(series, t, k + 1);
                if (change > 0) gains += change;
                else losses -= change;
            }
            double g = gains / RsiPeriod, l = losses / RsiPeriod;
            if (l == 0) return g > 0 ? 100 : 50;
            return 100 - 100 / (1 + g / l);
        }
    }
}
