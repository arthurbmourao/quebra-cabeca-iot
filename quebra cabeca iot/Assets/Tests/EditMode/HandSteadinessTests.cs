using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>
    /// The help for a shaking hand: a cable keeps the pin it is over, and only moves to another pin after the pointer has stayed there for
    /// a short time. The first part tests the rule alone, with the time given by hand. The second plugs real cables into the ESP32.
    /// </summary>
    public class HandSteadinessTests
    {
        private static ConnectionTarget Pin(string name) => new ConnectionTarget("esp32:" + name, "node:" + name, name, "esp32", null, Vector3.zero);

        // ---------- The rule ----------

        [Test]
        public void TheFirstPin_IsChosenAtOnce()
        {
            var stabilizer = new TargetStabilizer { SwitchDelay = 0.25f };

            Assert.IsTrue(stabilizer.Update(true, Pin("A"), 0f, out ConnectionTarget chosen));
            Assert.AreEqual("esp32:A", chosen.PointKey);
            Assert.IsFalse(stabilizer.IsSwitchPending);
        }

        [Test]
        public void AnotherPin_IsOnlyChosenAfterTheDelay()
        {
            var stabilizer = new TargetStabilizer { SwitchDelay = 0.25f };
            stabilizer.Update(true, Pin("A"), 0f, out _);

            stabilizer.Update(true, Pin("B"), 1.00f, out ConnectionTarget chosen);
            Assert.AreEqual("esp32:A", chosen.PointKey, "B just became the nearest");
            Assert.IsTrue(stabilizer.IsSwitchPending);

            stabilizer.Update(true, Pin("B"), 1.20f, out chosen);
            Assert.AreEqual("esp32:A", chosen.PointKey, "0.2 s is not enough");
            Assert.AreEqual(0.8f, stabilizer.PendingProgress(1.20f), 1e-3f);

            stabilizer.Update(true, Pin("B"), 1.25f, out chosen);
            Assert.AreEqual("esp32:B", chosen.PointKey, "0.25 s on B: the choice moves");
            Assert.IsFalse(stabilizer.IsSwitchPending);
        }

        [Test]
        public void AShakingHand_NeverMovesTheChoice()
        {
            var stabilizer = new TargetStabilizer { SwitchDelay = 0.25f };
            stabilizer.Update(true, Pin("A"), 0f, out _);

            // The nearest pin flips between A and B every 50 ms, for two seconds.
            for (int i = 1; i <= 40; i++)
            {
                ConnectionTarget nearest = Pin(i % 2 == 0 ? "A" : "B");
                stabilizer.Update(true, nearest, i * 0.05f, out ConnectionTarget chosen);
                Assert.AreEqual("esp32:A", chosen.PointKey, $"at step {i}");
            }
        }

        [Test]
        public void ThePendingTime_RestartsWhenTheNewPinChanges()
        {
            var stabilizer = new TargetStabilizer { SwitchDelay = 0.25f };
            stabilizer.Update(true, Pin("A"), 0f, out _);

            stabilizer.Update(true, Pin("B"), 1.00f, out _);
            stabilizer.Update(true, Pin("C"), 1.20f, out _); // not B any more: the count starts again for C
            stabilizer.Update(true, Pin("C"), 1.40f, out ConnectionTarget chosen);

            Assert.AreEqual("esp32:A", chosen.PointKey, "C has been the nearest for 0.2 s only");
            stabilizer.Update(true, Pin("C"), 1.45f, out chosen);
            Assert.AreEqual("esp32:C", chosen.PointKey);
        }

        [Test]
        public void GoingBackToTheChosenPin_CancelsTheSwitch()
        {
            var stabilizer = new TargetStabilizer { SwitchDelay = 0.25f };
            stabilizer.Update(true, Pin("A"), 0f, out _);
            stabilizer.Update(true, Pin("B"), 1.00f, out _);
            Assert.IsTrue(stabilizer.IsSwitchPending);

            stabilizer.Update(true, Pin("A"), 1.10f, out _);

            Assert.IsFalse(stabilizer.IsSwitchPending);
            stabilizer.Update(true, Pin("B"), 1.20f, out ConnectionTarget chosen);
            Assert.AreEqual("esp32:A", chosen.PointKey, "the time on B starts from zero again");
        }

        [Test]
        public void LeavingEveryPin_IsNotDelayed_AndTheNextPinIsChosenAtOnce()
        {
            var stabilizer = new TargetStabilizer { SwitchDelay = 0.25f };
            stabilizer.Update(true, Pin("A"), 0f, out _);

            Assert.IsFalse(stabilizer.Update(false, default, 0.01f, out ConnectionTarget none));
            Assert.IsFalse(none.IsValid);

            Assert.IsTrue(stabilizer.Update(true, Pin("B"), 0.02f, out ConnectionTarget chosen));
            Assert.AreEqual("esp32:B", chosen.PointKey, "there was no pin to hold, so there is no delay");
        }

        [Test]
        public void ADelayOfZero_TurnsTheHelpOff()
        {
            var stabilizer = new TargetStabilizer { SwitchDelay = 0f };
            stabilizer.Update(true, Pin("A"), 0f, out _);

            stabilizer.Update(true, Pin("B"), 0.001f, out ConnectionTarget chosen);

            Assert.AreEqual("esp32:B", chosen.PointKey);
        }

        // ---------- Real cables ----------

        private static readonly Vector3 CameraPosition = new Vector3(0f, 1.55f, -1.6f);

        private GameObject labObject;
        private ComponentSpawner spawner;
        private LabContext context;
        private float now;

        private static Ray RayTo(Vector3 point) => new Ray(CameraPosition, (point - CameraPosition).normalized);

        private Vector3 PinPosition(string pin) => spawner.Esp32.GetPin(pin).position;

        private CableController Cable() => spawner.CableControllers.First(c => c.JumperColor == JumperColor.Red);

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            labObject.AddComponent<LabEnvironment>().Build();
            spawner = labObject.AddComponent<ComponentSpawner>();
            spawner.Spawn();
            context = spawner.Context;

            now = 0f;
            CablePlug.TimeSource = () => now;
            CablePlug.SwitchDelaySeconds = 0.25f;
        }

        [TearDown]
        public void TearDown()
        {
            CablePlug.TimeSource = () => Time.unscaledTime;
            CablePlug.SwitchDelaySeconds = 0.25f;
            Object.DestroyImmediate(labObject);
        }

        private CablePlug PickUpPlug(CableController cable)
        {
            CablePlug plug = cable.GetPlug(CableEnd.A);
            plug.BeginCarry(RayTo(plug.transform.position));
            return plug;
        }

        private void AssertMarkerAt(string pin, string message)
        {
            Assert.IsTrue(context.Marker.IsVisible, message);
            Assert.AreEqual(0f, Vector3.Distance(PinPosition(pin), context.Marker.transform.position), 1e-4f, message);
        }

        [Test]
        public void ThePlug_HoldsThePin_UntilThePointerStaysOnAnotherOne()
        {
            CableController cable = Cable();
            CablePlug plug = PickUpPlug(cable);

            plug.UpdateCarry(RayTo(PinPosition("GPIO25")));
            AssertMarkerAt("GPIO25", "the first pin is chosen at once");

            now = 0.05f;
            plug.UpdateCarry(RayTo(PinPosition("GPIO26")));
            AssertMarkerAt("GPIO25", "the hand moved to the next pin, but the marker waits");

            now = 0.20f;
            plug.UpdateCarry(RayTo(PinPosition("GPIO26")));
            AssertMarkerAt("GPIO25", "0.15 s on the new pin is not enough");

            now = 0.31f;
            plug.UpdateCarry(RayTo(PinPosition("GPIO26")));
            AssertMarkerAt("GPIO26", "0.26 s on the new pin: the marker follows");

            plug.EndCarry();
            Assert.IsTrue(cable.IsConnected(CableEnd.A));
            Assert.AreEqual("esp32:GPIO26", cable.GetTarget(CableEnd.A).PointKey);
        }

        [Test]
        public void AShakingHand_PlugsTheCableIntoThePinItWasOver_NotItsNeighbor()
        {
            CableController cable = Cable();
            CablePlug plug = PickUpPlug(cable);

            // The pointer flips between GPIO25 and GPIO26 every 50 ms, and the trigger is released in the middle of it.
            for (int i = 0; i <= 20; i++)
            {
                now = i * 0.05f;
                plug.UpdateCarry(RayTo(PinPosition(i % 2 == 0 ? "GPIO25" : "GPIO26")));
            }
            plug.EndCarry();

            Assert.IsTrue(cable.IsConnected(CableEnd.A));
            Assert.AreEqual("esp32:GPIO25", cable.GetTarget(CableEnd.A).PointKey, "the first pin it was steady on");
        }

        [Test]
        public void WithTheHelpOff_ThePlugFollowsThePointerAtOnce()
        {
            CablePlug.SwitchDelaySeconds = 0f;
            CablePlug plug = PickUpPlug(Cable());

            plug.UpdateCarry(RayTo(PinPosition("GPIO25")));
            now = 0.001f;
            plug.UpdateCarry(RayTo(PinPosition("GPIO26")));

            AssertMarkerAt("GPIO26", "no delay");
        }

        [Test]
        public void MovingAwayFromEveryPin_HidesTheMarkerAtOnce()
        {
            CablePlug plug = PickUpPlug(Cable());
            plug.UpdateCarry(RayTo(PinPosition("GPIO25")));
            Assert.IsTrue(context.Marker.IsVisible);

            now = 0.01f;
            float benchY = labObject.GetComponent<LabEnvironment>().BenchSurfaceY;
            plug.UpdateCarry(RayTo(new Vector3(0.5f, benchY + 0.05f, -0.2f)));

            Assert.IsFalse(context.Marker.IsVisible, "leaving the pin is not delayed");
        }

        [Test]
        public void ANewCarry_StartsWithoutAnyHeldPin()
        {
            CableController cable = Cable();
            CablePlug plug = PickUpPlug(cable);
            plug.UpdateCarry(RayTo(PinPosition("GPIO25")));
            plug.EndCarry();
            cable.GetPlug(CableEnd.A).BeginCarry(RayTo(cable.GetPlug(CableEnd.A).transform.position)); // picks it up again: the pin is released

            now = 0.01f;
            cable.GetPlug(CableEnd.A).UpdateCarry(RayTo(PinPosition("GPIO27")));

            AssertMarkerAt("GPIO27", "the pin held in the last carry is forgotten");
        }
    }
}
