using System;
using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    public enum MessageKind
    {
        Info,
        Success,
        Warning,
        Error
    }

    /// <summary>
    /// What the interactive objects share: the circuit they report to, the bench dimensions, the lists of snap points
    /// and connection points, and a channel to send messages to the user.
    /// One instance is created by <see cref="ComponentSpawner"/> and handed to every component and cable.
    /// </summary>
    public sealed class LabContext
    {
        /// <summary>Largest distance from the pointer ray to a pin or jack that still counts as pointing at it, in meters.</summary>
        public const float PointRadius = 0.009f;

        /// <summary>Largest horizontal distance from the pointer to a breadboard hole that still counts, in meters.</summary>
        public const float HoleRadius = 0.006f;

        /// <summary>Height above the bench of a plug that is being carried, in meters.</summary>
        public const float PlugHoverHeight = 0.06f;

        public readonly CircuitManager Circuit = new CircuitManager();

        /// <summary>The ESP32 as seen from the lab computer: the program being written and the one stored in the board.</summary>
        public readonly EspDevice Esp;

        /// <summary>The computer screen where the ESP32 is programmed. Null when the room has no computer (tests).</summary>
        public Transform ComputerScreen;

        public LabContext()
        {
            Esp = new EspDevice(Circuit);
        }

        /// <summary>Y coordinate of the top of the work surface.</summary>
        public float SurfaceY;

        /// <summary>Area of the work surface. Carried components stay inside it.</summary>
        public Bounds BenchArea;

        public readonly List<ComponentBase> Components = new List<ComponentBase>();
        public readonly List<SnapPoint> SnapPoints = new List<SnapPoint>();
        public readonly List<ConnectionPoint> ConnectionPoints = new List<ConnectionPoint>();
        public readonly List<BreadboardModel> Breadboards = new List<BreadboardModel>();

        /// <summary>Highlight shown at the plug point a cable end is about to use.</summary>
        public ConnectionMarker Marker;

        /// <summary>Raised when something should be told to the user.</summary>
        public event Action<string, MessageKind> MessageRaised;

        public void Notify(string text, MessageKind kind = MessageKind.Info)
        {
            MessageRaised?.Invoke(text, kind);
        }

        /// <summary>
        /// Finds the plug point the pointer ray is aiming at: an ESP32 pin, a jack on the traffic light
        /// or a breadboard hole. When several are close, the nearest one wins.
        /// </summary>
        public bool TryFindTarget(Ray ray, out ConnectionTarget target)
        {
            target = default;
            float best = float.MaxValue;

            foreach (var point in ConnectionPoints)
            {
                float distance = RayMath.DistanceToPoint(ray, point.transform.position);
                if (distance <= PointRadius && distance < best)
                {
                    best = distance;
                    target = point.Target;
                }
            }

            foreach (var board in Breadboards)
            {
                float planeY = board.transform.TransformPoint(new Vector3(0f, board.TopSurfaceY, 0f)).y;
                if (!RayMath.RayPlane(ray, planeY, out Vector3 onPlane)) continue;
                if (!board.TryGetNearestHole(onPlane, HoleRadius, out BreadboardHole hole)) continue;

                Vector3 holePosition = board.transform.TransformPoint(hole.LocalPosition);
                float distance = Vector2.Distance(new Vector2(onPlane.x, onPlane.z), new Vector2(holePosition.x, holePosition.z));
                if (distance >= best) continue;

                best = distance;
                string boardId = board.GetComponent<ComponentBase>() != null ? board.GetComponent<ComponentBase>().Id : "breadboard";
                target = new ConnectionTarget(
                    CircuitNames.BreadboardPoint(boardId, hole.Key),
                    CircuitNames.BreadboardNode(boardId, hole.StripId),
                    "protoboard " + hole.Label,
                    boardId,
                    board.transform,
                    hole.LocalPosition);
            }

            return target.IsValid;
        }

        /// <summary>
        /// Height at which something dropped at this position comes to rest: the bench surface, or the top of a
        /// component that is below it (for example a resistor lying on the breadboard).
        /// </summary>
        /// <param name="ignoreRoot">The object being dropped. Its own colliders are skipped.</param>
        public float FindSupportHeight(Vector3 position, Transform ignoreRoot)
        {
            Physics.SyncTransforms();
            var origin = new Vector3(position.x, SurfaceY + 1.5f, position.z);
            float best = SurfaceY;

            foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, 3f))
            {
                if (ignoreRoot != null && hit.collider.transform.IsChildOf(ignoreRoot)) continue;
                var component = hit.collider.GetComponentInParent<ComponentBase>();
                if (component == null || component.IsCarried) continue;
                best = Mathf.Max(best, hit.point.y);
            }
            return best;
        }
    }
}
