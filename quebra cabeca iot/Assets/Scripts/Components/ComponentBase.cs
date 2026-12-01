using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    public enum ComponentType
    {
        Esp32,
        Breadboard,
        TrafficLight,
        Led,
        Resistor
    }

    /// <summary>
    /// Makes a procedural model an interactive component: it gets a collider, a name and an id, can be hovered,
    /// picked up, turned, snapped into a <see cref="SnapPoint"/> or dropped on the bench.
    /// It owns no geometry: the model scripts (ESP32Model, LEDModel...) draw it.
    /// Add it with <see cref="Initialize"/> right after the model is built, while the object is at the origin without rotation.
    /// </summary>
    public class ComponentBase : MonoBehaviour, IGrabbable
    {
        /// <summary>How high above the bench a component floats while it is carried, in meters.</summary>
        public const float CarryLift = 0.05f;

        private const float MinColliderSize = 0.02f;

        private readonly List<Renderer> modelRenderers = new List<Renderer>();
        private ObjectMovement movement;
        private ObjectRotation rotation;
        private VisualStateTinter tinter;

        private Vector3 grabOffset;
        private float carryY;
        private float bottomOffset;
        private SnapPoint candidate;
        private bool candidateValid;
        private string lastCandidateMessage;

        public string Id { get; private set; }
        public ComponentType Type { get; private set; }
        public LabContext Context { get; private set; }

        /// <summary>True for objects that stay in place (the traffic light).</summary>
        public bool IsFixed { get; private set; }

        public bool IsCarried { get; private set; }

        /// <summary>The snap point where this component is installed, or null.</summary>
        public SnapPoint InstalledIn { get; private set; }

        public string DisplayName { get; private set; }

        public bool CanGrab => !IsFixed;

        /// <summary>The rotation the user chose, ignoring the snap preview.</summary>
        public Quaternion UserRotation => rotation.UserRotation;

        /// <param name="colliderSplitHeight">
        /// 0 gives one box collider around the whole model. A positive value (meters, in local space) gives two boxes:
        /// one for the parts below that height and one for the parts above it. The traffic light uses it so that
        /// things dropped over its base rest on the base and not on top of the housing.
        /// </param>
        public void Initialize(string id, ComponentType type, string displayName, LabContext context,
            bool isFixed = false, float colliderSplitHeight = 0f)
        {
            Id = id;
            Type = type;
            DisplayName = displayName;
            Context = context;
            IsFixed = isFixed;

            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.GetComponent<MeshFilter>() != null) modelRenderers.Add(renderer);
            }

            BuildColliders(colliderSplitHeight);
            movement = gameObject.AddComponent<ObjectMovement>();
            rotation = gameObject.AddComponent<ObjectRotation>();
            tinter = new VisualStateTinter(transform);
            context.Components.Add(this);
        }

        /// <summary>The LED color, when this component is an LED.</summary>
        public bool TryGetLedColor(out LedColor color)
        {
            var led = GetComponent<LEDModel>();
            color = led != null ? led.LedColor : default;
            return led != null;
        }

        /// <summary>World bounds of the visible model (text labels are not included).</summary>
        public Bounds GetBounds()
        {
            Bounds bounds = modelRenderers[0].bounds;
            for (int i = 1; i < modelRenderers.Count; i++) bounds.Encapsulate(modelRenderers[i].bounds);
            return bounds;
        }

        /// <summary>
        /// Changes the normal look of a part of this component (an LED dome that lights up). The new look survives the
        /// hover, carry and snap tints.
        /// </summary>
        public void SetBaseMaterial(Renderer renderer, Material material)
        {
            tinter.SetBaseMaterial(renderer, material);
        }

        /// <summary>Moves and turns to the final pose at once. Used when no frames will run (tests, restart).</summary>
        public void FinishMotion()
        {
            movement.JumpToTarget();
            rotation.JumpToTarget();
            Physics.SyncTransforms();
        }

        // ---------- Called by SnapPoint ----------

        internal void SetInstalled(SnapPoint snap)
        {
            InstalledIn = snap;
        }

        internal void ClearInstalled()
        {
            InstalledIn = null;
        }

        // ---------- IGrabbable ----------

        public void SetHover(bool hovering)
        {
            if (IsCarried || IsFixed) return;
            tinter.Set(hovering ? VisualState.Hover : VisualState.Normal);
        }

        public void BeginCarry(Ray ray)
        {
            if (IsFixed) return;

            // Taking a component out of its place removes it from the circuit.
            if (InstalledIn != null) InstalledIn.Release(this);

            IsCarried = true;
            candidate = null;
            candidateValid = false;
            lastCandidateMessage = null;

            Bounds bounds = GetBounds();
            bottomOffset = transform.position.y - bounds.min.y;
            carryY = Context.SurfaceY + CarryLift + bottomOffset;

            // Keep the point the user grabbed under the pointer instead of snapping the pivot to it.
            grabOffset = Vector3.zero;
            if (RayMath.RayPlane(ray, transform.position.y, out Vector3 hit))
            {
                grabOffset = transform.position - hit;
                grabOffset.y = 0f;
            }

            movement.Cancel();
            rotation.BeginUser(transform.rotation);
            tinter.Set(VisualState.Carried);
            UpdateGuides();
        }

        public void UpdateCarry(Ray ray)
        {
            if (!IsCarried) return;

            FindCandidate(ray);
            UpdateGuides();

            if (candidate != null && candidateValid)
            {
                // Preview the installed pose.
                movement.SetTarget(candidate.GetInstallPosition(this));
                rotation.SetOverride(candidate.GetInstallRotation(this, out _));
                tinter.Set(VisualState.SnapValid);
                return;
            }

            rotation.ClearOverride();
            if (RayMath.RayPlane(ray, carryY, out Vector3 onPlane))
            {
                Vector3 desired = new Vector3(onPlane.x + grabOffset.x, carryY, onPlane.z + grabOffset.z);
                movement.SetTarget(ObjectMovement.ClampToArea(desired, transform.position, GetBounds(), Context.BenchArea));
            }
            tinter.Set(candidate != null ? VisualState.SnapInvalid : VisualState.Carried);
        }

        public void Rotate(float degrees)
        {
            if (IsCarried) rotation.RotateYaw(degrees);
        }

        public void EndCarry()
        {
            if (!IsCarried) return;
            IsCarried = false;
            HideGuides();

            if (candidate != null && candidateValid)
            {
                Install(candidate);
            }
            else
            {
                DropOnBench();
                if (candidate != null && lastCandidateMessage != null)
                    Context.Notify(lastCandidateMessage + " O componente continua disponível.", MessageKind.Warning);
            }

            tinter.Set(VisualState.Normal);
            candidate = null;
            candidateValid = false;
        }

        // ---------- Internals ----------

        private void Install(SnapPoint snap)
        {
            snap.Install(this);
            movement.SetTarget(snap.GetInstallPosition(this));
            Quaternion final = snap.GetInstallRotation(this, out _);
            rotation.SetFinal(final);
            Context.Notify($"{DisplayName} encaixado.", MessageKind.Success);
        }

        private void DropOnBench()
        {
            Vector3 position = movement.HasTarget ? movement.Target : transform.position;
            position = ObjectMovement.ClampToArea(position, transform.position, GetBounds(), Context.BenchArea);

            float support = Context.FindSupportHeight(position, transform);
            position.y = support + bottomOffset;
            movement.SetTarget(position);
            rotation.SetFinal(rotation.UserRotation);
        }

        /// <summary>Picks the snap point nearest to the pointer ray, if any is close enough.</summary>
        private void FindCandidate(Ray ray)
        {
            SnapPoint best = null;
            float bestDistance = float.MaxValue;
            foreach (var snap in Context.SnapPoints)
            {
                float distance = snap.DistanceToRay(ray);
                if (distance <= snap.Radius && distance < bestDistance)
                {
                    best = snap;
                    bestDistance = distance;
                }
            }

            candidate = best;
            candidateValid = false;
            if (best == null)
            {
                lastCandidateMessage = null;
                return;
            }

            candidateValid = best.CanAccept(this, out string reason);
            if (!candidateValid && reason != lastCandidateMessage) Context.Notify(reason, MessageKind.Warning);
            lastCandidateMessage = candidateValid ? null : reason;
        }

        private void UpdateGuides()
        {
            foreach (var snap in Context.SnapPoints)
            {
                if (snap == candidate)
                    snap.SetGuide(candidateValid ? GuideState.Active : GuideState.Rejected);
                else
                    snap.SetGuide(snap.AcceptsType(Type) && snap.IsFree ? GuideState.Available : GuideState.Hidden);
            }
        }

        private void HideGuides()
        {
            foreach (var snap in Context.SnapPoints) snap.SetGuide(GuideState.Hidden);
        }

        private void BuildColliders(float splitHeight)
        {
            if (splitHeight <= 0f)
            {
                AddBoxCollider(modelRenderers);
                return;
            }

            var low = new List<Renderer>();
            var high = new List<Renderer>();
            foreach (var renderer in modelRenderers)
            {
                float centerY = transform.InverseTransformPoint(renderer.bounds.center).y;
                (centerY < splitHeight ? low : high).Add(renderer);
            }
            if (low.Count > 0) AddBoxCollider(low);
            if (high.Count > 0) AddBoxCollider(high);
        }

        /// <summary>Adds a box collider around some renderers. Thin parts are padded so they are easy to point at.</summary>
        private void AddBoxCollider(List<Renderer> renderers)
        {
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            foreach (var renderer in renderers)
            {
                Bounds b = renderer.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 local = transform.InverseTransformPoint(corner);
                    min = Vector3.Min(min, local);
                    max = Vector3.Max(max, local);
                }
            }

            Vector3 size = max - min;
            for (int axis = 0; axis < 3; axis++) size[axis] = Mathf.Max(size[axis], MinColliderSize);

            var box = gameObject.AddComponent<BoxCollider>();
            box.center = (min + max) * 0.5f;
            box.size = size;
        }
    }
}
