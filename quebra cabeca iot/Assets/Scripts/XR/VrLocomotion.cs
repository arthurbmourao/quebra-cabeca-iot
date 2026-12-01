using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Walking around the lab in VR. The left thumbstick moves the user in the direction the head faces, the right thumbstick turns
    /// the view in fixed steps ("snap turn", which avoids the dizziness that smooth turning causes).
    /// The user cannot leave the room or walk through the bench, with the same limits as the desktop camera: the head position is
    /// kept inside <see cref="LabEnvironment.RoomBounds"/> and outside the blocked volumes, and the user slides along them.
    /// </summary>
    public sealed class VrLocomotion : MonoBehaviour
    {
        public const float MoveSpeed = 1.5f;
        public const float SnapDegrees = 30f;
        public const float SnapThreshold = 0.7f;
        public const float SnapCooldownSeconds = 0.3f;
        public const float BodyRadius = 0.25f;

        private VrRig rig;
        private LabEnvironment environment;
        private float nextSnapTime;
        private bool stickWasCentered = true;

        public void Initialize(VrRig vrRig, LabEnvironment lab)
        {
            rig = vrRig;
            environment = lab;
        }

        private void Update()
        {
            if (rig == null) return;
            Vector2 move = rig.Left.IsTracked ? rig.Left.Stick : Vector2.zero;
            float turn = rig.Right.IsTracked ? rig.Right.Stick.x : 0f;
            Tick(move, turn, Time.deltaTime, Time.unscaledTime);
        }

        /// <summary>One step of the movement. Public so it can be tested with made-up stick values.</summary>
        /// <param name="move">Left thumbstick. X is sideways, Y is forward.</param>
        /// <param name="turn">Right thumbstick X, from -1 (left) to 1 (right).</param>
        public void Tick(Vector2 move, float turn, float deltaTime, float time)
        {
            if (rig == null) return;
            SnapTurn(turn, time);

            if (move.sqrMagnitude < 0.04f) return; // a small dead zone, so a resting thumb does not drift
            if (move.sqrMagnitude > 1f) move.Normalize();

            // "Forward" is where the head looks, flattened to the floor.
            Vector3 forward = Vector3.ProjectOnPlane(rig.Head.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(rig.Head.transform.up, Vector3.up); // looking straight up or down
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            Vector3 delta = (forward * move.y + right * move.x) * (MoveSpeed * deltaTime);
            rig.transform.position += Resolve(rig.Head.transform.position, delta);
        }

        private void SnapTurn(float turn, float time)
        {
            if (Mathf.Abs(turn) < SnapThreshold)
            {
                stickWasCentered = true;
                return;
            }
            // One turn per push of the stick. It must go back to the center, or wait for the cooldown, to turn again.
            if (!stickWasCentered && time < nextSnapTime) return;
            stickWasCentered = false;
            nextSnapTime = time + SnapCooldownSeconds;
            rig.transform.RotateAround(rig.Head.transform.position, Vector3.up, turn > 0f ? SnapDegrees : -SnapDegrees);
        }

        /// <summary>The part of the wanted movement that keeps the head inside the room and out of the blocked volumes.</summary>
        public Vector3 Resolve(Vector3 headPosition, Vector3 delta)
        {
            if (environment == null) return delta;
            Vector3 current = headPosition;
            Vector3 desired = ClampToRoom(headPosition + delta);

            // Each axis on its own, so the user slides along walls and the bench instead of stopping.
            Vector3 result = current;
            var candidate = new Vector3(desired.x, result.y, result.z);
            if (!IsBlocked(candidate)) result = candidate;
            candidate = new Vector3(result.x, result.y, desired.z);
            if (!IsBlocked(candidate)) result = candidate;
            return new Vector3(result.x - current.x, 0f, result.z - current.z);
        }

        private Vector3 ClampToRoom(Vector3 position)
        {
            Bounds room = environment.RoomBounds;
            position.x = Mathf.Clamp(position.x, room.min.x + BodyRadius, room.max.x - BodyRadius);
            position.z = Mathf.Clamp(position.z, room.min.z + BodyRadius, room.max.z - BodyRadius);
            return position;
        }

        private bool IsBlocked(Vector3 position)
        {
            foreach (Bounds volume in environment.BlockedVolumes)
            {
                // Only the floor plan counts: the user is taller than the bench, but must not step into its body.
                Bounds expanded = volume;
                expanded.Expand(new Vector3(BodyRadius * 2f, 0f, BodyRadius * 2f));
                var flat = new Vector3(position.x, expanded.center.y, position.z);
                if (expanded.Contains(flat)) return true;
            }
            return false;
        }
    }
}
