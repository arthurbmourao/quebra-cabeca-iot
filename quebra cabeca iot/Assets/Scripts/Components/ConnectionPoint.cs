using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// A labeled spot where a cable end can be plugged: an ESP32 pin, a resistor jack or the return post of the traffic light.
    /// It is added to an anchor transform of the model, so it moves with the component.
    /// (Breadboard holes are not objects. The breadboard model computes them from the pointer position.)
    /// </summary>
    public class ConnectionPoint : MonoBehaviour
    {
        public string PointKey { get; private set; }
        public string NodeId { get; private set; }
        public string Label { get; private set; }
        public string OwnerId { get; private set; }

        public ConnectionTarget Target => new ConnectionTarget(PointKey, NodeId, Label, OwnerId, transform, Vector3.zero);

        /// <summary>Adds a connection point to an anchor and registers it in the lab.</summary>
        /// <param name="pointKey">Unique name of the physical spot.</param>
        /// <param name="nodeId">Name of the electrical node the spot belongs to.</param>
        /// <param name="label">Name in Portuguese for messages.</param>
        public static ConnectionPoint Create(Transform anchor, string pointKey, string nodeId, string label,
            string ownerId, LabContext context)
        {
            var point = anchor.gameObject.AddComponent<ConnectionPoint>();
            point.PointKey = pointKey;
            point.NodeId = nodeId;
            point.Label = label;
            point.OwnerId = ownerId;
            context.ConnectionPoints.Add(point);
            return point;
        }
    }
}
