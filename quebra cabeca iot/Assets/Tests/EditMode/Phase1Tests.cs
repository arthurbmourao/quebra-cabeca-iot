using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>Phase 1 checks: environment geometry, lighting and camera movement rules.</summary>
    public class Phase1Tests
    {
        private class FakeInput : ILabInput
        {
            public Vector2 Move { get; set; }
            public float Vertical { get; set; }
            public Vector2 LookDeltaDegrees { get; set; }
            public bool Sprint { get; set; }
        }

        private GameObject labObject;
        private GameObject cameraObject;
        private LabEnvironment environment;
        private LabCameraController controller;

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            environment = labObject.AddComponent<LabEnvironment>();
            environment.Build();

            cameraObject = new GameObject("Cam");
            controller = cameraObject.AddComponent<LabCameraController>();
            controller.ResetView();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(labObject);
        }

        // ---------- Environment ----------

        [Test]
        public void Environment_BuildsRoomAndBench()
        {
            Assert.IsTrue(environment.IsBuilt);
            foreach (var name in new[] { "Floor", "Wall_Back", "Wall_Front", "Wall_Left", "Wall_Right",
                                         "BenchTop", "WorkMat", "Leg_0", "Leg_1", "Leg_2", "Leg_3", "LowerShelf" })
            {
                Assert.IsNotNull(FindDeep(labObject.transform, name), $"missing {name}");
            }
        }

        [Test]
        public void Environment_BenchSurfaceIsAtWorkHeightAndCentered()
        {
            Assert.IsNotNull(environment.BenchSurface);
            Assert.AreEqual(0.9f, environment.BenchSurface.position.y, 1e-4f);
            Assert.AreEqual(0f, environment.BenchSurface.position.x, 1e-4f);
            Assert.AreEqual(0f, environment.BenchSurface.position.z, 1e-4f);
            Assert.AreEqual(environment.BenchSurfaceY, environment.BenchSurface.position.y, 1e-4f);
        }

        [Test]
        public void Environment_WorkMatTopIsExactlyAtSurfaceHeight()
        {
            var mat = FindDeep(labObject.transform, "WorkMat");
            float top = mat.position.y + mat.localScale.y * 0.5f;
            Assert.AreEqual(environment.BenchSurfaceY, top, 1e-4f);
        }

        [Test]
        public void Environment_SurfacesHaveColliders_DecorHasNot()
        {
            Assert.IsNotNull(FindDeep(labObject.transform, "Floor").GetComponent<BoxCollider>());
            Assert.IsNotNull(FindDeep(labObject.transform, "BenchTop").GetComponent<BoxCollider>());
            Assert.IsNull(FindDeep(labObject.transform, "Leg_0").GetComponent<Collider>());
        }

        [Test]
        public void Environment_AllRenderersHaveMaterialAndMesh()
        {
            var renderers = labObject.GetComponentsInChildren<MeshRenderer>();
            Assert.Greater(renderers.Length, 10);
            foreach (var r in renderers)
            {
                Assert.IsNotNull(r.sharedMaterial, r.name);
                if (r.GetComponent<TextMesh>() != null) continue; // text labels build their own mesh
                Assert.IsNotNull(r.GetComponent<MeshFilter>().sharedMesh, r.name);
            }
        }

        [Test]
        public void Environment_BuildTwiceDoesNotDuplicate()
        {
            int before = labObject.GetComponentsInChildren<MeshRenderer>().Length;
            environment.Build();
            Assert.AreEqual(before, labObject.GetComponentsInChildren<MeshRenderer>().Length);
        }

        [Test]
        public void Environment_CameraStartIsInsideRoomAndNotInsideBench()
        {
            Vector3 start = environment.CameraStartPosition;
            Assert.IsTrue(environment.RoomBounds.Contains(start));
            foreach (var blocked in environment.BlockedVolumes) Assert.IsFalse(blocked.Contains(start));
        }

        // ---------- Materials ----------

        [Test]
        public void MaterialFactory_ReusesMaterialsAndHasShader()
        {
            var a = MaterialFactory.Get(Color.red, 0.1f, 0.5f);
            var b = MaterialFactory.Get(Color.red, 0.1f, 0.5f);
            var c = MaterialFactory.Get(Color.blue, 0.1f, 0.5f);
            Assert.AreSame(a, b);
            Assert.AreNotSame(a, c);
            Assert.IsNotNull(a.shader);
            Assert.AreNotEqual("Hidden/InternalErrorShader", a.shader.name);
        }

        // ---------- Lighting ----------

        [Test]
        public void Lighting_CreatesBenchSpotOnceAndOneShadowCaster()
        {
            var lighting = labObject.AddComponent<LabLighting>();
            lighting.Apply();
            var first = lighting.BenchSpot;
            lighting.Apply();

            Assert.IsNotNull(first);
            Assert.AreSame(first, lighting.BenchSpot);
            Assert.AreEqual(LightType.Spot, first.type);
            Assert.Greater(first.transform.position.y, environment.BenchSurfaceY);
            Assert.AreEqual(LightShadows.None, first.shadows);

            int shadowCasters = 0;
            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.shadows != LightShadows.None) shadowCasters++;
            Assert.LessOrEqual(shadowCasters, 1);
        }

        // ---------- Camera ----------

        [Test]
        public void Camera_StartsLookingAtTheBench()
        {
            Vector3 toTarget = (environment.CameraStartTarget - cameraObject.transform.position).normalized;
            Assert.Greater(Vector3.Dot(cameraObject.transform.forward, toTarget), 0.999f);
        }

        [Test]
        public void Camera_ForwardInputMovesForwardAtConfiguredSpeed()
        {
            var input = new FakeInput { Move = Vector2.up };
            Vector3 before = cameraObject.transform.position;
            controller.Tick(input, 0.1f);
            Vector3 moved = cameraObject.transform.position - before;
            Assert.AreEqual(0.18f, new Vector2(moved.x, moved.z).magnitude, 1e-3f); // 1.8 m/s * 0.1 s
            Assert.AreEqual(0f, moved.y, 1e-4f); // forward is horizontal even when looking down
        }

        [Test]
        public void Camera_SprintIsFasterThanWalking()
        {
            var walk = new FakeInput { Move = Vector2.up };
            var run = new FakeInput { Move = Vector2.up, Sprint = true };
            Vector3 p0 = cameraObject.transform.position;
            controller.Tick(walk, 0.1f);
            float walkDist = (cameraObject.transform.position - p0).magnitude;
            cameraObject.transform.position = p0;
            controller.Tick(run, 0.1f);
            float runDist = (cameraObject.transform.position - p0).magnitude;
            Assert.Greater(runDist, walkDist * 1.5f);
        }

        [Test]
        public void Camera_LookChangesYawAndClampsPitch()
        {
            float yaw = controller.Yaw;
            controller.Tick(new FakeInput { LookDeltaDegrees = new Vector2(15f, 0f) }, 0.016f);
            Assert.AreEqual(yaw + 15f, controller.Yaw, 1e-3f);

            controller.Tick(new FakeInput { LookDeltaDegrees = new Vector2(0f, 500f) }, 0.016f);
            Assert.AreEqual(80f, controller.Pitch, 1e-3f);
            controller.Tick(new FakeInput { LookDeltaDegrees = new Vector2(0f, -900f) }, 0.016f);
            Assert.AreEqual(-80f, controller.Pitch, 1e-3f);
        }

        [Test]
        public void Camera_StaysInsideRoom()
        {
            var input = new FakeInput { Move = new Vector2(1f, 1f), Vertical = 1f, Sprint = true };
            for (int i = 0; i < 600; i++) controller.Tick(input, 0.1f);
            Vector3 p = cameraObject.transform.position;
            Bounds room = environment.RoomBounds;
            Assert.IsTrue(room.Contains(p), p.ToString());
            Assert.LessOrEqual(p.y, 2.6f + 1e-4f);

            input = new FakeInput { Move = new Vector2(-1f, -1f), Vertical = -1f, Sprint = true };
            for (int i = 0; i < 600; i++) controller.Tick(input, 0.1f);
            p = cameraObject.transform.position;
            Assert.IsTrue(room.Contains(p), p.ToString());
            Assert.GreaterOrEqual(p.y, 0.4f - 1e-4f);
        }

        [Test]
        public void Camera_CannotWalkThroughBenchBodyButCanPassAboveIt()
        {
            // Low camera facing the bench (+Z): must stop in front of it.
            cameraObject.transform.position = new Vector3(0f, 0.8f, -1.5f);
            cameraObject.transform.rotation = Quaternion.identity;
            controller.Tick(new FakeInput(), 0.016f);          // sync after manual move
            for (int i = 0; i < 100; i++) controller.Tick(new FakeInput { Move = Vector2.up }, 0.1f);
            Assert.Less(cameraObject.transform.position.z, -0.5f, "went through the bench");

            // High camera: free to fly over the bench.
            cameraObject.transform.position = new Vector3(0f, 1.8f, -1.5f);
            for (int i = 0; i < 50; i++) controller.Tick(new FakeInput { Move = Vector2.up }, 0.1f);
            Assert.Greater(cameraObject.transform.position.z, 0.5f, "could not fly over the bench");
        }

        [Test]
        public void Camera_SlidesAlongBenchInsteadOfStopping()
        {
            // Diagonal move into the bench front face: Z is blocked but X must still change.
            cameraObject.transform.position = new Vector3(-0.2f, 0.8f, -0.76f);
            cameraObject.transform.rotation = Quaternion.identity;
            float x0 = cameraObject.transform.position.x;
            controller.Tick(new FakeInput { Move = new Vector2(1f, 1f) }, 0.1f);
            Assert.Greater(cameraObject.transform.position.x, x0);
            Assert.LessOrEqual(cameraObject.transform.position.z, -0.76f + 1e-4f);
        }

        // ---------- Helpers ----------

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
