using UnityEngine;
using UnityEngine.InputSystem;

namespace IoTLab
{
    /// <summary>
    /// <see cref="ILabInput"/> for keyboard and mouse (the WebGL target).
    /// W/A/S/D or arrow keys move, Q/E go down/up, Shift sprints.
    /// Look rotation happens only while the right mouse button is held, so the cursor stays
    /// free for clicking components and UI buttons in later phases.
    /// </summary>
    public class KeyboardMouseInput : MonoBehaviour, ILabInput
    {
        [Tooltip("Degrees of rotation per pixel of mouse movement.")]
        [SerializeField] private float lookSensitivity = 0.12f;

        public Vector2 Move
        {
            get
            {
                var keyboard = Keyboard.current;
                if (keyboard == null) return Vector2.zero;

                float x = Axis(keyboard.dKey, keyboard.rightArrowKey) - Axis(keyboard.aKey, keyboard.leftArrowKey);
                float y = Axis(keyboard.wKey, keyboard.upArrowKey) - Axis(keyboard.sKey, keyboard.downArrowKey);
                var move = new Vector2(x, y);
                return move.sqrMagnitude > 1f ? move.normalized : move;
            }
        }

        public float Vertical
        {
            get
            {
                var keyboard = Keyboard.current;
                if (keyboard == null) return 0f;
                return (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);
            }
        }

        public Vector2 LookDeltaDegrees
        {
            get
            {
                var mouse = Mouse.current;
                if (mouse == null || !mouse.rightButton.isPressed) return Vector2.zero;

                Vector2 delta = mouse.delta.ReadValue();
                // Moving the mouse up (positive delta.y) must look up, which is a negative pitch.
                return new Vector2(delta.x, -delta.y) * lookSensitivity;
            }
        }

        public bool Sprint
        {
            get
            {
                var keyboard = Keyboard.current;
                return keyboard != null && keyboard.leftShiftKey.isPressed;
            }
        }

        private static float Axis(UnityEngine.InputSystem.Controls.KeyControl a, UnityEngine.InputSystem.Controls.KeyControl b)
        {
            return a.isPressed || b.isPressed ? 1f : 0f;
        }
    }
}
