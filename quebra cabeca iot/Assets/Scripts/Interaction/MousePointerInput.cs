using UnityEngine;
using UnityEngine.InputSystem;

namespace IoTLab
{
    /// <summary>
    /// <see cref="IPointerInput"/> for the mouse and keyboard. The left button grabs, the mouse wheel turns the carried
    /// object by 15 degrees per notch, and the R key turns it by 45 degrees (Shift reverses the direction).
    /// The right button turns the camera, so picking pauses while it is held.
    /// </summary>
    public class MousePointerInput : MonoBehaviour, IPointerInput
    {
        [SerializeField] private float wheelStepDegrees = 15f;
        [SerializeField] private float keyStepDegrees = 45f;

        public Vector2 ScreenPosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        public bool GrabPressed => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        public bool GrabHeld => Mouse.current != null && Mouse.current.leftButton.isPressed;

        public bool GrabReleased => Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;

        public bool CameraLookActive => Mouse.current != null && Mouse.current.rightButton.isPressed;

        public float RotateDegrees
        {
            get
            {
                float degrees = 0f;

                // The wheel value depends on the browser (1 or 120 per notch), so only its sign is used.
                if (Mouse.current != null)
                {
                    float scroll = Mouse.current.scroll.ReadValue().y;
                    if (scroll > 0f) degrees += wheelStepDegrees;
                    else if (scroll < 0f) degrees -= wheelStepDegrees;
                }

                var keyboard = Keyboard.current;
                if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                    degrees += keyboard.leftShiftKey.isPressed ? -keyStepDegrees : keyStepDegrees;

                return degrees;
            }
        }
    }
}
