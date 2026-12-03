// 这个文件是新观战场景的总控：挂上记住的模型，接上观战底座。
// 一场三个回合按流程往下走。
// 它按自己的时钟一天一天推，把每天的数交给画面；空格、R 按流程换到开场、观战、结算、总分。
// 它不算数（观战底座 AgentArenaFeed、ArenaRoundFeed），也不管每一块怎么画（ArenaView 和它的几块）。
// 一条决定：每个回合用场景里那个 Agent 的一份新拷贝来走，换回合就换一份。
// 因为 Agent 走哪个回合只在初始化时定一次。
// 一条决定：第一个回合一开局，就把三个回合的对手都先跑好。
// 这样开场和任务栏从一开始就有门槛的数。
// 2026-12-03 定（W28 67B「做什么」第 1、6、9 条；68B「做什么」第 1、5 条）。

using System;
using System.Collections.Generic;
using System.IO;
using Gym.Core.Arena;
using Gym.Core.Env;
using Gym.Core.Market;
using Gym.Runtime.Agents;
using Gym.Runtime.Configuration;
using Gym.Runtime.Watch;
using Unity.MLAgents;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gym.Runtime.Arena
{
    /// <summary>
    /// 这个类是新观战场景的总控。P 暂停和继续，[ 调慢，] 调快，R 回到回合开头，暂停时 N 走一天；右上角四个按钮同样。
    /// 空格：开场时开始，结算时去下一回合；总分页按 R 回到第一回合开场。
    /// 从哪一回合开始：<see cref="RoundChoice"/>（菜单设），没有就用场景里写的那一个（默认 2022 熊市）。
    /// </summary>
    public sealed class ArenaController : MonoBehaviour
    {
        /// <summary>选模型的菜单，没有模型时画面上叫人去点它。</summary>
        public const string MenuPath = "Gym/Arena/Watch a Model...";

        /// <summary>相机近平面和远平面，单位是设计稿像素；舞台里的东西都在这两者之间。</summary>
        const float Near = 10, Far = 20000;

        [SerializeField] TradingAgent agent;
        [SerializeField] UIDocument document;
        [SerializeField] Camera stageCamera;
        [SerializeField] MeshFilter stageMesh;
        [SerializeField] Font labelMedium;
        [SerializeField] Font labelSemiBold;
        [SerializeField] Font labelBold;
        [SerializeField] Font numbers;
        [SerializeField] Texture2D agentPicture;
        [SerializeField] Texture2D rivalPicture;
        [Tooltip("Round to start from when the menu has not chosen one: validation-bear, validation-recovery or validation.")]
        [SerializeField] string roundName = ArenaRounds.Bear.Name;

        ArenaStageMesh mesh;
        RenderTexture stageTexture;
        AgentWatchTarget target;
        TradingAgent walking;
        ArenaRoundFeed shownFeed;
        int shownDay = -1;
        int speedIndex = ArenaLayout.StartSpeedIndex;
        string modelName = "";

        /// <summary>按记录把模型挂到 Agent 上的那个东西；editor 加载时登记，打出来的包里为 null。</summary>
        public static IWatchModelSource ModelSource { get; set; }
        /// <summary>菜单选的回合名；为 null 时用场景里写的那一个。</summary>
        public static string RoundChoice { get; set; }

        /// <summary>场景里的 Agent（场景生成器接上）；它自己一直不启用，每个回合拿它的一份拷贝来走。</summary>
        public TradingAgent Agent { get => agent; set => agent = value; }
        /// <summary>正在走这一回合的那份 Agent 拷贝；还没开始看时是 null。</summary>
        public TradingAgent Walking => walking;
        /// <summary>挂画面的 UIDocument。</summary>
        public UIDocument Document { get => document; set => document = value; }
        /// <summary>拍舞台 3D 画面的相机。</summary>
        public Camera StageCamera { get => stageCamera; set => stageCamera = value; }
        /// <summary>舞台网格挂在哪。</summary>
        public MeshFilter StageMesh { get => stageMesh; set => stageMesh = value; }
        /// <summary>开始的回合名（场景里写的）。</summary>
        public string RoundName { get => roundName; set => roundName = value; }

        /// <summary>这个函数把四个字体文件和两张图交进来（场景生成器调）。</summary>
        public void UseArt(Font medium, Font semiBold, Font bold, Font mono, Texture2D agentImage, Texture2D rivalImage)
        {
            labelMedium = medium;
            labelSemiBold = semiBold;
            labelBold = bold;
            numbers = mono;
            agentPicture = agentImage;
            rivalPicture = rivalImage;
        }

        /// <summary>画面；Start 之后才有。</summary>
        public ArenaView View { get; private set; }
        /// <summary>这一回合不变的信息；Start 之后才有。</summary>
        public ArenaSession Session { get; private set; }
        /// <summary>正在走的这一回合的观战底座；开始看以后才有。</summary>
        public AgentArenaFeed Feed { get; private set; }
        /// <summary>正在走的这一回合的播放；开始看以后才有。</summary>
        public WatchPlayback Playback { get; private set; }
        /// <summary>这一场三个回合的账：预跑的对手和走完的结算单。</summary>
        public ArenaMatch Match { get; } = new ArenaMatch();
        /// <summary>流程走到哪一站了。</summary>
        public ArenaStop Stop { get; private set; }
        /// <summary>开始看了（模型挂上了）。</summary>
        public bool IsWatching => Playback != null;
        /// <summary>画面正在显示的那一回合的数据。</summary>
        public ArenaRoundFeed ShownFeed => shownFeed;
        /// <summary>画面正在显示第几天（从 0 数），还没走是 −1。</summary>
        public int ShownDay => shownDay;
        /// <summary>为 true 时 Update 不拨播放的时钟，只有测试和截图工具拨它。</summary>
        public bool ManualClock { get; set; }
        /// <summary>正在看的模型（记录里的 asset 路径）；没有模型时为 null。</summary>
        public string ModelAsset { get; private set; }

        void Start()
        {
            document.panelSettings = Instantiate(document.panelSettings);
            View = new ArenaView(new ArenaFonts(labelMedium, labelSemiBold, labelBold, numbers), agentPicture, rivalPicture);
            document.rootVisualElement.Add(View.Root);
            View.Pressed += Press;
            SetUpStage();
            TryWatch();
        }

        /// <summary>
        /// 这个函数按记录挂模型，从选好的那一回合的开场开始；没有记录、编辑器外、挂不上时在画面上说去点哪个菜单。
        /// 截图工具没有模型时先拍一张，再记住模型、调它一次。
        /// </summary>
        public void TryWatch()
        {
            if (IsWatching) return;
            ArenaRound round = ArenaRounds.Get(RoundChoice ?? roundName);
            WatchModelRecord record = WatchModelMemory.Read();
            ModelAsset = record?.model_asset;
            // 模型牌写训练时那一次的名字（.onnx 所在的文件夹名），例如 dd-0.5-s4-20261203
            modelName = record == null ? "" : RunName(record);
            string problem = record == null ? null
                : ModelSource == null ? "the Arena scene can only attach a model inside the Unity editor"
                : StartRound(round.Order);
            if (record == null || problem != null)
            {
                if (problem != null) Debug.LogWarning("[Gym] " + problem);
                ModelAsset = null;
                GymSettings settings = GymConfigLoader.LoadForRuntime();
                Session = SessionFor(settings, round, "", settings.ObservationSet);
                View.ShowSession(Session);
                Redraw(false);
                View.ShowNoModel(MenuPath);
                return;
            }
            Debug.Log($"[Gym] arena: watching {record.model_asset} (chosen from {record.source_file}) from {round}");
            GoTo(ArenaFlow.Start(round));
        }

        /// <summary>
        /// 这个函数做一个命令：暂停、调慢、调快、重来、走一天。还没开始看时什么都不做。
        /// 开场时按暂停或走一天，直接进观战；总分页按 R 回到第一回合开场。
        /// </summary>
        public void Press(ArenaCommand command)
        {
            if (!IsWatching) return;
            if (command == ArenaCommand.Restart)
            {
                Restart();
                return;
            }
            if ((command == ArenaCommand.Pause || command == ArenaCommand.StepOne) && Stop.Phase == ArenaPhase.Intro) GoTo(ArenaFlow.PlayKey(Stop));
            if (Stop.Phase == ArenaPhase.Final) return;
            ArenaCommands.Apply(Playback, command);
            speedIndex = Playback.SpeedIndex;
        }

        /// <summary>这个函数是空格做的事：开场时开始观战，结算时去下一回合或总分；别的时候不动。</summary>
        public void Next()
        {
            if (!IsWatching) return;
            ArenaStop to = ArenaFlow.Next(Stop);
            if (to.Phase == Stop.Phase && to.Round == Stop.Round) return;
            GoTo(to);
        }

        void Update()
        {
            foreach ((KeyCode key, ArenaCommand command) in ArenaCommands.Keys)
                if (Input.GetKeyDown(key)) Press(command);
            if (Input.GetKeyDown(ArenaFlow.NextKey)) Next();
            View?.Tick(Time.unscaledDeltaTime);
            if (IsWatching && !ManualClock && Stop.Phase == ArenaPhase.Watch) Playback.Advance(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// 离开时不把 Academy 的自动步进打开。
        /// 因为打开它会新建一个物体，卸载场景的途中新建物体 Unity 会报错。
        /// 新观战只在 editor 里用，退出播放时 Academy 本来就没了。
        /// </summary>
        void OnDestroy()
        {
            // 场景卸载时那份 Agent 拷贝跟着一起删，这里只断开事件，不去停用它
            DropRound(false);
            if (stageTexture != null)
            {
                if (stageCamera != null) stageCamera.targetTexture = null;
                stageTexture.Release();
                Destroy(stageTexture);
            }
        }

        /// <summary>
        /// 这个函数换到流程里的一站。
        /// 开场时换一份新的 Agent 去走那一回合；结算和总分打开那一整页。
        /// 流程怎么走只看 <see cref="ArenaFlow"/>，这里只照它做。
        /// </summary>
        void GoTo(ArenaStop to)
        {
            ArenaStop from = Stop;
            Stop = to;
            switch (to.Phase)
            {
                case ArenaPhase.Intro:
                    if (walking == null || Feed.Round.Order != to.Round || from.Phase == ArenaPhase.Final)
                    {
                        if (from.Phase == ArenaPhase.Final) Match.ClearReports();
                        string problem = StartRound(to.Round);
                        if (problem != null) throw new InvalidOperationException(problem);
                    }
                    View.Intro.Show(Session, Match.Preview(to.Round), Feed.Current?.Training);
                    break;
                case ArenaPhase.Result:
                    View.Result.Show(Session, Feed.LastReport, Match, Feed.LastRound.Days.Count);
                    break;
                case ArenaPhase.Final:
                    View.Final.Show(Session, Match);
                    break;
            }
            View.ShowPhase(to.Phase);
        }

        /// <summary>
        /// 这个函数是 R 做的事。观战和结算时回到这一回合的第一天；总分页时回到第一回合开场；开场时不动。
        /// 走完后 Agent 已经自己回到开头，再重来不会再报「回合开始」。
        /// 所以直接换成正在走的那一局。
        /// </summary>
        void Restart()
        {
            ArenaStop to = ArenaFlow.Restart(Stop);
            if (to.Phase == ArenaPhase.Intro)
            {
                if (Stop.Phase == ArenaPhase.Final) GoTo(to);
                return;
            }
            ArenaCommands.Apply(Playback, ArenaCommand.Restart);
            GoTo(to);
            shownFeed = Feed.Current;
            shownDay = -1;
            Redraw(false);
        }

        /// <summary>
        /// 这个函数拿场景里 Agent 的一份新拷贝去走第 <paramref name="round"/> 个回合：挂模型、接底座、接播放，再启用它。
        /// 启用时 Agent 马上开局，底座跑完这一回合的对手，<see cref="OnRoundStarted"/> 接着写好这一回合的信息。
        /// 出错：模型挂不上时返回原因（英文），什么都不启用。
        /// </summary>
        string StartRound(int round)
        {
            DropRound(true);
            GameObject copy = Instantiate(agent.gameObject, agent.transform.parent);
            copy.name = $"{agent.gameObject.name} R{round + 1}";
            var next = copy.GetComponent<TradingAgent>();
            if (!ModelSource.TryAttach(next, ModelAsset, out string why))
            {
                Destroy(copy);
                return why;
            }
            walking = next;
            Feed = new AgentArenaFeed(next, ArenaRounds.All[round].Name);
            Feed.RoundStarted += OnRoundStarted;
            Feed.DayRecorded += OnDayRecorded;
            Feed.RoundFinished += OnRoundFinished;
            Academy.Instance.AutomaticSteppingEnabled = false;
            target = new AgentWatchTarget(next);
            Playback = new WatchPlayback(target, ArenaLayout.DaysPerSecond, speedIndex);
            Playback.Changed += () => Redraw(true);
            copy.SetActive(true);
            return null;
        }

        /// <summary>
        /// 这个函数放下正在走的那一回合：先断开底座和播放；<paramref name="removeAgent"/> 为 true 时再停用、删掉那份 Agent 拷贝。
        /// 为什么先断开：停用时别再有事件进来（2026-12-03 执行时定，W28 68C）。
        /// </summary>
        void DropRound(bool removeAgent)
        {
            Playback?.Dispose();
            target?.Dispose();
            Feed?.Dispose();
            Playback = null;
            target = null;
            Feed = null;
            if (!removeAgent || walking == null) return;
            walking.gameObject.SetActive(false);
            Destroy(walking.gameObject);
            walking = null;
        }

        void OnRoundStarted(ArenaRoundFeed round)
        {
            // 这一回合的信息只在这份 Agent 第一次开局时写一次、建一次格子；它走到头自己再开局时不清空重建
            if (Session == null || Session.Round != Feed.Round || Session.ModelName.Length == 0)
            {
                Session = SessionFor(walking.Settings, Feed.Round, modelName, walking.Env.ObservationSet);
                if (!Match.Previewed) Match.UsePreviews(Previews(walking.Env, Session));
                CheckPreview(round);
                View.ShowSession(Session, Match);
            }
            // 走到头时画面定格在最后一天，不理会紧接着 Agent 自己开的下一局，直到按 R
            if (Playback != null && Playback.Frozen) return;
            shownFeed = round;
            shownDay = -1;
            Redraw(false);
        }

        void OnDayRecorded(ArenaDay day)
        {
            shownFeed = Feed.Current;
            shownDay = day.Number;
            Redraw(true);
        }

        /// <summary>这个函数在一回合走完时记下结算单，流程进结算那一页。</summary>
        void OnRoundFinished(ArenaRoundScore score)
        {
            Match.Finished(Feed.LastReport);
            GoTo(ArenaFlow.RoundOver(Stop.Phase == ArenaPhase.Intro ? new ArenaStop(ArenaPhase.Watch, Stop.Round) : Stop));
        }

        /// <summary>
        /// 这个函数核这一回合真开局时跑的对手和开场前预跑的一样（门槛、天数）。
        /// 不一样说明两边的环境不一样，开场写的门槛就是错的，日志写一条错误。
        /// </summary>
        void CheckPreview(ArenaRoundFeed round)
        {
            ArenaRoundFeed preview = Match.Preview(round.Round.Order);
            if (preview.ThresholdValue != round.ThresholdValue || preview.OpponentDayCount != round.OpponentDayCount)
                Debug.LogError($"[Gym] arena: the rival of {round.Round} walked {round.OpponentDayCount} days with the line {round.ThresholdValue}, " +
                               $"but the preview said {preview.OpponentDayCount} days with {preview.ThresholdValue}");
        }

        /// <summary>
        /// 这个函数回答模型叫什么：选的 .onnx 所在文件夹的名字（训练那一次的名字）；文件夹名拿不到时用导入后的文件名。
        /// 举例：results/round5/dd-0.5-s4-20261203/TradingAgent.onnx → 答 dd-0.5-s4-20261203。
        /// </summary>
        public static string RunName(WatchModelRecord record)
        {
            string folder = string.IsNullOrEmpty(record.source_file) ? null : Path.GetFileName(Path.GetDirectoryName(record.source_file));
            return string.IsNullOrEmpty(folder) ? Path.GetFileNameWithoutExtension(record.model_asset) : folder;
        }

        /// <summary>这个函数在第一个开局的环境上，按三个回合的日子先把三个对手都跑完。</summary>
        static ArenaRoundFeed[] Previews(TradingEnv template, ArenaSession session)
        {
            var feeds = new ArenaRoundFeed[ArenaRounds.All.Count];
            for (int i = 0; i < feeds.Length; i++) feeds[i] = ArenaRoundFeed.Preview(ArenaRounds.All[i], session.Segments[i], template);
            return feeds;
        }

        /// <summary>这个函数按现在显示的那一回合、那一天重画画面和舞台。</summary>
        void Redraw(bool jump)
        {
            if (View == null || Session == null) return;
            var status = new ArenaStatus(Playback?.Paused ?? false, Playback?.Finished ?? false, Playback?.StepsPerSecond ?? ArenaLayout.DaysPerSecond[ArenaLayout.StartSpeedIndex]);
            View.Show(new ArenaFrame(Session, shownFeed, shownDay, status), jump);
            mesh.Draw(View.Pillars, View.TrailLanes, View.Overlay.RivalLane);
        }

        /// <summary>这个函数把舞台的相机、网格和那张图接好。
        /// 相机按设计稿的透视拍进图里，图铺在画面的舞台那块。</summary>
        void SetUpStage()
        {
            int scale = ArenaLayout.StageSupersample;
            stageTexture = new RenderTexture((int)ArenaLayout.Stage.width * scale, (int)ArenaLayout.Stage.height * scale, 24)
            {
                antiAliasing = 4,
                name = "Arena stage",
            };
            stageCamera.targetTexture = stageTexture;
            stageCamera.clearFlags = CameraClearFlags.SolidColor;
            stageCamera.backgroundColor = ArenaPalette.Stage;
            stageCamera.transform.SetPositionAndRotation(ArenaStageGeometry.CameraPosition, Quaternion.identity);
            stageCamera.nearClipPlane = Near;
            stageCamera.farClipPlane = Far;
            stageCamera.projectionMatrix = ArenaStageGeometry.Projection(Near, Far);
            mesh = new ArenaStageMesh();
            stageMesh.sharedMesh = mesh.Mesh;
            stageMesh.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            View.SetStageImage(stageTexture);
        }

        /// <summary>
        /// 这个函数把截一张图要用的那张图交出来：画面整块画进 <paramref name="texture"/>；给 null 时回到画在屏幕上。
        /// </summary>
        public void RenderInto(RenderTexture texture) => document.panelSettings.targetTexture = texture;

        /// <summary>这个函数按设置写出这一回合的信息：三段日子从 gym-config.json 来，旋钮的档和带宽也是。</summary>
        static ArenaSession SessionFor(GymSettings settings, ArenaRound round, string modelName, ObservationSet set)
        {
            var segments = new List<SegmentSpec>();
            foreach (ArenaRound r in ArenaRounds.All)
            {
                if (!settings.TryGetEvaluationSegment(r.Name, out SegmentSpec segment))
                    throw new InvalidOperationException($"gym-config.json has no evaluation segment {r.Name}");
                segments.Add(segment);
            }
            return new ArenaSession(round, segments, modelName, settings.Current?.Symbol, settings.DialLevels, settings.RebalanceBand, set);
        }
    }
}
