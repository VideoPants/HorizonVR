using System.Collections.Generic;
using HorizonVR.Speech;
using NUnit.Framework;
using UnityEngine;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>Hands-free voice: the energy VAD state machine, pre-roll segmentation and half-duplex TTS gating.</summary>
    public sealed class VoiceActivityTests
    {
        const int Rate = 16000;
        VadSettings _s;
        EnergyVad _vad;
        int Frame => _s.FrameSamples(Rate);

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<VadSettings>(); // defaults: 20 ms frames, attack 3, hangover 750 ms, min 300 ms
            _vad = new EnergyVad(_s);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_s);

        float[] Tone(float rms, int frames = 1, float hz = 220f, int startSample = 0)
        {
            var amp = rms * Mathf.Sqrt(2f);
            var x = new float[Frame * frames];
            for (var i = 0; i < x.Length; i++) x[i] = amp * Mathf.Sin(2f * Mathf.PI * hz * (startSample + i) / Rate);
            return x;
        }

        List<VadEvent> Feed(float rms, int frames, bool gated = false)
        {
            var events = new List<VadEvent>();
            for (var f = 0; f < frames; f++)
            {
                var ev = _vad.Process(Tone(rms), 0, Frame, gated);
                if (ev != VadEvent.None) events.Add(ev);
            }

            return events;
        }

        int Frames(int ms) => _s.Frames(ms);

        [Test]
        public void SilenceAdaptsTheNoiseFloorAndNeverTriggers()
        {
            Assert.IsEmpty(Feed(0.01f, Frames(3000)), "steady room noise is not speech");
            Assert.AreEqual(VadState.Silence, _vad.State);
            Assert.Greater(_vad.NoiseFloor, 0.008f, "floor rose towards the room level");
            Assert.Greater(_vad.StartThreshold, 0.025f, "threshold follows the floor (ratio 3)");
        }

        [Test]
        public void SpeechStartsAfterAttackFramesAndEndsAfterHangover()
        {
            Feed(0.003f, 50);
            Assert.IsEmpty(Feed(0.1f, _s.attackFrames - 1), "not yet: still in onset");
            Assert.AreEqual(VadState.Onset, _vad.State);
            CollectionAssert.AreEqual(new[] { VadEvent.SpeechStarted }, Feed(0.1f, 1));
            Assert.IsEmpty(Feed(0.1f, Frames(800)));
            Assert.IsEmpty(Feed(0.003f, Frames(_s.hangoverMs) - 1), "a pause shorter than the hangover keeps the utterance open");
            Assert.AreEqual(VadState.Hangover, _vad.State);
            CollectionAssert.AreEqual(new[] { VadEvent.SpeechEnded }, Feed(0.003f, 1));
            Assert.AreEqual(VadState.Silence, _vad.State);
        }

        [Test]
        public void ShortPausesBetweenWordsDoNotEndTheUtterance()
        {
            Feed(0.003f, 50);
            var events = new List<VadEvent>();
            for (var word = 0; word < 4; word++)
            {
                events.AddRange(Feed(0.08f, Frames(300)));
                events.AddRange(Feed(0.003f, Frames(300))); // < hangover
            }

            events.AddRange(Feed(0.003f, Frames(_s.hangoverMs)));
            CollectionAssert.AreEqual(new[] { VadEvent.SpeechStarted, VadEvent.SpeechEnded }, events);
        }

        [Test]
        public void ABlipShorterThanMinSpeechIsRejected()
        {
            Feed(0.003f, 50);
            var events = Feed(0.2f, Frames(100));            // door knock / cough
            events.AddRange(Feed(0.003f, Frames(_s.hangoverMs)));
            CollectionAssert.AreEqual(new[] { VadEvent.SpeechStarted, VadEvent.Rejected }, events);
        }

        [Test]
        public void OneLoudFrameIsNotEnoughToStart()
        {
            Feed(0.003f, 50);
            Assert.IsEmpty(Feed(0.2f, 1));
            Assert.IsEmpty(Feed(0.003f, 5));
            Assert.AreEqual(VadState.Silence, _vad.State);
        }

        [Test]
        public void MaxUtteranceLengthForcesTheEnd()
        {
            Feed(0.003f, 50);
            var events = Feed(0.1f, Frames(_s.maxUtteranceSeconds * 1000)); // the forced end lands on the last frame
            CollectionAssert.AreEqual(new[] { VadEvent.SpeechStarted, VadEvent.SpeechEnded }, events);
        }

        [Test]
        public void GatedTtsIsIgnoredAndDoesNotRaiseTheFloor()
        {
            Feed(0.003f, 50);
            var floor = _vad.NoiseFloor;
            Assert.IsEmpty(Feed(0.1f, Frames(2000), gated: true), "the avatar's own voice is not a turn");
            Assert.AreEqual(VadState.Silence, _vad.State);
            Assert.AreEqual(floor, _vad.NoiseFloor, 1e-6, "TTS must not teach the VAD that speech is noise");
        }

        [Test]
        public void BargeInNeedsAClearlyHigherLevel()
        {
            _s.allowBargeIn = true;
            Feed(0.003f, 50);
            Assert.IsEmpty(Feed(0.05f, Frames(500), gated: true), "normal speech level over TTS: still ignored");
            Assert.Less(0.05f, _vad.BargeInThreshold);
            CollectionAssert.AreEqual(new[] { VadEvent.SpeechStarted }, Feed(_vad.BargeInThreshold * 1.5f, _s.attackFrames, gated: true));
        }

        [Test]
        public void BargeInOffIgnoresEvenLoudSpeechWhileGated()
        {
            _s.allowBargeIn = false;
            Feed(0.003f, 50);
            Assert.IsEmpty(Feed(0.5f, Frames(500), gated: true));
        }

        [Test]
        public void GateCoversSpeakingPlusTheTail()
        {
            var gate = new HalfDuplexGate(0.4f);
            Assert.IsFalse(gate.Update(false, 0.0), "nothing played yet");
            Assert.IsTrue(gate.Update(true, 1.0), "assistant speaking");
            Assert.IsTrue(gate.Update(true, 3.0));
            Assert.IsTrue(gate.Update(false, 3.3), "tail after the speech ends (echo)");
            Assert.IsFalse(gate.Update(false, 3.5), "tail over: listening again");
            gate.Update(true, 4.0);
            gate.Clear();
            Assert.IsFalse(gate.IsGated(4.1));
        }

        [Test]
        public void SegmenterKeepsThePreRollSoTheFirstSyllableIsNotLost()
        {
            var seg = new UtteranceSegmenter(_vad, _s, Rate);
            float[] utterance = null;
            var started = 0;
            seg.SpeechStarted += () => started++;
            seg.UtteranceReady += u => utterance = u;

            var t = 0;
            void Push(float rms, int ms)
            {
                var x = Tone(rms, Frames(ms), startSample: t);
                t += x.Length;
                // odd chunk sizes, like a microphone delivers
                for (var i = 0; i < x.Length; i += 333) seg.Push(x, i, Mathf.Min(333, x.Length - i), false);
            }

            Push(0.003f, 1000);
            Push(0.1f, 600);
            Push(0.003f, _s.hangoverMs + 40);

            Assert.AreEqual(1, started);
            Assert.IsNotNull(utterance, "utterance delivered on silence");
            var seconds = utterance.Length / (float)Rate;
            Assert.GreaterOrEqual(seconds, 0.6f + _s.preRollMs / 1000f - 0.03f, "speech + pre-roll + hangover");
            Assert.Less(seconds, 0.6f + (_s.preRollMs + _s.hangoverMs + 200) / 1000f);
            var lead = EnergyVad.Rms(utterance, 0, Frame * 5);
            Assert.Less(lead, 0.01f, "it begins with the quiet pre-roll, before the voice");
            var speechStart = Frame * _s.Frames(_s.preRollMs);
            Assert.Greater(EnergyVad.Rms(utterance, speechStart, Frame), 0.05f, "…and the very first speech frame is inside");
        }

        [Test]
        public void ManualPushToTalkRecordsEverythingAndRespectsMinimum()
        {
            var seg = new UtteranceSegmenter(_vad, _s, Rate);
            var ready = 0;
            seg.UtteranceReady += _ => ready++;
            seg.BeginManual();
            var x = Tone(0.0f, Frames(100));
            seg.Push(x, 0, x.Length, true);
            Assert.IsNull(seg.EndManual(), "a 0.1 s tap is too short");

            seg.BeginManual();
            x = Tone(0.05f, Frames(1000));
            seg.Push(x, 0, x.Length, true); // gated doesn't matter: the user pressed the button
            var rec = seg.EndManual();
            Assert.IsNotNull(rec);
            Assert.GreaterOrEqual(rec.Length, Rate * 0.99f);
            Assert.AreEqual(0, ready, "manual mode never fires the hands-free event");
        }
    }
}
