using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Builds basic 3D shapes (box, cylinder, sphere) in code. All component models
    /// (ESP32, LED, resistor, breadboard...) are composed from these shapes.
    /// Meshes are shared between all instances, so there is one copy of each in memory.
    /// Objects get no collider unless one is requested.
    /// </summary>
    public static class ProceduralShapes
    {
        private static Mesh cubeMesh;
        private static Mesh cylinderMesh;
        private static Mesh sphereMesh;

        /// <summary>Box with the given full size (meters), centered on localPosition.</summary>
        public static GameObject Box(string name, Transform parent, Vector3 localPosition,
            Vector3 size, Material material, bool collider = false)
        {
            var go = Create(name, parent, localPosition, GetMesh(PrimitiveType.Cube, ref cubeMesh), size, material);
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Cylinder along the local Y axis, centered on localPosition.</summary>
        public static GameObject Cylinder(string name, Transform parent, Vector3 localPosition,
            float radius, float height, Material material)
        {
            // The built-in cylinder mesh has radius 0.5 and height 2.
            var scale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            return Create(name, parent, localPosition, GetMesh(PrimitiveType.Cylinder, ref cylinderMesh), scale, material);
        }

        /// <summary>Sphere with the given radius, centered on localPosition.</summary>
        public static GameObject Sphere(string name, Transform parent, Vector3 localPosition,
            float radius, Material material)
        {
            var scale = Vector3.one * (radius * 2f);
            return Create(name, parent, localPosition, GetMesh(PrimitiveType.Sphere, ref sphereMesh), scale, material);
        }

        private static GameObject Create(string name, Transform parent, Vector3 localPosition,
            Mesh mesh, Vector3 localScale, Material material)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static Mesh GetMesh(PrimitiveType type, ref Mesh cached)
        {
            if (cached != null) return cached;

            var temp = GameObject.CreatePrimitive(type);
            temp.SetActive(false);
            cached = temp.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(temp);
            else Object.DestroyImmediate(temp);
            return cached;
        }
    }
}
