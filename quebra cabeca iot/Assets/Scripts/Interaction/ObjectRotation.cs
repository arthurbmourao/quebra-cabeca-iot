using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Turns an object smoothly. It keeps two rotations: the one the user chose by turning the object
    /// (<see cref="UserRotation"/>), and an optional override used while the object previews a snap point.
    /// When the object leaves the snap point, the override is cleared and it goes back to the user's rotation.
    /// </summary>
    public class ObjectRotation : MonoBehaviour
    {
        [Tooltip("Higher values turn faster.")]
        [SerializeField] private float turnSharpness = 20f;

        private Quaternion user = Quaternion.identity;
        private Quaternion? overrideRotation;
        private bool active;

        /// <summary>The rotation the user asked for, ignoring any snap preview.</summary>
        public Quaternion UserRotation => user;

        /// <summary>The rotation the object is heading to.</summary>
        public Quaternion Target => overrideRotation ?? user;

        /// <summary>Starts a new carry: the user rotation becomes the current rotation.</summary>
        public void BeginUser(Quaternion current)
        {
            user = current;
            overrideRotation = null;
            active = true;
        }

        /// <summary>Turns around the world vertical axis.</summary>
        public void RotateYaw(float degrees)
        {
            user = Quaternion.AngleAxis(degrees, Vector3.up) * user;
            active = true;
        }

        public void SetOverride(Quaternion rotation)
        {
            overrideRotation = rotation;
            active = true;
        }

        public void ClearOverride()
        {
            if (overrideRotation == null) return;
            overrideRotation = null;
            active = true;
        }

        /// <summary>Makes a rotation the new user rotation, for example after the object was installed.</summary>
        public void SetFinal(Quaternion rotation)
        {
            user = rotation;
            overrideRotation = null;
            active = true;
        }

        /// <summary>Turns to the target at once. Used when no frames will run (tests, restart).</summary>
        public void JumpToTarget()
        {
            transform.rotation = Target;
            active = false;
        }

        private void Update()
        {
            if (!active) return;

            float blend = 1f - Mathf.Exp(-turnSharpness * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Target, blend);
            if (Quaternion.Angle(transform.rotation, Target) < 0.05f)
            {
                transform.rotation = Target;
                active = false;
            }
        }
    }
}
