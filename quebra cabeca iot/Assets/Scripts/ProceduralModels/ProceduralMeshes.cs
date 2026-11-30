using System;
using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Generates meshes that the Unity primitives cannot provide: a square plate with a round hole
    /// (used for the traffic light front) and a hollow tube (used for hoods).
    /// Vertices and triangles are created in code. Meshes are cached by their parameters.
    /// </summary>
    public static class ProceduralMeshes
    {
        private static readonly Dictionary<(float, float, float, int), Mesh> plateCache =
            new Dictionary<(float, float, float, int), Mesh>();
        private static readonly Dictionary<(float, float, float, int), Mesh> tubeCache =
            new Dictionary<(float, float, float, int), Mesh>();

        /// <summary>
        /// Square plate centered on the origin, lying in the XY plane, with a round hole in its center.
        /// The front face looks toward -Z. The four outer edges are left open (cover them with walls).
        /// </summary>
        /// <param name="segments">Points around the hole. Must be a multiple of 8.</param>
        public static Mesh PlateWithRoundHole(float size, float holeRadius, float thickness, int segments = 32)
        {
            if (segments < 8 || segments % 8 != 0)
                throw new ArgumentException("segments must be a multiple of 8.", nameof(segments));
            if (holeRadius <= 0f || holeRadius >= size * 0.5f)
                throw new ArgumentException("holeRadius must be positive and smaller than half of size.", nameof(holeRadius));

            var key = (size, holeRadius, thickness, segments);
            if (plateCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var b = new MeshBuilder();
            float half = size * 0.5f;
            float zFront = -thickness * 0.5f;
            float zBack = thickness * 0.5f;

            var circleFront = new int[segments];
            var squareFront = new int[segments];
            var circleBack = new int[segments];
            var squareBack = new int[segments];
            var wallFront = new int[segments];
            var wallBack = new int[segments];

            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                // Point where the ray at this angle meets the square. Because segments is a multiple of 8,
                // the square corners (45 degrees) always fall exactly on a ray.
                float toSquare = half / Mathf.Max(Mathf.Abs(cos), Mathf.Abs(sin));
                var circle = new Vector2(cos, sin) * holeRadius;
                var square = new Vector2(cos, sin) * toSquare;

                circleFront[i] = b.Add(new Vector3(circle.x, circle.y, zFront), Vector3.back);
                squareFront[i] = b.Add(new Vector3(square.x, square.y, zFront), Vector3.back);
                circleBack[i] = b.Add(new Vector3(circle.x, circle.y, zBack), Vector3.forward);
                squareBack[i] = b.Add(new Vector3(square.x, square.y, zBack), Vector3.forward);

                var inward = new Vector3(-cos, -sin, 0f);
                wallFront[i] = b.Add(new Vector3(circle.x, circle.y, zFront), inward);
                wallBack[i] = b.Add(new Vector3(circle.x, circle.y, zBack), inward);
            }

            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                b.Quad(circleFront[i], circleFront[j], squareFront[j], squareFront[i], Vector3.back);
                b.Quad(circleBack[i], circleBack[j], squareBack[j], squareBack[i], Vector3.forward);

                Vector3 inwardFacing = b.Normal(wallFront[i]) + b.Normal(wallFront[j]);
                b.Quad(wallFront[i], wallFront[j], wallBack[j], wallBack[i], inwardFacing);
            }

            var mesh = b.ToMesh("Proc_PlateWithHole");
            plateCache[key] = mesh;
            return mesh;
        }

        /// <summary>Hollow tube along the Y axis, centered on the origin, with open ends.</summary>
        public static Mesh Tube(float innerRadius, float outerRadius, float height, int segments = 24)
        {
            if (segments < 3) throw new ArgumentException("segments must be at least 3.", nameof(segments));
            if (innerRadius <= 0f || outerRadius <= innerRadius)
                throw new ArgumentException("Radii must satisfy 0 < inner < outer.");

            var key = (innerRadius, outerRadius, height, segments);
            if (tubeCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var b = new MeshBuilder();
            float top = height * 0.5f;
            float bottom = -height * 0.5f;

            var outerTop = new int[segments];
            var outerBottom = new int[segments];
            var innerTop = new int[segments];
            var innerBottom = new int[segments];
            var capOuterTop = new int[segments];
            var capInnerTop = new int[segments];
            var capOuterBottom = new int[segments];
            var capInnerBottom = new int[segments];

            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                outerTop[i] = b.Add(radial * outerRadius + Vector3.up * top, radial);
                outerBottom[i] = b.Add(radial * outerRadius + Vector3.up * bottom, radial);
                innerTop[i] = b.Add(radial * innerRadius + Vector3.up * top, -radial);
                innerBottom[i] = b.Add(radial * innerRadius + Vector3.up * bottom, -radial);

                capOuterTop[i] = b.Add(radial * outerRadius + Vector3.up * top, Vector3.up);
                capInnerTop[i] = b.Add(radial * innerRadius + Vector3.up * top, Vector3.up);
                capOuterBottom[i] = b.Add(radial * outerRadius + Vector3.up * bottom, Vector3.down);
                capInnerBottom[i] = b.Add(radial * innerRadius + Vector3.up * bottom, Vector3.down);
            }

            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                b.Quad(outerTop[i], outerTop[j], outerBottom[j], outerBottom[i], b.Normal(outerTop[i]) + b.Normal(outerTop[j]));
                b.Quad(innerTop[i], innerTop[j], innerBottom[j], innerBottom[i], b.Normal(innerTop[i]) + b.Normal(innerTop[j]));
                b.Quad(capOuterTop[i], capOuterTop[j], capInnerTop[j], capInnerTop[i], Vector3.up);
                b.Quad(capOuterBottom[i], capOuterBottom[j], capInnerBottom[j], capInnerBottom[i], Vector3.down);
            }

            var mesh = b.ToMesh("Proc_Tube");
            tubeCache[key] = mesh;
            return mesh;
        }

        /// <summary>Small helper that collects vertices and builds correctly wound quads.</summary>
        internal sealed class MeshBuilder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public int Add(Vector3 position, Vector3 normal)
            {
                vertices.Add(position);
                normals.Add(normal);
                return vertices.Count - 1;
            }

            public Vector3 Normal(int index) => normals[index];

            /// <summary>
            /// Adds the quad a-b-c-d as two triangles, choosing the winding so that the visible
            /// side faces the given direction.
            /// </summary>
            public void Quad(int a, int b, int c, int d, Vector3 facing)
            {
                Vector3 n = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                if (Vector3.Dot(n, facing) >= 0f)
                {
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    triangles.Add(a); triangles.Add(c); triangles.Add(d);
                }
                else
                {
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(a); triangles.Add(d); triangles.Add(c);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
