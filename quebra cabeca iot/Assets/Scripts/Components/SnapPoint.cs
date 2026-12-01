using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>How the guide of a snap point is shown.</summary>
    public enum GuideState
    {
        Hidden,
        Available,  // a place where the carried component could go
        Active,     // the carried component is over this place and fits
        Rejected    // the carried component is over this place and does not fit
    }

    /// <summary>
    /// A place where a component can be installed: a bench area for the ESP32 or the breadboard, an LED compartment
    /// of the traffic light, or a resistor position on its base. The transform of this object is the installed pose.
    /// It checks compatibility (type, LED color, free or taken), records the placement in the circuit, and draws a
    /// glowing guide that is shown while a matching component is carried.
    /// </summary>
    public class SnapPoint : MonoBehaviour
    {
        private LabContext context;
        private Transform guideRoot;
        private readonly List<Renderer> guideRenderers = new List<Renderer>();
        private GuideState guideState = GuideState.Hidden;
        private bool helpHighlighted;

        /// <summary>Color of the place the help system points at. It differs from the blue "available" guide.</summary>
        public static readonly Color HelpColor = new Color(1f, 0.78f, 0.1f);

        public string Id { get; private set; }
        public ComponentType Accepts { get; private set; }
        public bool RequiresLedColor { get; private set; }
        public LedColor RequiredLed { get; private set; }

        /// <summary>Distance from the pointer ray, in meters, at which a carried component is attracted.</summary>
        public float Radius { get; private set; }

        /// <summary>What the place is for, with article, for example "o LED vermelho". Used in messages.</summary>
        public string AcceptedName { get; private set; }

        public ComponentBase Occupant { get; private set; }

        public bool IsFree => Occupant == null;

        public GuideState Guide => guideState;

        /// <summary>Adds a snap point to a transform and registers it in the lab.</summary>
        public static SnapPoint Create(Transform pose, string id, ComponentType accepts, string acceptedName,
            float radius, LabContext context)
        {
            var snap = pose.gameObject.AddComponent<SnapPoint>();
            snap.Id = id;
            snap.Accepts = accepts;
            snap.AcceptedName = acceptedName;
            snap.Radius = radius;
            snap.context = context;
            context.SnapPoints.Add(snap);
            return snap;
        }

        /// <summary>Restricts an LED compartment to one color.</summary>
        public SnapPoint RequireLed(LedColor color)
        {
            RequiresLedColor = true;
            RequiredLed = color;
            return this;
        }

        // ---------- Rules ----------

        public bool CanAccept(ComponentBase component, out string reason)
        {
            reason = null;

            if (component.Type != Accepts)
            {
                reason = $"Este local é para {AcceptedName}, e não para o item que você está segurando ({component.DisplayName}).";
                return false;
            }

            if (RequiresLedColor && component.TryGetLedColor(out LedColor color) && color != RequiredLed)
            {
                reason = $"Este compartimento é do LED {RequiredLed.ToPortuguese()}. Este LED é {color.ToPortuguese()}.";
                return false;
            }

            if (Occupant != null && Occupant != component)
            {
                reason = "Este local já está ocupado.";
                return false;
            }
            return true;
        }

        public bool AcceptsType(ComponentType type) => type == Accepts;

        /// <summary>Where the origin of the component goes when installed.</summary>
        public Vector3 GetInstallPosition(ComponentBase component)
        {
            return transform.position;
        }

        /// <summary>
        /// Rotation of the component when installed, and whether it ends up reversed.
        /// For an LED, reversed means the legs are swapped: the anode (+) is on the side of the cathode (-) place.
        /// The polarity comes from the rotation the user chose, not from the preview, so turning the LED flips it.
        /// </summary>
        public Quaternion GetInstallRotation(ComponentBase component, out bool reversed)
        {
            // The side of the component's own +X axis, as the user has turned it.
            Vector3 alongX = component.UserRotation * Vector3.right;
            reversed = Vector3.Dot(alongX, transform.right) < 0f;

            // The LED anode is on its +X side. For the other components, flipping by 180 degrees
            // just picks the closest of two equal orientations, and it is not a polarity.
            return reversed ? transform.rotation * Quaternion.Euler(0f, 180f, 0f) : transform.rotation;
        }

        /// <summary>Distance from the pointer ray to the installed position, in meters.</summary>
        public float DistanceToRay(Ray ray)
        {
            return RayMath.DistanceToPoint(ray, transform.position);
        }

        // ---------- Install and release ----------

        public void Install(ComponentBase component)
        {
            GetInstallRotation(component, out bool reversed);
            Occupant = component;
            component.SetInstalled(this);
            context.Circuit.SetPlacement(Id, new PlacementData(component.Id, component.Type, Id,
                component.Type == ComponentType.Led && reversed));
        }

        public void Release(ComponentBase component)
        {
            if (Occupant != component) return;
            Occupant = null;
            component.ClearInstalled();
            context.Circuit.RemovePlacement(Id);
        }

        // ---------- Guide ----------

        /// <summary>Guide for a bench area: a glowing rectangle outline lying on the surface.</summary>
        public SnapPoint AddFrameGuide(float width, float depth)
        {
            const float edge = 0.004f;
            const float height = 0.002f;
            float y = height * 0.5f;
            AddGuideBox("Top", new Vector3(0f, y, depth * 0.5f - edge * 0.5f), new Vector3(width, height, edge));
            AddGuideBox("Bottom", new Vector3(0f, y, -depth * 0.5f + edge * 0.5f), new Vector3(width, height, edge));
            AddGuideBox("Left", new Vector3(-width * 0.5f + edge * 0.5f, y, 0f), new Vector3(edge, height, depth));
            AddGuideBox("Right", new Vector3(width * 0.5f - edge * 0.5f, y, 0f), new Vector3(edge, height, depth));
            return this;
        }

        /// <summary>Guide for an LED compartment: a glowing ring in front of the hood, around the hole.</summary>
        /// <param name="forwardOffset">How far in front of the installed pose the ring floats, in meters.</param>
        public SnapPoint AddRingGuide(float innerRadius, float outerRadius, float forwardOffset)
        {
            var ring = new GameObject("Ring");
            ring.transform.SetParent(EnsureGuideRoot(), false);
            ring.transform.localPosition = new Vector3(0f, forwardOffset, 0f); // the pose's +Y points out of the front
            ring.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Tube(innerRadius, outerRadius, 0.002f);
            guideRenderers.Add(ring.AddComponent<MeshRenderer>());
            return this;
        }

        /// <summary>Guide for a resistor position: glowing pads where the two legs go.</summary>
        public SnapPoint AddPadGuide(Vector3[] localCenters, Vector3 size)
        {
            for (int i = 0; i < localCenters.Length; i++) AddGuideBox("Pad" + i, localCenters[i], size);
            return this;
        }

        /// <summary>True while the help system points at this place. It is independent of the guide shown during a carry.</summary>
        public bool IsHelpHighlighted => helpHighlighted;

        /// <summary>
        /// Shows or hides the help highlight. The carry guide (<see cref="SetGuide"/>) has priority while it is visible,
        /// and the help highlight comes back when the carry guide hides.
        /// </summary>
        public void SetHelpHighlight(bool on)
        {
            if (on == helpHighlighted) return;
            helpHighlighted = on;
            ApplyGuide();
        }

        public void SetGuide(GuideState state)
        {
            if (state == guideState) return;
            guideState = state;
            ApplyGuide();
        }

        private void ApplyGuide()
        {
            if (guideRoot == null) return;

            bool visible = guideState != GuideState.Hidden || helpHighlighted;
            guideRoot.gameObject.SetActive(visible);
            if (!visible) return;

            Material material = guideState != GuideState.Hidden
                ? MaterialFactory.GetGlowing(ColorOf(guideState), guideState == GuideState.Available ? 0.8f : 1.6f)
                : MaterialFactory.GetGlowing(HelpColor, 1.6f);
            foreach (var renderer in guideRenderers) renderer.sharedMaterial = material;
        }

        private static Color ColorOf(GuideState state)
        {
            switch (state)
            {
                case GuideState.Active: return new Color(0.2f, 1f, 0.3f);
                case GuideState.Rejected: return new Color(1f, 0.2f, 0.2f);
                default: return new Color(0.3f, 0.7f, 1f);
            }
        }

        private void AddGuideBox(string boxName, Vector3 localPosition, Vector3 size)
        {
            var box = ProceduralShapes.Box(boxName, EnsureGuideRoot(), localPosition, size, MaterialFactory.Get(Color.white));
            guideRenderers.Add(box.GetComponent<Renderer>());
        }

        private Transform EnsureGuideRoot()
        {
            if (guideRoot != null) return guideRoot;
            var go = new GameObject("Guide");
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            guideRoot = go.transform;
            return guideRoot;
        }
    }
}
