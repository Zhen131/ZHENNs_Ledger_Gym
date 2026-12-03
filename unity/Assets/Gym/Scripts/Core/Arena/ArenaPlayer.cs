// 这个文件管试玩时人走一个回合：人选档，环境照对手那一套规矩一天天走。
// 它不管画面和按键（Runtime 的试玩），也不管智能体怎么走（TradingAgent）。
// 人每天的数、门槛判定、结算单都交给 ArenaRoundFeed，这里不另写算法。
// 一条决定：人的账户就是一个旋钮环境，档位、每天一次、5 个点的带宽都用对手的那一份。
// 所以一个键都不按时，人和对手「永远 50%」逐位相同。
// 2026-12-03 定（W28 69B「做什么」第 3 条、本批特有的红线第 1 条）。

using System;
using System.Collections.Generic;
using Gym.Core.Env;
using Gym.Core.Evaluation;
using Gym.Core.Market;

namespace Gym.Core.Arena
{
    /// <summary>
    /// 这个类是试玩里人的那一边。
    /// 它是一个按评估方式开局的旋钮环境，加一份陪它走的观战底座。
    /// 底座 <see cref="Feed"/> 里 Agent 那一边记的就是人，Opponent 那一边是对手。
    /// 用法：开局后用 <see cref="Choose"/> 改档，每走一天调一次 <see cref="Step"/>，走完调 <see cref="Report"/>。
    /// </summary>
    public sealed class ArenaPlayer
    {
        readonly TradingEnv env;
        readonly float[] observation;

        /// <summary>
        /// 这个构造函数在一个回合的日子上给人开一局。
        /// 币、K 线、本金、观测档和链上数据由调用方给；档位、带宽和手续费用对手那一份。
        /// 出错：段名不是回合名、段超出数据时抛 ArgumentException。
        /// </summary>
        public ArenaPlayer(ArenaRound round, SegmentSpec segment, CandleSeries series, SymbolRules rules, double initialCash,
            ObservationSet observationSet, OnChainDaily onChain)
        {
            env = TradingEnv.ForSegment(series, rules, segment, initialCash, 0, 0, observationSet, Dial(), onChain);
            env.ResetForEvaluation(0, ArenaRoundFeed.Cost());
            Feed = new ArenaRoundFeed(round, segment, env, People());
            observation = new float[env.ObservationSize];
        }

        /// <summary>
        /// 这个构造函数不核日期，只给 Core 的测试用：<paramref name="fresh"/> 是测试手造的、还没开局的环境。
        /// 出错：环境不是对手那一套旋钮时抛 ArgumentException。
        /// </summary>
        internal ArenaPlayer(ArenaRound round, TradingEnv fresh)
        {
            env = fresh ?? throw new ArgumentNullException(nameof(fresh));
            if (env.Dial == null || env.Dial.Band != Baselines.OpponentBand)
                throw new ArgumentException("a person plays on the rival's dial: levels, 24 candles and a 5-point band");
            env.ResetForEvaluation(0, ArenaRoundFeed.Cost());
            Feed = new ArenaRoundFeed(round, env, People());
            observation = new float[env.ObservationSize];
        }

        /// <summary>
        /// 这个函数照智能体某一回合的环境 <paramref name="template"/> 给人开一局。
        /// 币、K 线、本金、观测档和链上数据都跟它一样，所以人看到的数和智能体一样。
        /// </summary>
        public static ArenaPlayer Like(ArenaRound round, SegmentSpec segment, TradingEnv template)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            return new ArenaPlayer(round, segment, template.Series, template.Rules, template.InitialCash, template.ObservationSet,
                template.OnChain);
        }

        /// <summary>
        /// 这个函数交出人用的旋钮：档位、每次决策的根数、带宽都是对手的固定参数。
        /// 举例：0.3、0.5、0.7 三档，24 根一次，偏出 0.05 才调仓。
        /// </summary>
        public static DialSettings Dial() =>
            new DialSettings(Baselines.OpponentLevels, Baselines.OpponentDecisionHours, Baselines.OpponentBand);

        /// <summary>
        /// 人开局时的档：对手拧着的那一档，也就是 50%（下标 1）。
        /// 为什么从 50% 开始：派工单写「开局是 50%」（W28 69B「做什么」第 2 条）。
        /// </summary>
        public static int StartLevel => IndexOf(Baselines.OpponentLevels, Baselines.OpponentMiddleLevel);

        /// <summary>这一局的观战底座：每天的数、门槛判定和结算单都在这里，Agent 那一边是人。</summary>
        public ArenaRoundFeed Feed { get; }
        /// <summary>人的环境；开别的回合的预跑要照它的币和日子（只读，不许走它）。</summary>
        public TradingEnv Env => env;
        /// <summary>下一个决策日用哪一档（下标），开局是 <see cref="StartLevel"/>。</summary>
        public int Level { get; private set; } = StartLevel;
        /// <summary>人能选的档，例如 0.3、0.5、0.7。</summary>
        public IReadOnlyList<double> Levels => env.Dial.Levels;
        /// <summary>这一局走完了。</summary>
        public bool Done => env.Done;

        /// <summary>
        /// 这个函数记下人想要的档，从下一个决策日起生效；已经走过的天不变。
        /// 出错：下标不在档位里时抛 ArgumentOutOfRangeException。
        /// </summary>
        public void Choose(int level)
        {
            if (level < 0 || level >= Levels.Count)
                throw new ArgumentOutOfRangeException(nameof(level), level, $"pick one of the {Levels.Count} levels");
            Level = level;
        }

        /// <summary>
        /// 这个函数让人走一天：先记下这一刻的观测，再按 <see cref="Level"/> 拧旋钮，环境连走一天。
        /// 这一天交给底座记下，和观战记智能体的一天同一个做法。
        /// 出错：已经走完时抛 InvalidOperationException。
        /// </summary>
        public ArenaDay Step()
        {
            if (env.Done) throw new InvalidOperationException("the person has finished this round");
            env.WriteObservation(observation);
            DialStepResult step = env.StepDial(Level);
            return Feed.RecordDay(observation, step);
        }

        /// <summary>这个函数在走完后交出结算单：Agent 那一边是人，判定就是人过没过门槛。</summary>
        public ArenaRoundReport Report() => Feed.Report();

        /// <summary>人没有奖励设置，底座里每天的得分留空。</summary>
        static ModelTrainingSettings People() => ModelTrainingSettings.Unknown("a person plays; there is no reward");

        /// <summary>这个函数找一个档在档位里的下标；找不到时抛 ArgumentException。</summary>
        static int IndexOf(IReadOnlyList<double> levels, double level)
        {
            for (int i = 0; i < levels.Count; i++)
                if (levels[i] == level) return i;
            throw new ArgumentException($"the levels have no {level}");
        }
    }
}
