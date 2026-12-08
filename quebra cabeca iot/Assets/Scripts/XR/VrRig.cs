using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace IoTLab
{
    /// <summary>
    /// The user's body in the lab when wearing the headset: an origin object on the floor, the camera as a child that follows the
    /// head, two controller models that follow the hands, and the pointing ray with its small dot.
    /// Moving the user around the room means moving this object (see <see cref="VrLocomotion"/>), never the camera itself.
    /// It is created in code, like the rest of the lab, by <see cref="LabBootstrap"/> when a headset is active.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class VrRig : MonoBehaviour
    {
        private const float RayDefaultLength = 3f;
        private const float RayWidth = 0.004f;
        private const float ReticleRadius = 0.007f;

        private InputAction headPosition;
        private InputAction headRotation;
        private Transform leftVisual;
        private Transform rightVisual;
        private LineRenderer rayLine;
        private Transform reticle;

        /// <summary>The camera that shows the world in the headset.</summary>
        public Camera Head { get; private set; }

        public XrHand Left { get; private set; }

        public XrHand Right { get; private set; }

        /// <summary>The eye height of a seated user, in meters above the floor. A seated user is lifted to it, so the bench is where it should be.</summary>
        public const float SeatedEyeHeight = 1.45f;

        /// <summary>True once the headset has given the position of the head. Before that the camera is where it was created.</summary>
        public bool HasTracking { get; private set; }

        /// <summary>True while the user is seated, which lifts the whole rig (see <see cref="SetSeated"/>).</summary>
        public bool Seated { get; private set; }

        /// <summary>When set, the ray stops on the first world panel it points at.</summary>
        public WorldPanelPointer PanelPointer { get; set; }

        /// <summary>Creates the rig and makes <paramref name="camera"/> its head.</summary>
        public static VrRig Create(Camera camera)
        {
            var go = new GameObject("VR Rig");
            VrRig rig = go.AddComponent<VrRig>();
            rig.Build(camera);
            return rig;
        }

        private void Build(Camera camera)
        {
            Head = camera;
            // The controllers are held close to the body. The default near plane of 0.3 m would cut them off.
            camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, 0.05f);

            // The origin stands on the floor, under where the camera was and facing the same way.
            Vector3 cameraPosition = camera.transform.position;
            transform.SetPositionAndRotation(new Vector3(cameraPosition.x, 0f, cameraPosition.z),
                Quaternion.Euler(0f, camera.transform.eulerAngles.y, 0f));
            camera.transform.SetParent(transform, false);
            camera.transform.localPosition = Vector3.zero;
            camera.transform.localRotation = Quaternion.identity;

            headPosition = new InputAction("HeadPosition", InputActionType.Value);
            headPosition.AddBinding("<XRHMD>/centerEyePosition");
            headPosition.AddBinding("<XRHMD>/devicePosition");
            headPosition.Enable();
            headRotation = new InputAction("HeadRotation", InputActionType.Value);
            headRotation.AddBinding("<XRHMD>/centerEyeRotation");
            headRotation.AddBinding("<XRHMD>/deviceRotation");
            headRotation.Enable();

            Left = new XrHand(false);
            Right = new XrHand(true);
            leftVisual = CreateControllerModel(transform, "LeftController", left: true);
            rightVisual = CreateControllerModel(transform, "RightController", left: false);
            BuildRay();

            UseFloorOrigin();
            Application.onBeforeRender += OnBeforeRender;
        }

        private void OnDestroy()
        {
            Application.onBeforeRender -= OnBeforeRender;
            headPosition?.Dispose();
            headRotation?.Dispose();
            Left?.Dispose();
            Right?.Dispose();
        }

        private void Update()
        {
            ApplyPoses();
            UpdateRay();
        }

        private void OnBeforeRender()
        {
            ApplyPoses();
        }

        /// <summary>Puts the camera and the controller models where the headset says the head and the hands are.</summary>
        private void ApplyPoses()
        {
            if (Head == null) return;
            if (headRotation.controls.Count > 0)
            {
                Quaternion rotation = headRotation.ReadValue<Quaternion>();
                if (rotation.x != 0f || rotation.y != 0f || rotation.z != 0f || rotation.w != 0f)
                {
                    Head.transform.localRotation = rotation;
                    if (headPosition.controls.Count > 0)
                    {
                        Head.transform.localPosition = headPosition.ReadValue<Vector3>();
                        HasTracking = true;
                    }
                }
            }
            PlaceHand(Left, leftVisual);
            PlaceHand(Right, rightVisual);
        }

        /// <summary>
        /// The model follows the aim pose, the same pose the ray starts from, so the ray always comes out of the front of the controller
        /// that is drawn. The grip pose is only a fallback inside <see cref="XrHand.TryGetAimPose"/>.
        /// </summary>
        private static void PlaceHand(XrHand hand, Transform visual)
        {
            bool tracked = hand.TryGetAimPose(out Vector3 position, out Quaternion rotation);
            if (visual.gameObject.activeSelf != tracked) visual.gameObject.SetActive(tracked);
            if (!tracked) return;
            visual.localPosition = position;
            visual.localRotation = rotation;
        }

        // ---------- Placing the user ----------

        /// <summary>
        /// Moves the rig so that the head is over <paramref name="floorPoint"/> (only the horizontal position counts) and, when a yaw is given,
        /// looks that way. The head keeps its place inside the play area, so the user does not slide away from where he stands in the room.
        /// This is what teleporting and the jumps to the stations do.
        /// </summary>
        public void PlaceHead(Vector3 floorPoint, float? headYawDegrees = null)
        {
            if (headYawDegrees.HasValue)
            {
                float delta = Mathf.DeltaAngle(HeadYaw(), headYawDegrees.Value);
                transform.RotateAround(Head.transform.position, Vector3.up, delta);
            }
            Vector3 move = floorPoint - Head.transform.position;
            move.y = 0f;
            transform.position += move;
        }

        /// <summary>The direction the head looks, in degrees around the vertical axis.</summary>
        public float HeadYaw()
        {
            Vector3 forward = Vector3.ProjectOnPlane(Head.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Head.transform.up, Vector3.up);
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Seated mode for users who cannot or do not want to stand: the rig is lifted so that the eyes are at <see cref="SeatedEyeHeight"/>.
        /// The headset measures from the floor, so without this a seated user would see the bench at chest height.
        /// </summary>
        public void SetSeated(bool seated)
        {
            if (seated == Seated) return;
            Seated = seated;
            float lift = seated ? Mathf.Clamp(SeatedEyeHeight - Head.transform.localPosition.y, 0f, 0.8f) : 0f;
            Vector3 position = transform.position;
            position.y = lift;
            transform.position = position;
        }

        // ---------- Tracking space ----------

        /// <summary>Asks the headset to measure heights from the floor, so the bench is at the height of a real bench.</summary>
        private static void UseFloorOrigin()
        {
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (XRInputSubsystem subsystem in subsystems)
                subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
        }

        /// <summary>A line about the state of the hands, for the device log: tracking, poses and where the models are.</summary>
        public string Describe()
        {
            string Hand(string name, XrHand hand, Transform visual)
            {
                bool aim = hand.TryGetAimPose(out Vector3 aimPosition, out _);
                bool grip = hand.TryGetGripPose(out _, out _);
                int renderers = visual != null ? visual.GetComponentsInChildren<Renderer>(true).Length : -1;
                string where = visual != null ? visual.position.ToString("F2") : "-";
                return $"{name}: tracked={hand.IsTracked} aim={aim} grip={grip} modelActive={(visual != null && visual.gameObject.activeSelf)} renderers={renderers} at {where}";
            }
            return $"head {Head.transform.position:F2} tracking={HasTracking} | {Hand("L", Left, leftVisual)} | {Hand("R", Right, rightVisual)}";
        }

        // ---------- Controllers ----------

        // The model is drawn in the frame of the pointing ray: +Z is where the ray goes, +Y is up, and the origin is where the ray starts,
        // at the front of the head of the controller. The handle leans back and down from there, like in the real one.
        private const float HandleLeanDegrees = 30f;   // from vertical, the top of the handle leaning toward the front
        private static readonly Vector3 HandleCenter = new Vector3(0f, -0.065f, -0.07f);
        private static readonly Vector3 HeadCenter = new Vector3(0f, -0.012f, -0.035f);

        /// <summary>
        /// A model of a Meta Quest Touch controller (the Quest 3 one, without the tracking ring): light grey body, a rounded head with a dark
        /// face plate on top that holds the thumbstick and the two face buttons, a trigger at the front of the handle, and the handle below.
        /// The user sees the same controller in the virtual hand as in the real one, so he knows where the trigger and the buttons are.
        /// </summary>
        /// <param name="left">The left one has the X and Y buttons on the right of the stick, the right one has A and B on the left of it.</param>
        /// <param name="gripFrame">True when the parent follows the grip pose of the headset (the real controllers). False when the parent
        /// already points along the ray (the simulated hands).</param>
        public static Transform CreateControllerModel(Transform parent, string name, bool left = false, bool gripFrame = false)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            // The body is built in the frame of the ray. With a grip pose the whole body is turned to the ray's frame and moved so that
            // the handle, not the tip, is in the palm.
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            if (gripFrame)
            {
                body.localRotation = Quaternion.Euler(XrHand.GripToAimPitchDegrees, 0f, 0f);
                body.localPosition = -(body.localRotation * HandleCenter);
            }

            Material shell = MaterialFactory.Get(new Color(0.7f, 0.71f, 0.74f), 0f, 0.5f);
            Material plate = MaterialFactory.Get(new Color(0.1f, 0.1f, 0.11f), 0.1f, 0.5f);
            Material rubber = MaterialFactory.Get(new Color(0.05f, 0.05f, 0.06f), 0f, 0.3f);
            Material button = MaterialFactory.Get(new Color(0.45f, 0.46f, 0.5f), 0.1f, 0.5f);

            // Handle: a cylinder along the lean of the handle.
            GameObject handle = ProceduralShapes.Cylinder("Handle", body, HandleCenter, 0.0165f, 0.1f, shell);
            handle.transform.localRotation = Quaternion.Euler(HandleLeanDegrees, 0f, 0f);

            // Head: a rounded puck, wider than the handle, with a flat top for the face plate.
            GameObject head = ProceduralShapes.Cylinder("Head", body, HeadCenter, 0.5f, 1f, shell);
            head.transform.localScale = new Vector3(0.062f, 0.016f, 0.088f);

            // Face plate on top of the head, tilted toward the user. Stick and buttons sit on it.
            var face = new GameObject("Face").transform;
            face.SetParent(body, false);
            face.localPosition = new Vector3(0f, HeadCenter.y + 0.016f + 0.003f, HeadCenter.z - 0.004f);
            face.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            GameObject faceplate = ProceduralShapes.Cylinder("FacePlate", face, Vector3.zero, 0.026f, 0.006f, plate);
            faceplate.transform.localScale = new Vector3(0.052f, 0.003f, 0.062f);

            // The thumbstick is on the inner side (toward the other hand), the two buttons on the outer side.
            float inner = left ? 1f : -1f;
            ProceduralShapes.Cylinder("StickBase", face, new Vector3(inner * 0.006f, 0.004f, 0.008f), 0.0105f, 0.003f, rubber);
            ProceduralShapes.Cylinder("StickStem", face, new Vector3(inner * 0.006f, 0.009f, 0.008f), 0.0045f, 0.011f, rubber);
            ProceduralShapes.Cylinder("StickCap", face, new Vector3(inner * 0.006f, 0.0155f, 0.008f), 0.0095f, 0.004f, rubber);
            float outer = -inner;
            ProceduralShapes.Cylinder("ButtonLower", face, new Vector3(outer * 0.013f, 0.0045f, -0.008f), 0.0058f, 0.004f, button);
            ProceduralShapes.Cylinder("ButtonUpper", face, new Vector3(outer * 0.013f, 0.0045f, 0.014f), 0.0058f, 0.004f, button);

            // Trigger: a lever on the front of the handle, just under the head.
            GameObject trigger = ProceduralShapes.Box("Trigger", body, new Vector3(0f, -0.047f, -0.037f), new Vector3(0.016f, 0.04f, 0.012f), shell);
            trigger.transform.localRotation = Quaternion.Euler(HandleLeanDegrees - 8f, 0f, 0f);
            return root;
        }

        private void BuildRay()
        {
            var rayObject = new GameObject("PointerRay");
            rayObject.transform.SetParent(transform, false);
            rayLine = rayObject.AddComponent<LineRenderer>();
            rayLine.useWorldSpace = true;
            rayLine.positionCount = 2;
            rayLine.startWidth = RayWidth;
            rayLine.endWidth = RayWidth * 0.5f;
            rayLine.sharedMaterial = MaterialFactory.GetGlowing(new Color(0.3f, 0.8f, 1f), 1.2f);
            rayLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rayLine.receiveShadows = false;
            rayLine.enabled = false;

            reticle = ProceduralShapes.Sphere("PointerDot", transform, Vector3.zero, ReticleRadius,
                MaterialFactory.GetGlowing(new Color(0.5f, 0.9f, 1f), 2f)).transform;
            reticle.gameObject.SetActive(false);
        }

        private void UpdateRay()
        {
            if (!Right.TryGetAimPose(out Vector3 position, out Quaternion rotation))
            {
                rayLine.enabled = false;
                reticle.gameObject.SetActive(false);
                return;
            }

            Vector3 origin = transform.TransformPoint(position);
            Vector3 direction = transform.rotation * rotation * Vector3.forward;
            float length = RayDefaultLength;
            bool hit = false;

            if (PanelPointer != null && PanelPointer.HitDistance < length)
            {
                length = PanelPointer.HitDistance;
                hit = true;
            }
            if (Physics.Raycast(origin, direction, out RaycastHit physicsHit, length))
            {
                length = physicsHit.distance;
                hit = true;
            }

            Vector3 end = origin + direction * length;
            rayLine.enabled = true;
            rayLine.SetPosition(0, origin);
            rayLine.SetPosition(1, end);
            reticle.gameObject.SetActive(hit);
            reticle.position = end;
        }
    }
}
