using System;
using System.IO;
using HorizonVR.Interaction;
using UnityEngine;

namespace HorizonVR.Assistant
{
    /// <summary>
    /// Debug hook: submit a typed turn without wearing the headset. Push a text file to the app's files folder:
    /// <c>adb push cmd.txt /sdcard/Android/data/&lt;package&gt;/files/hvr_cmd.txt</c>. Content is the request, optionally
    /// prefixed with <c>point=OBJECT_ID|</c> to simulate controller pointing (e.g. <c>point=KT01_Tomato|bring that to the sink</c>).
    /// The file is deleted when read; the turn shows up in logcat as a normal [Assistant] line.
    /// </summary>
    public sealed class RemoteCommandInbox : MonoBehaviour
    {
        public const string FileName = "hvr_cmd.txt";

        [SerializeField] AssistantTurnController controller;
        [SerializeField] float pollSeconds = 1f;

        float _next;

        public static string PathOnDevice => Path.Combine(Application.persistentDataPath, FileName);

        void Awake()
        {
            if (controller == null) controller = GetComponent<AssistantTurnController>();
        }

        void Update()
        {
            if (Time.unscaledTime < _next || controller == null || controller.Busy) return;
            if (controller.Runtime == null || !controller.Runtime.IsInitialised) return; // keep the file until a scenario runs
            _next = Time.unscaledTime + pollSeconds;
            var path = PathOnDevice;
            if (!File.Exists(path)) return;
            string text;
            try
            {
                text = File.ReadAllText(path).Trim();
                File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[HorizonVR] Remote command not read: {e.Message}", this);
                return;
            }

            if (text.StartsWith("point=", StringComparison.Ordinal) && text.Contains("|"))
            {
                var cut = text.IndexOf('|');
                var id = text.Substring(6, cut - 6).Trim();
                text = text.Substring(cut + 1).Trim();
                var pointing = FindAnyObjectByType<PointingProvider>();
                if (pointing != null) pointing.Simulate(id, 2f);
            }

            if (string.IsNullOrEmpty(text)) return;
            Debug.Log($"[HorizonVR] Remote command: \"{text}\"", this);
            _ = controller.SubmitTextAsync(text);
        }
    }
}
