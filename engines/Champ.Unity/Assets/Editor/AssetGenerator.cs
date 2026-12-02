using System.IO;
using UnityEditor;
using UnityEngine;

namespace Champ.Unity.Editor
{
    /// <summary>
    /// CastleView builds its whole scene from code, including per-wall lit materials it paints
    /// via a cloned Material.color. A build only keeps a shader if some serialized asset
    /// references it, so a runtime-only material would render magenta (missing shader).
    /// Resources/BlockMaterial.mat and CutoutMaterial.mat are real serialized references to the
    /// scene's lit shaders (Resources/ChampLit*.shader, plain diffuse: Standard's per-light cost
    /// was most of the keep's frame), and anything under Resources/ is always kept, so this
    /// regenerates them if they're ever missing.
    /// </summary>
    public static class AssetGenerator
    {
        const string MaterialPath = "Assets/Resources/BlockMaterial.mat";

        [MenuItem("Champ/Regenerate Runtime Materials")]
        public static void RegenerateBlockMaterial()
        {
            Directory.CreateDirectory("Assets/Resources");
            var shader = Shader.Find("Champ/Lit");
            if (shader == null)
            {
                Debug.LogError("Champ/Lit shader not found; cannot regenerate BlockMaterial.");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Wrote {MaterialPath}");
            RegenerateCutoutMaterial(Shader.Find("Champ/LitCutout"));
        }

        const string CutoutPath = "Assets/Resources/CutoutMaterial.mat";

        // The props' material: a drawing's transparent corners are neither drawn nor shadowed.
        static void RegenerateCutoutMaterial(Shader shader)
        {
            if (shader == null)
            {
                Debug.LogError("Champ/LitCutout shader not found; cannot regenerate CutoutMaterial.");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(CutoutPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, CutoutPath);
            }

            material.shader = shader;
            material.SetFloat("_Cutoff", 0.5f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log($"Wrote {CutoutPath}");
        }
    }
}
