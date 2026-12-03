// 这个文件管调仓规则：按目标仓位，定这一根 K 线下买单、卖单还是不动。
// 它只出主意，不碰账户；真正成交、记账在 TradingEnv.cs 和 Account.cs。
// 目标仓位从哪来也不归它管：旋钮模式由模型选档，对手和规则线由 Baselines.cs 定。
// 一条决定：模型只拧仓位旋钮，买卖全交给这条规则，模型不能直接下单。
// 2026-10-21 定（W22 22A 第二节第 1 条）。

using System;

namespace Gym.Core.Env
{
    /// <summary>
    /// 这个类是调仓规则，仓位按「币值 ÷ 总资产」算。
    /// 第二轮的三条规则线用它（带宽 0.10）；旋钮模式的环境和两个对手也用它（带宽 0.05）。
    /// 第五轮训练时减去的对手也用它，经 TradingEnv.RebalanceOrder 和模型走同一段。
    /// 算法就是第二轮三条规则线一直用的那一条，没改过。
    /// </summary>
    public static class Rebalancer
    {
        /// <summary>
        /// 这个函数按目标仓位定下单：p = 币值 ÷ 总资产。
        /// 目标 − p 大于带宽时买，比例（占现金）= min(1, (目标 − p) × 总资产 ÷ 现金)；现金不为正时比例为 1。
        /// p − 目标大于带宽时卖，比例（占持币）= min(1, (p − 目标) ÷ p)；其余不动，比例 0。
        /// 总资产不为正时不动。
        /// 举例：目标 50%、现金 5,000、币值 1,000、带宽 0.05 → 答买，比例 0.4，即花 2,000。
        /// 举例：目标 50%、现金 5,000、币值 10,000 → 答卖，比例 0.25，即卖 2,500 的币。
        /// 为什么旋钮模式带宽是 5 个点：试算时 2、5、10 个点收益差不多，只差手续费笔数。
        /// 2026-10-21 定（W22 22A 第二节第 6 条）。
        /// </summary>
        public static (TradeAction action, double fraction) Order(double target, double cash, double coinValue, double band)
        {
            double equity = cash + coinValue;
            if (!(equity > 0)) return (TradeAction.Hold, 0);
            double p = coinValue / equity;
            if (target - p > band)
                return (TradeAction.Buy, cash > 0 ? Math.Min(1, (target - p) * equity / cash) : 1);
            if (p - target > band)
                return (TradeAction.Sell, Math.Min(1, (p - target) / p));
            return (TradeAction.Hold, 0);
        }
    }
}
