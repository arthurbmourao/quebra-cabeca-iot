using UnityEngine;

namespace IoTLab
{
    /// <summary>The three LED colors used by the traffic light.</summary>
    public enum LedColor
    {
        Red,
        Yellow,
        Green
    }

    public static class LedColorExtensions
    {
        /// <summary>Base color of the LED plastic.</summary>
        public static Color ToColor(this LedColor color)
        {
            switch (color)
            {
                case LedColor.Red: return new Color(0.9f, 0.08f, 0.08f);
                case LedColor.Yellow: return new Color(0.98f, 0.8f, 0.05f);
                default: return new Color(0.1f, 0.75f, 0.15f);
            }
        }

        /// <summary>Name in Portuguese, used in messages to the user.</summary>
        public static string ToPortuguese(this LedColor color)
        {
            switch (color)
            {
                case LedColor.Red: return "vermelho";
                case LedColor.Yellow: return "amarelo";
                default: return "verde";
            }
        }
    }

    /// <summary>
    /// Procedural 3D model of a 5 mm through-hole LED: flange, cylindrical body, rounded dome and two legs.
    /// The anode (+) leg is longer than the cathode (-) leg, like on a real LED.
    /// The origin is the bottom of the flange, the dome points to +Y and the legs hang toward -Y.
    /// Set the color with <see cref="SetColor"/> before <see cref="Build"/>.
    /// It is built in the "off" look (opaque). <see cref="LitMaterial"/> is the look when it is on, and
    /// <see cref="LedController"/> switches between them.
    /// </summary>
    public class LEDModel : MonoBehaviour
    {
        private const float LegSpacing = 2.54f;
        private const float AnodeLegLength = 24f;
        private const float CathodeLegLength = 21f;
        private const float LitIntensity = 2.5f;

        [SerializeField] private LedColor ledColor = LedColor.Red;

        /// <summary>True after <see cref="Build"/> has created the geometry.</summary>
        public bool IsBuilt { get; private set; }

        public LedColor LedColor => ledColor;

        /// <summary>Anchor at the tip of the longer (positive) leg.</summary>
        public Transform Anode { get; private set; }

        /// <summary>Anchor at the tip of the shorter (negative) leg.</summary>
        public Transform Cathode { get; private set; }

        /// <summary>Renderer of the dome, the part that will glow when the LED is on.</summary>
        public Renderer Dome { get; private set; }

        /// <summary>Renderer of the cylindrical body.</summary>
        public Renderer Body { get; private set; }

        /// <summary>Dull plastic of the dome and body while the LED is off.</summary>
        public Material OffMaterial { get; private set; }

        /// <summary>Bright, glowing plastic of the dome and body while the LED is on.</summary>
        public Material LitMaterial { get; private set; }

        /// <summary>Height of the top of the dome above the origin, in meters.</summary>
        public float DomeTop => M(8.5f);

        /// <summary>Changes the color. Only allowed before the model is built.</summary>
        public void SetColor(LedColor color)
        {
            if (IsBuilt) throw new System.InvalidOperationException("The LED color cannot change after Build.");
            ledColor = color;
        }

        private void Awake()
        {
            Build();
        }

        public void Build()
        {
            if (IsBuilt) return;
            IsBuilt = true;

            Color baseColor = ledColor.ToColor();
            var plastic = MaterialFactory.Get(baseColor * 0.6f, 0f, 0.75f);
            var flangeMat = MaterialFactory.Get(baseColor * 0.45f, 0f, 0.6f);
            var metal = MaterialFactory.Get(new Color(0.75f, 0.77f, 0.8f), 0.95f, 0.7f);

            ProceduralShapes.Cylinder("Flange", transform, V(0, 0.5f, 0), M(2.9f), M(1f), flangeMat);
            var body = ProceduralShapes.Cylinder("Body", transform, V(0, 3.5f, 0), M(2.5f), M(5f), plastic);
            // The sphere is centered on the top of the body, so only its upper half shows.
            var dome = ProceduralShapes.Sphere("Dome", transform, V(0, 6f, 0), M(2.5f), plastic);

            ProceduralShapes.Box("LegAnode", transform, V(LegSpacing * 0.5f, -AnodeLegLength * 0.5f, 0),
                V(0.5f, AnodeLegLength, 0.5f), metal);
            ProceduralShapes.Box("LegCathode", transform, V(-LegSpacing * 0.5f, -CathodeLegLength * 0.5f, 0),
                V(0.5f, CathodeLegLength, 0.5f), metal);

            Anode = CreateAnchor("Anode", V(LegSpacing * 0.5f, -AnodeLegLength, 0));
            Cathode = CreateAnchor("Cathode", V(-LegSpacing * 0.5f, -CathodeLegLength, 0));
            Body = body.GetComponent<Renderer>();
            Dome = dome.GetComponent<Renderer>();
            OffMaterial = plastic;
            LitMaterial = MaterialFactory.GetGlowing(baseColor, LitIntensity);
        }

        private Transform CreateAnchor(string anchorName, Vector3 localPosition)
        {
            var t = new GameObject(anchorName).transform;
            t.SetParent(transform, false);
            t.localPosition = localPosition;
            return t;
        }

        private static float M(float mm) => LabScale.Mm(mm);

        private static Vector3 V(float x, float y, float z) => LabScale.Mm(x, y, z);
    }
}
