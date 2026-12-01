using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IoTLab
{
    /// <summary>
    /// Creates and caches solid-color materials for procedural geometry.
    /// No textures are used (WebGL memory budget). The shader is taken from the
    /// active render pipeline instead of Shader.Find, because Shader.Find can fail
    /// in WebGL builds when the shader was stripped.
    /// </summary>
    public static class MaterialFactory
    {
        private static Shader shader;
        private static readonly Dictionary<(Color, float, float), Material> cache =
            new Dictionary<(Color, float, float), Material>();

        /// <summary>Returns a shared opaque material. Same arguments return the same instance.</summary>
        public static Material Get(Color color, float metallic = 0f, float smoothness = 0.3f)
        {
            var key = (color, metallic, smoothness);
            if (cache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            var material = new Material(ResolveShader())
            {
                name = $"Procedural_{ColorUtility.ToHtmlStringRGB(color)}",
                color = color
            };

            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            else if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);

            cache[key] = material;
            return material;
        }

        private static readonly Dictionary<(Material, Color, float, float), Material> tintCache =
            new Dictionary<(Material, Color, float, float), Material>();
        private static readonly Dictionary<(Color, float), Material> glowCache =
            new Dictionary<(Color, float), Material>();

        /// <summary>
        /// Returns a copy of a material pushed toward a tint color, with a soft glow. Used for selection and snap feedback.
        /// The copy keeps the original shader and settings, and the same arguments return the same instance.
        /// </summary>
        /// <param name="amount">0 keeps the original color, 1 uses the tint color.</param>
        /// <param name="emission">Strength of the glow in the tint color.</param>
        public static Material GetTinted(Material original, Color tint, float amount, float emission)
        {
            var key = (original, tint, amount, emission);
            if (tintCache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            var copy = new Material(original) { name = original.name + "_Tint" };
            copy.color = Color.Lerp(original.color, tint, amount);
            EnableEmission(copy, tint * emission);
            tintCache[key] = copy;
            return copy;
        }

        /// <summary>Returns a shared material of the given color that glows. Used for snap point guides.</summary>
        public static Material GetGlowing(Color color, float intensity = 1.5f)
        {
            var key = (color, intensity);
            if (glowCache.TryGetValue(key, out var existing) && existing != null)
                return existing;

            var material = Get(color, 0f, 0.2f);
            var copy = new Material(material) { name = "Glow_" + ColorUtility.ToHtmlStringRGB(color) };
            EnableEmission(copy, color * intensity);
            glowCache[key] = copy;
            return copy;
        }

        private static void EnableEmission(Material material, Color emission)
        {
            if (!material.HasProperty("_EmissionColor")) return;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        /// <summary>
        /// Path in a Resources folder of a material that uses the shader of the procedural materials. In a player,
        /// the shader is only included in the build if some asset uses it, and the procedural materials are created in
        /// code, so nothing else does. This material (and its emissive twin, which keeps the emission variant) fixes that.
        /// The editor script ShaderAnchors creates both.
        /// </summary>
        public const string ShaderAnchorPath = "ShaderAnchors/ProceduralShaderAnchor";

        private static Shader ResolveShader()
        {
            if (shader != null) return shader;

            // First choice: the shader that the build is known to contain.
            var anchor = Resources.Load<Material>(ShaderAnchorPath);
            if (anchor != null) shader = anchor.shader;

            if (shader == null)
            {
                var pipeline = GraphicsSettings.currentRenderPipeline;
                if (pipeline != null && pipeline.defaultMaterial != null)
                    shader = pipeline.defaultMaterial.shader;
            }

            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null)
            {
                throw new InvalidOperationException(
                    "No usable shader found for procedural materials. Run the menu 'IoT Lab / Create Shader Anchors' and build again.");
            }
            return shader;
        }
    }
}
