using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>URP materials and the animator controller for the Rocketbox chef (idempotent).</summary>
    public static class ChefAvatarAssets
    {
        public const string Dir = RocketboxImportFix.Root + "Chef_Female_01/";
        public const string Model = Dir + "Chef_Female_01_facial.fbx";
        public const string Controller = Dir + "ChefAvatar.controller";
        const string Anims = RocketboxImportFix.Root + "Animations/";

        static readonly (string state, string file)[] Loops =
        {
            ("Idle", "f_idle_neutral_01"), ("Listen", "f_gestic_listen_neutral_01"),
            ("Think", "f_gestic_thoughtful_01"), ("Talk", "f_gestic_talk_neutral_01"),
        };

        static readonly (string trigger, string file)[] Gestures =
        {
            ("Point", "f_gestic_presentation_right_01"), ("Demonstrate", "f_work_table"),
            ("Nod", "f_gestic_listen_accept_01"), ("Shrug", "f_gestic_shrug_01"),
        };

        /// <summary>Remaps the FBX's embedded materials to URP Lit materials by texture prefix (body/head).</summary>
        public static void BuildMaterials()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Directory.CreateDirectory(Dir + "Materials");
            var changed = false;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Model))
            {
                if (asset is not Material embedded) continue;
                var part = embedded.name.ToLowerInvariant().Contains("head") ? "head" : "body";
                var suffix = part == "head" ? "_a" : "";
                var path = $"{Dir}Materials/Chef_{part}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(lit);
                    AssetDatabase.CreateAsset(mat, path);
                }

                var color = Tex($"f110_{part}_color{suffix}");
                mat.SetTexture("_BaseMap", color);
                mat.SetTexture("_BumpMap", Tex($"f110_{part}_normal{suffix}"));
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_Smoothness", 0.3f);
                if (color != null && TextureHasAlpha(color))
                {
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", 0.4f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                }

                EditorUtility.SetDirty(mat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), mat);
                changed = true;
            }

            AssetDatabase.SaveAssets();
            if (changed) importer.SaveAndReimport();
        }

        public static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(Controller);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            ac.AddParameter("State", AnimatorControllerParameterType.Int);
            var layer = ac.layers;
            layer[0].iKPass = true; // look-at + pointing IK
            ac.layers = layer;
            var sm = ac.layers[0].stateMachine;
            var loops = new List<AnimatorState>();
            for (var i = 0; i < Loops.Length; i++)
            {
                var s = sm.AddState(Loops[i].state);
                s.motion = Clip(Loops[i].file);
                loops.Add(s);
            }

            // Loop states switch among themselves (not from Any State, so gestures can finish).
            for (var a = 0; a < loops.Count; a++)
            for (var b = 0; b < loops.Count; b++)
            {
                if (a == b) continue;
                var t = loops[a].AddTransition(loops[b]);
                t.AddCondition(AnimatorConditionMode.Equals, b, "State");
                t.hasExitTime = false;
                t.duration = 0.3f;
            }

            sm.defaultState = loops[0];
            foreach (var (trigger, file) in Gestures)
            {
                ac.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
                var s = sm.AddState(trigger);
                s.motion = Clip(file);
                var into = sm.AddAnyStateTransition(s);
                into.AddCondition(AnimatorConditionMode.If, 0, trigger);
                into.duration = 0.2f;
                var back = s.AddTransition(loops[0]);
                back.hasExitTime = true;
                back.exitTime = 0.85f;
                back.duration = 0.3f;
            }

            AssetDatabase.SaveAssets();
            return ac;
        }

        static Texture2D Tex(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}Textures/{name}.tga");

        static bool TextureHasAlpha(Texture2D tex) =>
            AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti && ti.DoesSourceTextureHaveAlpha();

        static AnimationClip Clip(string file)
        {
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath($"{Anims}{file}.max.fbx"))
                if (a is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            Debug.LogWarning($"[HorizonVR] Missing Rocketbox clip {file}");
            return null;
        }
    }
}
