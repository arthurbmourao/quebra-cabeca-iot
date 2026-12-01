using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// <see cref="IPointerInput"/> for the right Quest controller. It points with the controller ray and grabs with the
    /// trigger, so <see cref="ObjectGrabber"/> and the world panels work as they do with the mouse.
    /// A turns the object being carried by 45 degrees to one side and B to the other.
    /// The controller pose is relative to the headset origin, so the ray is moved into the world by the rig.
    /// </summary>
    public sealed class VrControllerInput : MonoBehaviour, IPointerInput, IRayProvider
    {
        public const float TurnStepDegrees = 45f;

        private XrHand hand;
        private Transform trackingSpace;

        /// <summary>Connects the controller to the rig that moves the user around the room.</summary>
        public void Initialize(XrHand rightHand, Transform origin)
        {
            hand = rightHand;
            trackingSpace = origin;
        }

        public bool TryGetRay(out Ray ray)
        {
            ray = default;
            if (hand == null || trackingSpace == null) return false;
            if (!hand.TryGetAimPose(out Vector3 position, out Quaternion rotation)) return false;
            Vector3 origin = trackingSpace.TransformPoint(position);
            Vector3 direction = trackingSpace.rotation * rotation * Vector3.forward;
            ray = new Ray(origin, direction);
            return true;
        }

        // The ray is the pointer. A controller has no screen position.
        public Vector2 ScreenPosition => Vector2.zero;

        public bool GrabPressed => hand != null && hand.TriggerPressedThisFrame;

        public bool GrabHeld => hand != null && hand.TriggerHeld;

        public bool GrabReleased => hand != null && hand.TriggerReleasedThisFrame;

        public bool CameraLookActive => false;

        public float RotateDegrees
        {
            get
            {
                if (hand == null) return 0f;
                float degrees = 0f;
                if (hand.PrimaryPressedThisFrame) degrees += TurnStepDegrees;
                if (hand.SecondaryPressedThisFrame) degrees -= TurnStepDegrees;
                return degrees;
            }
        }
    }
}
