using System.Linq;
using HorizonVR.Scenarios;
using NUnit.Framework;
using UnityEditor;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>The menu's catalog: every entry has a scene that exists and is enabled in Build Settings.</summary>
    public class ScenarioCatalogTests
    {
        [Test]
        public void CatalogScenariosHaveScenesInBuildSettings()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScenarioCatalog>(ScenarioCatalog.DefaultPath);
            Assert.IsNotNull(catalog, ScenarioCatalog.DefaultPath);
            var entries = catalog.Playable.ToList();
            Assert.GreaterOrEqual(entries.Count, 2);
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            Assert.AreEqual("Assets/_Project/Scenes/Main/HorizonVR_Base.unity", enabled[0], "Base first");
            foreach (var s in entries)
            {
                Assert.IsFalse(string.IsNullOrEmpty(s.Title), s.name);
                Assert.Contains($"Assets/_Project/Scenes/Scenarios/{s.sceneName}.unity", enabled, s.name);
            }
        }

        [Test]
        public void KitchenAndPCAssemblyAreListed()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScenarioCatalog>(ScenarioCatalog.DefaultPath);
            var scenes = catalog.Playable.Select(s => s.sceneName).ToList();
            CollectionAssert.IsSubsetOf(new[] { ScenarioScenes.Kitchen, ScenarioScenes.PCAssembly }, scenes);
            Assert.AreEqual("pc_assembly", catalog.FindByScene(ScenarioScenes.PCAssembly).scenarioKey);
        }
    }
}
