using System;
using UnityEngine;
using UnityEngine.Networking;

namespace HorizonVR.Platform
{
    /// <summary>
    /// Where the assistant backend lives. One asset (Resources/HorizonVR/BackendSettings) with a desktop/editor URL and a
    /// headset URL (the laptop's Tailscale address). Overrides, first wins: explicit (component field) → launch argument
    /// (<c>-backendUrl URL</c> on desktop, <c>adb shell am start … -e backendUrl URL</c> on Android) → saved override
    /// (<see cref="SetOverride"/>) → asset → <see cref="Fallback"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "HorizonVR/Backend Settings", fileName = "BackendSettings")]
    public sealed class BackendSettings : ScriptableObject
    {
        public const string ResourcePath = "HorizonVR/BackendSettings";
        public const string LaunchArgument = "backendUrl";
        public const string OverrideKey = "hvr.backendUrl";
        public const string Fallback = "http://127.0.0.1:8000";

        [Tooltip("Editor and desktop builds (backend on this machine)")]
        public string desktopUrl = Fallback;

        [Tooltip("Standalone headset builds (Android/Quest): the laptop's Tailscale IP or MagicDNS name, port 8000")]
        public string deviceUrl = Fallback;

        static BackendSettings _current;

        public static BackendSettings Current => _current != null ? _current : _current = Resources.Load<BackendSettings>(ResourcePath);

        /// <summary>The asset's URL for the platform this runs on.</summary>
        public string UrlForThisPlatform => IsHeadsetBuild ? deviceUrl : desktopUrl;

        static bool IsHeadsetBuild => Application.platform == RuntimePlatform.Android;

        /// <summary>The URL to use, with where it came from (for logs).</summary>
        public static string ResolveUrl(string explicitUrl, out string source)
        {
            if (Valid(explicitUrl)) { source = "component override"; return Clean(explicitUrl); }
            var launch = LaunchUrl();
            if (Valid(launch)) { source = "launch argument"; return Clean(launch); }
            var saved = PlayerPrefs.GetString(OverrideKey, "");
            if (Valid(saved)) { source = "saved override"; return Clean(saved); }
            var asset = Current;
            if (asset != null && Valid(asset.UrlForThisPlatform)) { source = "BackendSettings asset"; return Clean(asset.UrlForThisPlatform); }
            source = "fallback";
            return Fallback;
        }

        public static string ResolveUrl(string explicitUrl = null) => ResolveUrl(explicitUrl, out _);

        /// <summary>Remembers a URL on this device (empty clears it).</summary>
        public static void SetOverride(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) PlayerPrefs.DeleteKey(OverrideKey);
            else PlayerPrefs.SetString(OverrideKey, Clean(url));
            PlayerPrefs.Save();
        }

        /// <summary>GET /health once; logs and returns whether the backend answered.</summary>
        public static async Awaitable<bool> ProbeAsync(string baseUrl, int timeoutSeconds = 5)
        {
            using var request = UnityWebRequest.Get(Clean(baseUrl) + "/health");
            request.timeout = timeoutSeconds;
            try { await request.SendWebRequest(); }
            catch (Exception) { /* reported below */ }

            var ok = request.result == UnityWebRequest.Result.Success;
            if (ok) Debug.Log($"[HorizonVR] Backend {baseUrl} reachable: {Trim(request.downloadHandler.text)}");
            else Debug.LogWarning($"[HorizonVR] Backend {baseUrl} NOT reachable: {request.error}");
            return ok;
        }

        static string LaunchUrl() => LaunchArgs.Get(LaunchArgument, "HVR_BACKEND_URL");

        static bool Valid(string url) =>
            !string.IsNullOrWhiteSpace(url) && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                                                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        static string Clean(string url) => url.Trim().TrimEnd('/');
        static string Trim(string s) => s == null ? "" : s.Length > 80 ? s.Substring(0, 80) + "…" : s;
    }
}
