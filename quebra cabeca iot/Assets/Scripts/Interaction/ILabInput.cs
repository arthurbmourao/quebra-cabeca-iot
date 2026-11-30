using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Device-independent navigation input. Gameplay code reads this interface and never reads
    /// the keyboard or mouse directly. To support VR controllers later, add another implementation
    /// (for example one fed by XR thumbsticks and head rotation) and swap it on the camera object.
    /// </summary>
    public interface ILabInput
    {
        /// <summary>Horizontal movement, each axis from -1 to 1. X = strafe right, Y = forward.</summary>
        Vector2 Move { get; }

        /// <summary>Vertical movement from -1 (down) to 1 (up).</summary>
        float Vertical { get; }

        /// <summary>Rotation change this frame in degrees. X = yaw (right is positive), Y = pitch (down is positive).</summary>
        Vector2 LookDeltaDegrees { get; }

        /// <summary>True while the user asks for faster movement.</summary>
        bool Sprint { get; }
    }
}
