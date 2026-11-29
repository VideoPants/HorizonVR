using System.IO;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Remaps a Rocketbox model's embedded materials (e.g. m014_head, m014_body, m014_opacity) to URP Lit materials
    /// using the matching textures in its Textures folder. Works for any Rocketbox character; idempotent.
    /// </summary>
    public static class RocketboxMaterials
    {
        public static void Build(string modelPath)
        {
            var dir = Path.GetDirectoryName(modelPath)?.Replace('\\', '/') + "/";
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            SceneWiringUtility.EnsureFolder(dir + "Materials");
            var changed = false;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (asset is not Material embedded) continue;
                var part = Part(embedded.name);
                var mat = LoadOrCreate(dir, part, lit);
                var color = Texture(dir, embedded.name, part, "color");
                mat.SetTexture("_BaseMap", color);
                var normal = Texture(dir, embedded.name, part, "normal");
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }

                mat.SetFloat("_Smoothness", 0.3f);
                if (color != null && HasAlpha(color))
                {
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", 0.4f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    if (part == "opacity") mat.SetFloat("_Cull", 0f); // hair / lash cards: both sides
                }

                EditorUtility.SetDirty(mat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), mat);
                changed = true;
            }

            AssetDatabase.SaveAssets();
            if (changed) importer.SaveAndReimport();
        }

        /// <summary>"m014_head" → "head" (the character code differs per model).</summary>
        static string Part(string materialName)
        {
            var n = materialName.ToLowerInvariant();
            foreach (var p in new[] { "head", "body", "opacity" })
                if (n.Contains(p)) return p;
            return n;
        }

        static Material LoadOrCreate(string dir, string part, Shader lit)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { dir + "Materials" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).ToLowerInvariant().EndsWith("_" + part))
                    return AssetDatabase.LoadAssetAtPath<Material>(path); // keep existing (e.g. Chef_head)
            }

            var character = Path.GetFileName(dir.TrimEnd('/'));
            var mat = new Material(lit);
            AssetDatabase.CreateAsset(mat, $"{dir}Materials/{character}_{part}.mat");
            return mat;
        }

        /// <summary>{material}_{kind}*.tga, else any *_{part}_{kind}*.tga (e.g. f110_head_color_a).</summary>
        static Texture2D Texture(string dir, string materialName, string part, string kind)
        {
            Texture2D fallback = null;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir + "Textures" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (file.StartsWith($"{materialName.ToLowerInvariant()}_{kind}")) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (fallback == null && file.Contains($"_{part}_{kind}")) fallback = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            return fallback;
        }

        static bool HasAlpha(Texture2D tex) =>
            AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti && ti.DoesSourceTextureHaveAlpha();
    }
}
