using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace IoTLab.Tests
{
    /// <summary>Checks of the room furniture and decoration made by <see cref="LabDecor"/>.</summary>
    public class LabDecorTests
    {
        /// <summary>Keeps walking in one direction, sprinting.</summary>
        private sealed class WalkInput : ILabInput
        {
            public Vector2 Move { get; set; }
            public float Vertical => 0f;
            public Vector2 LookDeltaDegrees => Vector2.zero;
            public bool Sprint => true;
        }

        private GameObject labObject;
        private LabEnvironment lab;
        private Transform decor;

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            lab = labObject.AddComponent<LabEnvironment>();
            lab.Build();
            decor = labObject.GetComponentsInChildren<Transform>().First(t => t.name == LabDecor.RootName);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(labObject);
        }

        [Test]
        public void TheRoomIsFurnished()
        {
            Assert.IsNotNull(decor);
            int renderers = decor.GetComponentsInChildren<MeshRenderer>().Length;
            Assert.Greater(renderers, 150, "furniture, shelves, windows and small objects");
            Assert.Less(renderers, 700, "WebGL budget: every renderer is a draw call");

            foreach (string name in new[] { "Ceiling", "Rug", "Whiteboard", "DoorPanel", "WindowPane", "Locker", "Counter", "DeskTop", "RackShelf", "Extinguisher" })
                Assert.IsTrue(decor.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith(name)), "missing " + name);
        }

        [Test]
        public void TheRoomHasACeilingThatClosesTheSky()
        {
            Transform ceiling = decor.GetComponentsInChildren<Transform>().First(t => t.name == "Ceiling");
            Bounds room = lab.RoomBounds;
            Bounds bounds = ceiling.GetComponent<Renderer>().bounds;

            Assert.AreEqual(room.max.y, bounds.min.y, 1e-3f, "it sits right on top of the walls");
            Assert.GreaterOrEqual(bounds.size.x, room.size.x);
            Assert.GreaterOrEqual(bounds.size.z, room.size.z);
        }

        [Test]
        public void TheCeilingCastsNoShadow_SoTheSunStillReachesTheBench()
        {
            Transform ceiling = decor.GetComponentsInChildren<Transform>().First(t => t.name == "Ceiling");
            Assert.AreEqual(ShadowCastingMode.Off, ceiling.GetComponent<Renderer>().shadowCastingMode);

            // Panels, joints and wall pieces cast none either.
            foreach (string name in new[] { "LightFrame", "LightPanel", "TileJoint", "Whiteboard", "WindowFrame", "Rug" })
            {
                foreach (Renderer r in decor.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith(name)))
                    Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, r.name);
            }
        }

        [Test]
        public void TheBinAndThePlant_DoNotStandInsideEachOther()
        {
            Bounds Floor(Renderer r) { Bounds b = r.bounds; b.center = new Vector3(b.center.x, 0f, b.center.z); b.size = new Vector3(b.size.x, 0f, b.size.z); return b; }
            Renderer bin = decor.GetComponentsInChildren<Renderer>().First(r => r.name == "Bin");
            Renderer pot = decor.GetComponentsInChildren<Renderer>().First(r => r.name == "PlantPot");

            Assert.IsFalse(Floor(bin).Intersects(Floor(pot)), "the two do not share the same piece of floor");
        }

        [Test]
        public void TheMonitorIsExactlyAsBigAsTheProgramPanel_SoThePanelIsItsScreen()
        {
            Transform screen = lab.ComputerScreen;
            Assert.IsNotNull(screen);
            Assert.AreEqual(LabDecor.ProgramScreenWidth, screen.lossyScale.x, 1e-3f);
            Assert.AreEqual(LabDecor.ProgramScreenHeight, screen.lossyScale.y, 1e-3f);

            var computer = EspComputerPanel.Create(new LabContext(), null);
            try
            {
                computer.PlaceOn(screen);
                Renderer glass = screen.GetComponent<Renderer>();
                Vector3 local = screen.InverseTransformPoint(computer.transform.position);
                Assert.AreEqual(0f, local.x, 1e-3f, "centered on the screen");
                Assert.AreEqual(0f, local.y, 1e-3f, "centered on the screen");
                Assert.AreEqual(0.5f + 0.006f / screen.lossyScale.z, local.z, 1e-2f, "right on the glass, a hair in front of it");
                Assert.AreEqual(1f, Vector3.Dot(-computer.transform.forward, screen.forward), 1e-4f, "reads from the room side");
                Assert.AreEqual(screen.lossyScale.x, 1.2f * computer.transform.localScale.x, 1e-3f, "same width as the screen");
                Assert.IsNotNull(glass);
            }
            finally
            {
                Object.DestroyImmediate(computer.gameObject);
            }
        }

        [Test]
        public void DecorationHasNoColliders_SoItNeverBlocksPickingUpComponents()
        {
            Assert.IsEmpty(decor.GetComponentsInChildren<Collider>());
        }

        [Test]
        public void EveryDecorRendererHasAMaterial_AndOnlyTextsBuildTheirOwnMesh()
        {
            foreach (MeshRenderer r in decor.GetComponentsInChildren<MeshRenderer>())
            {
                Assert.IsNotNull(r.sharedMaterial, r.name);
                if (r.GetComponent<TextMesh>() != null) continue;
                Assert.IsNotNull(r.GetComponent<MeshFilter>().sharedMesh, r.name);
            }
        }

        [Test]
        public void EverythingIsInsideTheRoom()
        {
            Bounds room = lab.RoomBounds;
            room.Expand(0.02f); // paint-thin pieces sit on the wall surface

            foreach (MeshRenderer r in decor.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name == "Ceiling") continue;
                Bounds b = r.bounds;
                Assert.IsTrue(room.Contains(b.min) && room.Contains(b.max), $"{r.name} sticks out of the room: {b}");
            }
        }

        [Test]
        public void TheFurnitureBlocksTheCamera_ButNotTheStartNorTheBench()
        {
            Assert.Greater(lab.BlockedVolumes.Count, 8, "bench, locker, counter, desk, chair, rack, plant, bin, boxes");

            Vector3 start = lab.CameraStartPosition;
            foreach (Bounds volume in lab.BlockedVolumes)
                Assert.IsFalse(volume.Contains(start), $"the camera starts inside {volume}");

            // The user must still be able to stand in front of the bench to work: a 1 m wide strip in front of it is free.
            Bounds bench = lab.BlockedVolumes[0];
            for (float x = bench.min.x; x <= bench.max.x; x += 0.25f)
            {
                var spot = new Vector3(x, 1.5f, bench.min.z - 0.5f);
                foreach (Bounds volume in lab.BlockedVolumes.Skip(1))
                {
                    Bounds expanded = volume;
                    expanded.Expand(new Vector3(0.5f, 0f, 0.5f));
                    Assert.IsFalse(expanded.Contains(spot), $"furniture {volume} is in front of the bench at x={x}");
                }
            }
        }

        [Test]
        public void TheFurnitureStaysClearOfTheBenchAndTheWorkArea()
        {
            Bounds bench = lab.BlockedVolumes[0];
            foreach (Bounds volume in lab.BlockedVolumes.Skip(1))
                Assert.IsFalse(volume.Intersects(bench), $"{volume} overlaps the bench");
        }

        [Test]
        public void TheBlockedVolumesAreInsideTheRoom()
        {
            Bounds room = lab.RoomBounds;
            room.Expand(0.02f);
            foreach (Bounds volume in lab.BlockedVolumes.Skip(1))
                Assert.IsTrue(room.Contains(volume.min) && room.Contains(volume.max), $"{volume} sticks out of the room");
        }

        [Test]
        public void TheCameraCannotWalkThroughTheDeskOrTheRackOrTheCounter()
        {
            var cameraObject = new GameObject("Camera");
            try
            {
                var controller = cameraObject.AddComponent<LabCameraController>();
                typeof(LabCameraController).GetField("environment", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .SetValue(controller, lab);
                controller.ResetView();

                // Walk for a long time in every direction: it must never end up inside a volume.
                foreach (Vector2 direction in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right, new Vector2(1f, 1f), new Vector2(-1f, 1f) })
                {
                    cameraObject.transform.position = lab.CameraStartPosition;
                    var input = new WalkInput { Move = direction };
                    for (int i = 0; i < 400; i++)
                    {
                        controller.Tick(input, 0.05f);
                        Vector3 p = cameraObject.transform.position;
                        foreach (Bounds volume in lab.BlockedVolumes)
                            Assert.IsFalse(volume.Contains(p), $"inside {volume} at {p}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
