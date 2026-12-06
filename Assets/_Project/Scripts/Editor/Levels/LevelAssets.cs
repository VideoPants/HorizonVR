using System.Collections.Generic;
using System.Linq;
using HorizonVR.Actions;
using HorizonVR.Scenarios;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>Scenario data assets: the catalog, scenario definitions, and the Build Settings scene list.</summary>
    public static class LevelAssets
    {
        public const string ScenesDir = "Assets/_Project/Scenes/Scenarios";
        public const string DataDir = "Assets/_Project/ScriptableObjects/Scenarios";
        public const string ActionCatalogPath = "Assets/_Project/ScriptableObjects/Actions/ActionCatalog.asset";

        public static ScenarioCatalog LoadOrCreateCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScenarioCatalog>(ScenarioCatalog.DefaultPath);
            if (catalog != null) return catalog;
            catalog = ScriptableObject.CreateInstance<ScenarioCatalog>();
            AssetDatabase.CreateAsset(catalog, ScenarioCatalog.DefaultPath);
            return catalog;
        }

        public static ScenarioDefinition LoadOrCreateDefinition(string folderName, string sceneName, string key)
        {
            var folder = $"{DataDir}/{folderName}";
            SceneWiringUtility.EnsureFolder(folder);
            var path = $"{folder}/{folderName}.asset";
            var def = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ScenarioDefinition>();
                def.id = sceneName.ToLowerInvariant();
                def.scenarioKey = key;
                def.catalog = AssetDatabase.LoadAssetAtPath<ActionCatalog>(ActionCatalogPath);
                AssetDatabase.CreateAsset(def, path);
            }

            if (string.IsNullOrEmpty(def.sceneName)) def.sceneName = sceneName;
            EditorUtility.SetDirty(def);
            return def;
        }

        public static void AddToCatalog(ScenarioDefinition def)
        {
            var catalog = LoadOrCreateCatalog();
            if (!catalog.scenarios.Contains(def)) catalog.scenarios.Add(def);
            EditorUtility.SetDirty(catalog);
            SyncBuildSettings(catalog);
        }

        /// <summary>Base first, then every catalog scenario (enabled). Other scenes stay listed but disabled.</summary>
        public static void SyncBuildSettings(ScenarioCatalog catalog)
        {
            var wanted = new List<string> { ScenarioSceneMenu.BasePath };
            foreach (var s in catalog.Playable)
            {
                var path = $"{ScenesDir}/{s.sceneName}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null && !wanted.Contains(path)) wanted.Add(path);
                else if (!wanted.Contains(path)) Debug.LogWarning($"[HorizonVR] Scenario scene not found: {path}");
            }

            var scenes = wanted.Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            foreach (var old in EditorBuildSettings.scenes)
                if (!wanted.Contains(old.path) && System.IO.File.Exists(old.path)) scenes.Add(new EditorBuildSettingsScene(old.path, false));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
