using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Builds the virtual lab in code: room (floor and walls) and the workbench. The furniture and the decoration of
    /// the room come from <see cref="LabDecor"/>.
    /// Only geometry lives here. Lighting is handled by <see cref="LabLighting"/>
    /// and movement limits are consumed by <see cref="LabCameraController"/>.
    /// Dimensions are in meters. The floor top is at y = 0 and the bench is centered at x = 0, z = 0.
    /// </summary>
    public class LabEnvironment : MonoBehaviour
    {
        [Header("Room")]
        [SerializeField] private float roomWidth = 7f;   // X
        [SerializeField] private float roomDepth = 6f;   // Z
        [SerializeField] private float roomHeight = 3f;  // Y
        [SerializeField] private float wallThickness = 0.1f;

        [Header("Bench")]
        [SerializeField] private float benchWidth = 2.4f;   // X
        [SerializeField] private float benchDepth = 1.0f;   // Z
        [SerializeField] private float benchHeight = 0.9f;  // Y of the work surface

        private const float TopThickness = 0.05f;
        private const float MatThickness = 0.004f;
        private const float LegSize = 0.07f;

        private readonly List<Bounds> blockedVolumes = new List<Bounds>();
        private Transform root;

        /// <summary>True after the room and bench were created.</summary>
        public bool IsBuilt { get; private set; }

        /// <summary>Empty transform at the center of the work surface. Later phases place components relative to it.</summary>
        public Transform BenchSurface { get; private set; }

        /// <summary>Y coordinate of the top of the work surface.</summary>
        public float BenchSurfaceY => benchHeight;

        /// <summary>Inner volume of the room. The camera must stay inside it.</summary>
        public Bounds RoomBounds => new Bounds(
            new Vector3(0f, roomHeight * 0.5f, 0f),
            new Vector3(roomWidth, roomHeight, roomDepth));

        /// <summary>Area of the work surface (zero height). Components being carried stay inside it.</summary>
        public Bounds BenchTopBounds => new Bounds(
            new Vector3(0f, benchHeight, 0f),
            new Vector3(benchWidth, 0f, benchDepth));

        /// <summary>Solid volumes the camera cannot enter (the bench body, up to slightly above its surface).</summary>
        public IReadOnlyList<Bounds> BlockedVolumes => blockedVolumes;

        /// <summary>Suggested starting position for the camera: in front of the bench, at eye height.</summary>
        public Vector3 CameraStartPosition => new Vector3(0f, 1.55f, -(benchDepth * 0.5f + 1.1f));

        /// <summary>Point the camera should look at when it starts.</summary>
        public Vector3 CameraStartTarget => new Vector3(0f, benchHeight, 0f);

        private void Awake()
        {
            if (!IsBuilt) Build();
        }

        /// <summary>Creates the geometry. Safe to call once; later calls are ignored.</summary>
        public void Build()
        {
            if (IsBuilt) return;

            root = new GameObject("LabGeometry").transform;
            root.SetParent(transform, false);

            BuildRoom();
            BuildBench();
            LabDecor.Build(root, RoomBounds, blockedVolumes);
            ComputerScreen = FindByName(root, "MonitorScreen");
            IsBuilt = true;
        }

        /// <summary>
        /// The screen of the computer on the second desk. The ESP32 program panel floats in front of it. Its forward direction
        /// points into the room.
        /// </summary>
        public Transform ComputerScreen { get; private set; }

        private static Transform FindByName(Transform parent, string objectName)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
                if (child.name == objectName) return child;
            return null;
        }

        private void BuildRoom()
        {
            var floorMat = MaterialFactory.Get(new Color(0.32f, 0.33f, 0.35f), 0f, 0.35f);
            var wallMat = MaterialFactory.Get(new Color(0.82f, 0.85f, 0.88f), 0f, 0.1f);
            var trimMat = MaterialFactory.Get(new Color(0.25f, 0.28f, 0.32f), 0f, 0.2f);

            var room = new GameObject("Room").transform;
            room.SetParent(root, false);

            float t = wallThickness;

            // Floor: its top face is at y = 0.
            ProceduralShapes.Box("Floor", room, new Vector3(0f, -t * 0.5f, 0f),
                new Vector3(roomWidth + 2f * t, t, roomDepth + 2f * t), floorMat, collider: true);

            // Walls: inner faces sit on the room boundary.
            float halfW = roomWidth * 0.5f;
            float halfD = roomDepth * 0.5f;
            float midY = roomHeight * 0.5f;
            ProceduralShapes.Box("Wall_Back", room, new Vector3(0f, midY, halfD + t * 0.5f),
                new Vector3(roomWidth + 2f * t, roomHeight, t), wallMat, collider: true);
            ProceduralShapes.Box("Wall_Front", room, new Vector3(0f, midY, -halfD - t * 0.5f),
                new Vector3(roomWidth + 2f * t, roomHeight, t), wallMat, collider: true);
            ProceduralShapes.Box("Wall_Left", room, new Vector3(-halfW - t * 0.5f, midY, 0f),
                new Vector3(t, roomHeight, roomDepth), wallMat, collider: true);
            ProceduralShapes.Box("Wall_Right", room, new Vector3(halfW + t * 0.5f, midY, 0f),
                new Vector3(t, roomHeight, roomDepth), wallMat, collider: true);

            // Baseboards give the room a visual scale reference.
            const float baseH = 0.12f;
            const float baseD = 0.02f;
            ProceduralShapes.Box("Baseboard_Back", room, new Vector3(0f, baseH * 0.5f, halfD - baseD * 0.5f),
                new Vector3(roomWidth, baseH, baseD), trimMat);
            ProceduralShapes.Box("Baseboard_Front", room, new Vector3(0f, baseH * 0.5f, -halfD + baseD * 0.5f),
                new Vector3(roomWidth, baseH, baseD), trimMat);
            ProceduralShapes.Box("Baseboard_Left", room, new Vector3(-halfW + baseD * 0.5f, baseH * 0.5f, 0f),
                new Vector3(baseD, baseH, roomDepth), trimMat);
            ProceduralShapes.Box("Baseboard_Right", room, new Vector3(halfW - baseD * 0.5f, baseH * 0.5f, 0f),
                new Vector3(baseD, baseH, roomDepth), trimMat);
        }

        private void BuildBench()
        {
            var woodMat = MaterialFactory.Get(new Color(0.55f, 0.38f, 0.22f), 0f, 0.3f);
            var frameMat = MaterialFactory.Get(new Color(0.18f, 0.2f, 0.23f), 0.4f, 0.4f);
            var matMat = MaterialFactory.Get(new Color(0.12f, 0.14f, 0.16f), 0f, 0.15f);

            var bench = new GameObject("Bench").transform;
            bench.SetParent(root, false);

            float woodTopY = benchHeight - MatThickness;

            // Wooden top, slightly below the mat so the mat defines the work surface height.
            ProceduralShapes.Box("BenchTop", bench,
                new Vector3(0f, woodTopY - TopThickness * 0.5f, 0f),
                new Vector3(benchWidth, TopThickness, benchDepth), woodMat, collider: true);

            // Dark anti-static work mat. Its top face is exactly at benchHeight.
            ProceduralShapes.Box("WorkMat", bench,
                new Vector3(0f, benchHeight - MatThickness * 0.5f, 0f),
                new Vector3(benchWidth - 0.2f, MatThickness, benchDepth - 0.2f), matMat, collider: true);

            // Legs.
            float legHeight = woodTopY - TopThickness;
            float lx = benchWidth * 0.5f - LegSize * 0.5f - 0.04f;
            float lz = benchDepth * 0.5f - LegSize * 0.5f - 0.04f;
            int index = 0;
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    ProceduralShapes.Box($"Leg_{index++}", bench,
                        new Vector3(sx * lx, legHeight * 0.5f, sz * lz),
                        new Vector3(LegSize, legHeight, LegSize), frameMat);
                }
            }

            // Lower shelf, which also makes the bench read as a solid piece of furniture.
            ProceduralShapes.Box("LowerShelf", bench,
                new Vector3(0f, 0.2f, 0f),
                new Vector3(benchWidth - 0.2f, 0.03f, benchDepth - 0.2f), woodMat);

            // Anchor for later phases (components, snap points).
            var anchor = new GameObject("BenchSurface").transform;
            anchor.SetParent(bench, false);
            anchor.localPosition = new Vector3(0f, benchHeight, 0f);
            BenchSurface = anchor;

            // The camera cannot go through the bench body or just above its surface.
            const float clearanceAboveSurface = 0.1f;
            float blockedHeight = benchHeight + clearanceAboveSurface;
            blockedVolumes.Add(new Bounds(
                new Vector3(0f, blockedHeight * 0.5f, 0f),
                new Vector3(benchWidth, blockedHeight, benchDepth)));
        }
    }
}
