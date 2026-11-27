using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>Imports and places CC0 props: URP materials, fitted visuals, visual swaps.</summary>
    public static class PropUtility
    {
        const string LitShader = "Universal Render Pipeline/Lit";

        /// <summary>Creates (once) a URP Lit material with optional base and normal maps.</summary>
        public static Material EnsureLitMaterial(string path, Color color, string baseMapPath = null,
            string normalMapPath = null)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(Shader.Find(LitShader));
            material.SetColor("_BaseColor", color);
            if (baseMapPath != null) material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMapPath));
            if (normalMapPath != null)
            {
                MarkAsNormalMap(normalMapPath);
                material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalMapPath));
                material.EnableKeyword("_NORMALMAP");
            }

            material.SetFloat("_Smoothness", 0.35f);
            SceneWiringUtility.EnsureFolder(System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/'));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void MarkAsNormalMap(string texturePath)
        {
            if (!(AssetImporter.GetAtPath(texturePath) is TextureImporter importer) ||
                importer.textureType == TextureImporterType.NormalMap) return;
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Puts a model under <paramref name="root"/> as child "Visual", scaled so its largest side is
        /// <paramref name="targetSize"/> metres and its bottom centre sits on the root's pivot.
        /// </summary>
        public static GameObject AddFittedVisual(Transform root, string modelPath, float targetSize, Material material)
        {
            var existing = root.Find("Visual");
            if (existing != null) return existing.gameObject;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogError($"[HorizonVR] Model not found: {modelPath}");
                return null;
            }

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            Undo.RegisterCreatedObjectUndo(visual, "Add visual");
            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            if (material != null)
                foreach (var r in visual.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, _ => material);

            var b = SceneWiringUtility.WorldBounds(visual);
            var largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (largest > 0f) visual.transform.localScale *= targetSize / largest;
            b = SceneWiringUtility.WorldBounds(visual);
            visual.transform.position += root.position - new Vector3(b.center.x, b.min.y, b.center.z);
            return visual;
        }

        /// <summary>Removes the mesh drawn on the root itself (when a better model replaces it).</summary>
        public static void RemoveRootMesh(GameObject root)
        {
            var renderer = root.GetComponent<MeshRenderer>();
            if (renderer != null) Undo.DestroyObjectImmediate(renderer);
            var filter = root.GetComponent<MeshFilter>();
            if (filter != null) Undo.DestroyObjectImmediate(filter);
        }

        /// <summary>Uniformly scales a root so its renderers' width (largest horizontal side) is <paramref name="width"/>.</summary>
        public static void ScaleToWidth(Transform root, float width)
        {
            var b = SceneWiringUtility.WorldBounds(root.gameObject);
            var current = Mathf.Max(b.size.x, b.size.z);
            if (current <= 0f || Mathf.Abs(current - width) < 0.005f) return;
            Undo.RecordObject(root, "Scale prop");
            root.localScale *= width / current;
        }
    }
}
