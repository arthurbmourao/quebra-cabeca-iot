using System;
using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>The four power rails of the breadboard. "Top" is the far side (+Z) when seen from the user at -Z.</summary>
    public enum BreadboardRail
    {
        TopPlus,
        TopMinus,
        BottomMinus,
        BottomPlus
    }

    /// <summary>Identifies one hole of the breadboard, either in the main area or on a power rail.</summary>
    public readonly struct BreadboardHole
    {
        public readonly bool IsRail;
        public readonly char Row;
        public readonly int Column;
        public readonly BreadboardRail Rail;
        public readonly int Index;
        /// <summary>Position of the hole in the local space of the breadboard (at the top face).</summary>
        public readonly Vector3 LocalPosition;

        private BreadboardHole(bool isRail, char row, int column, BreadboardRail rail, int index, Vector3 localPosition)
        {
            IsRail = isRail;
            Row = row;
            Column = column;
            Rail = rail;
            Index = index;
            LocalPosition = localPosition;
        }

        public static BreadboardHole Main(char row, int column, Vector3 localPosition) =>
            new BreadboardHole(false, row, column, default, 0, localPosition);

        public static BreadboardHole OnRail(BreadboardRail rail, int index, Vector3 localPosition) =>
            new BreadboardHole(true, default, 0, rail, index, localPosition);

        /// <summary>Unique name of this hole inside its breadboard, for example "a8" or "TopPlus-3".</summary>
        public string Key => IsRail ? $"{Rail}-{Index}" : $"{Row}{Column}";

        /// <summary>Name of the metal strip that joins this hole with its neighbors.</summary>
        public string StripId => IsRail ? BreadboardModel.GetRailStripId(Rail) : BreadboardModel.GetStripId(Row, Column);

        /// <summary>Short name in Portuguese for messages, for example "a8" or "trilho + superior, furo 4".</summary>
        public string Label
        {
            get
            {
                if (!IsRail) return $"{Row}{Column}";
                string side = Rail == BreadboardRail.TopPlus || Rail == BreadboardRail.TopMinus ? "superior" : "inferior";
                string sign = Rail == BreadboardRail.TopPlus || Rail == BreadboardRail.BottomPlus ? "+" : "-";
                return $"trilho {sign} {side}, furo {Index + 1}";
            }
        }
    }

    /// <summary>
    /// Procedural 3D model of a half-size breadboard (400 tie points): 30 columns x 10 rows (a to j)
    /// plus four power rails of 25 holes each. Real size 82.6 x 54.6 x 8.5 mm. Scaled by <see cref="LabScale"/>.
    /// All 400 holes are drawn by a single generated mesh. Their positions are exposed through
    /// <see cref="GetHolePosition"/> and <see cref="GetRailHolePosition"/> so later phases can place and validate terminals.
    /// The length runs along X, row 'a' is at the far side (+Z) and the origin is the center of the bottom face.
    /// </summary>
    public class BreadboardModel : MonoBehaviour
    {
        public const int Columns = 30;
        public const int RailHoles = 25;
        public const string RowNames = "abcdefghij";

        // Dimensions in real millimeters.
        private const float Length = 82.6f;
        private const float Width = 54.6f;
        private const float Height = 8.5f;
        private const float Pitch = 2.54f;
        private const float CenterGap = 7.62f;      // distance between row e and row f
        private const float HoleSize = 1.4f;
        private const float RailOuterZ = 23.5f;
        private const float RailInnerZ = 20.96f;
        private const float SurfaceOffset = 0.05f;  // detail sits slightly above the top face to avoid flicker

        private float TopY => LabScale.Mm(Height);

        /// <summary>True after <see cref="Build"/> has created the geometry.</summary>
        public bool IsBuilt { get; private set; }

        /// <summary>Total number of holes drawn (300 in the main area and 100 on the rails).</summary>
        public int HoleCount { get; private set; }

        /// <summary>Local Y of the top face, where terminals rest.</summary>
        public float TopSurfaceY => TopY;

        /// <summary>Position of a main-area hole in the local space of the breadboard (at the top face).</summary>
        /// <param name="row">Row letter from 'a' to 'j'.</param>
        /// <param name="column">Column number from 1 to 30.</param>
        public Vector3 GetHolePosition(char row, int column)
        {
            int rowIndex = RowNames.IndexOf(char.ToLowerInvariant(row));
            if (rowIndex < 0) throw new ArgumentOutOfRangeException(nameof(row), "Row must be a letter from a to j.");
            if (column < 1 || column > Columns) throw new ArgumentOutOfRangeException(nameof(column), "Column must be from 1 to 30.");

            return new Vector3(ColumnX(column), TopY, LabScale.Mm(RowZ(rowIndex)));
        }

        /// <summary>Position of a rail hole in the local space of the breadboard (at the top face).</summary>
        /// <param name="index">Hole number from 0 to 24 along the rail.</param>
        public Vector3 GetRailHolePosition(BreadboardRail rail, int index)
        {
            if (index < 0 || index >= RailHoles) throw new ArgumentOutOfRangeException(nameof(index), "Rail hole must be from 0 to 24.");
            return new Vector3(RailX(index), TopY, LabScale.Mm(RailZ(rail)));
        }

        /// <summary>Same as <see cref="GetHolePosition"/> but in world space.</summary>
        public Vector3 GetHoleWorldPosition(char row, int column) => transform.TransformPoint(GetHolePosition(row, column));

        /// <summary>Same as <see cref="GetRailHolePosition"/> but in world space.</summary>
        public Vector3 GetRailHoleWorldPosition(BreadboardRail rail, int index) =>
            transform.TransformPoint(GetRailHolePosition(rail, index));

        /// <summary>
        /// Name of the metal strip that connects this hole to others: the five holes of a column half
        /// (rows a to e, or rows f to j) share one strip. Holes with the same strip name are electrically joined.
        /// </summary>
        public static string GetStripId(char row, int column)
        {
            int rowIndex = RowNames.IndexOf(char.ToLowerInvariant(row));
            if (rowIndex < 0) throw new ArgumentOutOfRangeException(nameof(row), "Row must be a letter from a to j.");
            return $"col{column}-{(rowIndex < 5 ? "top" : "bottom")}";
        }

        /// <summary>Name of the strip of a power rail. All 25 holes of a rail are joined.</summary>
        public static string GetRailStripId(BreadboardRail rail) => $"rail-{rail}";

        /// <summary>
        /// Finds the hole closest to a world position. Only the horizontal distance counts, so a plug held above
        /// the board still finds the hole under it.
        /// </summary>
        /// <param name="maxDistance">Largest horizontal distance, in meters, that still counts as a hit.</param>
        public bool TryGetNearestHole(Vector3 worldPosition, float maxDistance, out BreadboardHole hole)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            var flat = new Vector2(local.x, local.z);
            float best = float.MaxValue;
            hole = default;

            int column = Mathf.Clamp(Mathf.RoundToInt(local.x / LabScale.Mm(Pitch) + 15.5f), 1, Columns);
            for (int r = 0; r < RowNames.Length; r++)
            {
                float distance = (flat - new Vector2(ColumnX(column), LabScale.Mm(RowZ(r)))).magnitude;
                if (distance < best)
                {
                    best = distance;
                    hole = BreadboardHole.Main(RowNames[r], column, GetHolePosition(RowNames[r], column));
                }
            }

            foreach (BreadboardRail rail in Enum.GetValues(typeof(BreadboardRail)))
            {
                float railZ = LabScale.Mm(RailZ(rail));
                for (int i = 0; i < RailHoles; i++)
                {
                    float distance = (flat - new Vector2(RailX(i), railZ)).magnitude;
                    if (distance < best)
                    {
                        best = distance;
                        hole = BreadboardHole.OnRail(rail, i, GetRailHolePosition(rail, i));
                    }
                }
            }

            if (best > maxDistance)
            {
                hole = default;
                return false;
            }
            return true;
        }

        private void Awake()
        {
            Build();
        }

        public void Build()
        {
            if (IsBuilt) return;
            IsBuilt = true;

            var body = MaterialFactory.Get(new Color(0.93f, 0.93f, 0.9f), 0f, 0.4f);
            var groove = MaterialFactory.Get(new Color(0.78f, 0.78f, 0.75f), 0f, 0.3f);
            var red = MaterialFactory.Get(new Color(0.85f, 0.1f, 0.1f), 0f, 0.4f);
            var blue = MaterialFactory.Get(new Color(0.1f, 0.25f, 0.85f), 0f, 0.4f);

            ProceduralShapes.Box("Body", transform, V(0, Height * 0.5f, 0), V(Length, Height, Width), body);

            // Center channel (between rows e and f) and the colored lines along the rails.
            float detailY = Height + SurfaceOffset;
            ProceduralShapes.Box("CenterChannel", transform, V(0, detailY, 0), V(Length - 4f, 0.1f, CenterGap - 3f), groove);

            float railLength = RailX(RailHoles - 1) - RailX(0);
            float railLengthMm = railLength / (0.001f * LabScale.Factor) + 3f;
            foreach (BreadboardRail rail in Enum.GetValues(typeof(BreadboardRail)))
            {
                bool plus = rail == BreadboardRail.TopPlus || rail == BreadboardRail.BottomPlus;
                bool top = rail == BreadboardRail.TopPlus || rail == BreadboardRail.TopMinus;
                // Red line on the outer side of the "+" row, blue line on the inner side of the "-" row.
                float outward = top ? 1f : -1f;
                float lineZ = RailZ(rail) + (plus ? outward : -outward) * 2.3f;
                ProceduralShapes.Box($"Line_{rail}", transform, V(0, detailY, lineZ), V(railLengthMm, 0.1f, 0.5f), plus ? red : blue);
            }

            BuildHoles();
            BuildLabels();
        }

        private void BuildHoles()
        {
            var positions = new List<Vector3>(400);
            for (int r = 0; r < RowNames.Length; r++)
                for (int c = 1; c <= Columns; c++)
                    positions.Add(GetHolePosition(RowNames[r], c));
            foreach (BreadboardRail rail in Enum.GetValues(typeof(BreadboardRail)))
                for (int i = 0; i < RailHoles; i++)
                    positions.Add(GetRailHolePosition(rail, i));

            HoleCount = positions.Count;

            // One quad per hole, all in one mesh and one draw call.
            float half = LabScale.Mm(HoleSize) * 0.5f;
            float y = TopY + LabScale.Mm(SurfaceOffset * 2f);
            var vertices = new List<Vector3>(positions.Count * 4);
            var normals = new List<Vector3>(positions.Count * 4);
            var triangles = new List<int>(positions.Count * 6);
            foreach (Vector3 p in positions)
            {
                int start = vertices.Count;
                vertices.Add(new Vector3(p.x - half, y, p.z - half));
                vertices.Add(new Vector3(p.x - half, y, p.z + half));
                vertices.Add(new Vector3(p.x + half, y, p.z + half));
                vertices.Add(new Vector3(p.x + half, y, p.z - half));
                for (int k = 0; k < 4; k++) normals.Add(Vector3.up);
                // Clockwise seen from above (+Y), so the quad faces up.
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            var mesh = new Mesh { name = "Proc_BreadboardHoles" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("Holes");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFactory.Get(new Color(0.07f, 0.07f, 0.08f), 0f, 0.2f);
        }

        private void BuildLabels()
        {
            var textColor = new Color(0.15f, 0.15f, 0.18f);
            float labelY = Height + 0.15f;
            float size = LabScale.Mm(1.9f);

            // Row letters at the left end.
            for (int r = 0; r < RowNames.Length; r++)
            {
                ProceduralLabel.Create($"Row_{RowNames[r]}", transform,
                    new Vector3(LabScale.Mm(-39.3f), LabScale.Mm(labelY), LabScale.Mm(RowZ(r))),
                    RowNames[r].ToString(), size, textColor);
            }

            // Column numbers every five columns, between row a and the top rails.
            foreach (int column in new[] { 1, 5, 10, 15, 20, 25, 30 })
            {
                ProceduralLabel.Create($"Column_{column}", transform,
                    new Vector3(ColumnX(column), LabScale.Mm(labelY), LabScale.Mm(16.7f)),
                    column.ToString(), size, textColor);
            }

            // Polarity signs at the left end of each rail.
            foreach (BreadboardRail rail in Enum.GetValues(typeof(BreadboardRail)))
            {
                bool plus = rail == BreadboardRail.TopPlus || rail == BreadboardRail.BottomPlus;
                ProceduralLabel.Create($"Rail_{rail}", transform,
                    new Vector3(LabScale.Mm(-38.6f), LabScale.Mm(labelY), LabScale.Mm(RailZ(rail))),
                    plus ? "+" : "-", size * 1.3f, plus ? new Color(0.8f, 0.1f, 0.1f) : new Color(0.1f, 0.25f, 0.85f));
            }
        }

        // Column 1 is at the left (-X). Positions are in lab meters.
        private static float ColumnX(int column) => LabScale.Mm((column - 15.5f) * Pitch);

        // Rail holes come in 5 groups of 5 with one empty pitch between groups.
        private static float RailX(int index)
        {
            int group = index / 5;
            float steps = index + group;                       // extra empty pitch after each group
            float totalSteps = (RailHoles - 1) + (RailHoles / 5 - 1);
            return LabScale.Mm((steps - totalSteps * 0.5f) * Pitch);
        }

        // Row 'a' (index 0) is at +Z, row 'j' (index 9) at -Z. Result in millimeters.
        private static float RowZ(int rowIndex)
        {
            float distanceFromCenter = CenterGap * 0.5f + (rowIndex < 5 ? 4 - rowIndex : rowIndex - 5) * Pitch;
            return rowIndex < 5 ? distanceFromCenter : -distanceFromCenter;
        }

        // Result in millimeters.
        private static float RailZ(BreadboardRail rail)
        {
            switch (rail)
            {
                case BreadboardRail.TopPlus: return RailOuterZ;
                case BreadboardRail.TopMinus: return RailInnerZ;
                case BreadboardRail.BottomMinus: return -RailInnerZ;
                default: return -RailOuterZ;
            }
        }

        private static Vector3 V(float x, float y, float z) => LabScale.Mm(x, y, z);
    }
}
