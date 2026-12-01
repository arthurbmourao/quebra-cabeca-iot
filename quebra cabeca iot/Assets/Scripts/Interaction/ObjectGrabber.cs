using System;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Connects the pointer to the objects: it finds what the user points at, tints it, and when the grab button
    /// is pressed it starts carrying it. While an object is carried it passes the pointer ray and the rotation requests
    /// to it, and drops it when the button is released.
    /// It does not know how components snap or how cables connect. That belongs to <see cref="IGrabbable"/> objects.
    /// Put it on the camera object, next to an <see cref="IPointerInput"/> implementation.
    /// </summary>
    public class ObjectGrabber : MonoBehaviour
    {
        private const float MaxDistance = 20f;

        [SerializeField] private Camera viewCamera;

        private IPointerInput input;
        private IGrabbable hovered;
        private IGrabbable carried;

        /// <summary>
        /// Optional check for screen areas that belong to the interface (buttons, panels). While the pointer is over one,
        /// nothing is hovered or picked up. It does not stop an object that is already being carried.
        /// </summary>
        public Func<Vector2, bool> PointerBlocker { get; set; }

        /// <summary>
        /// Like <see cref="PointerBlocker"/>, but it receives the pointing ray, so it also works for a VR controller. The world
        /// panels use it: while the ray crosses a panel, nothing behind the panel is hovered or picked up.
        /// </summary>
        public Func<Ray, bool> RayBlocker { get; set; }

        /// <summary>What the pointer is over, or null.</summary>
        public IGrabbable Hovered => hovered;

        /// <summary>What the user is carrying, or null.</summary>
        public IGrabbable Carried => carried;

        private void Start()
        {
            input = GetComponent<IPointerInput>();
            if (input == null)
                Debug.LogWarning("ObjectGrabber: no IPointerInput found on this GameObject. Nothing can be picked up.", this);
            if (viewCamera == null) viewCamera = GetComponent<Camera>();
            if (viewCamera == null) viewCamera = Camera.main;
        }

        /// <summary>
        /// Replaces the pointer after Start, for example with the VR controller when a headset is detected.
        /// Anything being carried is dropped first, so no object stays stuck to the old pointer.
        /// </summary>
        public void SetInput(IPointerInput pointer)
        {
            if (carried != null)
            {
                carried.EndCarry();
                carried = null;
            }
            SetHovered(null);
            input = pointer;
        }

        private void Update()
        {
            if (input == null || viewCamera == null) return;

            // A controller knows its own ray. The mouse only has a position on the screen, which the camera turns into a ray.
            Ray ray;
            if (input is IRayProvider provider)
            {
                if (!provider.TryGetRay(out ray))
                {
                    // The controller lost tracking: nothing is pointed at, and a carried object is let go.
                    if (carried != null)
                    {
                        carried.EndCarry();
                        carried = null;
                    }
                    SetHovered(null);
                    return;
                }
            }
            else
            {
                ray = viewCamera.ScreenPointToRay(input.ScreenPosition);
            }

            if (carried == null && IsBlocked(input, ray))
            {
                SetHovered(null);
                return;
            }
            Tick(input, ray);
        }

        private bool IsBlocked(IPointerInput pointer, Ray ray)
        {
            if (PointerBlocker != null && PointerBlocker(pointer.ScreenPosition)) return true;
            return RayBlocker != null && RayBlocker(ray);
        }

        private void OnDisable()
        {
            if (carried != null)
            {
                carried.EndCarry();
                carried = null;
            }
            SetHovered(null);
        }

        /// <summary>One step of the interaction. Update calls it every frame. Public so it can be tested with fake input.</summary>
        public void Tick(IPointerInput pointer, Ray ray)
        {
            if (carried != null)
            {
                carried.UpdateCarry(ray);

                float turn = pointer.RotateDegrees;
                if (Mathf.Abs(turn) > 0f) carried.Rotate(turn);

                if (pointer.GrabReleased || !pointer.GrabHeld)
                {
                    carried.EndCarry();
                    carried = null;
                }
                return;
            }

            // While the camera is being turned, the pointer is not used for picking.
            if (pointer.CameraLookActive)
            {
                SetHovered(null);
                return;
            }

            SetHovered(FindGrabbable(ray));
            if (pointer.GrabPressed && hovered != null)
            {
                carried = hovered;
                SetHovered(null);
                carried.BeginCarry(ray);
            }
        }

        /// <summary>
        /// The nearest object the user can pick up along the ray. Fixed objects such as the traffic light are
        /// seen through, so a component installed inside it can still be picked. Any other solid thing blocks the ray.
        /// </summary>
        public static IGrabbable FindGrabbable(Ray ray)
        {
            // Cable plugs and components may have moved earlier in this same frame.
            Physics.SyncTransforms();
            RaycastHit[] hits = Physics.RaycastAll(ray, MaxDistance);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                IGrabbable grabbable = hit.collider.GetComponentInParent<IGrabbable>();
                if (grabbable == null) return null; // the bench, a wall or the floor is in the way
                if (grabbable.CanGrab) return grabbable;
            }
            return null;
        }

        private void SetHovered(IGrabbable next)
        {
            if (ReferenceEquals(next, hovered)) return;
            hovered?.SetHover(false);
            hovered = next;
            hovered?.SetHover(true);
        }
    }
}
