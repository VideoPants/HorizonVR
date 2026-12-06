using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Import fix for Microsoft Rocketbox avatars (adapted from the repo's MIT FixRocketboxMaxImport.cs), scoped to
    /// our Rocketbox folder so it never touches other assets: Humanoid rig, facial blendshapes, in-place looping
    /// clips, normal maps, 2K textures (memory), Bip02 → Bip01, only the high-poly mesh active.
    /// </summary>
    public sealed class RocketboxImportFix : AssetPostprocessor
    {
        public const string Root = "Assets/_Project/Art/Characters/Rocketbox/";
        static readonly string[] LoopingClips = { "idle", "listen_neutral", "talk", "thoughtful", "walk_neutral", "crouch_idle" };

        bool Mine => assetPath.StartsWith(Root);
        bool IsAnimation => assetPath.Contains("/Animations/");

        void OnPreprocessModel()
        {
            if (!Mine) return;
            var m = (ModelImporter)assetImporter;
            m.animationType = ModelImporterAnimationType.Human;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importBlendShapes = !IsAnimation;
            m.importAnimation = IsAnimation;
            m.importCameras = false;
            m.importLights = false;
            if (IsAnimation) m.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        void OnPreprocessAnimation()
        {
            if (!Mine || !IsAnimation) return;
            var m = (ModelImporter)assetImporter;
            var loop = false;
            foreach (var key in LoopingClips) loop |= assetPath.ToLowerInvariant().Contains(key);
            var clips = m.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = loop;
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true; // stay in place
                c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
            }

            m.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!Mine) return;
            var t = (TextureImporter)assetImporter;
            t.maxTextureSize = 2048;
            var path = assetPath.ToLowerInvariant();
            if (path.Contains("normal")) t.textureType = TextureImporterType.NormalMap;
            if (path.Contains("specular")) t.sRGBTexture = false;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!Mine) return;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Bip02")) t.name = t.name.Replace("Bip02", "Bip01");
                var n = t.name.ToLowerInvariant();
                if (n.Contains("poly") && !n.Contains("hipoly")) t.gameObject.SetActive(false);
            }
        }
    }
}
