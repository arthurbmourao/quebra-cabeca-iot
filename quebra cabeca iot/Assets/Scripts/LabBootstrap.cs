using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace IoTLab
{
    /// <summary>
    /// Adds to the scene what is not saved in it: the lab computer where the ESP32 is programmed, the pointer that presses buttons on
    /// world panels, and the VR mode.
    /// It creates itself after the scene loads, so the scene file does not change. It does nothing in a scene without a lab.
    /// There are three ways the lab can run:
    ///   - With a headset (a Meta Quest, or the Editor with Quest Link): the VR rig with its two controllers, walking and panels.
    ///   - In the Editor with no headset: simulated VR. The two controllers are drawn and the right one follows the mouse, and the VR
    ///     panels replace the flat interface, so the lab looks as it does in the headset. F2 goes back to the plain screen mode.
    ///   - Anywhere else (a browser, a build for PC): the plain screen mode with mouse and keyboard, plus the computer.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class LabBootstrap : MonoBehaviour
    {
        /// <summary>How long after the start a headset can still be detected. The XR system may need a moment to start.</summary>
        private const float HeadsetDetectionSeconds = 8f;

        /// <summary>How long to wait for the headset to report where the head is before the user is placed at the bench anyway.</summary>
        private const float TrackingWaitSeconds = 3f;

        /// <summary>How long to wait for a headset before the Editor switches to simulated VR.</summary>
        private const float SimulationDelaySeconds = 1.5f;

        /// <summary>
        /// Lets the Editor switch to simulated VR when no headset is found. Tests of the plain screen mode turn it off.
        /// </summary>
        public static bool SimulatedVrEnabled = true;

        private ComponentSpawner spawner;
        private LabEnvironment environment;
        private InterfaceManager ui;
        private Camera viewCamera;
        private ObjectGrabber grabber;
        private WorldPanelPointer panelPointer;
        private bool autoSimulate;
        private bool startPlaced;
        private float vrStartTime;

        /// <summary>The computer where the ESP32 is programmed. Null when the room has no computer.</summary>
        public EspComputerPanel Computer { get; private set; }

        /// <summary>The VR rig of a real headset. Null while no headset is active.</summary>
        public VrRig Rig { get; private set; }

        /// <summary>The VR panel with the controls of the lab. Null in the plain screen mode.</summary>
        public VrHud Hud { get; private set; }

        /// <summary>The controllers drawn without a headset. Null unless simulated VR is on.</summary>
        public SimulatedHands Hands { get; private set; }

        /// <summary>Walking, jumping and turning of the headset user. Null while no headset is active.</summary>
        public VrLocomotion Locomotion { get; private set; }

        /// <summary>The point-and-teleport of the left controller. Null while no headset is active.</summary>
        public VrTeleport Teleport { get; private set; }

        public bool IsVr => Rig != null;

        public bool IsSimulatedVr => Hands != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateInScene()
        {
            if (FindAnyObjectByType<ComponentSpawner>() == null) return;
            if (FindAnyObjectByType<LabBootstrap>() != null) return;
            new GameObject("LabBootstrap").AddComponent<LabBootstrap>();
        }

        private void Start()
        {
            spawner = FindAnyObjectByType<ComponentSpawner>();
            if (spawner == null) return;
            spawner.Spawn(); // does nothing when it already ran

            environment = FindAnyObjectByType<LabEnvironment>();
            ui = FindAnyObjectByType<InterfaceManager>();
            viewCamera = Camera.main;
            if (viewCamera == null) return;
            grabber = viewCamera.GetComponent<ObjectGrabber>();

            LabContext context = spawner.Context;
            context.ComputerScreen = environment != null ? environment.ComputerScreen : null;

            panelPointer = viewCamera.gameObject.AddComponent<WorldPanelPointer>();
            panelPointer.Initialize(viewCamera.GetComponent<IPointerInput>(), viewCamera, grabber);
            if (grabber != null) grabber.RayBlocker = panelPointer.IsRayOverPanel;

            BuildComputer(context);

            autoSimulate = Application.isEditor && SimulatedVrEnabled;
            TryEnterVr();
        }

        private void Update()
        {
            if (viewCamera == null) return;

            // A headset can come up a moment after the start. If simulated VR is already on, it makes way for the real one.
            if (Rig == null && Time.unscaledTime < HeadsetDetectionSeconds && XRSettings.isDeviceActive)
            {
                SetSimulatedVr(false);
                TryEnterVr();
            }

            if (Rig != null)
            {
                PlaceAtBenchWhenTracked();
                LogRigState();
                return;
            }

            if (autoSimulate && !IsSimulatedVr && Time.unscaledTime >= SimulationDelaySeconds)
            {
                Debug.Log("Meta Quest: nenhum headset ativo. Ligando o VR simulado (F2 volta para a tela comum). " +
                          "Para usar o Quest de verdade no Editor, rode IoT Lab > Meta Quest 3 > Configure Project e abra o Quest Link.");
                SetSimulatedVr(true);
            }

            // F2 switches between the plain screen and simulated VR, in the Editor.
            if (Application.isEditor && Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame)
            {
                autoSimulate = false; // the user chose, so it is not turned on again by itself
                SetSimulatedVr(!IsSimulatedVr);
            }
        }

        private float nextRigLog;

        /// <summary>Writes the state of the controllers to the log every few seconds. It goes to the device log file, see <see cref="DeviceLog"/>.</summary>
        private void LogRigState()
        {
            if (Time.unscaledTime < nextRigLog) return;
            nextRigLog = Time.unscaledTime + (Time.unscaledTime < 60f ? 3f : 30f);
            Debug.Log("VR " + Rig.Describe());
        }

        // ---------- Where the user stands ----------

        /// <summary>
        /// The user starts at the bench, not where the desktop camera starts. The head position is only known once the headset is tracking, so
        /// this waits for it (or for a short time), and then places the head over the bench station.
        /// </summary>
        private void PlaceAtBenchWhenTracked()
        {
            if (startPlaced || environment == null) return;
            if (!Rig.HasTracking && Time.unscaledTime - vrStartTime < TrackingWaitSeconds) return;
            startPlaced = true;
            GoTo(VrStations.Bench(environment), VrHud.SideYaw);
        }

        /// <summary>Jumps to a station: the headset user is teleported, and the VR panel follows to the side of the new view.</summary>
        /// <param name="panelYaw">Where the VR panel goes, as an angle to the left of the new view. It depends on the station, so the panel never covers
        /// what the user came for.</param>
        private void GoTo(StationPose pose, float panelYaw)
        {
            if (Rig != null) Rig.PlaceHead(pose.Position, pose.Yaw);
            else MoveCameraTo(pose);
            if (Hud != null) Hud.PlaceAside(panelYaw);
        }

        private void GoToComputer()
        {
            if (VrStations.TryComputer(spawner.Context.ComputerScreen, out StationPose pose)) GoTo(pose, VrHud.SideYawAtComputer);
        }

        /// <summary>Simulated VR: the same jump, done by moving the screen camera to eye height.</summary>
        private void MoveCameraTo(StationPose pose)
        {
            const float eyeHeight = 1.55f;
            Vector3 position = new Vector3(pose.Position.x, eyeHeight, pose.Position.z);
            var controller = viewCamera.GetComponent<LabCameraController>();
            if (controller != null)
            {
                controller.TeleportTo(position, pose.Yaw);
                return;
            }
            viewCamera.transform.SetPositionAndRotation(position, Quaternion.Euler(12f, pose.Yaw, 0f));
        }

        // ---------- The computer ----------

        private void BuildComputer(LabContext context)
        {
            Transform screen = context.ComputerScreen;
            if (screen == null) return;

            // The program is shown on the screen of the monitor itself.
            Computer = EspComputerPanel.Create(context, transform);
            Computer.PlaceOn(screen);
        }

        // ---------- Simulated VR ----------

        private bool MouseRay(out Ray ray)
        {
            ray = default;
            if (viewCamera == null || Mouse.current == null) return false;
            ray = viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            return true;
        }

        /// <summary>Turns the Editor's simulated VR on or off. It does nothing while a real headset is in use.</summary>
        public void SetSimulatedVr(bool on)
        {
            if (viewCamera == null || ui == null || Rig != null || on == IsSimulatedVr) return;

            if (on)
            {
                ui.DrawGui = false; // the VR panels draw the same controls
                Hands = SimulatedHands.Create(viewCamera);
                // Without a headset only the two jumps exist: teleporting and the posture need the controllers and the tracking.
                var navigation = new VrNavigation
                {
                    GoToBench = () => GoTo(VrStations.Bench(environment), VrHud.SideYaw),
                    GoToComputer = GoToComputer
                };
                Hud = VrHud.Create(ui, viewCamera.transform, () => Keyboard.current != null && Keyboard.current.yKey.wasPressedThisFrame, simulatedVr: true, nav: navigation,
                    togglePressed: () => Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame);
                // Without controllers: the middle mouse button takes the panel anywhere, the left one takes it off the buttons.
                PanelDragger.Create(Hud.gameObject, Hud.Panel, viewCamera.transform, MouseRay,
                    () => Mouse.current != null && Mouse.current.middleButton.isPressed,
                    () => Mouse.current != null && Mouse.current.leftButton.isPressed);
            }
            else
            {
                ui.DrawGui = true;
                if (Hands != null) Remove(Hands.gameObject);
                if (Hud != null) Remove(Hud.gameObject);
                Hands = null;
                Hud = null;
            }
        }

        private static void Remove(GameObject go)
        {
            // Destroy is not allowed in Edit Mode, which is where the tests of this class run.
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        // ---------- Headset ----------

        private void TryEnterVr()
        {
            if (Rig != null || ui == null || viewCamera == null || !XRSettings.isDeviceActive) return;

            ui.DrawGui = false; // the headset cannot show the flat interface

            Disable<LabCameraController>();
            Disable<KeyboardMouseInput>();
            Disable<MousePointerInput>();

            Rig = VrRig.Create(viewCamera);

            var controller = viewCamera.gameObject.AddComponent<VrControllerInput>();
            controller.Initialize(Rig.Right, Rig.transform);
            if (grabber != null) grabber.SetInput(controller);
            panelPointer.SetInput(controller);
            Rig.PanelPointer = panelPointer;

            Locomotion = Rig.gameObject.AddComponent<VrLocomotion>();
            Locomotion.Initialize(Rig, environment);
            Teleport = Rig.gameObject.AddComponent<VrTeleport>();
            Teleport.Initialize(Rig, Locomotion);
            vrStartTime = Time.unscaledTime;

            var navigation = new VrNavigation
            {
                GoToBench = () => GoTo(VrStations.Bench(environment), VrHud.SideYaw),
                GoToComputer = GoToComputer,
                MovementLabel = () => Locomotion.Mode == VrLocomotion.MoveMode.Teleport ? "Teleporte" : "Contínuo",
                ToggleMovement = () => Locomotion.Mode = Locomotion.Mode == VrLocomotion.MoveMode.Teleport ? VrLocomotion.MoveMode.Smooth : VrLocomotion.MoveMode.Teleport,
                PostureLabel = () => Rig.Seated ? "Sentado" : "Em pé",
                TogglePosture = () => Rig.SetSeated(!Rig.Seated)
            };
            Hud = VrHud.Create(ui, Rig.Head.transform, () => Rig.Left.SecondaryPressedThisFrame, nav: navigation,
                togglePressed: () => Rig.Left.PrimaryPressedThisFrame);
            // The panel can be taken with the grip button (or the trigger, off the buttons) and carried anywhere. The right stick pushes it away or pulls it closer.
            PanelDragger.Create(Hud.gameObject, Hud.Panel, Rig.Head.transform, controller.TryGetRay,
                () => Rig.Right.GripHeld, () => Rig.Right.TriggerHeld, () => Rig.Right.Stick.y);
        }

        private void Disable<T>() where T : Behaviour
        {
            T component = viewCamera.GetComponent<T>();
            if (component != null) component.enabled = false;
        }
    }
}
