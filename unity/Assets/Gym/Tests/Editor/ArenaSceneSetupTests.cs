// 这个文件测提交进仓库的新观战场景和它用的东西。
// 测场景里挂了什么、Agent 怎么设、在不在打包清单里、字体许可带没带。
// 它存在是为了防场景生成器漏接相机、网格、画面、字体或图。
// 还防新场景混进训练包、评估包，
// 或者字体文件进了仓库却没带 OFL.txt。

using System.IO;
using System.Linq;
using Gym.Editor;
using Gym.Runtime.Agents;
using Gym.Runtime.Arena;
using NUnit.Framework;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Gym.Tests.Editor
{
    public class ArenaSceneSetupTests
    {
        // 新场景有一个总控，接好了 Agent、相机、网格和画面；Agent 不启用、按评估方式开局、只推理、不带模型。
        [Test]
        public void TheArenaScene_IsWiredAndItsAgentIsOffWithoutAModel()
        {
            Scene scene = EditorSceneManager.OpenScene(GymSceneBuilder.ArenaScenePath, OpenSceneMode.Additive);
            try
            {
                ArenaController[] controllers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ArenaController>(true)).ToArray();
                Assert.AreEqual(1, controllers.Length);
                ArenaController c = controllers[0];
                Assert.IsNotNull(c.Agent);
                Assert.IsNotNull(c.StageCamera);
                Assert.IsNotNull(c.StageMesh);
                Assert.IsNotNull(c.Document);
                Assert.IsNotNull(c.Document.panelSettings);
                Assert.IsFalse(c.Agent.gameObject.activeSelf, "off until a model is attached");
                Assert.AreEqual(AgentStartMode.Evaluation, c.Agent.StartMode);
                var behavior = c.Agent.GetComponent<BehaviorParameters>();
                Assert.AreEqual(BehaviorType.InferenceOnly, behavior.BehaviorType);
                Assert.IsNull(new SerializedObject(behavior).FindProperty("m_Model").objectReferenceValue, "no model is saved in the scene");
                Assert.AreEqual("validation-bear", c.RoundName, "the bear round by default");
                Assert.AreEqual(2, c.StageMesh.GetComponent<MeshRenderer>().sharedMaterials.Length);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        // 新场景不进打包清单（训练包、评估包里没有它）。
        [Test]
        public void TheArenaScene_IsNotInTheBuild()
        {
            Assert.IsTrue(File.Exists(GymSceneBuilder.ArenaScenePath));
            Assert.IsFalse(EditorBuildSettings.scenes.Any(s => s.path == GymSceneBuilder.ArenaScenePath));
        }

        // 四个字体文件和两张图都在 Art 下，每个字体文件夹里带着 OFL.txt；画面设置按 1600 × 900 缩放。
        [Test]
        public void TheFontsCarryTheirLicence_AndThePanelScalesFrom1600x900()
        {
            foreach (string font in new[] { GymSceneBuilder.ArenaFontMediumPath, GymSceneBuilder.ArenaFontSemiBoldPath,
                         GymSceneBuilder.ArenaFontBoldPath, GymSceneBuilder.ArenaFontMonoPath })
            {
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Font>(font), font);
                Assert.IsTrue(File.Exists(Path.Combine(Path.GetDirectoryName(font), "OFL.txt")), $"{font} has its OFL.txt");
            }
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(GymSceneBuilder.ArenaAgentPicturePath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(GymSceneBuilder.ArenaRivalPicturePath));
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(GymSceneBuilder.ArenaPanelPath);
            Assert.AreEqual(new Vector2Int(ArenaLayout.ScreenWidth, ArenaLayout.ScreenHeight), panel.referenceResolution);
            Assert.IsNotNull(panel.themeStyleSheet);
        }
    }
}
