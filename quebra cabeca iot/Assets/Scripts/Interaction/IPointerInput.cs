using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Device-independent input for picking things up. Like <see cref="ILabInput"/>, it lets VR controllers
    /// replace the mouse later: a controller ray would provide the screen position and the trigger would be the grab button.
    /// </summary>
    public interface IPointerInput
    {
        /// <summary>Pointer position in screen pixels.</summary>
        Vector2 ScreenPosition { get; }

        /// <summary>True only on the frame the grab button went down.</summary>
        bool GrabPressed { get; }

        /// <summary>True while the grab button is held.</summary>
        bool GrabHeld { get; }

        /// <summary>True only on the frame the grab button went up.</summary>
        bool GrabReleased { get; }

        /// <summary>Rotation requested this frame, in degrees around the vertical axis.</summary>
        float RotateDegrees { get; }

        /// <summary>True while the camera is being turned. Picking is paused during that time.</summary>
        bool CameraLookActive { get; }
    }
}
