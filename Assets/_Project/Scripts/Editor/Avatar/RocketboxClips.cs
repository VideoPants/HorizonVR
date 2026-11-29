using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>Rocketbox clip lookup by animation set: the same motion exists as f_* (female) and m_* (male).</summary>
    public static class RocketboxClips
    {
        public const string Dir = RocketboxImportFix.Root + "Animations/";

        public static string Prefix(AnimationSet set) => set == AnimationSet.Male ? "m_" : "f_";

        /// <summary>Clip from <c>{prefix}{motion}.max.fbx</c>, e.g. motion "idle_neutral_01".</summary>
        public static AnimationClip Get(AnimationSet set, string motion)
        {
            var file = $"{Dir}{Prefix(set)}{motion}.max.fbx";
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(file))
                if (a is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            Debug.LogWarning($"[HorizonVR] Missing Rocketbox clip {file}");
            return null;
        }
    }
}
