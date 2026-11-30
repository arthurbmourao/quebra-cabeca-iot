using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// The behavior of one jumper cable. Each end is either free (lying on the bench), carried (held above the bench by
    /// the pointer) or connected (plugged into a pin, a jack or a breadboard hole). It redraws the wire every time an end
    /// moves, and reports to the <see cref="CircuitManager"/>: it occupies the point of each connected end and, when both
    /// ends are connected, stores the connection.
    /// The geometry itself is drawn by <see cref="CableModel"/>.
    /// </summary>
    [RequireComponent(typeof(CableModel))]
    public class CableController : MonoBehaviour
    {
        private enum EndState
        {
            Free,
            Carried,
            Connected
        }

        /// <summary>Height of the plug axis above a surface when it lies on its side, in meters.</summary>
        public static readonly float LyingHeight = LabScale.Mm(1.4f);

        private sealed class End
        {
            public EndState State;
            public Vector3 Tip;               // used when Free or Carried
            public ConnectionTarget Target;   // used when Connected
            public CablePlug Plug;
        }

        private readonly End[] ends = { new End(), new End() };
        private CableModel model;
        private LabContext context;
        private Vector3 lastTipA = new Vector3(float.NaN, 0, 0);
        private Vector3 lastTipB;
        private bool dirty = true;

        public string Id { get; private set; }

        public CableModel Model => model;

        /// <summary>The lab this cable belongs to. Used by its plugs.</summary>
        public LabContext GetContext() => context;

        public JumperColor JumperColor => model.JumperColor;

        public bool IsFullyConnected => ends[0].State == EndState.Connected && ends[1].State == EndState.Connected;

        /// <summary>Creates the grab handles on both plugs. Call it once after the cable model is built.</summary>
        public void Initialize(string id, LabContext labContext)
        {
            Id = id;
            context = labContext;
            model = GetComponent<CableModel>();
            if (!model.IsBuilt) model.Build();

            ends[0].Plug = CablePlug.Attach(model.TipA, this, CableEnd.A);
            ends[1].Plug = CablePlug.Attach(model.TipB, this, CableEnd.B);
            SetFree(CableEnd.A, model.TipA.position);
            SetFree(CableEnd.B, model.TipB.position);
        }

        public bool IsConnected(CableEnd end) => Get(end).State == EndState.Connected;

        public bool IsCarried(CableEnd end) => Get(end).State == EndState.Carried;

        /// <summary>The point where this end is plugged. Only valid when <see cref="IsConnected"/> is true.</summary>
        public ConnectionTarget GetTarget(CableEnd end) => Get(end).Target;

        /// <summary>Current position of the metal tip of an end.</summary>
        public Vector3 GetTipPosition(CableEnd end)
        {
            End e = Get(end);
            return e.State == EndState.Connected ? e.Target.WorldPosition : e.Tip;
        }

        public CablePlug GetPlug(CableEnd end) => Get(end).Plug;

        // ---------- State changes ----------

        /// <summary>Checks whether an end can be plugged into a target, and says why not when it cannot.</summary>
        public bool CanConnect(CableEnd end, ConnectionTarget target, out string reason)
        {
            reason = null;
            if (context.Circuit.IsPointOccupied(target.PointKey) && !IsOccupiedByThisEnd(end, target))
            {
                reason = $"{Capitalize(target.Label)} já está em uso por outro cabo.";
                return false;
            }

            End other = Get(Other(end));
            if (other.State == EndState.Connected && other.Target.PointKey == target.PointKey)
            {
                reason = "As duas pontas do mesmo cabo não podem ficar no mesmo ponto.";
                return false;
            }
            return true;
        }

        public bool TryConnect(CableEnd end, ConnectionTarget target, out string reason)
        {
            if (!CanConnect(end, target, out reason)) return false;

            Disconnect(end);
            End e = Get(end);
            context.Circuit.TryOccupyPoint(target.PointKey, Id);
            e.State = EndState.Connected;
            e.Target = target;
            dirty = true;
            UpdateRecord();
            return true;
        }

        /// <summary>Unplugs an end and leaves it where it was, in the air, ready to be carried or dropped.</summary>
        public void Disconnect(CableEnd end)
        {
            End e = Get(end);
            if (e.State != EndState.Connected) return;

            Vector3 tip = e.Target.WorldPosition;
            context.Circuit.ReleasePoint(e.Target.PointKey, Id);
            e.State = EndState.Free;
            e.Tip = tip;
            dirty = true;
            UpdateRecord();
        }

        public void SetCarried(CableEnd end, Vector3 tip)
        {
            End e = Get(end);
            if (e.State == EndState.Connected) Disconnect(end);
            e.State = EndState.Carried;
            e.Tip = tip;
            dirty = true;
        }

        public void SetFree(CableEnd end, Vector3 tip)
        {
            End e = Get(end);
            if (e.State == EndState.Connected) Disconnect(end);
            e.State = EndState.Free;
            e.Tip = tip;
            dirty = true;
        }

        // ---------- Drawing ----------

        private void LateUpdate()
        {
            Refresh();
        }

        /// <summary>Moves the plugs and redraws the wire if an end moved. Called every frame, and by tests.</summary>
        public void Refresh()
        {
            Vector3 tipA = GetTipPosition(CableEnd.A);
            Vector3 tipB = GetTipPosition(CableEnd.B);
            if (!dirty && (tipA - lastTipA).sqrMagnitude < 1e-10f && (tipB - lastTipB).sqrMagnitude < 1e-10f) return;

            dirty = false;
            lastTipA = tipA;
            lastTipB = tipB;
            model.SetEndpoints(tipA, ExitDirection(CableEnd.A, tipA, tipB), tipB, ExitDirection(CableEnd.B, tipB, tipA));
        }

        /// <summary>
        /// Direction in which the wire leaves a plug. A plug in a hole or held by the user stands up.
        /// A plug lying on the bench points toward the other end, or sideways when both ends are lying.
        /// </summary>
        private Vector3 ExitDirection(CableEnd end, Vector3 tip, Vector3 otherTip)
        {
            if (Get(end).State != EndState.Free) return Vector3.up;
            if (Get(Other(end)).State == EndState.Free) return Vector3.forward;

            Vector3 toOther = otherTip - tip;
            toOther.y = 0f;
            return toOther.sqrMagnitude > 1e-6f ? toOther.normalized : Vector3.forward;
        }

        private void UpdateRecord()
        {
            if (IsFullyConnected)
                context.Circuit.SetConnection(new ConnectionData(Id, ends[0].Target, ends[1].Target));
            else
                context.Circuit.RemoveConnection(Id);
        }

        private bool IsOccupiedByThisEnd(CableEnd end, ConnectionTarget target)
        {
            End e = Get(end);
            return e.State == EndState.Connected && e.Target.PointKey == target.PointKey;
        }

        private End Get(CableEnd end) => ends[end == CableEnd.A ? 0 : 1];

        private static CableEnd Other(CableEnd end) => end == CableEnd.A ? CableEnd.B : CableEnd.A;

        private static string Capitalize(string text)
        {
            return string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }
    }
}
