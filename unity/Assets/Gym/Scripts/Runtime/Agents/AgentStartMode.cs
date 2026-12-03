namespace Gym.Runtime.Agents
{
    /// <summary>
    /// Agent 怎么开局。数值写死：场景和预制体里存的是数，旧试玩的开局方式（1）第 69 批删掉以后，评估仍是 2。
    /// </summary>
    public enum AgentStartMode
    {
        /// <summary>在训练段里随机起步，episode 长度取自配置。</summary>
        Training = 0,
        /// <summary>在评估用的分段（-gymSegment，默认 test）上完整走一遍，全是现金，没有随机。</summary>
        Evaluation = 2,
    }
}
