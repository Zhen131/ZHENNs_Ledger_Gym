// 这个文件管「模型查过了、能挂」时交出来的结果：要用的观测集、动作模式和训练设置。
// 它不管怎么查（WatchSetup.CheckModel），也不管怎么挂到 Agent 上（WatchModelAttacher.cs）。
// 没有特别的决定。

using Gym.Core.Arena;
using Gym.Core.Env;

namespace Gym.Editor
{
    /// <summary>这个类是 <see cref="WatchSetup.CheckModel"/> 查过以后交出的结果，挂模型时照它设 Agent。</summary>
    public sealed class WatchModelFit
    {
        /// <summary>这个构造函数记下查出来的结果；只给 <see cref="WatchSetup.CheckModel"/> 用。</summary>
        internal WatchModelFit(ObservationSet observationSet, bool observationSetFromConfig, ActionMode actionMode,
            bool actionModeFromConfig, ModelTrainingSettings training)
        {
            ObservationSet = observationSet;
            ObservationSetFromConfig = observationSetFromConfig;
            ActionMode = actionMode;
            ActionModeFromConfig = actionModeFromConfig;
            Training = training;
        }

        /// <summary>观战要用的观测集。</summary>
        public ObservationSet ObservationSet { get; }
        /// <summary>观测集是从模型旁的 config-used.yaml 读来的（不是配置或命令行）。</summary>
        public bool ObservationSetFromConfig { get; }
        /// <summary>观战要用的动作模式。</summary>
        public ActionMode ActionMode { get; }
        /// <summary>动作模式是从模型旁的 config-used.yaml 读来的。</summary>
        public bool ActionModeFromConfig { get; }
        /// <summary>模型训练时的奖励设置；读不到时是「不知道」和原因。</summary>
        public ModelTrainingSettings Training { get; }
    }
}
