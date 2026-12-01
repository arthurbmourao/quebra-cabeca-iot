using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>How an interactive object is shown to the user.</summary>
    public enum VisualState
    {
        Normal,
        Hover,       // the pointer is over the object
        Carried,     // the object is being carried
        SnapValid,   // carried object is over a place where it fits
        SnapInvalid  // carried object is over a place where it does not fit
    }

    /// <summary>
    /// Shows a <see cref="VisualState"/> by swapping the materials of an object to tinted copies.
    /// The original materials are kept and restored when the state goes back to Normal.
    /// Text labels are left alone, and so are the parts of the object that were added later (call <see cref="Refresh"/>).
    /// </summary>
    public sealed class VisualStateTinter
    {
        private readonly Transform root;
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly List<Material> originals = new List<Material>();

        public VisualState State { get; private set; } = VisualState.Normal;

        public VisualStateTinter(Transform root)
        {
            this.root = root;
            Refresh();
        }

        /// <summary>Collects the renderers again. Call it after parts were added or removed.</summary>
        public void Refresh()
        {
            Set(VisualState.Normal);
            renderers.Clear();
            originals.Clear();
            foreach (var meshRenderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (meshRenderer.GetComponent<MeshFilter>() == null) continue; // text labels have no MeshFilter
                renderers.Add(meshRenderer);
                originals.Add(meshRenderer.sharedMaterial);
            }
        }

        /// <summary>
        /// Changes the normal look of one renderer (for example an LED dome that lights up) without losing it later:
        /// the new material is what comes back when the state returns to Normal. While the object is tinted, the new
        /// material is shown tinted too.
        /// </summary>
        public void SetBaseMaterial(Renderer renderer, Material material)
        {
            int index = renderers.IndexOf(renderer);
            if (index < 0)
            {
                renderer.sharedMaterial = material;
                return;
            }

            originals[index] = material;
            renderer.sharedMaterial = State == VisualState.Normal
                ? material
                : MaterialFactory.GetTinted(material, TintOf(State), AmountOf(State), EmissionOf(State));
        }

        public void Set(VisualState state)
        {
            if (state == State) return;
            State = state;

            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].sharedMaterial = state == VisualState.Normal
                    ? originals[i]
                    : MaterialFactory.GetTinted(originals[i], TintOf(state), AmountOf(state), EmissionOf(state));
            }
        }

        private static Color TintOf(VisualState state)
        {
            switch (state)
            {
                case VisualState.Hover: return new Color(1f, 0.92f, 0.45f);
                case VisualState.Carried: return new Color(0.55f, 0.8f, 1f);
                case VisualState.SnapValid: return new Color(0.2f, 1f, 0.35f);
                default: return new Color(1f, 0.2f, 0.2f);
            }
        }

        private static float AmountOf(VisualState state)
        {
            return state == VisualState.Hover || state == VisualState.Carried ? 0.3f : 0.5f;
        }

        private static float EmissionOf(VisualState state)
        {
            return state == VisualState.Hover || state == VisualState.Carried ? 0.2f : 0.45f;
        }
    }
}
