// 这个文件管把「模型训练时的奖励设置」挂在 Agent 身上，从编辑器里挂模型那一步带到观战的底座。
// 它不管设置怎么读出来（编辑器的 ModelTrainingConfig.cs），也不管怎么用（AgentArenaFeed.cs）。
// 一条决定：挂模型的接口 IWatchModelSource 不改，设置靠 Agent 身上的这个小组件传过去。
// 2026-12-03 定（W28 66B 第 2.1 节第 2 条「不改 IWatchModelSource 的接口」）。

using Gym.Core.Arena;
using Gym.Runtime.Agents;
using UnityEngine;

namespace Gym.Runtime.Arena
{
    /// <summary>
    /// 这个组件记着 Agent 现在挂的模型训练时的奖励设置。
    /// 编辑器里挂模型时写它；观战的底座开局时读它，按它决定每天的得分显示还是留空。
    /// </summary>
    public sealed class ModelTrainingSettingsRecord : MonoBehaviour
    {
        /// <summary>挂上的模型训练时的奖励设置；还没写过时是 null。</summary>
        public ModelTrainingSettings Settings { get; set; }

        /// <summary>这个函数把训练设置写到 <paramref name="agent"/> 身上，已有的就改写。</summary>
        public static void Write(TradingAgent agent, ModelTrainingSettings settings)
        {
            var record = agent.GetComponent<ModelTrainingSettingsRecord>();
            if (record == null) record = agent.gameObject.AddComponent<ModelTrainingSettingsRecord>();
            record.Settings = settings;
        }

        /// <summary>这个函数读 <paramref name="agent"/> 身上的训练设置；没写过时答「不知道」，原因写明模型不是经观战挂上的。</summary>
        public static ModelTrainingSettings Of(TradingAgent agent)
        {
            var record = agent.GetComponent<ModelTrainingSettingsRecord>();
            return record != null && record.Settings != null
                ? record.Settings
                : ModelTrainingSettings.Unknown("the model was not attached through the watch model source");
        }
    }
}
