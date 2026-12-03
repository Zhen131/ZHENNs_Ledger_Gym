// 这个文件是试玩场景的总控：开一局，倒数，让时间往前走，接住 1 2 3 和 P [ ] R，走完进结算。
// 选了模型时，先让场景里 Agent 的一份拷贝在这一回合整段走完，再陪人一天天放出来。
// 它不算数（ArenaPlayer、观战底座），也不管每一块怎么画（ArenaPlayView 和它的几块）。
// 一条决定：智能体用观战同一套挂模型和底座的路走，所以每天的数和观战逐位相同。
// 一条决定：重来只换一个新的人，智能体那一份不重跑。
// 2026-12-03 定（W28 69B「做什么」第 1～6 条）。

using System;
using System.Collections.Generic;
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
    /// <summary>试玩走到哪一步了。</summary>
    public enum ArenaPlayPhase
    {
        /// <summary>开始前中间倒数 3、2、1；可以先按 1 2 3 选好开局的档。</summary>
        Countdown,
        /// <summary>时间自己往前走，人随时换档。</summary>
        Play,
        /// <summary>走完了，结算页；空格再玩一次。</summary>
        Result,
    }

    /// <summary>
    /// 这个类是试玩场景的总控。1 2 3 选档，P 暂停和继续，[ 调慢，] 调快，R 重来，暂停时 N 走一天；
    /// 结算页按空格或 R 再玩一次。从哪一回合玩：菜单选的回合，没有就用场景里写的（默认 2022 熊市）。
    /// </summary>
    public sealed class ArenaPlayController : MonoBehaviour
    {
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
        [SerializeField] Texture2D playerPicture;
        [SerializeField] Texture2D agentPicture;
        [SerializeField] Texture2D rivalPicture;
        [Tooltip("Round to play when the menu has not chosen one: validation-bear, validation-recovery or validation.")]
        [SerializeField] string roundName = ArenaRounds.Bear.Name;

        ArenaStageMesh mesh;
        RenderTexture stageTexture;
        float countdownLeft;
        int speedIndex = ArenaPlayRules.StartSpeedIndex;

        /// <summary>场景里的 Agent（场景生成器接上）；它自己一直不启用，挂模型时拿它的一份拷贝来走。</summary>
        public TradingAgent Agent { get => agent; set => agent = value; }
        /// <summary>挂画面的 UIDocument。</summary>
        public UIDocument Document { get => document; set => document = value; }
        /// <summary>拍舞台 3D 画面的相机。</summary>
        public Camera StageCamera { get => stageCamera; set => stageCamera = value; }
        /// <summary>舞台网格挂在哪。</summary>
        public MeshFilter StageMesh { get => stageMesh; set => stageMesh = value; }
        /// <summary>要玩的回合名（场景里写的）。</summary>
        public string RoundName { get => roundName; set => roundName = value; }

        /// <summary>画面；Start 之后才有。</summary>
        public ArenaPlayView View { get; private set; }
        /// <summary>这一局不变的信息；开局之后才有。</summary>
        public ArenaSession Session { get; private set; }
        /// <summary>这一局；开局之后才有。</summary>
        public ArenaPlayGame Game { get; private set; }
        /// <summary>这一局的播放；开局之后才有。</summary>
        public WatchPlayback Playback { get; private set; }
        /// <summary>现在走到哪一步。</summary>
        public ArenaPlayPhase Phase { get; private set; }
        /// <summary>倒数还剩几秒。</summary>
        public float CountdownLeft => countdownLeft;
        /// <summary>为 true 时 Update 不拨时钟，只有测试和截图工具拨它（<see cref="Tick"/>）。</summary>
        public bool ManualClock { get; set; }
        /// <summary>智能体的模型（记录里的 asset 路径）；没选模型或挂不上时为 null。</summary>
        public string ModelAsset { get; private set; }
        /// <summary>人走完那一局的结算单；还没走完时是 null。</summary>
        public ArenaRoundReport PlayerReport { get; private set; }

        /// <summary>这个函数把四个字体和三张图交进来（场景生成器调）。</summary>
        public void UseArt(Font medium, Font semiBold, Font bold, Font mono, Texture2D player, Texture2D agentImage, Texture2D rivalImage)
        {
            labelMedium = medium;
            labelSemiBold = semiBold;
            labelBold = bold;
            numbers = mono;
            playerPicture = player;
            agentPicture = agentImage;
            rivalPicture = rivalImage;
        }

        void Start()
        {
            document.panelSettings = Instantiate(document.panelSettings);
            View = new ArenaPlayView(new ArenaFonts(labelMedium, labelSemiBold, labelBold, numbers), playerPicture, agentPicture, rivalPicture);
            document.rootVisualElement.Add(View.Root);
            View.Pressed += Press;
            SetUpStage();
            Begin();
        }

        /// <summary>
        /// 这个函数开一局：按记录挂模型，让智能体在这一回合整段走完；没有记录、挂不上时只有人和对手。
        /// 再开好人、预跑三个回合的对手，从倒数开始。截图工具换了模型以后再调它一次。
        /// </summary>
        public void Begin()
        {
            Playback?.Dispose();
            ArenaRound round = ArenaRounds.Get(ArenaController.RoundChoice ?? roundName);
            GymSettings settings = GymConfigLoader.LoadForRuntime();
            List<SegmentSpec> segments = Segments(settings);
            SegmentSpec segment = segments[round.Order];

            WatchModelRecord record = WatchModelMemory.Read();
            ArenaAgentRun run = null;
            ModelAsset = null;
            if (record != null)
            {
                run = RunAgent(round, segment, record, out string problem);
                if (run == null) Debug.LogWarning($"[Gym] arena play: no agent this time: {problem}");
                else ModelAsset = record.model_asset;
            }
            Func<ArenaPlayer> newPlayer = run != null
                ? () => ArenaPlayer.Like(round, segment, run.Template)
                : (Func<ArenaPlayer>)(() => new ArenaPlayer(round, segment, settings.Series, settings.Rules, settings.Config.initialCash,
                    ArenaPlayRules.NoModelObservations, null));
            Game = new ArenaPlayGame(newPlayer, run?.Round, run?.Report);
            Game.DayWalked += _ => Redraw(true);
            Game.Restarted += () => Redraw(false);

            string modelName = run == null ? "" : ArenaController.RunName(record);
            Session = new ArenaSession(round, segments, modelName, settings.Current?.Symbol, Game.Player.Levels, ArenaPlayer.Dial().Band,
                Game.Player.Env.ObservationSet);
            var match = new ArenaMatch();
            var previews = new ArenaRoundFeed[ArenaRounds.All.Count];
            for (int i = 0; i < previews.Length; i++) previews[i] = ArenaRoundFeed.Preview(ArenaRounds.All[i], segments[i], Game.Player.Env);
            match.UsePreviews(previews);
            View.ShowSession(Session, match, Game.HasAgent);

            Playback = new WatchPlayback(Game, ArenaLayout.DaysPerSecond, speedIndex);
            Playback.Changed += () => Redraw(false);
            Game.Finished += OnFinished;
            Debug.Log($"[Gym] arena play: {round}, " + (Game.HasAgent ? $"with the agent {record.model_asset}" : "just the person and the rival"));
            StartCountdown();
        }

        /// <summary>
        /// 这个函数做一个命令：暂停、调慢、调快、重来、走一天。
        /// 结算页按重来就再玩一次；倒数时按暂停停住倒数。
        /// </summary>
        public void Press(ArenaCommand command)
        {
            if (Playback == null) return;
            if (command == ArenaCommand.Restart)
            {
                PlayAgain();
                return;
            }
            if (Phase == ArenaPlayPhase.Result) return;
            if (Phase == ArenaPlayPhase.Countdown && command == ArenaCommand.StepOne) return;
            ArenaCommands.Apply(Playback, command);
            speedIndex = Playback.SpeedIndex;
        }

        /// <summary>这个函数记下人按的档（下标），从下一个决策日起生效；结算页上不管用。</summary>
        public void Choose(int level)
        {
            if (Game == null || Phase == ArenaPlayPhase.Result) return;
            Game.Choose(level);
            Redraw(false);
        }

        /// <summary>这个函数是空格做的事：结算页上再玩一次，别的时候不动。</summary>
        public void Next()
        {
            if (Phase == ArenaPlayPhase.Result) PlayAgain();
        }

        /// <summary>这个函数把时钟往前拨 <paramref name="seconds"/> 秒：倒数时数倒数，走的时候往前走，动效照走。</summary>
        public void Tick(float seconds)
        {
            View?.Tick(seconds);
            if (Playback == null) return;
            if (Phase == ArenaPlayPhase.Countdown)
            {
                if (Playback.Paused) return;
                countdownLeft = Math.Max(0, countdownLeft - seconds);
                View.ShowCountdown(countdownLeft);
                if (countdownLeft <= 0) Phase = ArenaPlayPhase.Play;
                return;
            }
            if (Phase == ArenaPlayPhase.Play) Playback.Advance(seconds);
        }

        void Update()
        {
            foreach ((KeyCode key, int level) in ArenaPlayRules.LevelKeys)
                if (Input.GetKeyDown(key)) Choose(level);
            foreach ((KeyCode key, ArenaCommand command) in ArenaCommands.Keys)
                if (Input.GetKeyDown(key)) Press(command);
            if (Input.GetKeyDown(ArenaFlow.NextKey)) Next();
            if (!ManualClock) Tick(Time.unscaledDeltaTime);
        }

        void OnDestroy()
        {
            Playback?.Dispose();
            if (stageTexture == null) return;
            if (stageCamera != null) stageCamera.targetTexture = null;
            stageTexture.Release();
            Destroy(stageTexture);
        }

        /// <summary>这个函数让人回到第一天、从 50% 重新来，先倒数。</summary>
        void PlayAgain()
        {
            View.Result.Hide();
            PlayerReport = null;
            Playback.Restart();
            StartCountdown();
        }

        void StartCountdown()
        {
            Phase = ArenaPlayPhase.Countdown;
            countdownLeft = ArenaPlayRules.CountdownSeconds;
            View.Result.Hide();
            View.ShowCountdown(countdownLeft);
            Redraw(false);
        }

        /// <summary>这个函数在人走完最后一天时进结算：人的结算单由底座出，智能体用它自己那一份。</summary>
        void OnFinished()
        {
            PlayerReport = Game.Player.Report();
            Phase = ArenaPlayPhase.Result;
            View.Result.Show(Session, PlayerReport, Game.AgentReport, Game.Player.Feed.Days.Count);
        }

        /// <summary>这个函数按人走到的那一天重画画面和舞台。</summary>
        void Redraw(bool jump)
        {
            if (View == null || Session == null || Game == null) return;
            var status = new ArenaStatus(Playback?.Paused ?? false, Game.Over, Playback?.StepsPerSecond ?? ArenaLayout.DaysPerSecond[ArenaPlayRules.StartSpeedIndex]);
            var frame = new ArenaFrame(Session, Game.Player.Feed, Game.DayIndex, status);
            View.Show(frame, Game, jump);
            mesh.Draw(View.Pillars, View.Trails(), View.Overlay.RivalLane);
        }

        /// <summary>
        /// 这个函数让场景里 Agent 的一份拷贝挂上模型，在这一回合整段走完。
        /// 它交出每天的数、结算单和它的环境。
        /// 走的路和观战一样：同一个挂模型的办法、同一份底座，自动步进关掉、一步一步推。
        /// 出错：没有挂模型的办法、挂不上时返回 null，原因写进 <paramref name="problem"/>。
        /// </summary>
        ArenaAgentRun RunAgent(ArenaRound round, SegmentSpec segment, WatchModelRecord record, out string problem)
        {
            if (ArenaController.ModelSource == null)
            {
                problem = "the arena can only attach a model inside the Unity editor";
                return null;
            }
            GameObject copy = Instantiate(agent.gameObject, agent.transform.parent);
            copy.name = $"{agent.gameObject.name} (play)";
            var walker = copy.GetComponent<TradingAgent>();
            if (!ArenaController.ModelSource.TryAttach(walker, record.model_asset, out problem))
            {
                Destroy(copy);
                return null;
            }
            var feed = new AgentArenaFeed(walker, round.Name);
            try
            {
                Academy.Instance.AutomaticSteppingEnabled = false;
                copy.SetActive(true);
                // 一天一步；多给一倍的步数，走不完就是出了错
                int limit = 2 * ((segment.EndDate - segment.StartDate).Days + 2);
                for (int i = 0; feed.LastReport == null; i++)
                {
                    if (i > limit) throw new InvalidOperationException($"the agent did not finish {round} within {limit} steps");
                    Academy.Instance.EnvironmentStep();
                }
                return new ArenaAgentRun(feed.LastRound, feed.LastReport, walker.Env);
            }
            finally
            {
                feed.Dispose();
                copy.SetActive(false);
                Destroy(copy);
            }
        }

        /// <summary>这个函数按 gym-config.json 列出三个回合的段，按回合名单的顺序。</summary>
        static List<SegmentSpec> Segments(GymSettings settings)
        {
            var segments = new List<SegmentSpec>();
            foreach (ArenaRound r in ArenaRounds.All)
            {
                if (!settings.TryGetEvaluationSegment(r.Name, out SegmentSpec segment))
                    throw new InvalidOperationException($"gym-config.json has no evaluation segment {r.Name}");
                segments.Add(segment);
            }
            return segments;
        }

        /// <summary>这个函数把舞台的相机、网格和那张图接好，和观战一样。</summary>
        void SetUpStage()
        {
            int scale = ArenaLayout.StageSupersample;
            stageTexture = new RenderTexture((int)ArenaLayout.Stage.width * scale, (int)ArenaLayout.Stage.height * scale, 24)
            {
                antiAliasing = 4,
                name = "Arena play stage",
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

        /// <summary>这个函数把截一张图要用的那张图交出来：画面整块画进 <paramref name="texture"/>；给 null 时回到画在屏幕上。</summary>
        public void RenderInto(RenderTexture texture) => document.panelSettings.targetTexture = texture;

        /// <summary>智能体在这一回合走完的那一份：每天的数、结算单、它用的环境（人照它开局）。</summary>
        sealed class ArenaAgentRun
        {
            public ArenaAgentRun(ArenaRoundFeed round, ArenaRoundReport report, TradingEnv template)
            {
                Round = round;
                Report = report;
                Template = template;
            }

            public ArenaRoundFeed Round { get; }
            public ArenaRoundReport Report { get; }
            public TradingEnv Template { get; }
        }
    }
}
