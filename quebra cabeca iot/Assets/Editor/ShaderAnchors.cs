using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace IoTLab.Editor
{
    /// <summary>
    /// Creates the two materials that make a player contain the shader used by <see cref="MaterialFactory"/>.
    /// All lab materials are created in code, so no asset refers to the shader and a build would remove it
    /// ("No usable shader found for procedural materials"). These assets sit in a Resources folder, so they are always
    /// included. The second one has emission turned on, which keeps the shader variant that glowing materials need.
    /// </summary>
    public static class ShaderAnchors
    {
        public const string Folder = "Assets/Resources/ShaderAnchors";
        public const string PlainName = "ProceduralShaderAnchor";
        public const string EmissiveName = "ProceduralShaderAnchorEmissive";

        [MenuItem("IoT Lab/Create Shader Anchors")]
        public static void Ensure()
        {
            Shader shader = FindShader();
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "ShaderAnchors");

            EnsureMaterial(PlainName, shader, emissive: false);
            EnsureMaterial(EmissiveName, shader, emissive: true);
            AssetDatabase.SaveAssets();
        }

        private static Shader FindShader()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            Shader shader = pipeline != null && pipeline.defaultMaterial != null ? pipeline.defaultMaterial.shader : null;
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("No lit shader found to anchor.");
            return shader;
        }

        private static void EnsureMaterial(string materialName, Shader shader, bool emissive)
        {
            string path = $"{Folder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                material = new Material(shader) { name = materialName };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            if (emissive && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.white);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(material);
        }
    }
}
