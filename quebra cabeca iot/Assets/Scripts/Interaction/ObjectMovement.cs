using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Moves an object smoothly toward a target position. The owner sets a new target every frame while the object
    /// is carried, and once more when it is dropped or snapped. Also holds the helper that keeps an object inside an area.
    /// </summary>
    public class ObjectMovement : MonoBehaviour
    {
        [Tooltip("Higher values follow the target faster.")]
        [SerializeField] private float followSharpness = 20f;

        public bool HasTarget { get; private set; }

        public Vector3 Target { get; private set; }

        public void SetTarget(Vector3 position)
        {
            Target = position;
            HasTarget = true;
        }

        /// <summary>Moves to the target at once. Used when no frames will run (tests, restart).</summary>
        public void JumpToTarget()
        {
            if (!HasTarget) return;
            transform.position = Target;
            HasTarget = false;
        }

        public void Cancel()
        {
            HasTarget = false;
        }

        private void Update()
        {
            if (!HasTarget) return;

            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, Target, blend);
            if ((transform.position - Target).sqrMagnitude < 1e-8f)
            {
                transform.position = Target;
                HasTarget = false;
            }
        }

        /// <summary>
        /// Returns the pivot position that keeps the whole object (its bounds) inside the area in X and Z.
        /// Y is not changed.
        /// </summary>
        /// <param name="desiredPivot">Where the pivot should go.</param>
        /// <param name="currentPivot">Where the pivot is now, to know how the bounds sit around it.</param>
        /// <param name="bounds">Current bounds of the object.</param>
        public static Vector3 ClampToArea(Vector3 desiredPivot, Vector3 currentPivot, Bounds bounds, Bounds area)
        {
            Vector3 centerOffset = bounds.center - currentPivot;
            float x = ClampAxis(desiredPivot.x + centerOffset.x, area.min.x + bounds.extents.x, area.max.x - bounds.extents.x);
            float z = ClampAxis(desiredPivot.z + centerOffset.z, area.min.z + bounds.extents.z, area.max.z - bounds.extents.z);
            return new Vector3(x - centerOffset.x, desiredPivot.y, z - centerOffset.z);
        }

        private static float ClampAxis(float value, float min, float max)
        {
            if (min > max) return (min + max) * 0.5f; // the object is larger than the area
            return Mathf.Clamp(value, min, max);
        }
    }
}
