using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Point-and-teleport, the way of moving that Meta recommends for comfort and that needs no room to walk. Push the left thumbstick
    /// forward to aim: an arc leaves the left controller and a ring on the floor shows where you would land (green when you can stand
    /// there, red when you cannot). Let go of the stick to jump there. The view does not slide, so nothing makes the user dizzy.
    /// It is active only while <see cref="VrLocomotion.Mode"/> is Teleport.
    /// </summary>
    public sealed class VrTeleport : MonoBehaviour
    {
        /// <summary>How far the thumbstick must be pushed forward to start aiming.</summary>
        public const float AimThreshold = 0.7f;

        /// <summary>The thumbstick has to come back below this to jump. The gap between the two avoids jumps caused by a shaky thumb.</summary>
        public const float ReleaseThreshold = 0.3f;

        /// <summary>Launch speed of the arc, in meters per second. It sets how far a flat aim reaches.</summary>
        public const float ArcSpeed = 7f;

        /// <summary>The farthest jump, measured on the floor, in meters.</summary>
        public const float MaxDistance = 8f;

        private const float Gravity = 9.8f;
        private const int ArcPoints = 24;
        private const float MarkerRadius = 0.28f;

        private static readonly Color ValidColor = new Color(0.2f, 1f, 0.35f);
        private static readonly Color InvalidColor = new Color(1f, 0.25f, 0.2f);

        private VrRig rig;
        private VrLocomotion locomotion;
        private LineRenderer arc;
        private Transform marker;
        private Renderer markerRenderer;
        private bool aiming;

        /// <summary>True while the thumbstick is held forward.</summary>
        public bool IsAiming => aiming;

        /// <summary>Where the jump would land, on the floor. Only meaningful while aiming.</summary>
        public Vector3 Target { get; private set; }

        /// <summary>True when the user can stand at <see cref="Target"/>.</summary>
        public bool TargetIsValid { get; private set; }

        public void Initialize(VrRig vrRig, VrLocomotion vrLocomotion)
        {
            rig = vrRig;
            locomotion = vrLocomotion;

            arc = new GameObject("TeleportArc").AddComponent<LineRenderer>();
            arc.transform.SetParent(transform, false);
            arc.useWorldSpace = true;
            arc.positionCount = ArcPoints;
            arc.startWidth = 0.012f;
            arc.endWidth = 0.012f;
            arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arc.receiveShadows = false;
            arc.enabled = false;

            marker = ProceduralShapes.Cylinder("TeleportMarker", transform, Vector3.zero, MarkerRadius, 0.01f, MaterialFactory.GetGlowing(ValidColor, 1.6f)).transform;
            markerRenderer = marker.GetComponent<Renderer>();
            marker.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (rig == null || locomotion == null) return;

            bool active = locomotion.Mode == VrLocomotion.MoveMode.Teleport && rig.Left.IsTracked;
            if (!active)
            {
                if (aiming) Cancel();
                return;
            }

            float stick = rig.Left.Stick.y;
            Ray aim = default;
            if (stick > ReleaseThreshold && rig.Left.TryGetAimPose(out Vector3 position, out Quaternion rotation))
                aim = new Ray(rig.transform.TransformPoint(position), rig.transform.rotation * rotation * Vector3.forward);
            else if (stick > ReleaseThreshold)
            {
                // The controller lost tracking while aiming: drop the aim without jumping.
                if (aiming) Cancel();
                return;
            }

            Tick(stick, aim);
        }

        /// <summary>One step of the aiming. Update calls it every frame. Public so it can be tested with made-up stick values and rays.</summary>
        /// <param name="stickForward">The left thumbstick pushed forward, from -1 to 1.</param>
        /// <param name="aim">The ray of the left controller in the world.</param>
        public void Tick(float stickForward, Ray aim)
        {
            if (!aiming && stickForward > AimThreshold) aiming = true;
            if (!aiming) return;

            if (stickForward < ReleaseThreshold)
            {
                bool jump = TargetIsValid;
                Vector3 destination = Target;
                Cancel();
                if (jump) locomotion.TeleportTo(destination);
                return;
            }

            TargetIsValid = TryFindTarget(aim, out Vector3 point);
            Target = point;
            Show(aim);
        }

        /// <summary>
        /// Follows the arc of a thrown object from the controller down to the floor. Returns the landing point and whether the user can
        /// stand there. The landing point is returned even when it is not valid, so that it can be shown in red.
        /// </summary>
        public bool TryFindTarget(Ray aim, out Vector3 point)
        {
            point = default;
            Vector3 velocity = aim.direction.normalized * ArcSpeed;

            // Height above the floor: y(t) = y0 + vy t - g t^2 / 2. It reaches the floor at the positive root.
            float y0 = aim.origin.y;
            if (y0 <= 0.01f) return false;
            float time = (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2f * Gravity * y0)) / Gravity;

            point = new Vector3(aim.origin.x + velocity.x * time, 0f, aim.origin.z + velocity.z * time);
            Vector3 flat = point - new Vector3(aim.origin.x, 0f, aim.origin.z);
            if (flat.magnitude > MaxDistance) return false;
            return locomotion.IsStandable(point);
        }

        private void Show(Ray aim)
        {
            Color color = TargetIsValid ? ValidColor : InvalidColor;
            Material material = MaterialFactory.GetGlowing(color, 1.6f);

            // Draw the arc up to the landing point.
            Vector3 velocity = aim.direction.normalized * ArcSpeed;
            float time = (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2f * Gravity * Mathf.Max(aim.origin.y, 0.01f))) / Gravity;
            for (int i = 0; i < ArcPoints; i++)
            {
                float t = time * i / (ArcPoints - 1);
                Vector3 p = aim.origin + velocity * t + Vector3.down * (0.5f * Gravity * t * t);
                if (i == ArcPoints - 1) p.y = 0.01f;
                arc.SetPosition(i, p);
            }
            arc.sharedMaterial = material;
            arc.enabled = true;

            marker.position = new Vector3(Target.x, 0.012f, Target.z);
            markerRenderer.sharedMaterial = material;
            marker.gameObject.SetActive(true);
        }

        private void Cancel()
        {
            aiming = false;
            TargetIsValid = false;
            if (arc != null) arc.enabled = false;
            if (marker != null) marker.gameObject.SetActive(false);
        }
    }
}
