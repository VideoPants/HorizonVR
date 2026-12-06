using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Standalone Meta Quest (Pro) build from the project's Meta Quest build profile (OpenXR only, no Meta XR SDKs): OpenXR for Android with the Meta Quest feature and the
    /// Touch Pro / Touch / Khronos simple controller profiles, Android player settings (ARM64, IL2CPP, API 32+, cleartext
    /// HTTP to the laptop backend), a separate "Quest" quality level. Only Android/Quest-scoped settings are changed, so the
    /// Linux desktop setup stays as it is. Menu: HorizonVR > Quest.
    /// </summary>
    public static class QuestSetup
    {
        public const string MetaQuestPlatformGuid = "80657fe557de4d17822398b3a01b8c9e"; // BuildTargetDiscovery: "Meta Quest"
        public const string ProfilePath = "Assets/Settings/Build Profiles/Meta Quest.asset";
        public const string QuestRpAsset = "Assets/_Project/Settings/Rendering/Quest_RPAsset.asset";
        public const string MobileRpAsset = "Assets/_Project/Settings/Rendering/Mobile_RPAsset.asset";
        public const string QualityName = "Quest";
        public const string ApplicationId = "com.horizonvr.app";
        public static string ApkPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "HorizonVR-builds", "HorizonVR-Quest.apk");

        static readonly string[] ControllerProfiles =
        {
            "UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchProControllerProfile",
            "UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile",
            "UnityEngine.XR.OpenXR.Features.Interactions.KHRSimpleControllerProfile",
        };

        const string MetaQuestFeature = "UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature";

        public static bool AndroidInstalled => BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);

        [MenuItem("HorizonVR/Quest/1. Configure for Meta Quest (OpenXR, player, quality)")]
        public static void SetUpAll()
        {
            Debug.Log("[HorizonVR] Quest setup:\n" + ConfigureXR() + "\n" + ConfigurePlayer() + "\n" + ConfigureQuality() + "\n" + EnsureProfile());
            AssetDatabase.SaveAssets();
        }

        [MenuItem("HorizonVR/Quest/2. Build Quest APK")]
        public static void BuildMenu() => Build();

        /// <summary>OpenXR loader for Android + Meta Quest feature + controller interaction profiles.</summary>
        public static string ConfigureXR()
        {
            // XR Plug-in Management's own GetOrCreate (internal) makes Assets/XR/XRGeneralSettingsPerBuildTarget.asset.
            var all = (XRGeneralSettingsPerBuildTarget)typeof(XRGeneralSettingsPerBuildTarget)
                .GetMethod("GetOrCreate", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(null, null);
            if (all != null && !all.HasSettingsForBuildTarget(BuildTargetGroup.Android)) all.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            if (all != null && !all.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android)) all.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var perTarget = all != null ? all.SettingsForBuildTarget(BuildTargetGroup.Android) : null;
            if (perTarget == null) return "XR: could not create Android XR settings (open Project Settings > XR Plug-in Management once).";
            perTarget.InitManagerOnStart = true;
            var loader = XRPackageMetadataStore.AssignLoader(perTarget.Manager, typeof(OpenXRLoader).FullName, BuildTargetGroup.Android);

            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null) return $"XR: loader={loader}, no OpenXR settings for Android.";
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            var enabled = "";
            foreach (var feature in settings.GetFeatures())
            {
                var type = feature.GetType().FullName;
                if (type != MetaQuestFeature && Array.IndexOf(ControllerProfiles, type) < 0) continue;
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
                enabled += feature.GetType().Name + " ";
            }

            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(perTarget);
            EditorUtility.SetDirty(all);
            return $"XR: Android OpenXR loader={loader}, features: {enabled}";
        }

        /// <summary>Android-only player settings (do not touch Standalone/Linux).</summary>
        public static string ConfigurePlayer()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel32)
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32; // Meta Quest store minimum
            PlayerSettings.SetApplicationIdentifier(android, ApplicationId);
            PlayerSettings.Android.forceInternetPermission = true; // backend over Tailscale
            // The backend is plain HTTP on the laptop (Tailscale encrypts the link); desktop builds need this too.
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            return $"Player: Android IL2CPP ARM64, minSdk {PlayerSettings.Android.minSdkVersion}, id {ApplicationId}, HTTP {PlayerSettings.insecureHttpOption}, colour {PlayerSettings.colorSpace}";
        }

        /// <summary>A "Quest" quality level with its own URP asset (no HDR, 4x MSAA), default for Android and Meta Quest.</summary>
        public static string ConfigureQuality()
        {
            if (AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(QuestRpAsset) == null) AssetDatabase.CopyAsset(MobileRpAsset, QuestRpAsset);
            var rp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(QuestRpAsset);
            var so = new SerializedObject(rp);
            void Set(string name, Action<SerializedProperty> apply) { var p = so.FindProperty(name); if (p != null) apply(p); }
            Set("m_SupportsHDR", p => p.boolValue = false);
            Set("m_MSAA", p => p.intValue = 4);
            Set("m_RenderScale", p => p.floatValue = 1f);
            Set("m_ShadowDistance", p => p.floatValue = 12f);
            Set("m_SupportsCameraOpaqueTexture", p => p.boolValue = false);
            Set("m_SupportsCameraDepthTexture", p => p.boolValue = false);
            so.ApplyModifiedPropertiesWithoutUndo();

            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = qs.FindProperty("m_QualitySettings");
            var index = -1;
            for (var i = 0; i < levels.arraySize; i++)
                if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == QualityName) index = i;
            if (index < 0)
            {
                levels.InsertArrayElementAtIndex(0); // copy of the Mobile level, appended at the end
                levels.MoveArrayElement(1, levels.arraySize - 1);
                index = levels.arraySize - 1;
                levels.GetArrayElementAtIndex(index).FindPropertyRelative("name").stringValue = QualityName;
            }

            var level = levels.GetArrayElementAtIndex(index);
            level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = rp;
            var excluded = level.FindPropertyRelative("excludedTargetPlatforms");
            if (excluded != null)
            {
                excluded.ClearArray();
                foreach (var platform in new[] { "Standalone", "WebGL", "iPhone" })
                {
                    excluded.InsertArrayElementAtIndex(excluded.arraySize);
                    excluded.GetArrayElementAtIndex(excluded.arraySize - 1).stringValue = platform;
                }
            }

            var defaults = qs.FindProperty("m_PerPlatformDefaultQuality");
            for (var i = 0; i < defaults.arraySize; i++)
            {
                var entry = defaults.GetArrayElementAtIndex(i);
                var key = entry.FindPropertyRelative("first").stringValue;
                if (key == "Android" || key == "MetaQuest") entry.FindPropertyRelative("second").intValue = index;
            }

            qs.ApplyModifiedPropertiesWithoutUndo();
            return $"Quality: level {index} '{QualityName}' ({QuestRpAsset}) default for Android + MetaQuest";
        }

        /// <summary>Finds the Meta Quest build profile (added by hand: File > Build Profiles > Add > Meta Quest, OpenXR only).</summary>
        public static string EnsureProfile()
        {
            var profile = Profile();
            if (profile != null) return "Profile: " + AssetDatabase.GetAssetPath(profile);
            return AndroidInstalled
                ? "Profile: none yet - File > Build Profiles > Add Build Profile > Meta Quest (OpenXR Plugin only), then run this again."
                : "Profile: Android Build Support not installed yet (Unity Hub), then restart the Editor and add the Meta Quest profile.";
        }

        /// <summary>The project's Meta Quest profile: any BuildProfile asset whose platform is Meta Quest (or named like it).</summary>
        public static BuildProfile Profile()
        {
            var direct = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (direct != null) return direct;
            foreach (var guid in AssetDatabase.FindAssets("t:BuildProfile"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                if (profile != null && (IsMetaQuest(profile) || path.Contains("Quest"))) return profile;
            }

            return null;
        }

        static bool IsMetaQuest(BuildProfile profile)
        {
            var field = typeof(BuildProfile).GetProperty("platformGuid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field != null && field.GetValue(profile)?.ToString() == MetaQuestPlatformGuid;
        }

        /// <summary>Builds the APK from the Meta Quest profile (outside the repo).</summary>
        public static string Build()
        {
            var profile = Profile();
            if (profile == null) return "No Meta Quest profile: run HorizonVR > Quest > 1 first.";
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = profile,
                locationPathName = ApkPath,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            var text = $"[HorizonVR] Quest build {summary.result}: {ApkPath} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors, {summary.totalTime})";
            Debug.Log(text);
            return text;
        }
    }
}
