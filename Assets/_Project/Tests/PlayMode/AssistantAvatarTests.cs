using System.Collections;
using HorizonVR.Assistant;
using HorizonVR.Speech;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>The shared AssistantAvatar base, seen through the Kitchen chef: persona, humanoid, own voice, lip-sync.</summary>
    public class AssistantAvatarTests : KitchenSceneFixture
    {
        [UnitySetUp] public IEnumerator SetUp() => LoadKitchen();
        [UnityTearDown] public IEnumerator TearDown() => UnloadKitchen();

        [UnityTest]
        public IEnumerator Chef_IsHumanoid_AndMouthMovesWhileSpeaking()
        {
            var chef = SceneObject<AssistantAvatar>();
            Assert.IsInstanceOf<ChefAvatar>(chef, "Kitchen's assistant is the chef");
            Assert.AreEqual("chef", chef.PersonaKey);
            Assert.AreEqual("af_heart", chef.VoiceId);
            Assert.IsTrue(chef.GetComponent<Animator>().isHuman, "chef rig is Humanoid");
            Assert.IsNotNull(chef.Voice, "chef has a voice");

            var face = FindFace(chef);
            var halo = chef.GetComponent<AvatarHalo>();
            Assert.IsTrue(face != null || halo != null, "either a face mesh with visemes or a status halo");
            GameObject ear = null; // Kitchen alone has no camera: without a listener Unity outputs no audio
            if (Object.FindAnyObjectByType<AudioListener>() == null)
                ear = new GameObject("TestListener", typeof(AudioListener));
            var samples = new float[60000]; // 2.5 s at 24 kHz
            for (var i = 0; i < samples.Length; i++) // vowel-like buzz with syllable rhythm
                samples[i] = 0.6f * Mathf.Sin(i * 0.06f) * Mathf.Abs(Mathf.Sin(i * 0.0012f));
            chef.Voice.Play(WavCodec.Encode(samples, 24000));

            var maxMouth = 0f;
            var maxGlow = 0f;
            var end = Time.realtimeSinceStartup + 1.5f; // audio starts a few DSP buffers late
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                if (face != null) maxMouth = Mathf.Max(maxMouth, MouthWeight(face));
                if (halo != null) maxGlow = Mathf.Max(maxGlow, halo.Glow);
            }

            Assert.IsTrue(chef.IsSpeaking);
            if (face != null) Assert.Greater(maxMouth, 5f, "jaw/visemes move with the voice");
            else Assert.Greater(maxGlow, 1.15f, "status halo pulses with the voice");
            chef.Voice.Stop();
            if (ear != null) Object.Destroy(ear);
        }

        static SkinnedMeshRenderer FindFace(Component chef)
        {
            foreach (var r in chef.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (r.sharedMesh != null && BlendShapes.Find(r.sharedMesh, "AA_VI_10_aa") >= 0) return r;
            return null;
        }

        static float MouthWeight(SkinnedMeshRenderer face)
        {
            var max = 0f;
            for (var i = 0; i < face.sharedMesh.blendShapeCount; i++)
            {
                var name = face.sharedMesh.GetBlendShapeName(i);
                if (name.Contains("AA_VI_") || name.Contains("JawOpen")) max = Mathf.Max(max, face.GetBlendShapeWeight(i));
            }

            return max;
        }
    }
}
