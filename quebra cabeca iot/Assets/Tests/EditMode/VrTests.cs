using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>
    /// The Meta Quest side of the lab, without a headset: walking and turning in the room, the controller pointer, and how
    /// <see cref="ObjectGrabber"/> uses a ray that comes from a controller. Reading the real controllers needs the device and is
    /// checked by running the app on the Quest.
    /// </summary>
    public class VrTests
    {
        private GameObject labObject;
        private LabEnvironment environment;
        private GameObject cameraObject;
        private VrRig rig;

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            environment = labObject.AddComponent<LabEnvironment>();
            environment.Build();
        }

        [TearDown]
        public void TearDown()
        {
            if (rig != null) Object.DestroyImmediate(rig.gameObject);
            if (cameraObject != null) Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(labObject);
        }

        private VrLocomotion MakeLocomotion(bool withRig)
        {
            if (withRig)
            {
                cameraObject = new GameObject("Camera");
                cameraObject.AddComponent<Camera>();
                cameraObject.transform.position = new Vector3(0f, 1.6f, -1.6f);
                rig = VrRig.Create(cameraObject.GetComponent<Camera>());
            }
            var locomotion = (withRig ? rig.gameObject : labObject).AddComponent<VrLocomotion>();
            locomotion.Initialize(rig, environment);
            return locomotion;
        }

        private Bounds Bench => environment.BlockedVolumes.First(v => v.Contains(new Vector3(0f, 0.1f, 0f)));

        // ---------- Rig ----------

        [Test]
        public void TheRig_StandsOnTheFloor_AndTheCameraBecomesItsHead()
        {
            MakeLocomotion(true);

            Assert.AreEqual(0f, rig.transform.position.y, "the origin is on the floor");
            Assert.AreEqual(-1.6f, rig.transform.position.z, 1e-4f, "under where the camera was");
            Assert.AreSame(rig.transform, rig.Head.transform.parent);
            Assert.AreEqual(Vector3.zero, rig.Head.transform.localPosition);
            Assert.IsNotNull(rig.Left);
            Assert.IsNotNull(rig.Right);
        }

        [Test]
        public void WithoutAHeadset_NoControllerIsTracked_AndThereIsNoRay()
        {
            MakeLocomotion(true);
            var input = cameraObject.AddComponent<VrControllerInput>();
            input.Initialize(rig.Right, rig.transform);

            Assert.IsFalse(rig.Right.IsTracked);
            Assert.IsFalse(input.TryGetRay(out _));
            Assert.IsFalse(input.GrabPressed);
            Assert.IsFalse(input.GrabHeld);
            Assert.AreEqual(0f, input.RotateDegrees);
            Assert.IsFalse(input.CameraLookActive);
        }

        [Test]
        public void AControllerThatWasNeverConnected_GivesNoRay()
        {
            var input = new GameObject("Input").AddComponent<VrControllerInput>();
            try
            {
                Assert.IsFalse(input.TryGetRay(out _));
                Assert.IsFalse(input.GrabPressed);
            }
            finally
            {
                Object.DestroyImmediate(input.gameObject);
            }
        }

        // ---------- Walking ----------

        [Test]
        public void WalkingForward_MovesTheRigWhereTheHeadLooks()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            float before = rig.transform.position.z;

            locomotion.Tick(new Vector2(0f, 1f), 0f, 0.1f, 0f);

            Assert.AreEqual(before + VrLocomotion.MoveSpeed * 0.1f, rig.transform.position.z, 1e-3f);
            Assert.AreEqual(0f, rig.transform.position.x, 1e-4f);
        }

        [Test]
        public void ARestingThumb_DoesNotMoveTheUser()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            Vector3 before = rig.transform.position;

            locomotion.Tick(new Vector2(0.1f, 0.1f), 0f, 1f, 0f);

            Assert.AreEqual(before, rig.transform.position);
        }

        [Test]
        public void WalkingSideways_FollowsTheHead()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            rig.Head.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // the head looks toward +X

            locomotion.Tick(new Vector2(0f, 1f), 0f, 0.1f, 0f);

            Assert.AreEqual(VrLocomotion.MoveSpeed * 0.1f, rig.transform.position.x, 1e-3f);
        }

        [Test]
        public void TheUser_CannotWalkIntoTheBench()
        {
            VrLocomotion locomotion = MakeLocomotion(true);

            for (int i = 0; i < 60; i++) locomotion.Tick(new Vector2(0f, 1f), 0f, 0.1f, 0f);

            float limit = Bench.min.z - VrLocomotion.BodyRadius;
            Assert.LessOrEqual(rig.Head.transform.position.z, limit + 1e-3f);
            Assert.Greater(rig.Head.transform.position.z, limit - 0.2f, "it got as close as it could");
        }

        [Test]
        public void TheUser_SlidesAlongTheBench_InsteadOfStopping()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            float limit = Bench.min.z - VrLocomotion.BodyRadius;
            Vector3 head = new Vector3(-0.5f, 1.6f, limit - 0.01f);

            Vector3 allowed = locomotion.Resolve(head, new Vector3(0.3f, 0f, 0.3f));

            Assert.AreEqual(0.3f, allowed.x, 1e-4f, "free to go sideways");
            Assert.AreEqual(0f, allowed.z, 1e-4f, "blocked toward the bench");
        }

        [Test]
        public void TheUser_CannotLeaveTheRoom()
        {
            VrLocomotion locomotion = MakeLocomotion(false);
            Bounds room = environment.RoomBounds;
            Vector3 head = new Vector3(0f, 1.6f, -1.6f);

            Vector3 allowed = locomotion.Resolve(head, new Vector3(0f, 0f, -50f));

            Assert.AreEqual(room.min.z + VrLocomotion.BodyRadius, head.z + allowed.z, 1e-3f);
        }

        [Test]
        public void WalkingDoesNotChangeTheHeightOfTheHead()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            Vector3 allowed = locomotion.Resolve(new Vector3(0f, 1.6f, -1.6f), new Vector3(0f, 5f, 0.2f));
            Assert.AreEqual(0f, allowed.y);
        }

        // ---------- Turning ----------

        [Test]
        public void ThePushOfTheStick_TurnsTheViewInASingleStep()
        {
            VrLocomotion locomotion = MakeLocomotion(true);

            locomotion.Tick(Vector2.zero, 1f, 0.016f, 0f);
            Assert.AreEqual(VrLocomotion.SnapDegrees, rig.transform.eulerAngles.y, 1e-2f);

            // Holding the stick does not keep turning.
            locomotion.Tick(Vector2.zero, 1f, 0.016f, 0.05f);
            locomotion.Tick(Vector2.zero, 1f, 0.016f, 0.1f);
            Assert.AreEqual(VrLocomotion.SnapDegrees, rig.transform.eulerAngles.y, 1e-2f);

            // Back to the center and pushed again: one more step.
            locomotion.Tick(Vector2.zero, 0f, 0.016f, 0.5f);
            locomotion.Tick(Vector2.zero, 1f, 0.016f, 0.6f);
            Assert.AreEqual(VrLocomotion.SnapDegrees * 2f, rig.transform.eulerAngles.y, 1e-2f);
        }

        [Test]
        public void PushingLeft_TurnsTheOtherWay()
        {
            VrLocomotion locomotion = MakeLocomotion(true);

            locomotion.Tick(Vector2.zero, -1f, 0.016f, 0f);

            Assert.AreEqual(360f - VrLocomotion.SnapDegrees, rig.transform.eulerAngles.y, 1e-2f);
        }

        [Test]
        public void TurningTheView_KeepsTheHeadInPlace()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            rig.Head.transform.localPosition = new Vector3(0.3f, 1.6f, 0.2f);
            Vector3 before = rig.Head.transform.position;

            locomotion.Tick(Vector2.zero, 1f, 0.016f, 0f);

            Assert.AreEqual(before.x, rig.Head.transform.position.x, 1e-3f);
            Assert.AreEqual(before.z, rig.Head.transform.position.z, 1e-3f);
        }

        // ---------- Simulated VR (the Editor, no headset) ----------

        private readonly System.Collections.Generic.List<GameObject> extras = new System.Collections.Generic.List<GameObject>();

        [TearDown]
        public void TearDownExtras()
        {
            foreach (GameObject extra in extras) if (extra != null) Object.DestroyImmediate(extra);
            extras.Clear();
        }

        private GameObject Track(GameObject go)
        {
            extras.Add(go);
            return go;
        }

        private Camera MakeCamera(bool mainCamera = false)
        {
            cameraObject = new GameObject("Camera");
            if (mainCamera) cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            cameraObject.transform.position = new Vector3(0f, 1.6f, -1.6f);
            return camera;
        }

        private InterfaceManager MakeInterface()
        {
            var ui = Track(new GameObject("UI")).AddComponent<InterfaceManager>();
            Call(ui, "Start");
            return ui;
        }

        [Test]
        public void TheSimulatedHands_DrawBothControllers_AndAimTheRightOneAtTheCursor()
        {
            Camera camera = MakeCamera();
            camera.transform.position = new Vector3(0f, 100f, 0f); // high above the room, so nothing is in the way
            SimulatedHands hands = SimulatedHands.Create(camera);
            Track(hands.gameObject);
            Physics.SyncTransforms();

            hands.Aim(new Ray(camera.transform.position, Vector3.forward));

            Assert.IsNotNull(hands.Left);
            Assert.IsNotNull(hands.Right);
            Assert.AreNotSame(hands.Left, hands.Right);
            Assert.Less(camera.transform.InverseTransformPoint(hands.Left.position).x, 0f, "the left controller is on the left");
            Assert.Greater(camera.transform.InverseTransformPoint(hands.Right.position).x, 0f, "the right controller is on the right");

            // Nothing is in the way, so the ray ends 3 m along the cursor ray, and the controller points at that spot.
            Vector3 target = camera.transform.position + Vector3.forward * 3f;
            Vector3 toTarget = (target - hands.Right.position).normalized;
            Assert.AreEqual(1f, Vector3.Dot(hands.Right.forward, toTarget), 1e-3f);
            Assert.AreEqual((target - hands.Right.position).magnitude, hands.RayLength, 1e-3f);
        }

        [Test]
        public void TheSimulatedRay_StopsOnTheFirstThingItHits()
        {
            Camera camera = MakeCamera();
            SimulatedHands hands = SimulatedHands.Create(camera);
            Track(hands.gameObject);
            Physics.SyncTransforms();

            // Straight down: the floor of the lab is 1.6 m below the camera.
            hands.Aim(new Ray(camera.transform.position, Vector3.down));

            Vector3 floorPoint = new Vector3(0f, 0f, -1.6f);
            Assert.AreEqual((floorPoint - hands.Right.position).magnitude, hands.RayLength, 1e-2f);
        }

        [Test]
        public void TheSimulatedRay_StopsOnAPanelInFrontOfIt()
        {
            Camera camera = MakeCamera();
            // A panel 1 m ahead of the camera, readable from where the camera is.
            var panelRoot = Track(new GameObject("PanelRoot"));
            panelRoot.transform.position = camera.transform.position + Vector3.forward * 1f;
            WorldPanel.Create("Panel", panelRoot.transform, 1000f, 600f, Color.black);
            SimulatedHands hands = SimulatedHands.Create(camera);
            Track(hands.gameObject);
            Physics.SyncTransforms();

            hands.Aim(new Ray(camera.transform.position, Vector3.forward));

            Vector3 target = camera.transform.position + Vector3.forward * 1f;
            Assert.AreEqual((target - hands.Right.position).magnitude, hands.RayLength, 1e-3f);
        }

        [Test]
        public void ThePanelOfTheHeadset_ShowsTheStateOfTheLab_AndItsButtonsWork()
        {
            SpawnLab();
            Camera camera = MakeCamera();
            InterfaceManager ui = MakeInterface();
            bool recenter = false;
            VrHud hud = VrHud.Create(ui, camera.transform, () => recenter);
            Track(hud.gameObject);

            PanelButton Find(string text) => hud.Panel.Buttons.First(b => b.Text == text);
            Call(hud, "LateUpdate");

            Find("Validar montagem").Click();
            Assert.IsNotNull(ui.Context.Circuit.LastValidation, "the button validates the assembly");
            Assert.IsNotNull(ui.CurrentMessage);

            Find("Executar simulação").Click();
            Assert.IsFalse(ui.Simulation.IsRunning, "the simulation is locked until the circuit is valid");

            Assert.IsFalse(ui.Help.IsOpen);
            Find("Ajuda").Click();
            Call(hud, "LateUpdate");
            Assert.IsTrue(ui.Help.IsOpen);
            Assert.IsTrue(Find("Fechar").IsShown, "the help buttons appear while it is open");
            Assert.AreEqual(0, ui.Help.CurrentIndex, "nothing is done yet, so the help starts at the first step");
            Assert.IsFalse(Find("< Anterior").Interactable, "the first step has nothing before it");

            int step = ui.Help.CurrentIndex;
            Find("Próxima >").Click();
            Assert.AreEqual(step + 1, ui.Help.CurrentIndex);

            Find("Fechar").Click();
            Call(hud, "LateUpdate");
            Assert.IsFalse(ui.Help.IsOpen);
            Assert.IsFalse(Find("Fechar").IsShown, "and disappear when it is closed");
        }

        [Test]
        public void ThePanelOfTheHeadset_ComesBackInFrontOfTheUser_WhenAsked()
        {
            SpawnLab();
            Camera camera = MakeCamera();
            InterfaceManager ui = MakeInterface();
            bool recenter = false;
            VrHud hud = VrHud.Create(ui, camera.transform, () => recenter);
            Track(hud.gameObject);
            Vector3 before = hud.transform.position;

            camera.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // the user turned to face +X
            recenter = true;
            Call(hud, "Update");

            Vector3 toPanel = hud.transform.position - camera.transform.position;
            toPanel.y = 0f;
            Assert.AreNotEqual(before, hud.transform.position);
            Assert.AreEqual(1f, Vector3.Dot(toPanel.normalized, Vector3.right), 1e-3f, "the panel is straight ahead now");
            Assert.AreEqual(1f, Vector3.Dot(hud.transform.forward, Vector3.right), 1e-3f, "and its front faces the user");
        }

        [Test]
        public void TheBootstrap_TurnsSimulatedVrOnAndOff_AndSwapsTheInterface()
        {
            SpawnLab();
            Camera camera = MakeCamera(mainCamera: true);
            camera.gameObject.AddComponent<ObjectGrabber>();
            camera.gameObject.AddComponent<MousePointerInput>();
            InterfaceManager ui = MakeInterface();

            var bootstrap = Track(new GameObject("Bootstrap")).AddComponent<LabBootstrap>();
            Call(bootstrap, "Start");

            Assert.IsNotNull(bootstrap.Computer, "the lab computer exists");
            Assert.IsFalse(bootstrap.IsSimulatedVr);
            Assert.IsFalse(bootstrap.IsVr);
            Assert.IsTrue(ui.DrawGui, "the plain screen mode draws the flat interface");

            bootstrap.SetSimulatedVr(true);
            Assert.IsTrue(bootstrap.IsSimulatedVr);
            Assert.IsNotNull(bootstrap.Hands);
            Assert.IsNotNull(bootstrap.Hud);
            Assert.IsFalse(ui.DrawGui, "the VR panel replaces the flat interface");
            Assert.IsFalse(ui.IsPointerOverUi(new Vector2(10f, 10f)), "the hidden interface does not block clicks");

            bootstrap.SetSimulatedVr(false);
            Assert.IsFalse(bootstrap.IsSimulatedVr);
            Assert.IsTrue(bootstrap.Hands == null && bootstrap.Hud == null);
            Assert.IsTrue(ui.DrawGui);
        }

        // ---------- Pointer and grabber ----------

        private static void Call(object target, string method)
        {
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(target, null);
        }

        private ObjectGrabber MakeGrabber(IPointerInput pointer)
        {
            cameraObject = new GameObject("Camera");
            cameraObject.AddComponent<Camera>();
            var grabber = cameraObject.AddComponent<ObjectGrabber>();
            // Start finds the camera. There is no pointer on the object yet, which only logs a warning, and the pointer comes next.
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no IPointerInput"));
            Call(grabber, "Start");
            grabber.SetInput(pointer);
            return grabber;
        }

        private ComponentSpawner SpawnLab()
        {
            var spawner = labObject.AddComponent<ComponentSpawner>();
            spawner.Spawn();
            return spawner;
        }

        private static Ray RayDownOnto(Component model)
        {
            Bounds bounds = model.GetComponent<ComponentBase>().GetBounds();
            return new Ray(bounds.center + Vector3.up * 0.5f, Vector3.down);
        }

        [Test]
        public void TheGrabber_UsesTheRayOfAController_NotTheMousePosition()
        {
            ComponentSpawner spawner = SpawnLab();
            LEDModel led = spawner.Leds[0];
            var controller = new FakeRayPointer { Ray = RayDownOnto(led) };
            ObjectGrabber grabber = MakeGrabber(controller);

            Call(grabber, "Update");

            Assert.IsNotNull(grabber.Hovered, "the ray points at the LED");
            Assert.AreEqual(led.GetComponent<ComponentBase>().DisplayName, grabber.Hovered.DisplayName);
        }

        [Test]
        public void ARayBlocker_StopsTheGrabberFromHoveringWhatIsBehindAPanel()
        {
            ComponentSpawner spawner = SpawnLab();
            var controller = new FakeRayPointer { Ray = RayDownOnto(spawner.Leds[0]) };
            ObjectGrabber grabber = MakeGrabber(controller);
            Call(grabber, "Update");
            Assert.IsNotNull(grabber.Hovered);

            grabber.RayBlocker = ray => true;
            Call(grabber, "Update");

            Assert.IsNull(grabber.Hovered);
        }

        [Test]
        public void WhenTheControllerLosesTracking_ThePieceInTheHandIsLetGo()
        {
            ComponentSpawner spawner = SpawnLab();
            var controller = new FakeRayPointer { Ray = RayDownOnto(spawner.Leds[0]), GrabPressed = true, GrabHeld = true };
            ObjectGrabber grabber = MakeGrabber(controller);

            Call(grabber, "Update");
            Assert.IsNotNull(grabber.Carried, "the trigger picked it up");

            controller.GrabPressed = false;
            controller.Ray = null;
            Call(grabber, "Update");

            Assert.IsNull(grabber.Carried);
            Assert.IsNull(grabber.Hovered);
        }

        [Test]
        public void ChangingThePointer_DropsWhatTheOldOneCarried()
        {
            ComponentSpawner spawner = SpawnLab();
            var first = new FakeRayPointer { Ray = RayDownOnto(spawner.Leds[0]), GrabPressed = true, GrabHeld = true };
            ObjectGrabber grabber = MakeGrabber(first);
            Call(grabber, "Update");
            Assert.IsNotNull(grabber.Carried);

            grabber.SetInput(new FakeRayPointer());

            Assert.IsNull(grabber.Carried);
        }
    }
}
