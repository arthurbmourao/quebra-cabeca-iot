using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IoTLab
{
    /// <summary>
    /// One Meta Quest controller, read through the Input System. The poses are in tracking space: relative to the
    /// <see cref="VrRig"/>, not to the world.
    /// The bindings use the layout of the OpenXR "Oculus Touch Controller" profile, which the Quest 3 controllers use too:
    /// the pointer (aim) pose, the grip pose, the trigger, the thumbstick and the face buttons (A/B on the right, X/Y on the left).
    /// </summary>
    public sealed class XrHand : IDisposable
    {
        private readonly InputAction aimPosition;
        private readonly InputAction aimRotation;
        private readonly InputAction gripPosition;
        private readonly InputAction gripRotation;
        private readonly InputAction isTracked;
        private readonly InputAction trigger;
        private readonly InputAction grip;
        private readonly InputAction stick;
        private readonly InputAction primary;
        private readonly InputAction secondary;

        public bool IsRight { get; }

        public XrHand(bool right)
        {
            IsRight = right;
            string hand = right ? "{RightHand}" : "{LeftHand}";
            aimPosition = Action("AimPosition", InputActionType.Value, $"<XRController>{hand}/pointerPosition");
            aimRotation = Action("AimRotation", InputActionType.Value, $"<XRController>{hand}/pointerRotation");
            gripPosition = Action("GripPosition", InputActionType.Value, $"<XRController>{hand}/devicePosition");
            gripRotation = Action("GripRotation", InputActionType.Value, $"<XRController>{hand}/deviceRotation");
            isTracked = Action("IsTracked", InputActionType.Button, $"<XRController>{hand}/isTracked");
            trigger = Action("Trigger", InputActionType.Button, $"<XRController>{hand}/{{TriggerButton}}");
            // The button under the middle finger, on the side of the handle.
            grip = Action("Grip", InputActionType.Button, $"<XRController>{hand}/{{GripButton}}");
            stick = Action("Stick", InputActionType.Value, $"<XRController>{hand}/{{Primary2DAxis}}");
            // A on the right controller, X on the left one.
            primary = Action("Primary", InputActionType.Button, $"<XRController>{hand}/{{PrimaryButton}}");
            // B on the right controller, Y on the left one.
            secondary = Action("Secondary", InputActionType.Button, $"<XRController>{hand}/{{SecondaryButton}}");
        }

        private static InputAction Action(string name, InputActionType type, string binding)
        {
            var action = new InputAction(name, type, binding);
            action.Enable();
            return action;
        }

        /// <summary>True while the headset sees this controller.</summary>
        public bool IsTracked => isTracked.IsPressed();

        /// <summary>
        /// The pose the user points with. It uses the aim pose of the runtime when the controller offers one. When it does not,
        /// it falls back to the grip pose tilted down, which is how a Touch controller is naturally held to point.
        /// </summary>
        public bool TryGetAimPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!IsTracked) return false;

            if (aimPosition.controls.Count > 0 && aimRotation.controls.Count > 0)
            {
                Quaternion aim = aimRotation.ReadValue<Quaternion>();
                if (!IsEmpty(aim))
                {
                    position = aimPosition.ReadValue<Vector3>();
                    rotation = aim;
                    return true;
                }
            }

            if (!TryGetGripPose(out position, out Quaternion grip)) return false;
            rotation = grip * Quaternion.Euler(GripToAimPitchDegrees, 0f, 0f);
            return true;
        }

        /// <summary>The pose of the controller body, used to draw it.</summary>
        public bool TryGetGripPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!IsTracked || gripRotation.controls.Count == 0) return false;
            Quaternion grip = gripRotation.ReadValue<Quaternion>();
            if (IsEmpty(grip)) return false;
            position = gripPosition.ReadValue<Vector3>();
            rotation = grip;
            return true;
        }

        /// <summary>Only used when the runtime gives no aim pose. Tune it on the device if the ray feels off.</summary>
        public const float GripToAimPitchDegrees = 35f;

        public bool TriggerPressedThisFrame => trigger.WasPressedThisFrame();

        public bool TriggerHeld => trigger.IsPressed();

        public bool TriggerReleasedThisFrame => trigger.WasReleasedThisFrame();

        /// <summary>The side button of the handle, pressed with the middle finger.</summary>
        public bool GripHeld => grip.IsPressed();

        /// <summary>The thumbstick, each axis from -1 to 1.</summary>
        public Vector2 Stick => stick.ReadValue<Vector2>();

        /// <summary>A (right) or X (left).</summary>
        public bool PrimaryPressedThisFrame => primary.WasPressedThisFrame();

        /// <summary>B (right) or Y (left).</summary>
        public bool SecondaryPressedThisFrame => secondary.WasPressedThisFrame();

        private static bool IsEmpty(Quaternion q) => q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f;

        public void Dispose()
        {
            aimPosition.Dispose();
            aimRotation.Dispose();
            gripPosition.Dispose();
            gripRotation.Dispose();
            isTracked.Dispose();
            trigger.Dispose();
            grip.Dispose();
            stick.Dispose();
            primary.Dispose();
            secondary.Dispose();
        }
    }
}
