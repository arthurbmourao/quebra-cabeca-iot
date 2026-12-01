using System;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Jumper colors. Each signal cable has the color of the LED it drives, which is also the color of its ESP32 pin
    /// marker and of the traffic light jack, so the three always match.
    /// </summary>
    public enum JumperColor
    {
        Red,     // GPIO 25, red LED
        Black,   // GND
        Yellow,  // GPIO 26, yellow LED
        Green    // GPIO 27, green LED
    }

    public static class JumperColorExtensions
    {
        /// <summary>Name in Portuguese, used in messages to the user.</summary>
        public static string ToPortuguese(this JumperColor color)
        {
            switch (color)
            {
                case JumperColor.Red: return "vermelho";
                case JumperColor.Black: return "preto";
                case JumperColor.Yellow: return "amarelo";
                default: return "verde";
            }
        }

        public static Color ToColor(this JumperColor color)
        {
            switch (color)
            {
                case JumperColor.Red: return new Color(0.85f, 0.08f, 0.08f);
                case JumperColor.Black: return new Color(0.08f, 0.08f, 0.09f);
                case JumperColor.Yellow: return new Color(0.98f, 0.85f, 0.1f);
                default: return new Color(0.1f, 0.7f, 0.2f);
            }
        }
    }

    /// <summary>
    /// Procedural 3D model of a jumper wire: a metal pin and a plastic housing at each end, joined by a
    /// round wire. The wire is a mesh that is regenerated whenever <see cref="SetEndpoints"/> is called,
    /// so its length and shape always match the two points it connects.
    /// This class only draws the cable. Which hole or pin it is connected to is decided in the connection phase.
    /// Set the color with <see cref="SetColor"/> before <see cref="Build"/>.
    /// </summary>
    public class CableModel : MonoBehaviour
    {
        private const int RadialSegments = 8;
        private const int Rings = 24;
        private const float WireRadius = 0.75f;   // millimeters
        private const float PinLength = 6f;
        private const float HousingLength = 11f;
        private const float HousingSize = 2.54f;
        private const float PinThickness = 0.64f;

        [SerializeField] private JumperColor jumperColor = JumperColor.Red;

        private Mesh wireMesh;
        private Vector3[] vertices;
        private Vector3[] normals;
        private Transform plugA;
        private Transform plugB;

        public bool IsBuilt { get; private set; }

        public JumperColor JumperColor => jumperColor;

        /// <summary>Metal tip of the first end. Its position is the point that touches a hole or pin.</summary>
        public Transform TipA => plugA;

        /// <summary>Metal tip of the second end.</summary>
        public Transform TipB => plugB;

        /// <summary>Approximate length of the visible wire in meters, from the last call to SetEndpoints.</summary>
        public float WireLength { get; private set; }

        /// <summary>The generated wire mesh, exposed for inspection and tests.</summary>
        public Mesh WireMesh => wireMesh;

        public void SetColor(JumperColor color)
        {
            if (IsBuilt) throw new InvalidOperationException("The cable color cannot change after Build.");
            jumperColor = color;
        }

        private void Awake()
        {
            Build();
        }

        public void Build()
        {
            if (IsBuilt) return;
            IsBuilt = true;

            var plastic = MaterialFactory.Get(jumperColor.ToColor(), 0f, 0.45f);
            var metal = MaterialFactory.Get(new Color(0.78f, 0.8f, 0.83f), 0.95f, 0.7f);

            plugA = CreatePlug("PlugA", plastic, metal);
            plugB = CreatePlug("PlugB", plastic, metal);

            var wire = new GameObject("Wire");
            wire.transform.SetParent(transform, false);
            wireMesh = CreateWireMesh();
            wire.AddComponent<MeshFilter>().sharedMesh = wireMesh;
            wire.AddComponent<MeshRenderer>().sharedMaterial = plastic;

            // Default pose: both ends upright, 10 cm apart.
            SetEndpoints(transform.TransformPoint(new Vector3(-0.05f, 0f, 0f)), transform.TransformPoint(new Vector3(0.05f, 0f, 0f)));
        }

        /// <summary>
        /// Places both ends and redraws the wire. Both plugs stand upright (tip down) and the wire arcs upward between them.
        /// </summary>
        /// <param name="tipA">World position of the first metal tip.</param>
        /// <param name="tipB">World position of the second metal tip.</param>
        public void SetEndpoints(Vector3 tipA, Vector3 tipB)
        {
            SetEndpoints(tipA, Vector3.up, tipB, Vector3.up);
        }

        /// <summary>
        /// Places both ends and redraws the wire.
        /// </summary>
        /// <param name="exitDirA">Direction from the first tip along its plug toward the wire (up for a plug stuck in a hole).</param>
        /// <param name="exitDirB">Same for the second end.</param>
        public void SetEndpoints(Vector3 tipA, Vector3 exitDirA, Vector3 tipB, Vector3 exitDirB)
        {
            if (!IsBuilt) Build();

            Vector3 dirA = exitDirA.sqrMagnitude > 1e-6f ? exitDirA.normalized : Vector3.up;
            Vector3 dirB = exitDirB.sqrMagnitude > 1e-6f ? exitDirB.normalized : Vector3.up;

            plugA.SetPositionAndRotation(tipA, Quaternion.FromToRotation(Vector3.up, dirA));
            plugB.SetPositionAndRotation(tipB, Quaternion.FromToRotation(Vector3.up, dirB));

            float plugLength = LabScale.Mm(PinLength + HousingLength);
            Vector3 start = tipA + dirA * plugLength;
            Vector3 end = tipB + dirB * plugLength;

            // Cubic Bezier: the wire leaves each plug along its axis and bends toward the other end.
            float reach = Mathf.Clamp(0.4f * Vector3.Distance(start, end), LabScale.Mm(12f), LabScale.Mm(45f));
            Vector3 c1 = start + dirA * reach;
            Vector3 c2 = end + dirB * reach;

            UpdateWireMesh(start, c1, c2, end);
        }

        private Transform CreatePlug(string plugName, Material plastic, Material metal)
        {
            var plug = new GameObject(plugName).transform;
            plug.SetParent(transform, false);

            // The plug origin is the metal tip. The pin goes up from it, then the housing, then the wire.
            ProceduralShapes.Box("Pin", plug, V(0, PinLength * 0.5f, 0), V(PinThickness, PinLength, PinThickness), metal);
            ProceduralShapes.Box("Housing", plug, V(0, PinLength + HousingLength * 0.5f, 0),
                V(HousingSize, HousingLength, HousingSize), plastic);
            return plug;
        }

        private Mesh CreateWireMesh()
        {
            int vertexCount = Rings * RadialSegments;
            vertices = new Vector3[vertexCount];
            normals = new Vector3[vertexCount];

            var triangles = new int[(Rings - 1) * RadialSegments * 6];
            int t = 0;
            for (int ring = 0; ring < Rings - 1; ring++)
            {
                for (int seg = 0; seg < RadialSegments; seg++)
                {
                    int a = ring * RadialSegments + seg;
                    int b = ring * RadialSegments + (seg + 1) % RadialSegments;
                    int c = (ring + 1) * RadialSegments + (seg + 1) % RadialSegments;
                    int d = (ring + 1) * RadialSegments + seg;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = d;
                }
            }

            var mesh = new Mesh { name = "Proc_CableWire" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            return mesh;
        }

        private void UpdateWireMesh(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            float radius = LabScale.Mm(WireRadius);
            WireLength = 0f;
            Vector3 previous = default;

            for (int ring = 0; ring < Rings; ring++)
            {
                float u = ring / (float)(Rings - 1);
                Vector3 center = Bezier(p0, p1, p2, p3, u);
                Vector3 tangent = BezierTangent(p0, p1, p2, p3, u).normalized;

                // Any vector that is not parallel to the tangent gives a stable frame.
                Vector3 reference = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
                Vector3 n = Vector3.Cross(reference, tangent).normalized;
                Vector3 b = Vector3.Cross(tangent, n);

                for (int seg = 0; seg < RadialSegments; seg++)
                {
                    float angle = 2f * Mathf.PI * seg / RadialSegments;
                    Vector3 radial = n * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                    int index = ring * RadialSegments + seg;
                    // The mesh lives in local space, so the wire follows the cable object when it moves.
                    vertices[index] = transform.InverseTransformPoint(center + radial * radius);
                    normals[index] = transform.InverseTransformDirection(radial).normalized;
                }

                if (ring > 0) WireLength += Vector3.Distance(previous, center);
                previous = center;
            }

            wireMesh.vertices = vertices;
            wireMesh.normals = normals;
            wireMesh.RecalculateBounds();
        }

        private static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float v = 1f - u;
            return v * v * v * p0 + 3f * v * v * u * p1 + 3f * v * u * u * p2 + u * u * u * p3;
        }

        private static Vector3 BezierTangent(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float v = 1f - u;
            return 3f * v * v * (p1 - p0) + 6f * v * u * (p2 - p1) + 3f * u * u * (p3 - p2);
        }

        private static Vector3 V(float x, float y, float z) => LabScale.Mm(x, y, z);
    }
}
