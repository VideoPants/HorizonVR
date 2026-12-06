using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace HorizonVR.Platform
{
    /// <summary>Asks for the microphone once at startup on Android (push-to-talk needs it); nothing elsewhere.</summary>
    public static class AppPermissions
    {
        public static bool MicrophoneAllowed
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
                return true;
#endif
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void RequestMicrophone()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(Permission.Microphone)) return;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => Debug.Log("[HorizonVR] Microphone permission granted");
            callbacks.PermissionDenied += _ => Debug.LogWarning("[HorizonVR] Microphone permission denied: type or use the menu instead");
            Permission.RequestUserPermission(Permission.Microphone, callbacks);
#endif
        }
    }
}
