using System.Collections.Generic;
using System.IO;
using Gym.Core.Env;
using Gym.Runtime.Agents;
using Gym.Runtime.Arena;
using Gym.Runtime.Evaluation;
using Gym.Runtime.Play;
using Gym.Runtime.Watch;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Gym.Editor
{
    /// <summary>
    /// 用代码生成 Agent 的 prefab 和各个 scene，这样不用打开 editor 界面，从命令行就能重新生成：
    ///
    ///   Unity -batchmode -nographics -projectPath "$PWD/unity" -executeMethod Gym.Editor.GymSceneBuilder.BuildAll -quit
    /// </summary>
    public static class GymSceneBuilder
    {
        public const string PrefabPath = "Assets/Gym/Prefabs/TradingAgent.prefab";
        public const string TrainingScenePath = "Assets/Gym/Scenes/Training.unity";
        public const string PlayScenePath = "Assets/Gym/Scenes/Play.unity";
        public const string EvalScenePath = "Assets/Gym/Scenes/Eval.unity";
        /// <summary>观战：不进打包清单，只在 editor 里用。</summary>
        public const string WatchScenePath = "Assets/Gym/Scenes/Watch.unity";
        public const string ChartMaterialPath = "Assets/Gym/Art/Materials/CandleChart.mat";
        public const int TrainingAgentCount = 16;

        // ---- 新观战（第 67 批起）：场景和它用的字体、图片、着色器、画面设置，路径都写在这里

        /// <summary>新的观战主画面：不进打包清单，只在 editor 里用。</summary>
        public const string ArenaScenePath = "Assets/Gym/Scenes/Arena.unity";
        /// <summary>新观战画面的 UI Toolkit 设置：按 1600 × 900 缩放。</summary>
        public const string ArenaPanelPath = "Assets/Gym/Art/UI/ArenaPanel.asset";
        /// <summary>UI Toolkit 运行时要的主题文件，只引用 Unity 自带的默认主题。</summary>
        public const string ArenaThemePath = "Assets/Gym/Art/UI/ArenaTheme.tss";
        /// <summary>舞台用的着色器：纯色、不受光照。</summary>
        public const string ArenaShaderPath = "Assets/Gym/Art/Shaders/ArenaUnlit.shader";
        /// <summary>舞台不透明的那份材质（写深度）。</summary>
        public const string ArenaSolidMaterialPath = "Assets/Gym/Art/Materials/ArenaSolid.mat";
        /// <summary>舞台半透明的那份材质（不写深度）。</summary>
        public const string ArenaSeeThroughMaterialPath = "Assets/Gym/Art/Materials/ArenaSeeThrough.mat";
        /// <summary>英文标签的字体，中等粗细；许可在同一文件夹的 OFL.txt。</summary>
        public const string ArenaFontMediumPath = "Assets/Gym/Art/Fonts/ChakraPetch/ChakraPetch-Medium.ttf";
        /// <summary>英文标签的字体，半粗。</summary>
        public const string ArenaFontSemiBoldPath = "Assets/Gym/Art/Fonts/ChakraPetch/ChakraPetch-SemiBold.ttf";
        /// <summary>英文标签的字体，粗。</summary>
        public const string ArenaFontBoldPath = "Assets/Gym/Art/Fonts/ChakraPetch/ChakraPetch-Bold.ttf";
        /// <summary>数字的字体（可变字体，Unity 只用它的默认粗细，粗的用 Unity 自己加粗）；许可在同一文件夹的 OFL.txt。</summary>
        public const string ArenaFontMonoPath = "Assets/Gym/Art/Fonts/JetBrainsMono/JetBrainsMono[wght].ttf";
        /// <summary>智能体的图，512 × 512，透明底。</summary>
        public const string ArenaAgentPicturePath = "Assets/Gym/Art/Sprites/agent.png";
        /// <summary>对手「永远 50%」的图。</summary>
        public const string ArenaRivalPicturePath = "Assets/Gym/Art/Sprites/rival.png";
        /// <summary>试玩时上台的人的图，512 × 512，透明底（W28 69B「做什么」第 7 条）。</summary>
        public const string ArenaPlayerPicturePath = "Assets/Gym/Art/Sprites/player.png";
        /// <summary>新的试玩：人和智能体、对手三方比；不进打包清单，只在 editor 里用。</summary>
        public const string ArenaPlayScenePath = "Assets/Gym/Scenes/ArenaPlay.unity";

        [MenuItem("Gym/Rebuild Prefab and Scenes")]
        public static void BuildAll()
        {
            GameObject prefab = BuildAgentPrefab();
            BuildTrainingScene(prefab);
            Material chartMaterial = BuildChartMaterial();
            BuildPlayScene(prefab, chartMaterial);
            BuildWatchScene(prefab, chartMaterial);
            BuildArenaScene(prefab);
            BuildArenaPlayScene(prefab);
            BuildEvalScene(prefab);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Gym] prefab and scenes rebuilt");
        }

        /// <summary>
        /// 一个只跑一个评估 episode 的 Agent，加上推着它走 step、并写评估流水的 EvalRunner。
        /// 这里 Behavior Type 保持 Default（没有模型，所以它一直不动）；
        /// BuildScript.BuildMacEval 会复制一份，挂上模型并设为 Inference Only。
        /// </summary>
        public static void BuildEvalScene(GameObject prefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var agentObject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            agentObject.name = "TradingAgent (Eval)";
            var agent = agentObject.GetComponent<TradingAgent>();
            agent.StartMode = AgentStartMode.Evaluation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(agent);

            var runner = new GameObject("EvalRunner").AddComponent<EvalRunner>();
            runner.Agent = agent;

            AssetFolders.Ensure(Path.GetDirectoryName(EvalScenePath));
            EditorSceneManager.SaveScene(scene, EvalScenePath);
        }

        public static GameObject BuildAgentPrefab()
        {
            var go = new GameObject("TradingAgent");
            try
            {
                var agent = go.AddComponent<TradingAgent>();
                agent.MaxStep = 0;

                var behavior = go.GetComponent<BehaviorParameters>();
                behavior.BehaviorName = TradingAgent.BehaviorNameValue;
                behavior.BehaviorType = BehaviorType.Default;
                behavior.BrainParameters.VectorObservationSize = ObservationBuilder.Size;
                behavior.BrainParameters.NumStackedVectorObservations = 1;
                behavior.BrainParameters.ActionSpec = new ActionSpec(ActionCodec.ContinuousSize, new[] { ActionCodec.BranchSize });

                var requester = go.AddComponent<DecisionRequester>();
                requester.DecisionPeriod = 1;
                requester.DecisionStep = 0;
                requester.TakeActionsBetweenDecisions = false;

                AssetFolders.Ensure(Path.GetDirectoryName(PrefabPath));
                return PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        public static void BuildTrainingScene(GameObject prefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            for (int i = 0; i < TrainingAgentCount; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = $"TradingAgent ({i:00})";
                var agent = instance.GetComponent<TradingAgent>();
                agent.AgentIndex = i;
                PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
            }
            AssetFolders.Ensure(Path.GetDirectoryName(TrainingScenePath));
            EditorSceneManager.SaveScene(scene, TrainingScenePath);
        }

        public static Material BuildChartMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ChartMaterialPath);
            Shader shader = Shader.Find("Sprites/Default");
            if (material == null)
            {
                AssetFolders.Ensure(Path.GetDirectoryName(ChartMaterialPath));
                material = new Material(shader) { name = "CandleChart" };
                AssetDatabase.CreateAsset(material, ChartMaterialPath);
            }
            else
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }
            return material;
        }

        public static void BuildPlayScene(GameObject prefab, Material chartMaterial)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AddChartCamera();

            var agentObject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            agentObject.name = "TradingAgent (Play)";
            var agent = agentObject.GetComponent<TradingAgent>();
            agent.StartMode = AgentStartMode.PlayFromConfig;
            PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
            var behavior = agentObject.GetComponent<BehaviorParameters>();
            behavior.BehaviorType = BehaviorType.HeuristicOnly;
            PrefabUtility.RecordPrefabInstancePropertyModifications(behavior);

            var controller = new GameObject("PlayController").AddComponent<PlayController>();
            controller.Agent = agent;

            ScreenViews views = AddScreenViews(agent, chartMaterial);
            views.Hud.Controller = controller;

            AssetFolders.Ensure(Path.GetDirectoryName(PlayScenePath));
            EditorSceneManager.SaveScene(scene, PlayScenePath);
        }

        /// <summary>
        /// 观战：和 Play scene 同一套画面，键盘试玩换成 <see cref="WatchController"/>。Agent 照评估包设成只推理、
        /// 确定性、Burst（<see cref="BuildScript.UseEvaluationInference"/>，两处同一份），但不带模型、默认不激活：
        /// 只推理又没有模型时，ML-Agents 一启用就抛异常。WatchController 挂上记住的模型以后才激活它。
        /// 观战只在 editor 里用，不进打包清单。
        /// </summary>
        public static void BuildWatchScene(GameObject prefab, Material chartMaterial)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AddChartCamera();

            var agentObject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            agentObject.name = "TradingAgent (Watch)";
            var agent = agentObject.GetComponent<TradingAgent>();
            agent.StartMode = AgentStartMode.Evaluation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
            var behavior = agentObject.GetComponent<BehaviorParameters>();
            BuildScript.UseEvaluationInference(behavior);
            PrefabUtility.RecordPrefabInstancePropertyModifications(behavior);
            agentObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(agentObject);

            var controller = new GameObject("WatchController").AddComponent<WatchController>();
            ScreenViews views = AddScreenViews(agent, chartMaterial);
            var notice = new GameObject("WatchNotice").AddComponent<WatchNotice>();
            notice.Language = views.Language;

            controller.Agent = agent;
            controller.Language = views.Language;
            controller.Hud = views.Hud;
            controller.Chart = views.Chart;
            controller.Wallet = views.Wallet;
            controller.Avatar = views.Avatar;
            controller.Notice = notice;
            controller.FeeRate = agent.DefaultFeeRate;
            controller.FixedFee = agent.DefaultFixedFee;
            controller.Slippage = agent.DefaultSlippage;

            AssetFolders.Ensure(Path.GetDirectoryName(WatchScenePath));
            EditorSceneManager.SaveScene(scene, WatchScenePath);
        }

        /// <summary>
        /// 这个函数只重新生成新观战场景，不动别的场景和预制体：
        ///
        ///   Unity -batchmode -projectPath "$PWD/unity" -executeMethod Gym.Editor.GymSceneBuilder.BuildArena -quit
        /// </summary>
        public static void BuildArena()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new System.InvalidOperationException($"{PrefabPath} is missing; run BuildAll first");
            BuildArenaScene(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Gym] arena scene rebuilt");
        }

        /// <summary>
        /// 这个函数生成新的观战主画面场景。
        /// 场景里有一个不启用的 Agent，照评估包设成只推理、确定性。
        /// 还有一台拍舞台的透视相机，
        /// 舞台的网格，挂画面的 UIDocument，和把它们接起来的 <see cref="ArenaController"/>。
        /// 不进打包清单（W28 67B「做什么」第 1 条）。
        /// </summary>
        public static void BuildArenaScene(GameObject prefab)
        {
            (Scene scene, TradingAgent agent, Camera stageCamera, MeshFilter meshFilter, UIDocument document) = NewArenaScene(prefab, "TradingAgent (Arena)");
            var controller = new GameObject("ArenaController").AddComponent<ArenaController>();
            controller.Agent = agent;
            controller.Document = document;
            controller.StageCamera = stageCamera;
            controller.StageMesh = meshFilter;
            controller.UseArt(AssetDatabase.LoadAssetAtPath<Font>(ArenaFontMediumPath), AssetDatabase.LoadAssetAtPath<Font>(ArenaFontSemiBoldPath),
                AssetDatabase.LoadAssetAtPath<Font>(ArenaFontBoldPath), AssetDatabase.LoadAssetAtPath<Font>(ArenaFontMonoPath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(ArenaAgentPicturePath), AssetDatabase.LoadAssetAtPath<Texture2D>(ArenaRivalPicturePath));
            AssetFolders.Ensure(Path.GetDirectoryName(ArenaScenePath));
            EditorSceneManager.SaveScene(scene, ArenaScenePath);
        }

        /// <summary>
        /// 这个函数只重新生成新的试玩场景，不动别的场景和预制体：
        ///
        ///   Unity -batchmode -projectPath "$PWD/unity" -executeMethod Gym.Editor.GymSceneBuilder.BuildArenaPlay -quit
        /// </summary>
        public static void BuildArenaPlay()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) throw new System.InvalidOperationException($"{PrefabPath} is missing; run BuildAll first");
            BuildArenaPlayScene(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[Gym] arena play scene rebuilt");
        }

        /// <summary>
        /// 这个函数生成新的试玩场景。
        /// 和观战场景一样有一个不启用的 Agent；选了模型时拿它的拷贝先走完一回合。
        /// 还有舞台相机、舞台网格、UIDocument，和把它们接起来的 <see cref="ArenaPlayController"/>。
        /// 不进打包清单（W28 69B「怎样算做完」）。
        /// </summary>
        public static void BuildArenaPlayScene(GameObject prefab)
        {
            UseAsPicture(ArenaPlayerPicturePath);
            (Scene scene, TradingAgent agent, Camera stageCamera, MeshFilter meshFilter, UIDocument document) = NewArenaScene(prefab, "TradingAgent (Arena Play)");
            var controller = new GameObject("ArenaPlayController").AddComponent<ArenaPlayController>();
            controller.Agent = agent;
            controller.Document = document;
            controller.StageCamera = stageCamera;
            controller.StageMesh = meshFilter;
            controller.UseArt(AssetDatabase.LoadAssetAtPath<Font>(ArenaFontMediumPath), AssetDatabase.LoadAssetAtPath<Font>(ArenaFontSemiBoldPath),
                AssetDatabase.LoadAssetAtPath<Font>(ArenaFontBoldPath), AssetDatabase.LoadAssetAtPath<Font>(ArenaFontMonoPath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(ArenaPlayerPicturePath), AssetDatabase.LoadAssetAtPath<Texture2D>(ArenaAgentPicturePath),
                AssetDatabase.LoadAssetAtPath<Texture2D>(ArenaRivalPicturePath));
            AssetFolders.Ensure(Path.GetDirectoryName(ArenaPlayScenePath));
            EditorSceneManager.SaveScene(scene, ArenaPlayScenePath);
        }

        /// <summary>
        /// 这个函数开一个新场景，放好观战和试玩共用的几样。
        /// 一个不启用的 Agent，照评估包设成只推理、确定性。
        /// 还有拍舞台的透视相机、舞台网格和挂画面的 UIDocument。
        /// </summary>
        static (Scene scene, TradingAgent agent, Camera camera, MeshFilter mesh, UIDocument document) NewArenaScene(GameObject prefab, string agentName)
        {
            PanelSettings panel = BuildArenaPanel();
            (Material solid, Material seeThrough) = BuildArenaMaterials();
            UseAsPicture(ArenaAgentPicturePath);
            UseAsPicture(ArenaRivalPicturePath);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var agentObject = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            agentObject.name = agentName;
            var agent = agentObject.GetComponent<TradingAgent>();
            agent.StartMode = AgentStartMode.Evaluation;
            PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
            var behavior = agentObject.GetComponent<BehaviorParameters>();
            BuildScript.UseEvaluationInference(behavior);
            PrefabUtility.RecordPrefabInstancePropertyModifications(behavior);
            agentObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(agentObject);

            var stageCamera = new GameObject("Arena Stage Camera").AddComponent<Camera>();
            var stage = new GameObject("Arena Stage");
            var meshFilter = stage.AddComponent<MeshFilter>();
            stage.AddComponent<MeshRenderer>().sharedMaterials = new[] { solid, seeThrough };
            var document = new GameObject("Arena UI").AddComponent<UIDocument>();
            document.panelSettings = panel;
            return (scene, agent, stageCamera, meshFilter, document);
        }

        /// <summary>这个函数建（或更新）新观战画面的 UI Toolkit 设置和它引用的默认主题。</summary>
        static PanelSettings BuildArenaPanel()
        {
            AssetFolders.Ensure(Path.GetDirectoryName(ArenaPanelPath));
            if (!File.Exists(ArenaThemePath))
            {
                File.WriteAllText(ArenaThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ArenaThemePath);
            }
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(ArenaPanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, ArenaPanelPath);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ArenaThemePath);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(Gym.Runtime.Arena.ArenaLayout.ScreenWidth, Gym.Runtime.Arena.ArenaLayout.ScreenHeight);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.clearColor = true;
            panel.colorClearValue = Gym.Runtime.Arena.ArenaPalette.Background;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        /// <summary>这个函数建（或更新）舞台的两份材质：不透明的写深度、排在前面画；半透明的不写深度、排在后面画。</summary>
        static (Material solid, Material seeThrough) BuildArenaMaterials()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ArenaShaderPath);
            return (ArenaMaterial(ArenaSolidMaterialPath, shader, 1, 2000), ArenaMaterial(ArenaSeeThroughMaterialPath, shader, 0, 3000));
        }

        static Material ArenaMaterial(string path, Shader shader, float writeDepth, int queue)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                AssetFolders.Ensure(Path.GetDirectoryName(path));
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetFloat("_ZWrite", writeDepth);
            material.renderQueue = queue;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>这个函数把一张角色图设成透明底、缩小时不糊（带多级小图）。</summary>
        static void UseAsPicture(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) throw new FileNotFoundException(path);
            if (importer.alphaIsTransparency && importer.mipmapEnabled && importer.wrapMode == TextureWrapMode.Clamp) return;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// 给人看的 scene 共用的一套画面：语言切换、读数面板、K 线图、口袋、限帧、站在最新那根 candle 上的小人。
        /// 只有这类 scene 限帧；Training、Eval scene 不挂这些。
        /// </summary>
        static ScreenViews AddScreenViews(TradingAgent agent, Material chartMaterial)
        {
            var language = new GameObject("Language").AddComponent<PlayLanguageSwitch>();

            var hud = new GameObject("HUD").AddComponent<HudView>();
            hud.Agent = agent;
            hud.Language = language;

            CandleChartView chart = AddCandleChart(agent, chartMaterial);

            var wallet = new GameObject("Wallet").AddComponent<WalletView>();
            wallet.Agent = agent;
            wallet.Language = language;

            new GameObject("FrameRateLimiter").AddComponent<FrameRateLimiter>();

            var avatar = new GameObject("Avatar").AddComponent<AvatarView>();
            avatar.Agent = agent;
            avatar.Chart = chart;
            avatar.Language = language;

            return new ScreenViews(language, hud, chart, wallet, avatar);
        }

        /// <summary><see cref="AddScreenViews"/> 建出来的那几个画面组件，给调用方接到各自的控制器上。</summary>
        readonly struct ScreenViews
        {
            public ScreenViews(PlayLanguageSwitch language, HudView hud, CandleChartView chart, WalletView wallet, AvatarView avatar)
            {
                Language = language;
                Hud = hud;
                Chart = chart;
                Wallet = wallet;
                Avatar = avatar;
            }

            public readonly PlayLanguageSwitch Language;
            public readonly HudView Hud;
            public readonly CandleChartView Chart;
            public readonly WalletView Wallet;
            public readonly AvatarView Avatar;
        }

        /// <summary>一台对着图表、深色背景的正交相机。</summary>
        static void AddChartCamera()
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.08f, 0.10f);
            camera.transform.position = new Vector3(0, 0, -10);
        }

        /// <summary>图表放在 <see cref="PlayLayout.Chart"/> 那个框里，给左边的面板和右边、下边的刻度让地方。</summary>
        static CandleChartView AddCandleChart(TradingAgent agent, Material chartMaterial)
        {
            Rect area = PlayLayout.Chart;
            var chartObject = new GameObject("CandleChart");
            chartObject.transform.position = new Vector3(area.center.x, area.center.y, 0);
            chartObject.AddComponent<MeshFilter>();
            chartObject.AddComponent<MeshRenderer>().sharedMaterial = chartMaterial;
            var chart = chartObject.AddComponent<CandleChartView>();
            chart.Agent = agent;
            chart.Width = area.width;
            chart.Height = area.height;
            return chart;
        }

        public static void SetBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(TrainingScenePath, true),
                new EditorBuildSettingsScene(PlayScenePath, true),
                new EditorBuildSettingsScene(EvalScenePath, true),
            };
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
