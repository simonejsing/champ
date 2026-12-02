using System.IO;
using UnityEditor;
using UnityEngine;

namespace Champ.Unity.Editor
{
    /// <summary>
    /// CastleView builds its whole scene from code, including per-wall lit materials it paints
    /// via a cloned Material.color. A build only keeps a shader if some serialized asset
    /// references it -- a runtime-only Shader.Find("Standard") material has no such reference,
    /// so Standard gets stripped from Windows builds and every block renders magenta (missing
    /// shader). Resources/BlockMaterial.mat is a real serialized reference to Standard, and
    /// anything under Resources/ is always kept, so this regenerates it if it's ever missing.
    /// </summary>
    public static class AssetGenerator
    {
        const string MaterialPath = "Assets/Resources/BlockMaterial.mat";

        [MenuItem("Champ/Regenerate Runtime Materials")]
        public static void RegenerateBlockMaterial()
        {
            Directory.CreateDirectory("Assets/Resources");
            var shader = Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("Standard shader not found; cannot regenerate BlockMaterial.");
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
            RegenerateCutoutMaterial(shader);
        }

        const string CutoutPath = "Assets/Resources/CutoutMaterial.mat";

        // The props' material: Standard in cutout mode, so a drawing's transparent corners are
        // neither drawn nor shadowed. Its _ALPHATEST_ON variant is only kept in a build because
        // this serialized material uses it.
        static void RegenerateCutoutMaterial(Shader shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(CutoutPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, CutoutPath);
            }

            material.shader = shader;
            material.SetFloat("_Mode", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.SetFloat("_Glossiness", 0.1f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = 2450;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log($"Wrote {CutoutPath}");
        }
    }
}
