using System;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Lets the user take the VR panel and carry it wherever he wants. He points at the panel and holds the grip button (the side button
    /// of the controller) to take it from anywhere on it, or holds the trigger on a part of the panel that is not a button. While it is
    /// held, the panel follows the ray and keeps facing him. The thumbstick pushes it away or pulls it closer. Letting go leaves it there.
    /// </summary>
    public sealed class PanelDragger : MonoBehaviour
    {
        /// <summary>How close and how far the panel can be carried, in meters from the head.</summary>
        public const float MinDistance = 0.45f, MaxDistance = 3f;

        /// <summary>Lowest and highest point of the panel center, in meters above the floor.</summary>
        public const float MinHeight = 0.5f, MaxHeight = 2.3f;

        /// <summary>How fast the thumbstick pushes or pulls the panel, in meters per second at full tilt.</summary>
        public const float PushSpeed = 1.2f;

        /// <summary>Gives the pointing ray of the user. False when there is none.</summary>
        public delegate bool RayGetter(out Ray ray);

        private WorldPanel panel;
        private Transform head;
        private RayGetter getRay;
        private Func<bool> gripHeld;
        private Func<bool> triggerHeld;
        private Func<float> pushInput;

        private bool dragging;
        private bool dragWithGrip;
        private bool wasGrip, wasTrigger;
        private float distance;
        private Vector3 grabOffset; // where the panel was taken, in the local space of this object

        /// <summary>True while the panel is being carried.</summary>
        public bool IsDragging => dragging;

        public static PanelDragger Create(GameObject owner, WorldPanel panel, Transform head, RayGetter rayGetter,
            Func<bool> gripHeld, Func<bool> triggerHeld, Func<float> pushInput = null)
        {
            var dragger = owner.AddComponent<PanelDragger>();
            dragger.panel = panel;
            dragger.head = head;
            dragger.getRay = rayGetter;
            dragger.gripHeld = gripHeld;
            dragger.triggerHeld = triggerHeld;
            dragger.pushInput = pushInput;
            return dragger;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>One step. Public so tests can drive it with a fake ray and fake buttons.</summary>
        public void Tick(float deltaTime)
        {
            bool grip = gripHeld != null && gripHeld();
            bool trigger = triggerHeld != null && triggerHeld();
            bool gripStarted = grip && !wasGrip;
            bool triggerStarted = trigger && !wasTrigger;
            wasGrip = grip;
            wasTrigger = trigger;

            Ray ray = default;
            bool hasRay = getRay != null && getRay(out ray);

            if (!dragging)
            {
                if (!hasRay || panel == null || !panel.IsVisible) return;
                if (!gripStarted && !triggerStarted) return;
                if (!panel.Raycast(ray, WorldPanelPointer.MaxDistance, out float hit, out Vector2 point)) return;
                // The trigger is for clicking buttons. It only takes the panel from a place that is not a button.
                if (!gripStarted && panel.ButtonAt(point) != null) return;
                Begin(ray, hit, gripStarted);
                return;
            }

            bool stillHolding = dragWithGrip ? grip : trigger;
            if (!stillHolding || !hasRay || panel == null || !panel.IsVisible)
            {
                dragging = false;
                return;
            }
            Follow(ray, deltaTime);
        }

        private void Begin(Ray ray, float hitDistance, bool withGrip)
        {
            dragging = true;
            dragWithGrip = withGrip;
            distance = Mathf.Clamp(hitDistance, MinDistance, MaxDistance);
            // Remember which part of the panel is under the ray, so it does not jump to put its center on the ray.
            grabOffset = transform.InverseTransformPoint(ray.GetPoint(hitDistance));
        }

        private void Follow(Ray ray, float deltaTime)
        {
            if (pushInput != null) distance = Mathf.Clamp(distance + pushInput() * PushSpeed * deltaTime, MinDistance, MaxDistance);

            Vector3 target = ray.GetPoint(distance);
            Quaternion rotation = transform.rotation;
            Vector3 position = target - rotation * grabOffset;
            // The panel turns to face the user, so the part that was taken stays under the ray while it turns.
            for (int i = 0; i < 2; i++)
            {
                Vector3 away = Vector3.ProjectOnPlane(position - head.position, Vector3.up);
                if (away.sqrMagnitude > 1e-4f) rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
                position = target - rotation * grabOffset;
            }
            position.y = Mathf.Clamp(position.y, MinHeight, MaxHeight);
            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
