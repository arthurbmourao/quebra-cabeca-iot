using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Free-fly camera for the lab. Moves relative to the horizontal facing direction,
    /// stays inside the room and cannot pass through the bench.
    /// Reads input only through <see cref="ILabInput"/>.
    /// Place this component on the same GameObject as the camera and an ILabInput implementation.
    /// </summary>
    public class LabCameraController : MonoBehaviour
    {
        [SerializeField] private LabEnvironment environment;

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 1.8f;        // m/s
        [SerializeField] private float sprintMultiplier = 2.2f;
        [SerializeField] private float verticalSpeed = 1.0f;    // m/s
        [SerializeField] private float collisionRadius = 0.25f;
        [SerializeField] private float minHeight = 0.4f;
        [SerializeField] private float maxHeight = 2.6f;

        [Header("Look")]
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        private ILabInput input;
        private float yaw;
        private float pitch;
        private bool initialized;

        /// <summary>Current horizontal rotation in degrees.</summary>
        public float Yaw => yaw;

        /// <summary>Current vertical rotation in degrees (positive looks down).</summary>
        public float Pitch => pitch;

        private void Start()
        {
            input = GetComponent<ILabInput>();
            if (input == null)
                Debug.LogWarning("LabCameraController: no ILabInput found on this GameObject. The camera will not move.", this);

            ResetView();
        }

        private void Update()
        {
            if (input != null) Tick(input, Time.deltaTime);
        }

        /// <summary>Puts the camera at the environment's start pose, looking at the bench.</summary>
        public void ResetView()
        {
            if (environment == null) environment = FindAnyObjectByType<LabEnvironment>();

            if (environment != null)
            {
                transform.position = environment.CameraStartPosition;
                Vector3 toTarget = environment.CameraStartTarget - transform.position;
                Quaternion look = Quaternion.LookRotation(toTarget, Vector3.up);
                SetRotation(look.eulerAngles.y, NormalizeAngle(look.eulerAngles.x));
            }
            else
            {
                SetRotation(transform.eulerAngles.y, NormalizeAngle(transform.eulerAngles.x));
            }
            initialized = true;
        }

        /// <summary>
        /// Puts the camera at a position and turns it to a direction at once. Used by the jumps to the bench and to the computer in the
        /// simulated VR of the Editor. The position is not checked against the room, because the stations are chosen to be inside it.
        /// </summary>
        /// <param name="yawDegrees">Around the vertical axis. 0 looks toward +Z and 90 toward +X.</param>
        public void TeleportTo(Vector3 position, float yawDegrees, float pitchDegrees = 12f)
        {
            transform.position = position;
            SetRotation(yawDegrees, pitchDegrees);
            initialized = true;
        }

        /// <summary>Advances the camera by one step. Update calls it every frame. Public so it can be tested with fake input.</summary>
        public void Tick(ILabInput source, float deltaTime)
        {
            if (!initialized) ResetView();

            Vector2 look = source.LookDeltaDegrees;
            if (look != Vector2.zero) SetRotation(yaw + look.x, pitch + look.y);

            Vector2 move = source.Move;
            float vertical = source.Vertical;
            if (move == Vector2.zero && vertical == 0f) return;

            float speed = moveSpeed * (source.Sprint ? sprintMultiplier : 1f);
            Quaternion flatRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 delta = flatRotation * new Vector3(move.x, 0f, move.y) * (speed * deltaTime);
            delta.y = vertical * verticalSpeed * deltaTime;

            transform.position = Resolve(transform.position, transform.position + delta);
        }

        private void SetRotation(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>Applies each axis separately, so the camera slides along walls and the bench instead of stopping.</summary>
        private Vector3 Resolve(Vector3 current, Vector3 desired)
        {
            Vector3 limited = ClampToRoom(desired);
            Vector3 result = current;

            var candidate = new Vector3(limited.x, result.y, result.z);
            if (!IsBlocked(candidate)) result = candidate;

            candidate = new Vector3(result.x, limited.y, result.z);
            if (!IsBlocked(candidate)) result = candidate;

            candidate = new Vector3(result.x, result.y, limited.z);
            if (!IsBlocked(candidate)) result = candidate;

            return result;
        }

        private Vector3 ClampToRoom(Vector3 position)
        {
            if (environment == null) return position;

            Bounds room = environment.RoomBounds;
            position.x = Mathf.Clamp(position.x, room.min.x + collisionRadius, room.max.x - collisionRadius);
            position.z = Mathf.Clamp(position.z, room.min.z + collisionRadius, room.max.z - collisionRadius);
            position.y = Mathf.Clamp(position.y, minHeight, Mathf.Min(maxHeight, room.max.y - 0.1f));
            return position;
        }

        private bool IsBlocked(Vector3 position)
        {
            if (environment == null) return false;

            foreach (Bounds volume in environment.BlockedVolumes)
            {
                Bounds expanded = volume;
                expanded.Expand(new Vector3(collisionRadius * 2f, 0f, collisionRadius * 2f));
                if (expanded.Contains(position)) return true;
            }
            return false;
        }

        private static float NormalizeAngle(float degrees)
        {
            return degrees > 180f ? degrees - 360f : degrees;
        }
    }
}
