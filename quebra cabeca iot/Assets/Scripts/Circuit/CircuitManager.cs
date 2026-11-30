using System;
using System.Collections.Generic;
using System.Linq;

namespace IoTLab
{
    /// <summary>
    /// Keeps the logical state of the assembly: which component sits in which snap point and which cables join which
    /// electrical nodes. It knows nothing about 3D objects, so the validator and the simulation (later phases) can
    /// read it without depending on them.
    /// </summary>
    public sealed class CircuitManager
    {
        private readonly Dictionary<string, PlacementData> placements = new Dictionary<string, PlacementData>();
        private readonly Dictionary<string, ConnectionData> connections = new Dictionary<string, ConnectionData>();
        private readonly Dictionary<string, string> occupiedPoints = new Dictionary<string, string>();

        /// <summary>Raised after any change to placements, connections or occupied points.</summary>
        public event Action Changed;

        /// <summary>Raised when a validation was made, and when a change makes the last one outdated.</summary>
        public event Action ValidationChanged;

        private bool validationCurrent;

        public IReadOnlyCollection<PlacementData> Placements => placements.Values;

        /// <summary>Plug points in use: point name to the id of the cable that occupies it.</summary>
        public IReadOnlyDictionary<string, string> OccupiedPoints => occupiedPoints;

        /// <summary>The result of the last call to <see cref="Validate"/>, or null if the user never validated.</summary>
        public ValidationResult LastValidation { get; private set; }

        /// <summary>False when the assembly changed after the last validation, so its result no longer applies.</summary>
        public bool IsValidationCurrent => LastValidation != null && validationCurrent;

        /// <summary>
        /// True when the last validation found no error and nothing was changed since.
        /// The simulation can run only while this is true.
        /// </summary>
        public bool CanRunSimulation => IsValidationCurrent && LastValidation.IsValid;

        /// <summary>Checks the assembly now and remembers the result.</summary>
        public ValidationResult Validate()
        {
            LastValidation = CircuitValidator.Validate(this);
            validationCurrent = true;
            ValidationChanged?.Invoke();
            return LastValidation;
        }

        private void RaiseChanged()
        {
            if (validationCurrent)
            {
                // Any change makes the last result outdated and locks the simulation again.
                validationCurrent = false;
                ValidationChanged?.Invoke();
            }
            Changed?.Invoke();
        }

        /// <summary>Cables that have both ends plugged.</summary>
        public IReadOnlyCollection<ConnectionData> Connections => connections.Values;

        // ---------- Placements ----------

        public void SetPlacement(string snapId, PlacementData placement)
        {
            placements[snapId] = placement;
            RaiseChanged();
        }

        public bool RemovePlacement(string snapId)
        {
            bool removed = placements.Remove(snapId);
            if (removed) RaiseChanged();
            return removed;
        }

        /// <summary>The component installed in a snap point, or null when it is empty.</summary>
        public PlacementData GetPlacement(string snapId)
        {
            return placements.TryGetValue(snapId, out var placement) ? placement : null;
        }

        // ---------- Plug points ----------

        /// <summary>Marks a physical spot as used by a cable end. One spot takes one plug.</summary>
        public bool TryOccupyPoint(string pointKey, string cableId)
        {
            if (occupiedPoints.TryGetValue(pointKey, out var owner) && owner != cableId) return false;
            occupiedPoints[pointKey] = cableId;
            RaiseChanged();
            return true;
        }

        public void ReleasePoint(string pointKey, string cableId)
        {
            if (occupiedPoints.TryGetValue(pointKey, out var owner) && owner == cableId)
            {
                occupiedPoints.Remove(pointKey);
                RaiseChanged();
            }
        }

        public bool IsPointOccupied(string pointKey)
        {
            return occupiedPoints.ContainsKey(pointKey);
        }

        // ---------- Connections ----------

        /// <summary>Stores a cable that has both ends plugged. Replaces the previous record of the same cable.</summary>
        public void SetConnection(ConnectionData connection)
        {
            connections[connection.CableId] = connection;
            RaiseChanged();
        }

        public bool RemoveConnection(string cableId)
        {
            bool removed = connections.Remove(cableId);
            if (removed) RaiseChanged();
            return removed;
        }

        /// <summary>
        /// True when the two electrical nodes are joined through cables alone
        /// (resistors and LEDs are not followed, they are elements and not wires).
        /// </summary>
        public bool AreNodesConnected(string nodeA, string nodeB)
        {
            if (nodeA == nodeB) return true;

            var visited = new HashSet<string> { nodeA };
            var queue = new Queue<string>();
            queue.Enqueue(nodeA);
            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                foreach (var connection in connections.Values)
                {
                    string next = null;
                    if (connection.NodeA == current) next = connection.NodeB;
                    else if (connection.NodeB == current) next = connection.NodeA;
                    if (next == null || !visited.Add(next)) continue;
                    if (next == nodeB) return true;
                    queue.Enqueue(next);
                }
            }
            return false;
        }

        /// <summary>All cables that touch a node.</summary>
        public IEnumerable<ConnectionData> ConnectionsAt(string nodeId)
        {
            return connections.Values.Where(c => c.NodeA == nodeId || c.NodeB == nodeId);
        }

        /// <summary>Forgets everything. Used when the assembly is restarted.</summary>
        public void Clear()
        {
            placements.Clear();
            connections.Clear();
            occupiedPoints.Clear();
            LastValidation = null;
            validationCurrent = false;
            ValidationChanged?.Invoke();
            Changed?.Invoke();
        }
    }
}
