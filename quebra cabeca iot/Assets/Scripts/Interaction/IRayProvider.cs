using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// An <see cref="IPointerInput"/> that already knows the pointing ray in the world, such as a VR controller.
    /// The mouse does not implement it: the camera makes its ray from the cursor position instead.
    /// </summary>
    public interface IRayProvider
    {
        /// <summary>The ray the user is pointing with. False when there is none now (for example the controller lost tracking).</summary>
        bool TryGetRay(out Ray ray);
    }
}
