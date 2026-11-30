using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Single place that defines how big the components are in the lab.
    /// Models are described in real-world millimeters and multiplied by <see cref="Factor"/>,
    /// so every component keeps its real proportions and is easy to grab with the mouse.
    /// </summary>
    public static class LabScale
    {
        /// <summary>Uniform enlargement applied to every component (1 = real size).</summary>
        public const float Factor = 3f;

        /// <summary>Converts real-world millimeters to lab meters.</summary>
        public static float Mm(float millimeters)
        {
            return millimeters * 0.001f * Factor;
        }

        /// <summary>Converts a real-world millimeter vector to lab meters.</summary>
        public static Vector3 Mm(float x, float y, float z)
        {
            return new Vector3(Mm(x), Mm(y), Mm(z));
        }
    }
}
