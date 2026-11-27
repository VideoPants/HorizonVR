using System.Collections.Generic;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// The scenarios the menu offers, in menu order. Adding a scenario = new scene + its ScenarioDefinition added here
    /// (and the scene in Build Settings). No code changes.
    /// </summary>
    [CreateAssetMenu(menuName = "HorizonVR/Scenario Catalog", fileName = "ScenarioCatalog")]
    public sealed class ScenarioCatalog : ScriptableObject
    {
        public const string DefaultPath = "Assets/_Project/ScriptableObjects/Scenarios/ScenarioCatalog.asset";

        public List<ScenarioDefinition> scenarios = new List<ScenarioDefinition>();

        public IEnumerable<ScenarioDefinition> Playable
        {
            get
            {
                foreach (var s in scenarios)
                    if (s != null && !string.IsNullOrEmpty(s.sceneName)) yield return s;
            }
        }

        public ScenarioDefinition FindByScene(string sceneName) =>
            scenarios.Find(s => s != null && s.sceneName == sceneName);
    }
}
