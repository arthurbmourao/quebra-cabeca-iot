using UnityEngine;

namespace IoTLab
{
    /// <summary>Small geometry helpers for the pointer ray.</summary>
    public static class RayMath
    {
        /// <summary>Point where the ray crosses the horizontal plane at the given height. False when it never does.</summary>
        public static bool RayPlane(Ray ray, float planeY, out Vector3 point)
        {
            point = default;
            float dy = ray.direction.y;
            if (Mathf.Abs(dy) < 1e-6f) return false;

            float t = (planeY - ray.origin.y) / dy;
            if (t < 0f) return false;

            point = ray.origin + ray.direction * t;
            return true;
        }

        /// <summary>Shortest distance from a point to the ray (to the origin when the point is behind it).</summary>
        public static float DistanceToPoint(Ray ray, Vector3 point)
        {
            Vector3 toPoint = point - ray.origin;
            float along = Vector3.Dot(toPoint, ray.direction);
            if (along < 0f) return toPoint.magnitude;
            return Vector3.Cross(ray.direction, toPoint).magnitude;
        }
    }
}
