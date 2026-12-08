using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// The handle of one end of a jumper cable. The user points at the plug, presses to pull it out of where it is,
    /// moves it over a pin, a jack or a breadboard hole (a marker shows where it would connect), and releases to plug it.
    /// Released anywhere else, the plug lies on the bench or on top of what is under it.
    /// </summary>
    public class CablePlug : MonoBehaviour, IGrabbable
    {
        private CableController owner;
        private VisualStateTinter tinter;
        private ConnectionTarget target;
        private bool targetValid;
        private string lastMessage;
        private bool carried;
        private readonly TargetStabilizer stabilizer = new TargetStabilizer();

        /// <summary>
        /// Hand steadiness for people whose hand shakes: how long, in seconds, the pointer has to stay nearest to another pin before the plug
        /// moves its choice to it. Zero turns it off. It applies to every pin, jack and breadboard hole.
        /// </summary>
        public static float SwitchDelaySeconds = 0.25f;

        /// <summary>The clock of the steadiness delay. Tests replace it to move time by hand.</summary>
        public static System.Func<float> TimeSource = () => Time.unscaledTime;

        public CableEnd End { get; private set; }

        public bool CanGrab => true;

        public string DisplayName => $"ponta do cabo {owner.JumperColor.ToPortuguese()}";

        /// <summary>Adds the handle and its collider to the plug transform of a cable model.</summary>
        public static CablePlug Attach(Transform plug, CableController owner, CableEnd end)
        {
            var handle = plug.gameObject.AddComponent<CablePlug>();
            handle.owner = owner;
            handle.End = end;

            // Box around the pin and the plastic housing (17 mm long), a bit thicker than the real plug.
            var box = plug.gameObject.AddComponent<BoxCollider>();
            box.center = LabScale.Mm(0f, 9f, 0f);
            box.size = LabScale.Mm(6f, 20f, 6f);

            handle.tinter = new VisualStateTinter(plug);
            return handle;
        }

        public void SetHover(bool hovering)
        {
            if (carried) return;
            tinter.Set(hovering ? VisualState.Hover : VisualState.Normal);
        }

        public void BeginCarry(Ray ray)
        {
            carried = true;
            target = default;
            targetValid = false;
            lastMessage = null;
            stabilizer.Reset();

            // Pulling a plug out of a hole removes that connection.
            owner.SetCarried(End, owner.GetTipPosition(End));
            tinter.Set(VisualState.Carried);
            UpdateCarry(ray);
        }

        public void UpdateCarry(Ray ray)
        {
            LabContext context = owner.GetContext();
            Vector3 tip;

            // The nearest point jumps between neighbors when the hand shakes, so the choice only moves after a short delay.
            stabilizer.SwitchDelay = SwitchDelaySeconds;
            bool nearestFound = context.TryFindTarget(ray, out ConnectionTarget nearest);
            if (stabilizer.Update(nearestFound, nearest, TimeSource(), out ConnectionTarget found))
            {
                target = found;
                targetValid = owner.CanConnect(End, found, out string reason);
                tip = found.WorldPosition;
                ShowMarker(context, found.WorldPosition, targetValid);

                if (!targetValid && reason != lastMessage) context.Notify(reason, MessageKind.Warning);
                lastMessage = targetValid ? null : reason;
                tinter.Set(targetValid ? VisualState.SnapValid : VisualState.SnapInvalid);
            }
            else
            {
                target = default;
                targetValid = false;
                lastMessage = null;
                if (context.Marker != null) context.Marker.Hide();

                float hoverY = context.SurfaceY + LabContext.PlugHoverHeight;
                tip = RayMath.RayPlane(ray, hoverY, out Vector3 onPlane) ? onPlane : owner.GetTipPosition(End);
                tip = ClampToBench(context, tip);
                tinter.Set(VisualState.Carried);
            }

            owner.SetCarried(End, tip);
        }

        public void Rotate(float degrees)
        {
            // A plug has no orientation to choose.
        }

        public void EndCarry()
        {
            if (!carried) return;
            carried = false;

            LabContext context = owner.GetContext();
            if (context.Marker != null) context.Marker.Hide();

            if (targetValid && owner.TryConnect(End, target, out _))
            {
                string other = owner.IsConnected(Opposite(End)) ? " Cabo ligado nas duas pontas." : string.Empty;
                context.Notify($"Ponta conectada em {target.Label}.{other}", MessageKind.Success);
            }
            else
            {
                // Lie on the bench, or on top of the component under it.
                Vector3 tip = owner.GetTipPosition(End);
                float support = context.FindSupportHeight(tip, owner.transform);
                tip.y = support + CableController.LyingHeight;
                owner.SetFree(End, tip);
                if (target.IsValid && !targetValid && lastMessage != null)
                    context.Notify(lastMessage + " A ponta ficou solta.", MessageKind.Warning);
            }

            tinter.Set(VisualState.Normal);
            target = default;
            targetValid = false;
        }

        private static void ShowMarker(LabContext context, Vector3 position, bool valid)
        {
            if (context.Marker != null) context.Marker.Show(position, valid);
        }

        private static Vector3 ClampToBench(LabContext context, Vector3 tip)
        {
            Bounds area = context.BenchArea;
            tip.x = Mathf.Clamp(tip.x, area.min.x, area.max.x);
            tip.z = Mathf.Clamp(tip.z, area.min.z, area.max.z);
            return tip;
        }

        private static CableEnd Opposite(CableEnd end) => end == CableEnd.A ? CableEnd.B : CableEnd.A;
    }
}
