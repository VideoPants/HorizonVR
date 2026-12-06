using System;
using UnityEngine;

namespace HorizonVR.Platform
{
    /// <summary>
    /// Launch options: an Android intent extra on Quest (<c>adb shell am start … -e name value</c>), a <c>-name value</c>
    /// command-line argument or an environment variable on the desktop.
    /// </summary>
    public static class LaunchArgs
    {
        public static string Get(string name, string environmentVariable = null)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity.Call<AndroidJavaObject>("getIntent");
                return intent.Call<string>("getStringExtra", name);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[HorizonVR] Could not read launch extra '{name}': {e.Message}");
                return null;
            }
#else
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == "-" + name) return args[i + 1];
            return environmentVariable != null ? Environment.GetEnvironmentVariable(environmentVariable) : null;
#endif
        }
    }
}
