using System.Collections;
using HorizonVR.Speech;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>The Kitchen's Rocketbox chef: humanoid, speaks through its own voice, mouth moves while talking.</summary>
    public class ChefAvatarTests : KitchenSceneFixture
    {
        [UnitySetUp] public IEnumerator SetUp() => LoadKitchen();
        [UnityTearDown] public IEnumerator TearDown() => UnloadKitchen();

        [UnityTest]
        public IEnumerator Chef_IsHumanoid_AndMouthMovesWhileSpeaking()
        {
            var chef = Object.FindAnyObjectByType<ChefAvatarController>();
            Assert.IsNotNull(chef, "Kitchen has no ChefAvatar");
            Assert.IsTrue(chef.GetComponent<Animator>().isHuman, "chef rig is Humanoid");
            Assert.IsNotNull(chef.Voice, "chef has a voice");

            var face = FindFace(chef);
            Assert.IsNotNull(face, "face mesh with visemes");
            GameObject ear = null; // Kitchen alone has no camera: without a listener Unity outputs no audio
            if (Object.FindAnyObjectByType<AudioListener>() == null)
                ear = new GameObject("TestListener", typeof(AudioListener));
            var samples = new float[60000]; // 2.5 s at 24 kHz
            for (var i = 0; i < samples.Length; i++) // vowel-like buzz with syllable rhythm
                samples[i] = 0.6f * Mathf.Sin(i * 0.06f) * Mathf.Abs(Mathf.Sin(i * 0.0012f));
            chef.Voice.Play(WavCodec.Encode(samples, 24000));

            var maxMouth = 0f;
            var end = Time.realtimeSinceStartup + 1.5f; // audio starts a few DSP buffers late
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                maxMouth = Mathf.Max(maxMouth, MouthWeight(face));
            }

            Assert.IsTrue(chef.IsSpeaking);
            Assert.Greater(maxMouth, 5f, "jaw/visemes move with the voice");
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
