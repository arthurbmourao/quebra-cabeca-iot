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

        // ---------- Teleport, stations and posture ----------

        private VrTeleport MakeTeleport(out VrLocomotion locomotion)
        {
            locomotion = MakeLocomotion(true);
            rig.Head.transform.localPosition = new Vector3(0f, 1.6f, 0f); // a standing user
            var teleport = rig.gameObject.AddComponent<VrTeleport>();
            teleport.Initialize(rig, locomotion);
            return teleport;
        }

        // From 1.2 m above the floor, aiming 60 degrees down: the arc lands about 0.6 m ahead.
        private static Ray ShortAim => new Ray(new Vector3(0f, 1.2f, -1.6f), new Vector3(0f, -0.866f, 0.5f).normalized);

        // Aiming 25 degrees down lands about 1.8 m ahead, inside the bench.
        private static Ray AimIntoTheBench => new Ray(new Vector3(0f, 1.2f, -1.6f), new Vector3(0f, -0.4226f, 0.9063f).normalized);

        [Test]
        public void TeleportIsTheDefaultWayOfMoving()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            Assert.AreEqual(VrLocomotion.MoveMode.Teleport, locomotion.Mode);
        }

        [Test]
        public void TheTeleportArc_LandsOnTheFloorWhereTheAimSays()
        {
            VrTeleport teleport = MakeTeleport(out _);

            Assert.IsTrue(teleport.TryFindTarget(ShortAim, out Vector3 point));

            Assert.AreEqual(0f, point.y, "it lands on the floor");
            Assert.AreEqual(0f, point.x, 1e-3f);
            Assert.AreEqual(-1.6f + 0.61f, point.z, 0.03f);
        }

        [Test]
        public void TheTeleportArc_RefusesTheBenchAndTheWalls()
        {
            VrTeleport teleport = MakeTeleport(out _);

            Assert.IsFalse(teleport.TryFindTarget(AimIntoTheBench, out Vector3 inBench));
            Assert.IsTrue(Bench.Contains(new Vector3(inBench.x, 0.1f, inBench.z)), "the landing point is inside the bench, so it is refused");

            // Close to the back wall, aiming backward lands outside the room.
            Bounds room = environment.RoomBounds;
            var toTheWall = new Ray(new Vector3(0f, 1.2f, room.min.z + 0.2f), new Vector3(0f, -0.5f, -0.866f).normalized);
            Assert.IsFalse(teleport.TryFindTarget(toTheWall, out _));
        }

        [Test]
        public void PushingTheStickAndLettingGo_TeleportsTheUserToTheMarker()
        {
            VrTeleport teleport = MakeTeleport(out _);

            teleport.Tick(0.9f, ShortAim);
            Assert.IsTrue(teleport.IsAiming);
            Assert.IsTrue(teleport.TargetIsValid);
            Vector3 target = teleport.Target;
            Assert.AreEqual(-1.6f, rig.Head.transform.position.z, 1e-3f, "aiming does not move the user");

            teleport.Tick(0.1f, ShortAim);

            Assert.IsFalse(teleport.IsAiming);
            Assert.AreEqual(target.x, rig.Head.transform.position.x, 1e-3f);
            Assert.AreEqual(target.z, rig.Head.transform.position.z, 1e-3f);
            Assert.AreEqual(1.6f, rig.Head.transform.position.y, 1e-3f, "the height of the head does not change");
        }

        [Test]
        public void AnInvalidTarget_KeepsTheUserWhereHeIs()
        {
            VrTeleport teleport = MakeTeleport(out _);
            Vector3 before = rig.Head.transform.position;

            teleport.Tick(0.9f, AimIntoTheBench);
            Assert.IsTrue(teleport.IsAiming);
            Assert.IsFalse(teleport.TargetIsValid);
            teleport.Tick(0.1f, AimIntoTheBench);

            Assert.IsFalse(teleport.IsAiming);
            Assert.AreEqual(before, rig.Head.transform.position);
        }

        [Test]
        public void ALightPush_DoesNotStartAiming()
        {
            VrTeleport teleport = MakeTeleport(out _);
            Vector3 before = rig.Head.transform.position;

            teleport.Tick(0.5f, ShortAim);
            teleport.Tick(0.1f, ShortAim);

            Assert.IsFalse(teleport.IsAiming);
            Assert.AreEqual(before, rig.Head.transform.position);
        }

        [Test]
        public void AUserCanOnlyStandWhereThereIsRoom()
        {
            VrLocomotion locomotion = MakeLocomotion(false);
            Bounds room = environment.RoomBounds;

            Assert.IsTrue(locomotion.IsStandable(new Vector3(0f, 0f, Bench.min.z - 1f)), "in front of the bench");
            Assert.IsFalse(locomotion.IsStandable(new Vector3(0f, 0f, Bench.center.z)), "in the bench");
            Assert.IsFalse(locomotion.IsStandable(new Vector3(room.max.x + 1f, 0f, 0f)), "outside the room");
            Assert.IsFalse(locomotion.IsStandable(new Vector3(room.max.x - 0.1f, 0f, 0f)), "too close to the wall for the body");
        }

        [Test]
        public void TeleportingToAPlaceWithNoRoom_DoesNothing()
        {
            VrLocomotion locomotion = MakeLocomotion(true);
            Vector3 before = rig.transform.position;
            int jumps = 0;
            locomotion.Teleported += () => jumps++;

            Assert.IsFalse(locomotion.TeleportTo(new Vector3(0f, 0f, Bench.center.z)));
            Assert.AreEqual(before, rig.transform.position);
            Assert.AreEqual(0, jumps);

            Assert.IsTrue(locomotion.TeleportTo(new Vector3(0f, 0f, Bench.min.z - 1f)));
            Assert.AreEqual(1, jumps);
        }

        [Test]
        public void TheUser_CanBePlacedWhereHeLooksAtAChosenDirection_KeepingHisSpotInTheRoom()
        {
            MakeLocomotion(true);
            rig.Head.transform.localPosition = new Vector3(0.3f, 1.6f, 0.2f); // standing off center in his own room

            rig.PlaceHead(new Vector3(1f, 0f, -2f), 90f);

            Assert.AreEqual(1f, rig.Head.transform.position.x, 1e-3f);
            Assert.AreEqual(-2f, rig.Head.transform.position.z, 1e-3f);
            Assert.AreEqual(1.6f, rig.Head.transform.position.y, 1e-3f);
            Assert.AreEqual(90f, rig.HeadYaw(), 1e-2f, "he now looks toward +X");
        }

        [Test]
        public void TheSeatedUser_IsLiftedToEyeHeight_AndBackWhenHeStands()
        {
            MakeLocomotion(true);
            rig.Head.transform.localPosition = new Vector3(0f, 1.15f, 0f); // eyes of a seated person

            rig.SetSeated(true);
            Assert.IsTrue(rig.Seated);
            Assert.AreEqual(VrRig.SeatedEyeHeight, rig.Head.transform.position.y, 1e-3f);

            rig.SetSeated(false);
            Assert.IsFalse(rig.Seated);
            Assert.AreEqual(0f, rig.transform.position.y, 1e-4f);
        }

        [Test]
        public void TheBenchStation_IsInFrontOfTheBench_CloseEnoughToWorkAndFacingIt()
        {
            VrLocomotion locomotion = MakeLocomotion(false);

            StationPose station = VrStations.Bench(environment);

            Assert.IsTrue(locomotion.IsStandable(station.Position), "the user can stand there");
            float gap = Bench.min.z - station.Position.z;
            Assert.LessOrEqual(gap, 0.8f, "the bench is within reach");
            Assert.Greater(gap, VrLocomotion.BodyRadius, "but not so close that the body is in the bench");
            Assert.AreEqual(1f, Vector3.Dot(station.Forward, Vector3.forward), 1e-3f, "facing the bench");
        }

        [Test]
        public void TheComputerStation_IsInFrontOfTheScreen_AndFacesIt()
        {
            VrLocomotion locomotion = MakeLocomotion(false);
            Transform screen = environment.ComputerScreen;
            Assert.IsNotNull(screen);

            Assert.IsTrue(VrStations.TryComputer(screen, out StationPose station));

            Assert.IsTrue(locomotion.IsStandable(station.Position), "the user can stand there");
            Vector3 toScreen = screen.position - station.Position;
            toScreen.y = 0f;
            Assert.AreEqual(VrStations.ComputerDistance, toScreen.magnitude, 0.05f);
            Assert.AreEqual(1f, Vector3.Dot(toScreen.normalized, station.Forward), 1e-3f, "facing the screen");
            Assert.IsFalse(VrStations.TryComputer(null, out _), "a room without a computer has no station");
        }

        [Test]
        public void TheBenchAndTheComputer_AreCloserThanTheDesktopStartWas()
        {
            // The start used to be 1.1 m from the bench. The headset user now starts much nearer.
            StationPose station = VrStations.Bench(environment);
            Vector3 desktopStart = environment.CameraStartPosition;

            Assert.Greater(station.Position.z, desktopStart.z);
            Assert.LessOrEqual(Bench.min.z - station.Position.z, 0.8f);
        }

        [Test]
        public void ThePanel_ShowsOnlyTheNavigationButtonsItWasGiven_AndTheyWork()
        {
            SpawnLab();
            Camera camera = MakeCamera();
            InterfaceManager ui = MakeInterface();
            int bench = 0, computer = 0, movement = 0, posture = 0;
            string movementLabel = "Teleporte", postureLabel = "Em pé";
            var navigation = new VrNavigation
            {
                GoToBench = () => bench++,
                GoToComputer = () => computer++,
                MovementLabel = () => movementLabel,
                ToggleMovement = () => { movement++; movementLabel = "Contínuo"; },
                PostureLabel = () => postureLabel,
                TogglePosture = () => { posture++; postureLabel = "Sentado"; }
            };
            VrHud hud = VrHud.Create(ui, camera.transform, null, nav: navigation);
            Track(hud.gameObject);

            PanelButton Find(string text) => hud.Panel.Buttons.First(b => b.Text == text);
            Find("Bancada").Click();
            Find("Computador").Click();
            Find("Teleporte").Click();
            Find("Em pé").Click();
            Assert.AreEqual((1, 1, 1, 1), (bench, computer, movement, posture));

            Call(hud, "LateUpdate");
            Assert.IsTrue(hud.Panel.Buttons.Any(b => b.Text == "Contínuo"), "the label follows the state");
            Assert.IsTrue(hud.Panel.Buttons.Any(b => b.Text == "Sentado"));

            // A panel without navigation has none of these buttons.
            VrHud plain = VrHud.Create(ui, camera.transform, null);
            Track(plain.gameObject);
            Assert.IsFalse(plain.Panel.Buttons.Any(b => b.Text == "Bancada" || b.Text == "Computador"));
        }

        [Test]
        public void TheSpotWhereTheStoolWas_IsFreeToTeleportTo()
        {
            VrLocomotion locomotion = MakeLocomotion(false);

            Assert.IsFalse(environment.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("Stool")), "the stool is gone");
            Assert.IsTrue(locomotion.IsStandable(new Vector3(0.9f, 0f, -1.0f)), "a stool there used to block the teleport");
        }

        // How many view directions have both panels in them: where one panel hides part of the other.
        private static int DirectionsWhereOnePanelHidesTheOther(Camera camera, VrHud hud, EspComputerPanel computer)
        {
            int count = 0;
            for (float yaw = -130f; yaw <= 60f; yaw += 0.5f)
            {
                for (float pitch = -35f; pitch <= 35f; pitch += 2f)
                {
                    Quaternion look = camera.transform.rotation * Quaternion.Euler(pitch, yaw, 0f);
                    var ray = new Ray(camera.transform.position, look * Vector3.forward);
                    if (hud.Panel.Raycast(ray, 10f, out _, out _) && computer.Panel.Raycast(ray, 10f, out _, out _)) count++;
                }
            }
            return count;
        }

        [Test]
        public void AtTheComputer_TheAssemblyPanelStaysOutOfTheWayOfTheScreen()
        {
            SpawnLab();
            Transform screen = environment.ComputerScreen;
            Assert.IsTrue(VrStations.TryComputer(screen, out StationPose station));

            // The user stands at the computer station, looking at the program screen.
            Camera camera = MakeCamera();
            camera.transform.SetPositionAndRotation(new Vector3(station.Position.x, 1.6f, station.Position.z), Quaternion.Euler(0f, station.Yaw, 0f));
            EspComputerPanel computer = EspComputerPanel.Create(new LabContext(), null);
            Track(computer.gameObject);
            computer.PlaceOn(screen);


            VrHud hud = VrHud.Create(MakeInterface(), camera.transform, null);
            Track(hud.gameObject);

            hud.PlaceAside(-40f); // where it used to go
            Assert.Greater(DirectionsWhereOnePanelHidesTheOther(camera, hud, computer), 0, "at -40 degrees the panel covered the screen");

            hud.PlaceAside(VrHud.SideYawAtComputer);
            Assert.AreEqual(0, DirectionsWhereOnePanelHidesTheOther(camera, hud, computer), "at the computer the panel is out of the way");
        }

        [Test]
        public void ThePanel_CanBeHiddenAndShown_AndAHiddenPanelCannotBePointedAt()
        {
            SpawnLab();
            Camera camera = MakeCamera();
            bool toggle = false, recenter = false;
            VrHud hud = VrHud.Create(MakeInterface(), camera.transform, () => recenter, togglePressed: () => toggle);
            Track(hud.gameObject);
            Vector3 toPanel = (hud.transform.position - camera.transform.position).normalized;
            var ray = new Ray(camera.transform.position, toPanel);

            Assert.IsTrue(hud.IsVisible);
            Assert.IsTrue(hud.Panel.Raycast(ray, 10f, out _, out _), "it is where it was put");

            toggle = true;
            Call(hud, "Update");
            toggle = false;
            Assert.IsFalse(hud.IsVisible);
            Assert.IsFalse(hud.Panel.Raycast(ray, 10f, out _, out _), "hidden, it does not catch clicks nor block the ray");

            toggle = true;
            Call(hud, "Update");
            toggle = false;
            Assert.IsTrue(hud.IsVisible, "the same key shows it again");

            hud.SetVisible(false);
            recenter = true;
            Call(hud, "Update");
            Assert.IsTrue(hud.IsVisible, "asking for it to come close also brings it back");
        }

        // ---------- Carrying the panel around ----------

        private sealed class DragRig
        {
            public Camera Camera;
            public VrHud Hud;
            public PanelDragger Dragger;
            public Ray Ray;
            public bool Grip, Trigger;
            public float Push;
        }

        private DragRig MakeDragRig()
        {
            SpawnLab();
            var rig = new DragRig { Camera = MakeCamera() };
            rig.Hud = VrHud.Create(MakeInterface(), rig.Camera.transform, null);
            Track(rig.Hud.gameObject);
            rig.Dragger = PanelDragger.Create(rig.Hud.gameObject, rig.Hud.Panel, rig.Camera.transform,
                (out Ray ray) => { ray = rig.Ray; return true; }, () => rig.Grip, () => rig.Trigger, () => rig.Push);
            return rig;
        }

        private static Vector3 PanelPoint(WorldPanel panel, float x, float y)
            => panel.transform.TransformPoint(new Vector3(x - panel.Width * 0.5f, panel.Height * 0.5f - y, 0f));

        private static Ray RayAt(Vector3 from, Vector3 target) => new Ray(from, (target - from).normalized);

        [Test]
        public void HoldingTheGrip_OnThePanel_CarriesItAlongTheRay_AndLeavesItWhereItIsLetGo()
        {
            DragRig d = MakeDragRig();
            Vector3 eye = d.Camera.transform.position;
            d.Ray = RayAt(eye, PanelPoint(d.Hud.Panel, 700f, 600f)); // a part of the panel that is not a button
            Vector3 taken = PanelPoint(d.Hud.Panel, 700f, 600f);
            float distance = Vector3.Distance(eye, taken);

            d.Grip = true;
            d.Dragger.Tick(0.016f);
            Assert.IsTrue(d.Dragger.IsDragging);
            d.Dragger.Tick(0.016f);
            Assert.AreEqual(distance, Vector3.Distance(eye, PanelPoint(d.Hud.Panel, 700f, 600f)), 0.02f, "taking it does not make it jump");

            // The user turns 50 degrees to the right: the panel goes with the ray, at the same distance, still facing him.
            Vector3 flat = Vector3.ProjectOnPlane((taken - eye), Vector3.up).normalized;
            Vector3 toward = Quaternion.Euler(0f, 50f, 0f) * flat;
            d.Ray = new Ray(eye, toward);
            d.Dragger.Tick(0.016f);
            Vector3 held = PanelPoint(d.Hud.Panel, 700f, 600f);
            Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(held - eye, Vector3.up), toward), 3f, "the taken point is on the ray");
            Assert.AreEqual(distance, Vector3.Distance(eye, held), 0.05f);
            Vector3 away = Vector3.ProjectOnPlane(d.Hud.Panel.transform.position - eye, Vector3.up);
            Assert.Less(Vector3.Angle(d.Hud.transform.forward, away), 5f, "it keeps facing the user");

            // Letting go leaves it there.
            d.Grip = false;
            d.Dragger.Tick(0.016f);
            Vector3 left = d.Hud.transform.position;
            d.Ray = new Ray(eye, Vector3.back);
            d.Dragger.Tick(0.016f);
            Assert.IsFalse(d.Dragger.IsDragging);
            Assert.AreEqual(0f, Vector3.Distance(left, d.Hud.transform.position), 1e-4f);
        }

        [Test]
        public void TheTrigger_TakesThePanelOffItsButtons_ButOnAButtonItStillClicks()
        {
            DragRig d = MakeDragRig();
            Vector3 eye = d.Camera.transform.position;
            PanelButton validate = d.Hud.Panel.Buttons.First(b => b.Text == "Validar montagem");
            Vector2 onButton = validate.Area.center;

            d.Ray = RayAt(eye, PanelPoint(d.Hud.Panel, onButton.x, onButton.y));
            d.Trigger = true;
            d.Dragger.Tick(0.016f);
            Assert.IsFalse(d.Dragger.IsDragging, "on a button the trigger presses it, it does not carry the panel");

            d.Trigger = false;
            d.Dragger.Tick(0.016f);
            d.Ray = RayAt(eye, PanelPoint(d.Hud.Panel, 700f, 600f));
            d.Trigger = true;
            d.Dragger.Tick(0.016f);
            Assert.IsTrue(d.Dragger.IsDragging, "off the buttons the trigger carries it");
        }

        [Test]
        public void ThePanelCannotBeTakenFromTheAir_NorWhenHidden_AndTheStickPushesItAway()
        {
            DragRig d = MakeDragRig();
            Vector3 eye = d.Camera.transform.position;

            d.Ray = new Ray(eye, Vector3.up);
            d.Grip = true;
            d.Dragger.Tick(0.016f);
            Assert.IsFalse(d.Dragger.IsDragging, "pointing at nothing takes nothing");
            d.Grip = false;
            d.Dragger.Tick(0.016f);

            d.Hud.SetVisible(false);
            d.Ray = RayAt(eye, PanelPoint(d.Hud.Panel, 700f, 600f));
            d.Grip = true;
            d.Dragger.Tick(0.016f);
            Assert.IsFalse(d.Dragger.IsDragging, "a hidden panel is not there to be taken");
            d.Grip = false;
            d.Dragger.Tick(0.016f);
            d.Hud.SetVisible(true);

            d.Ray = RayAt(eye, PanelPoint(d.Hud.Panel, 700f, 600f));
            d.Grip = true;
            d.Dragger.Tick(0.016f);
            float before = Vector3.Distance(eye, d.Hud.transform.position);
            d.Push = 1f;
            for (int i = 0; i < 30; i++) d.Dragger.Tick(0.05f);
            Assert.Greater(Vector3.Distance(eye, d.Hud.transform.position), before + 0.3f, "stick forward pushes it away");
            d.Push = -1f;
            for (int i = 0; i < 200; i++) d.Dragger.Tick(0.05f);
            Assert.GreaterOrEqual(d.Hud.transform.position.y, PanelDragger.MinHeight - 1e-3f, "never under the floor");
        }

        // ---------- The controller the user sees in his hand ----------

        [Test]
        public void TheControllerModel_HasTheParts_OfAQuestTouchController()
        {
            var parent = new GameObject("Hand");
            Track(parent);
            Transform model = VrRig.CreateControllerModel(parent.transform, "Right");

            string[] names = model.GetComponentsInChildren<Transform>().Select(t => t.name).ToArray();
            foreach (string part in new[] { "Handle", "Head", "FacePlate", "StickCap", "ButtonLower", "ButtonUpper", "Trigger" })
                CollectionAssert.Contains(names, part);
            Assert.IsEmpty(model.GetComponentsInChildren<Collider>(), "the pointing ray goes through the controller, it never hits it");
            Assert.IsNull(model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Tip"), "no ball on a stick any more");
        }

        [Test]
        public void TheTwoControllers_AreMirrorImages_StickInsideAndButtonsOutside()
        {
            var parent = new GameObject("Hands");
            Track(parent);
            Transform left = VrRig.CreateControllerModel(parent.transform, "L", left: true);
            Transform right = VrRig.CreateControllerModel(parent.transform, "R", left: false);

            Vector3 Part(Transform model, string name) => model.GetComponentsInChildren<Transform>().First(t => t.name == name).position;
            Assert.Greater(Part(left, "StickCap").x, Part(left, "ButtonUpper").x, "left hand: the stick is on the side of the other hand, the buttons outside");
            Assert.Less(Part(right, "StickCap").x, Part(right, "ButtonUpper").x, "right hand: the other way round");
        }

        [Test]
        public void OnARealController_TheHandleIsInThePalm_AndTheRayStartsAtTheFrontOfTheHead()
        {
            var parent = new GameObject("Hand");
            Track(parent);
            Transform model = VrRig.CreateControllerModel(parent.transform, "R", gripFrame: true);

            Transform Find(string name) => model.GetComponentsInChildren<Transform>().First(t => t.name == name);
            Assert.AreEqual(0f, Find("Handle").position.magnitude, 1e-4f, "the grip pose is in the palm, on the handle");

            // The ray starts at the origin of the body frame and goes along its Z axis, which is the grip turned by the aim pitch.
            Transform body = Find("Body");
            Quaternion aim = Quaternion.Euler(XrHand.GripToAimPitchDegrees, 0f, 0f);
            Assert.AreEqual(1f, Quaternion.Dot(aim, body.localRotation), 1e-4f);
            Assert.Greater(Find("Head").position.z, Find("Handle").position.z - 0.05f, "the head is up front, above the handle");
            Assert.Greater(Find("Head").position.y - Find("Handle").position.y, 0.0f, "and above it");
        }

        // ---------- Simulated VR (the Editor, no headset) ----------

        private readonly System.Collections.Generic.List<GameObject> extras = new System.Collections.Generic.List<GameObject>();

        // The open scene has a main camera of its own. Tests that need Camera.main to be their camera switch the others off.
        private readonly System.Collections.Generic.List<Camera> hiddenCameras = new System.Collections.Generic.List<Camera>();

        private void MakeThisTheOnlyMainCamera(Camera keep)
        {
            foreach (Camera other in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (other == keep || !other.enabled || !other.CompareTag("MainCamera")) continue;
                other.enabled = false;
                hiddenCameras.Add(other);
            }
        }

        [TearDown]
        public void TearDownExtras()
        {
            foreach (GameObject extra in extras) if (extra != null) Object.DestroyImmediate(extra);
            extras.Clear();
            foreach (Camera camera in hiddenCameras) if (camera != null) camera.enabled = true;
            hiddenCameras.Clear();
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
            MakeThisTheOnlyMainCamera(camera);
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

            // The two jumps work without a headset: they move the screen camera.
            PanelButton OnPanel(string text) => bootstrap.Hud.Panel.Buttons.First(b => b.Text == text);
            OnPanel("Computador").Click();
            Vector3 toScreen = environment.ComputerScreen.position - camera.transform.position;
            toScreen.y = 0f;
            Assert.AreEqual(VrStations.ComputerDistance, toScreen.magnitude, 0.05f);

            // The panel comes along, to the left of the new view, and farther to the left at the computer.
            float PanelAngle()
            {
                Vector3 toHud = bootstrap.Hud.transform.position - camera.transform.position;
                toHud.y = 0f;
                return Vector3.SignedAngle(Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up), toHud, Vector3.up);
            }
            Assert.AreEqual(VrHud.SideYawAtComputer, PanelAngle(), 0.5f);

            OnPanel("Bancada").Click();
            Assert.AreEqual(VrHud.SideYaw, PanelAngle(), 0.5f);
            Assert.AreEqual(VrStations.Bench(environment).Position.z, camera.transform.position.z, 1e-3f);
            Assert.AreEqual(1.55f, camera.transform.position.y, 1e-3f);
            Assert.IsFalse(bootstrap.Hud.Panel.Buttons.Any(b => b.Text == "Teleporte"), "teleporting needs the controllers, so it is left out");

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
