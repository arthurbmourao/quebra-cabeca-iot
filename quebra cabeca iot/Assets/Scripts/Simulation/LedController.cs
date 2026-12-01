using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Turns one LED on and off. On, the dome and body use the glowing material of <see cref="LEDModel"/> and a small
    /// point light in the LED color shines on the surroundings. Off, it goes back to the dull plastic.
    /// It does not decide when to turn on. That is done by <see cref="TrafficLightController"/>.
    /// The point light is created once and only switched, so nothing is allocated while the simulation runs.
    /// </summary>
    public sealed class LedController : MonoBehaviour
    {
        private const float LightRange = 0.25f;
        private const float LightIntensity = 1.5f;

        private LEDModel model;
        private ComponentBase component;

        public bool IsOn { get; private set; }

        public LedColor LedColor => model.LedColor;

        /// <summary>The light that shines while the LED is on.</summary>
        public Light Glow { get; private set; }

        /// <summary>Call once, after the LED model is built and made a component.</summary>
        public void Initialize(LEDModel ledModel, ComponentBase owner)
        {
            model = ledModel;
            component = owner;

            var go = new GameObject("LedGlow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, model.DomeTop + 0.01f, 0f);

            Glow = go.AddComponent<Light>();
            Glow.type = LightType.Point;
            Glow.color = model.LedColor.ToColor();
            Glow.range = LightRange;
            Glow.intensity = LightIntensity;
            Glow.shadows = LightShadows.None; // shadows from extra lights are costly in WebGL
            Glow.enabled = false;
        }

        public void SetOn(bool on)
        {
            if (on == IsOn) return;
            IsOn = on;

            Material material = on ? model.LitMaterial : model.OffMaterial;
            // Through the component, so the glow survives hover and carry tints.
            component.SetBaseMaterial(model.Dome, material);
            component.SetBaseMaterial(model.Body, material);
            Glow.enabled = on;
        }
    }
}
