using System.Globalization;
using Gym.Core.Accounting;
using Gym.Runtime.Agents;
using Gym.Runtime.Configuration;
using Gym.Runtime.Play;
using Unity.MLAgents;
using UnityEngine;

namespace Gym.Runtime.Watch
{
    /// <summary>
    /// Watch scene：让训练好的模型来开试玩那套画面。Agent 在 scene 里默认不激活（只推理又没有模型时，ML-Agents
    /// 一启用就抛异常）。开场时按 <see cref="WatchModelMemory"/> 记住的模型，请 <see cref="ModelSource"/> 把它挂到
    /// Agent 上；挂上了就 <see cref="StartWatching"/>：设好分段和费用、关掉自动步进，再激活 Agent。没有模型就在
    /// 画面上说去点哪个菜单，Agent 一直不激活，日志里没有错误。之后按自己的时钟一步一步推，走法和评估包一样。
    ///
    /// P 暂停和继续；暂停时 N 走一步；[ 和 ] 在 <see cref="StepsPerSecondChoices"/> 里调慢、调快；R 回到段首重来；
    /// L（或左上角的按钮）切换语言，由 <see cref="PlayLanguageSwitch"/> 管。读数面板最下面写观战自己的按键和状态；
    /// 旋钮模式下「上一步」那一行写目标仓位和换档次数（<see cref="HudView.ShowsDialTarget"/>）。观战用哪种动作模式
    /// 看 gym-config.json 的 actionMode（或 -gymActionMode），测试用 <see cref="TradingAgent.ActionModeOverride"/>。
    /// 走到段尾就停住，画面定格在走完那一刻，提示按 R 重来。
    /// </summary>
    public class WatchController : MonoBehaviour, IReadoutControls
    {
        public static readonly float[] DefaultStepsPerSecond = { 1, 2, 5, 10, 20, 50, 100, 200, 500 };
        public const int DefaultSpeedIndex = 2;

        [SerializeField] TradingAgent agent;
        [SerializeField] PlayLanguageSwitch language;
        [SerializeField] HudView hud;
        [SerializeField] CandleChartView chart;
        [SerializeField] WalletView wallet;
        [SerializeField] AvatarView avatar;
        [SerializeField] WatchNotice notice;
        [Tooltip("Segment to watch. Keep the test segment for the final numbers; pick it only then.")]
        [SerializeField] EvaluationSegment segment = EvaluationSegment.Validation;
        [Tooltip("Fee per order as a share of the order (0.001 = 0.1 %).")]
        [SerializeField] double feeRate = CostModel.DefaultFeeRate;
        [Tooltip("Fixed fee per filled order, in USDT.")]
        [SerializeField] double fixedFee;
        [Tooltip("Price slippage against the trader (0.0005 = 5 bp).")]
        [SerializeField] double slippage;
        [Tooltip("The speeds, in steps per second, that the [ and ] keys move through, slowest first.")]
        [SerializeField] float[] stepsPerSecondChoices = (float[])DefaultStepsPerSecond.Clone();
        [Tooltip("Index in the speeds above to start at.")]
        [SerializeField] int startSpeedIndex = DefaultSpeedIndex;

        AgentWatchTarget target;

        /// <summary>按记录把模型挂到 Agent 上的那个东西；editor 加载时登记，打出来的包里为 null。</summary>
        public static IWatchModelSource ModelSource { get; set; }

        public TradingAgent Agent { get => agent; set => agent = value; }
        public PlayLanguageSwitch Language { get => language; set => language = value; }
        public HudView Hud { get => hud; set => hud = value; }
        public CandleChartView Chart { get => chart; set => chart = value; }
        public WalletView Wallet { get => wallet; set => wallet = value; }
        public AvatarView Avatar { get => avatar; set => avatar = value; }
        public WatchNotice Notice { get => notice; set => notice = value; }
        public EvaluationSegment Segment { get => segment; set => segment = value; }
        public double FeeRate { get => feeRate; set => feeRate = value; }
        public double FixedFee { get => fixedFee; set => fixedFee = value; }
        public double Slippage { get => slippage; set => slippage = value; }
        public float[] StepsPerSecondChoices { get => stepsPerSecondChoices; set => stepsPerSecondChoices = value; }
        public int StartSpeedIndex { get => startSpeedIndex; set => startSpeedIndex = value; }

        /// <summary>开始观战以后才有；之前为 null。</summary>
        public WatchPlayback Playback { get; private set; }

        public bool IsWatching => Playback != null;

        /// <summary>为 true 时 Update 不拨播放的时钟，只有测试和截图工具拨它（按键照样处理）。</summary>
        public bool ManualClock { get; set; }

        /// <summary>正在看的模型（记录里的 asset 路径）；没有模型时为 null。</summary>
        public string ModelAsset { get; private set; }

