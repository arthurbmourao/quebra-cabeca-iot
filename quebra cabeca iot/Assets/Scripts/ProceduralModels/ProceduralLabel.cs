using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Creates small 3D text labels (pin names, breadboard rows and columns) with Unity's TextMesh.
    /// All labels share the built-in font material, so they cost one extra material in total.
    /// </summary>
    public static class ProceduralLabel
    {
        private const int FontSize = 64;
        private static Font font;

        /// <param name="height">Approximate text line height in meters.</param>
        /// <param name="flat">True lays the text on a horizontal surface, readable from above.</param>
        public static TextMesh Create(string name, Transform parent, Vector3 localPosition, string text,
            float height, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool flat = true)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            // Facing up: the text front (-Z) turns toward +Y and its top points to +Z.
            t.localRotation = flat ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;

            var mesh = go.AddComponent<TextMesh>();
            mesh.font = GetFont();
            mesh.text = text;
            mesh.fontSize = FontSize;
            mesh.characterSize = height / (FontSize * 0.1f);
            mesh.anchor = anchor;
            mesh.alignment = TextAlignment.Left;
            mesh.color = color;

            var renderer = go.GetComponent<MeshRenderer>();
            if (mesh.font != null) renderer.sharedMaterial = mesh.font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        private static Font GetFont()
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }
}
