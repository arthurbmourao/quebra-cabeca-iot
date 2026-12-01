using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Lets the user point at the buttons of the <see cref="WorldPanel"/>s and press them. It uses the same pointer as the rest of
    /// the lab: the controller ray in VR, or the mouse cursor on a screen. Pressing the grab button over a panel button clicks it.
    /// Pointing at a panel also stops <see cref="ObjectGrabber"/> from picking up what is behind it (see <see cref="IsRayOverPanel"/>).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class WorldPanelPointer : MonoBehaviour
    {
        /// <summary>Panels farther than this from the pointer are ignored, in meters.</summary>
        public const float MaxDistance = 6f;

        private IPointerInput input;
        private Camera viewCamera;
        private ObjectGrabber grabber;
        private PanelButton hoveredButton;

        /// <summary>The panel the pointer is over, or null.</summary>
        public WorldPanel HoveredPanel { get; private set; }

        /// <summary>The button the pointer is over, or null.</summary>
        public PanelButton HoveredButton => hoveredButton;

        /// <summary>Distance to the panel under the pointer, or infinity when it points at none.</summary>
        public float HitDistance { get; private set; } = float.PositiveInfinity;

        /// <summary>Connects the pointer, the camera (for the mouse) and the grabber (to know when something is being carried).</summary>
        public void Initialize(IPointerInput pointer, Camera camera, ObjectGrabber objectGrabber)
        {
            input = pointer;
            viewCamera = camera;
            grabber = objectGrabber;
        }

        /// <summary>Changes the pointer, for example from the mouse to a controller when a headset is detected.</summary>
        public void SetInput(IPointerInput pointer)
        {
            input = pointer;
        }

        private void Update()
        {
            if (input == null) return;
            if (!TryGetRay(out Ray ray))
            {
                Tick(input, default, false);
                return;
            }
            Tick(input, ray, true);
        }

        private bool TryGetRay(out Ray ray)
        {
            ray = default;
            if (input is IRayProvider provider) return provider.TryGetRay(out ray);
            if (viewCamera == null) return false;
            ray = viewCamera.ScreenPointToRay(input.ScreenPosition);
            return true;
        }

        /// <summary>One step of the pointing. Update calls it every frame. Public so it can be tested with a fake pointer.</summary>
        public void Tick(IPointerInput pointer, Ray ray, bool hasRay)
        {
            WorldPanel panel = null;
            Vector2 point = default;
            float best = float.PositiveInfinity;

            // While an object is carried, panels are ignored, so a press cannot click a button through the carried object.
            bool carrying = grabber != null && grabber.Carried != null;
            if (hasRay && !carrying && !pointer.CameraLookActive)
            {
                foreach (WorldPanel candidate in WorldPanel.All)
                {
                    if (candidate.Raycast(ray, MaxDistance, out float distance, out Vector2 local) && distance < best)
                    {
                        best = distance;
                        panel = candidate;
                        point = local;
                    }
                }
            }

            PanelButton button = panel != null ? panel.ButtonAt(point) : null;
            if (!ReferenceEquals(button, hoveredButton))
            {
                hoveredButton?.SetHover(false);
                hoveredButton = button;
                hoveredButton?.SetHover(true);
            }

            HoveredPanel = panel;
            HitDistance = panel != null ? best : float.PositiveInfinity;

            if (button != null && pointer.GrabPressed) button.Click();
        }

        /// <summary>True when the ray crosses a panel. Used to keep <see cref="ObjectGrabber"/> from picking things behind it.</summary>
        public bool IsRayOverPanel(Ray ray)
        {
            foreach (WorldPanel panel in WorldPanel.All)
                if (panel.Raycast(ray, MaxDistance, out _, out _)) return true;
            return false;
        }
    }
}
