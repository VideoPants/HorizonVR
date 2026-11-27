using UnityEngine;

namespace HorizonVR.Speech
{
    /// <summary>Plays the avatar's synthesized WAV reply (placeholder until lip-sync in phase 5).</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class SpeechPlayer : MonoBehaviour
    {
        AudioSource _source;
        AudioClip _clip;

        public bool IsPlaying => _source != null && _source.isPlaying;
        public AudioSource Source => _source != null ? _source : _source = GetComponent<AudioSource>();

        /// <summary>Decodes and starts playback; returns the clip length in seconds (0 if nothing to play).</summary>
        public float Play(byte[] wav)
        {
            Stop();
            if (wav == null || wav.Length == 0) return 0f;
            var samples = WavCodec.Decode(wav, out var rate, out var channels);
            if (samples.Length == 0 || channels <= 0) return 0f;
            _clip = AudioClip.Create("AssistantSpeech", samples.Length / channels, channels, rate, false);
            _clip.SetData(samples, 0);
            Source.clip = _clip;
            Source.Play();
            return _clip.length;
        }

        public void Stop()
        {
            if (_source != null) _source.Stop();
            if (_clip != null) Destroy(_clip);
            _clip = null;
        }

        void OnDestroy() => Stop();
    }
}