        void Awake()
        {
            if (hud == null) return;
            hud.Controls = this;
            // 旋钮模式下「上一步」那一行改写成目标仓位和换档次数（下单模式照原样）
            hud.ShowsDialTarget = true;
        }

        void Start()
        {
            WatchModelRecord record = WatchModelMemory.Read();
            if (record == null)
            {
                ShowNoModel();
                return;
            }
            if (ModelSource == null)
            {
                Debug.LogWarning("[Gym] the Watch scene can only attach a model inside the Unity editor");
                ShowNoModel();
                return;
            }
            if (!ModelSource.TryAttach(agent, record.model_asset, out string problem))
            {
                Debug.LogWarning("[Gym] " + problem);
                ShowNoModel();
                return;
            }
            ModelAsset = record.model_asset;
            Debug.Log($"[Gym] watching {record.model_asset} (chosen from {record.source_file}) on the {segment} segment");
            StartWatching();
        }

        void ShowNoModel()
        {
            if (notice != null) notice.Show(WatchNoticeKind.NoModel);
        }

        /// <summary>
        /// 模型已经挂在 Agent 上以后调用：把分段和费用交给 Agent、关掉自动步进，再激活 Agent。Agent 一启用就会
        /// 初始化并回到段首，各个画面跟着画出来。
        /// </summary>
        public void StartWatching()
        {
            if (IsWatching || agent == null) return;
            // Agent 认段名；旧画面的枚举在这里换成名字，样子不变（第 69 批删旧画面）
            agent.SegmentOverride = segment == EvaluationSegment.Validation ? SegmentNames.Validation : SegmentNames.Test;
            agent.CostOverride = new CostModel(feeRate, fixedFee, slippage);
            Academy.Instance.AutomaticSteppingEnabled = false;
            target = new AgentWatchTarget(agent);
            Playback = new WatchPlayback(target, stepsPerSecondChoices, startSpeedIndex);
            Playback.Changed += OnPlaybackChanged;
            Playback.FrozenChanged += SetViewsFrozen;
            agent.gameObject.SetActive(true);
            OnPlaybackChanged();
        }

        void Update()
        {
            if (!IsWatching) return;
            if (Input.GetKeyDown(KeyCode.P)) Playback.TogglePause();
            if (Input.GetKeyDown(KeyCode.N)) Playback.StepOnce();
            if (Input.GetKeyDown(KeyCode.RightBracket)) Playback.Faster();
            if (Input.GetKeyDown(KeyCode.LeftBracket)) Playback.Slower();
            if (Input.GetKeyDown(KeyCode.R)) Playback.Restart();
            if (!ManualClock) Playback.Advance(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// 离开时不把 Academy 的自动步进打开：打开它会新建一个物体，卸载 scene 的途中新建物体 Unity 会报错。
        /// 观战只在 editor 里用，退出播放时 Academy 本来就没了。
        /// </summary>
        void OnDestroy()
        {
            if (Playback != null)
            {
                Playback.Changed -= OnPlaybackChanged;
                Playback.FrozenChanged -= SetViewsFrozen;
                Playback.Dispose();
            }
            target?.Dispose();
        }

        void SetViewsFrozen(bool frozen)
        {
            if (hud != null) hud.Frozen = frozen;
            if (chart != null) chart.Frozen = frozen;
            if (wallet != null) wallet.Frozen = frozen;
            if (avatar != null) avatar.Frozen = frozen;
        }

        void OnPlaybackChanged()
        {
            if (hud != null) hud.Draw();
            if (notice == null) return;
            if (Playback.Finished) notice.Show(WatchNoticeKind.EndOfSegment);
            else notice.Hide();
        }

        // ---- 读数面板最下面那几行（IReadoutControls）

        public string StatusLabel(PlayLanguage lang) =>
            PlayText.Format(PlayTextKey.WatchStatus, lang,
                PlayText.Get(segment == EvaluationSegment.Validation ? PlayTextKey.WatchSegmentValidation : PlayTextKey.WatchSegmentTest, lang));

        public string StatusValue(PlayLanguage lang)
        {
            if (Playback == null) return "-";
            if (Playback.Finished) return PlayText.Get(PlayTextKey.WatchFinished, lang);
            string speed = PlayText.Format(PlayTextKey.WatchSpeed, lang, Playback.StepsPerSecond.ToString("0.##", CultureInfo.InvariantCulture));
            return Playback.Paused ? speed + "  " + PlayText.Get(PlayTextKey.WatchPaused, lang) : speed;
        }

        public string KeysFirstLine(PlayLanguage lang) => PlayText.Get(PlayTextKey.WatchKeysFirst, lang);

        public string KeysSecondLine(PlayLanguage lang) => PlayText.Get(PlayTextKey.WatchKeysSecond, lang);
    }
}
