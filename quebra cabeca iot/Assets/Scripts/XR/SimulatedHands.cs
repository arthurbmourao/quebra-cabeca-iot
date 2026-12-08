using UnityEngine;
using UnityEngine.InputSystem;

namespace IoTLab
{
    /// <summary>
    /// The two Touch controllers and the pointing ray, shown without a headset. It is for working in the Editor: the right controller
    /// aims at whatever the mouse cursor points at, and the left one hangs at the side, so the lab looks like it does in the headset
    /// and the VR panels can be tried with the mouse.
    /// It only draws. The mouse and keyboard keep doing the picking and the walking, as in the normal screen mode.
    /// </summary>
    public sealed class SimulatedHands : MonoBehaviour
    {
        private const float DefaultRayLength = 3f;
        private const float MaxRayLength = 20f;

        // Where the hands rest, relative to the camera: to each side, a little low, in front of the face.
        private static readonly Vector3 LeftOffset = new Vector3(-0.22f, -0.28f, 0.45f);
        private static readonly Vector3 RightOffset = new Vector3(0.22f, -0.28f, 0.45f);

        private Camera head;
        private Transform leftHand;
        private Transform rightHand;
        private LineRenderer rayLine;
        private Transform dot;

        public Transform Left => leftHand;

        public Transform Right => rightHand;

        /// <summary>How long the drawn ray is, in meters. It stops where it hits something.</summary>
        public float RayLength { get; private set; }

        public static SimulatedHands Create(Camera camera)
        {
            var go = new GameObject("SimulatedHands");
            var hands = go.AddComponent<SimulatedHands>();
            hands.Build(camera);
            return hands;
        }

        private void Build(Camera camera)
        {
            head = camera;
            leftHand = VrRig.CreateControllerModel(transform, "LeftController", left: true);
            rightHand = VrRig.CreateControllerModel(transform, "RightController", left: false);

            rayLine = new GameObject("PointerRay").AddComponent<LineRenderer>();
            rayLine.transform.SetParent(transform, false);
            rayLine.useWorldSpace = true;
            rayLine.positionCount = 2;
            rayLine.startWidth = 0.004f;
            rayLine.endWidth = 0.002f;
            rayLine.sharedMaterial = MaterialFactory.GetGlowing(new Color(0.3f, 0.8f, 1f), 1.2f);
            rayLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rayLine.receiveShadows = false;

            dot = ProceduralShapes.Sphere("PointerDot", transform, Vector3.zero, 0.007f,
                MaterialFactory.GetGlowing(new Color(0.5f, 0.9f, 1f), 2f)).transform;
            dot.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (head == null) return;
            Ray cursor = Mouse.current != null
                ? head.ScreenPointToRay(Mouse.current.position.ReadValue())
                : new Ray(head.transform.position, head.transform.forward);
            Aim(cursor);
        }

        /// <summary>Puts the hands next to the camera and points the right one at what the cursor ray hits.</summary>
        public void Aim(Ray cursor)
        {
            Transform view = head.transform;
            leftHand.SetPositionAndRotation(view.TransformPoint(LeftOffset), view.rotation);

            float distance = DistanceToTarget(cursor, out bool hit);
            Vector3 target = cursor.GetPoint(distance);
            Vector3 origin = view.TransformPoint(RightOffset);
            Vector3 direction = target - origin;
            if (direction.sqrMagnitude < 1e-6f) direction = view.forward;

            rightHand.SetPositionAndRotation(origin, Quaternion.LookRotation(direction.normalized, view.up));

            // The ray ends at the target. The hand is closer to the camera than the target, so the length is measured from the hand.
            RayLength = direction.magnitude;
            rayLine.SetPosition(0, origin);
            rayLine.SetPosition(1, target);
            dot.gameObject.SetActive(hit);
            dot.position = target;
        }

        /// <summary>How far along the cursor ray the first thing is: a world panel or a solid object. Otherwise a default distance.</summary>
        private static float DistanceToTarget(Ray cursor, out bool hit)
        {
            float best = DefaultRayLength;
            hit = false;

            if (Physics.Raycast(cursor, out RaycastHit physicsHit, MaxRayLength))
            {
                best = physicsHit.distance;
                hit = true;
            }
            foreach (WorldPanel panel in WorldPanel.All)
            {
                // A panel in front of the first solid object is what the user points at.
                if (panel.Raycast(cursor, MaxRayLength, out float panelDistance, out _) && (!hit || panelDistance < best))
                {
                    best = panelDistance;
                    hit = true;
                }
            }
            return best;
        }
    }
}
