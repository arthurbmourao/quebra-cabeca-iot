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
            leftVisual = CreateControllerModel(transform, "LeftController");
            rightVisual = CreateControllerModel(transform, "RightController");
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

        private static void PlaceHand(XrHand hand, Transform visual)
        {
            bool tracked = hand.TryGetGripPose(out Vector3 position, out Quaternion rotation);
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

        // ---------- Controllers ----------

        /// <summary>A simple model of a Touch controller, made of a few shapes, with its forward axis along the pointing direction.</summary>
        public static Transform CreateControllerModel(Transform parent, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            Material body = MaterialFactory.Get(new Color(0.12f, 0.13f, 0.16f), 0.1f, 0.5f);
            Material accent = MaterialFactory.Get(new Color(0.3f, 0.75f, 1f), 0f, 0.4f);
            // The handle, tilted like the real one, and the tracking ring at the top.
            GameObject handle = ProceduralShapes.Box("Handle", root, new Vector3(0f, 0f, 0.02f), new Vector3(0.032f, 0.028f, 0.115f), body);
            handle.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            ProceduralShapes.Sphere("Tip", root, new Vector3(0f, 0.012f, 0.085f), 0.014f, accent);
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
