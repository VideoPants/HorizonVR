using System;
using HorizonVR.Scenarios;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Writes scenario data assets (procedure + its steps, scenario definition) from code builders, once: existing
    /// assets are returned untouched so hand edits in the Inspector are never overwritten. Shared by every scenario.
    /// </summary>
    public static class ScenarioAssetWriter
    {
        /// <summary>Saves <paramref name="built"/> as {folder}/{fileName}.asset and its steps as {folder}/Steps/{fileName}_NN_{id}.asset.</summary>
        public static RecipeDefinition WriteProcedure(RecipeDefinition built, string folder, string fileName)
        {
            var path = $"{folder}/{fileName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<RecipeDefinition>(path);
            if (existing != null) return existing;

            var stepsFolder = $"{folder}/Steps";
            SceneWiringUtility.EnsureFolder(stepsFolder);
            for (var i = 0; i < built.steps.Count; i++)
            {
                var step = built.steps[i];
                var stepPath = $"{stepsFolder}/{fileName}_{i + 1:00}_{step.id}.asset";
                var saved = AssetDatabase.LoadAssetAtPath<StepDefinition>(stepPath);
                if (saved == null)
                {
                    AssetDatabase.CreateAsset(step, stepPath);
                    saved = step;
                }

                built.steps[i] = saved;
            }

            AssetDatabase.CreateAsset(built, path);
            return built;
        }

        public static T LoadOrCreate<T>(string path, Func<T> create) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
