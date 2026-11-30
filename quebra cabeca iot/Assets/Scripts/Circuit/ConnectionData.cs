using UnityEngine;

namespace IoTLab
{
    /// <summary>The two ends of a jumper cable.</summary>
    public enum CableEnd
    {
        A,
        B
    }

    /// <summary>
    /// A place where a cable end can be plugged: an ESP32 pin, a jack on the traffic light or a breadboard hole.
    /// The position is read from the anchor every time, so it follows the object when the user moves it.
    /// </summary>
    public readonly struct ConnectionTarget
    {
        /// <summary>Unique name of this physical spot. Only one plug fits in a spot.</summary>
        public readonly string PointKey;

        /// <summary>
        /// Name of the electrical node. Spots joined by metal share a node, for example the five holes
        /// of a breadboard column half.
        /// </summary>
        public readonly string NodeId;

        /// <summary>Readable name in Portuguese, for messages and help.</summary>
        public readonly string Label;

        public readonly string OwnerId;
        public readonly Transform Anchor;
        public readonly Vector3 LocalOffset;

        public ConnectionTarget(string pointKey, string nodeId, string label, string ownerId, Transform anchor, Vector3 localOffset)
        {
            PointKey = pointKey;
            NodeId = nodeId;
            Label = label;
            OwnerId = ownerId;
            Anchor = anchor;
            LocalOffset = localOffset;
        }

        public bool IsValid => PointKey != null;

        public Vector3 WorldPosition => Anchor != null ? Anchor.TransformPoint(LocalOffset) : LocalOffset;
    }

    /// <summary>A jumper cable with both ends plugged. It joins the electrical nodes of its two ends.</summary>
    public sealed class ConnectionData
    {
        public string CableId { get; }
        public ConnectionTarget EndA { get; }
        public ConnectionTarget EndB { get; }

        public ConnectionData(string cableId, ConnectionTarget endA, ConnectionTarget endB)
        {
            CableId = cableId;
            EndA = endA;
            EndB = endB;
        }

        public string NodeA => EndA.NodeId;
        public string NodeB => EndB.NodeId;
    }

    /// <summary>A component installed in a snap point (an LED in a compartment, a resistor on the base, and so on).</summary>
    public sealed class PlacementData
    {
        public string ComponentId { get; }
        public ComponentType ComponentType { get; }
        public string SnapId { get; }

        /// <summary>For LEDs: true when installed with the legs swapped (anode and cathode inverted).</summary>
        public bool Reversed { get; }

        public PlacementData(string componentId, ComponentType componentType, string snapId, bool reversed)
        {
            ComponentId = componentId;
            ComponentType = componentType;
            SnapId = snapId;
            Reversed = reversed;
        }
    }
}
