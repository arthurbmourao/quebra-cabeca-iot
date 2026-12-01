using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>A pointer whose buttons the test presses by hand.</summary>
    internal sealed class FakePointer : IPointerInput
    {
        public Vector2 ScreenPosition { get; set; }
        public bool GrabPressed { get; set; }
        public bool GrabHeld { get; set; }
        public bool GrabReleased { get; set; }
        public float RotateDegrees { get; set; }
        public bool CameraLookActive { get; set; }
    }

    /// <summary>A pointer with its own ray, like a VR controller. A null ray means it lost tracking.</summary>
    internal sealed class FakeRayPointer : IPointerInput, IRayProvider
    {
        public Ray? Ray { get; set; }
        public Vector2 ScreenPosition => Vector2.zero;
        public bool GrabPressed { get; set; }
        public bool GrabHeld { get; set; }
        public bool GrabReleased { get; set; }
        public float RotateDegrees { get; set; }
        public bool CameraLookActive => false;

        public bool TryGetRay(out Ray ray)
        {
            ray = Ray ?? default;
            return Ray.HasValue;
        }
    }

    /// <summary>
    /// The world panels: where a ray meets them, which button is there, and how the pointer clicks it.
    /// The viewer stands at z = -2 and looks toward +Z. A panel at the origin with no rotation is readable from there.
    /// </summary>
    public class WorldPanelTests
    {
        private GameObject root;
        private WorldPanel panel;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Root");
            panel = WorldPanel.Create("Panel", root.transform, 1000f, 600f, Color.black);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        private static Ray FromViewer(float x, float y) => new Ray(new Vector3(x, y, -2f), Vector3.forward);

        // ---------- Geometry ----------

        [Test]
        public void ARay_HitsThePanel_AtTheRightPointAndDistance()
        {
            Assert.IsTrue(panel.Raycast(FromViewer(0f, 0f), 10f, out float distance, out Vector2 point));
            Assert.AreEqual(2f, distance, 1e-4f);
            Assert.AreEqual(new Vector2(500f, 300f), point, "the center, measured from the top left corner");

            // 0.25 m to the right and 0.1 m up is 250 units right and 100 units up of the center.
            Assert.IsTrue(panel.Raycast(FromViewer(0.25f, 0.1f), 10f, out _, out point));
            Assert.AreEqual(750f, point.x, 1e-2f);
            Assert.AreEqual(200f, point.y, 1e-2f);
        }

        [Test]
        public void ARay_MissesThePanel_WhenOutsideBehindParallelOrTooFar()
        {
            Assert.IsFalse(panel.Raycast(FromViewer(0.6f, 0f), 10f, out _, out _), "wider than the panel");
            Assert.IsFalse(panel.Raycast(FromViewer(0f, 0.4f), 10f, out _, out _), "taller than the panel");
            Assert.IsFalse(panel.Raycast(new Ray(new Vector3(0f, 0f, 2f), Vector3.back), 10f, out _, out _), "from behind");
            Assert.IsFalse(panel.Raycast(new Ray(new Vector3(0f, 0f, -2f), Vector3.right), 10f, out _, out _), "parallel");
            Assert.IsFalse(panel.Raycast(FromViewer(0f, 0f), 1f, out _, out _), "farther than the limit");
        }

        [Test]
        public void ThePanelSize_FollowsItsScale()
        {
            root.transform.localScale = Vector3.one * 2f;
            Assert.IsTrue(panel.Raycast(FromViewer(0.9f, 0f), 10f, out _, out Vector2 point), "now 2 m wide");
            Assert.AreEqual(950f, point.x, 1e-2f);
        }

        [Test]
        public void AHiddenPanel_CannotBePointedAt()
        {
            panel.gameObject.SetActive(false);
            Assert.IsFalse(panel.Raycast(FromViewer(0f, 0f), 10f, out _, out _));
        }

        [Test]
        public void ThePanel_FacesTheViewerWhenRotatedAwayFromHim()
        {
            // A viewer at +Z looking toward -Z sees the panel when it is turned half a circle.
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Assert.IsTrue(panel.Raycast(new Ray(new Vector3(0f, 0f, 2f), Vector3.back), 10f, out _, out _));
            Assert.IsFalse(panel.Raycast(FromViewer(0f, 0f), 10f, out _, out _));
        }

        // ---------- Buttons ----------

        [Test]
        public void AButton_IsFoundWhereItIs_AndRunsItsAction()
        {
            int clicks = 0;
            PanelButton button = panel.AddButton(100f, 100f, 200f, 80f, "Ok", () => clicks++);

            Assert.AreSame(button, panel.ButtonAt(new Vector2(150f, 140f)));
            Assert.IsNull(panel.ButtonAt(new Vector2(50f, 50f)));
            Assert.IsNull(panel.ButtonAt(new Vector2(150f, 190f)), "below the button");

            button.Click();
            Assert.AreEqual(1, clicks);
        }

        [Test]
        public void ADisabledOrHiddenButton_IgnoresClicks()
        {
            int clicks = 0;
            PanelButton button = panel.AddButton(100f, 100f, 200f, 80f, "Ok", () => clicks++);

            button.Interactable = false;
            button.Click();
            button.Interactable = true;
            button.IsShown = false;
            button.Click();

            Assert.AreEqual(0, clicks);
            Assert.IsNull(panel.ButtonAt(new Vector2(150f, 140f)), "a hidden button cannot be pointed at");
        }

        [Test]
        public void ADimmedButton_StillAnswersTheClick()
        {
            int clicks = 0;
            PanelButton button = panel.AddButton(100f, 100f, 200f, 80f, "Ok", () => clicks++);

            button.Dimmed = true;
            button.Click();

            Assert.AreEqual(1, clicks, "it is dimmed to say it is locked, and the click explains why");
        }

        // ---------- Pointer ----------

        private static Ray AtPanelPoint(float x, float y) => FromViewer((x - 500f) * 0.001f, (300f - y) * 0.001f);

        [Test]
        public void ThePointer_LightsUpTheButtonItPointsAt_AndClicksItOnPress()
        {
            int clicks = 0;
            PanelButton button = panel.AddButton(100f, 100f, 200f, 80f, "Ok", () => clicks++);
            var pointerObject = new GameObject("Pointer").AddComponent<WorldPanelPointer>();
            try
            {
                var fake = new FakePointer();
                pointerObject.Initialize(fake, null, null);

                pointerObject.Tick(fake, AtPanelPoint(200f, 140f), true);
                Assert.AreSame(panel, pointerObject.HoveredPanel);
                Assert.AreSame(button, pointerObject.HoveredButton);
                Assert.IsTrue(button.IsHovered);
                Assert.AreEqual(2f, pointerObject.HitDistance, 1e-3f);
                Assert.AreEqual(0, clicks, "pointing alone does not click");

                fake.GrabPressed = true;
                pointerObject.Tick(fake, AtPanelPoint(200f, 140f), true);
                Assert.AreEqual(1, clicks);

                fake.GrabPressed = false;
                pointerObject.Tick(fake, AtPanelPoint(800f, 500f), true);
                Assert.IsFalse(button.IsHovered);
                Assert.IsNull(pointerObject.HoveredButton);
                Assert.AreSame(panel, pointerObject.HoveredPanel, "still over the panel, just not over a button");
            }
            finally
            {
                Object.DestroyImmediate(pointerObject.gameObject);
            }
        }

        [Test]
        public void PressingOnThePanelBackground_ClicksNothing()
        {
            int clicks = 0;
            panel.AddButton(100f, 100f, 200f, 80f, "Ok", () => clicks++);
            var pointerObject = new GameObject("Pointer").AddComponent<WorldPanelPointer>();
            try
            {
                var fake = new FakePointer { GrabPressed = true };
                pointerObject.Initialize(fake, null, null);
                pointerObject.Tick(fake, AtPanelPoint(800f, 500f), true);
                Assert.AreEqual(0, clicks);
            }
            finally
            {
                Object.DestroyImmediate(pointerObject.gameObject);
            }
        }

        [Test]
        public void WhileTheCameraTurns_ThePointerDoesNotClick()
        {
            int clicks = 0;
            panel.AddButton(100f, 100f, 200f, 80f, "Ok", () => clicks++);
            var pointerObject = new GameObject("Pointer").AddComponent<WorldPanelPointer>();
            try
            {
                var fake = new FakePointer { GrabPressed = true, CameraLookActive = true };
                pointerObject.Initialize(fake, null, null);
                pointerObject.Tick(fake, AtPanelPoint(200f, 140f), true);
                Assert.AreEqual(0, clicks);
                Assert.IsNull(pointerObject.HoveredPanel);
            }
            finally
            {
                Object.DestroyImmediate(pointerObject.gameObject);
            }
        }

        [Test]
        public void TheNearestPanel_GetsTheClick()
        {
            int far = 0, near = 0;
            panel.AddButton(100f, 100f, 200f, 80f, "Far", () => far++);

            var nearRoot = new GameObject("NearRoot");
            nearRoot.transform.position = new Vector3(0f, 0f, -1f); // closer to the viewer
            WorldPanel nearPanel = WorldPanel.Create("Near", nearRoot.transform, 1000f, 600f, Color.black);
            nearPanel.AddButton(100f, 100f, 200f, 80f, "Near", () => near++);

            var pointerObject = new GameObject("Pointer").AddComponent<WorldPanelPointer>();
            try
            {
                var fake = new FakePointer { GrabPressed = true };
                pointerObject.Initialize(fake, null, null);
                pointerObject.Tick(fake, AtPanelPoint(200f, 140f), true);

                Assert.AreEqual(0, far);
                Assert.AreEqual(1, near);
                Assert.AreEqual(1f, pointerObject.HitDistance, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(pointerObject.gameObject);
                Object.DestroyImmediate(nearRoot);
            }
        }

        [Test]
        public void TheGrabber_IsBlockedOnlyWhileTheRayCrossesAPanel()
        {
            var pointerObject = new GameObject("Pointer").AddComponent<WorldPanelPointer>();
            try
            {
                Assert.IsTrue(pointerObject.IsRayOverPanel(AtPanelPoint(200f, 140f)));
                Assert.IsFalse(pointerObject.IsRayOverPanel(FromViewer(2f, 0f)), "points next to the panel");
            }
            finally
            {
                Object.DestroyImmediate(pointerObject.gameObject);
            }
        }

        [Test]
        public void DestroyedPanels_AreRemovedFromTheList()
        {
            Assert.IsTrue(WorldPanel.All.Contains(panel));
            Object.DestroyImmediate(root);
            root = new GameObject("Root");

            Assert.IsTrue(WorldPanel.All.All(p => p != null));
            Assert.IsFalse(WorldPanel.All.Contains(panel));
        }
    }
}
