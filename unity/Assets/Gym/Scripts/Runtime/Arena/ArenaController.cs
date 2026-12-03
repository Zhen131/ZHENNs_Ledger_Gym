// 这个文件是新观战场景的总控：挂上记住的模型，接上观战底座。
// 它按自己的时钟一天一天推，把每天的数交给画面。
// 它不算数（观战底座 AgentArenaFeed、ArenaRoundFeed），也不管每一块怎么画（ArenaView 和它的几块）。
// 一条决定：没有模型时 Agent 一直不启用，画面用中英两种文字说去点哪个菜单；日志里没有错误。
// 2026-12-03 定（W28 67B「做什么」第 1、6、9 条）。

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
    /// 看哪一回合：<see cref="RoundChoice"/>（菜单设），没有就用场景里写的那一个（默认 2022 熊市）。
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
        [Tooltip("Round to watch when the menu has not chosen one: validation-bear, validation-recovery or validation.")]
        [SerializeField] string roundName = ArenaRounds.Bear.Name;

        ArenaStageMesh mesh;
        RenderTexture stageTexture;
        AgentWatchTarget target;
        ArenaRoundFeed shownFeed;
        int shownDay = -1;

        /// <summary>按记录把模型挂到 Agent 上的那个东西；editor 加载时登记，打出来的包里为 null。</summary>
        public static IWatchModelSource ModelSource { get; set; }
        /// <summary>菜单选的回合名；为 null 时用场景里写的那一个。</summary>
        public static string RoundChoice { get; set; }

        /// <summary>场景里的 Agent（场景生成器接上）。</summary>
        public TradingAgent Agent { get => agent; set => agent = value; }
        /// <summary>挂画面的 UIDocument。</summary>
        public UIDocument Document { get => document; set => document = value; }
        /// <summary>拍舞台 3D 画面的相机。</summary>
        public Camera StageCamera { get => stageCamera; set => stageCamera = value; }
        /// <summary>舞台网格挂在哪。</summary>
        public MeshFilter StageMesh { get => stageMesh; set => stageMesh = value; }
        /// <summary>这一场的回合名（场景里写的）。</summary>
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
        /// <summary>这一场不变的信息；Start 之后才有。</summary>
        public ArenaSession Session { get; private set; }
        /// <summary>观战底座；开始看以后才有。</summary>
        public AgentArenaFeed Feed { get; private set; }
        /// <summary>播放；开始看以后才有。</summary>
        public WatchPlayback Playback { get; private set; }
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
        /// 这个函数按记录挂模型并开始看；没有记录、编辑器外、挂不上时在画面上说去点哪个菜单。
        /// 截图工具没有模型时先拍一张，再记住模型、调它一次。
        /// </summary>
        public void TryWatch()
        {
            if (IsWatching) return;
            string round = RoundChoice ?? roundName;
            WatchModelRecord record = WatchModelMemory.Read();
            string problem = record == null ? null
                : ModelSource == null ? "the Arena scene can only attach a model inside the Unity editor"
                : ModelSource.TryAttach(agent, record.model_asset, out string why) ? null : why;
            if (record == null || problem != null)
            {
                if (problem != null) Debug.LogWarning("[Gym] " + problem);
                GymSettings settings = GymConfigLoader.LoadForRuntime();
                Session = SessionFor(settings, ArenaRounds.Get(round), "", settings.ObservationSet);
                View.ShowSession(Session);
                Redraw(false);
                View.ShowNoModel(MenuPath);
                return;
            }
            ModelAsset = record.model_asset;
            // 没有模型时那一份是按配置写的；模型挂上以后观测档可能不同，等开局时按 Agent 重写
            Session = null;
            Feed = new AgentArenaFeed(agent, round);
            Feed.RoundStarted += OnRoundStarted;
            Feed.DayRecorded += OnDayRecorded;
            Academy.Instance.AutomaticSteppingEnabled = false;
            target = new AgentWatchTarget(agent);
            Playback = new WatchPlayback(target, ArenaLayout.DaysPerSecond, ArenaLayout.StartSpeedIndex);
            Playback.Changed += () => Redraw(true);
            Debug.Log($"[Gym] arena: watching {record.model_asset} (chosen from {record.source_file}) on {round}");
            agent.gameObject.SetActive(true);
        }

        /// <summary>这个函数做一个命令：暂停、调慢、调快、重来、走一天。还没开始看时什么都不做。</summary>
        public void Press(ArenaCommand command)
        {
            if (!IsWatching) return;
            ArenaCommands.Apply(Playback, command);
            if (command != ArenaCommand.Restart) return;
            // 走完后 Agent 已经自己回到开头，再重来不会再报一次「回合开始」。
            // 所以这里直接换成正在走的那一局
            shownFeed = Feed.Current;
            shownDay = -1;
            Redraw(false);
        }

        void Update()
        {
            foreach ((KeyCode key, ArenaCommand command) in ArenaCommands.Keys)
                if (Input.GetKeyDown(key)) Press(command);
            if (View != null) View.Overlay.Tick(Time.unscaledDeltaTime);
            if (IsWatching && !ManualClock) Playback.Advance(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// 离开时不把 Academy 的自动步进打开。
        /// 因为打开它会新建一个物体，卸载场景的途中新建物体 Unity 会报错。
        /// 新观战只在 editor 里用，退出播放时 Academy 本来就没了。
        /// </summary>
        void OnDestroy()
        {
            Playback?.Dispose();
            target?.Dispose();
            Feed?.Dispose();
            if (stageTexture != null)
            {
                if (stageCamera != null) stageCamera.targetTexture = null;
                stageTexture.Release();
                Destroy(stageTexture);
            }
        }

        void OnRoundStarted(ArenaRoundFeed round)
        {
            // 这一场的信息只在第一次开局时写一次、建一次格子；之后每局都一样，不再清空重建
            if (Session == null)
            {
                Session = SessionFor(agent.Settings, Feed.Round, Path.GetFileNameWithoutExtension(ModelAsset), agent.Env.ObservationSet);
                View.ShowSession(Session);
            }
            if (Session.Round != Feed.Round) throw new InvalidOperationException($"the session is {Session.Round}, the feed {Feed.Round}");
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

        /// <summary>这个函数按设置写出这一场的信息：三段日子从 gym-config.json 来，旋钮的档和带宽也是。</summary>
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
