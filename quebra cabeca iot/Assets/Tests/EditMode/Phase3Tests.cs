using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>Phase 3 checks: picking up, moving, turning, snapping, dropping and cable connections.</summary>
    public class Phase3Tests
    {
        private class FakePointer : IPointerInput
        {
            public Vector2 ScreenPosition { get; set; }
            public bool GrabPressed { get; set; }
            public bool GrabHeld { get; set; }
            public bool GrabReleased { get; set; }
            public float RotateDegrees { get; set; }
            public bool CameraLookActive { get; set; }
        }

        private static readonly Vector3 CameraPosition = new Vector3(0f, 1.55f, -1.6f);

        private GameObject labObject;
        private LabEnvironment lab;
        private ComponentSpawner spawner;
        private LabContext context;
        private List<string> messages;

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            lab = labObject.AddComponent<LabEnvironment>();
            lab.Build();
            spawner = labObject.AddComponent<ComponentSpawner>();
            messages = new List<string>();
            spawner.Context.MessageRaised += (text, kind) => messages.Add(text);
            spawner.Spawn();
            context = spawner.Context;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(labObject);
        }

        // ---------- Helpers ----------

        private static Ray RayTo(Vector3 point) => new Ray(CameraPosition, (point - CameraPosition).normalized);

        private ComponentBase Comp(Component model) => model.GetComponent<ComponentBase>();

        private ComponentBase Led(LedColor color) => Comp(spawner.Leds.First(l => l.LedColor == color));

        private SnapPoint Snap(string id) => context.SnapPoints.First(s => s.Id == id);

        /// <summary>Picks a component, points at a place, releases, and lets the motion finish.</summary>
        private void CarryTo(ComponentBase component, Vector3 target, float turnDegrees = 0f)
        {
            component.BeginCarry(RayTo(component.transform.position));
            if (turnDegrees != 0f) component.Rotate(turnDegrees);
            component.UpdateCarry(RayTo(target));
            component.EndCarry();
            component.FinishMotion();
        }

        private void DragPlug(CablePlug plug, Vector3 target)
        {
            plug.BeginCarry(RayTo(plug.transform.position));
            plug.UpdateCarry(RayTo(target));
            plug.EndCarry();
        }

        private CableController Cable(JumperColor color) => spawner.CableControllers.First(c => c.JumperColor == color);

        private Vector3 PinPosition(string pin) => spawner.Esp32.GetPin(pin).position;

        // ---------- Setup ----------

        [Test]
        public void Spawner_CreatesSnapPointsAndConnectionPoints()
        {
            Assert.AreEqual(8, context.SnapPoints.Count);   // 2 bench areas, 3 LED compartments, 3 resistor positions
            Assert.AreEqual(34, context.ConnectionPoints.Count); // 30 ESP32 pins, 3 jacks, 1 return post
            Assert.AreEqual(6, spawner.CableControllers.Count);
            Assert.AreEqual(12, labObject.GetComponentsInChildren<CablePlug>().Length);
            Assert.IsNotNull(context.Marker);
            Assert.IsFalse(context.Marker.IsVisible);
            Assert.AreEqual(9, context.Components.Count); // traffic light, ESP32, breadboard, 3 LEDs, 3 resistors
        }

        [Test]
        public void Spawner_OnlyTheTrafficLightIsFixed()
        {
            foreach (var component in context.Components)
                Assert.AreEqual(component.Type == ComponentType.TrafficLight, component.IsFixed, component.Id);
            Assert.IsFalse(Comp(spawner.TrafficLight).CanGrab);
            Assert.IsTrue(Led(LedColor.Red).CanGrab);
        }

        [Test]
        public void Spawner_StartsWithNothingInstalledOrConnected()
        {
            Assert.IsEmpty(context.Circuit.Placements);
            Assert.IsEmpty(context.Circuit.Connections);
            Assert.IsTrue(context.SnapPoints.All(s => s.IsFree && s.Guide == GuideState.Hidden));
        }

        [Test]
        public void Components_HaveColliders_AndTheTrafficLightHasTwo()
        {
            foreach (var component in context.Components)
                Assert.IsNotNull(component.GetComponent<Collider>(), component.Id);
            Assert.AreEqual(2, spawner.TrafficLight.GetComponents<BoxCollider>().Length);
            Assert.AreEqual(1, spawner.Esp32.GetComponents<BoxCollider>().Length);
        }

        [Test]
        public void SnapPointsAreFarFromTheInitialPositionsOfComponents()
        {
            foreach (var component in context.Components.Where(c => !c.IsFixed))
            {
                Vector3 center = component.GetBounds().center;
                foreach (var snap in context.SnapPoints)
                    Assert.Greater(Vector3.Distance(center, snap.transform.position), snap.Radius, $"{component.Id} starts inside {snap.Id}");
            }
        }

        // ---------- Pick up, move, turn, drop ----------

        [Test]
        public void Carry_LiftsTheComponentAboveTheBench_AndFollowsThePointer()
        {
            var resistor = Comp(spawner.Resistors[0]);
            float before = resistor.GetBounds().min.y;
            Assert.AreEqual(lab.BenchSurfaceY, before, 0.003f);

            resistor.BeginCarry(RayTo(resistor.transform.position));
            Assert.IsTrue(resistor.IsCarried);
            var target = new Vector3(-0.1f, lab.BenchSurfaceY + 0.07f, 0.0f);
            resistor.UpdateCarry(RayTo(target));
            resistor.FinishMotion();

            Assert.AreEqual(lab.BenchSurfaceY + ComponentBase.CarryLift, resistor.GetBounds().min.y, 0.003f);
            Assert.AreEqual(target.x, resistor.transform.position.x, 0.03f);
        }

        [Test]
        public void Drop_RestsOnTheBenchSurface()
        {
            var resistor = Comp(spawner.Resistors[0]);
            CarryTo(resistor, new Vector3(-0.1f, lab.BenchSurfaceY + 0.07f, -0.05f));
            Assert.IsFalse(resistor.IsCarried);
            Assert.AreEqual(lab.BenchSurfaceY, resistor.GetBounds().min.y, 0.003f);
            Assert.IsNull(resistor.InstalledIn);
        }

        [Test]
        public void Drop_StaysInsideTheBenchArea()
        {
            var led = Led(LedColor.Green);
            CarryTo(led, new Vector3(5f, lab.BenchSurfaceY, 0f)); // far to the right of the bench
            Bounds b = led.GetBounds();
            Assert.LessOrEqual(b.max.x, context.BenchArea.max.x + 1e-3f);
            Assert.GreaterOrEqual(b.min.x, context.BenchArea.min.x - 1e-3f);

            CarryTo(led, new Vector3(-5f, lab.BenchSurfaceY, 5f));
            b = led.GetBounds();
            Assert.GreaterOrEqual(b.min.x, context.BenchArea.min.x - 1e-3f);
            Assert.LessOrEqual(b.max.z, context.BenchArea.max.z + 1e-3f);
        }

        [Test]
        public void Drop_OverTheBreadboardRestsOnTopOfIt()
        {
            var board = Comp(spawner.Breadboard);
            var resistor = Comp(spawner.Resistors[0]);
            Vector3 over = board.GetBounds().center;
            over.y = lab.BenchSurfaceY + 0.07f;

            CarryTo(resistor, over);
            Assert.AreEqual(board.GetBounds().max.y, resistor.GetBounds().min.y, 0.004f);
        }

        [Test]
        public void Rotate_TurnsTheCarriedComponentAroundTheVerticalAxis()
        {
            var board = Comp(spawner.Breadboard);
            float yaw = board.transform.eulerAngles.y;
            board.BeginCarry(RayTo(board.transform.position));
            board.Rotate(90f);
            board.FinishMotion();
            Assert.AreEqual(Mathf.DeltaAngle(yaw, 90f), Mathf.DeltaAngle(yaw, board.transform.eulerAngles.y), 0.5f);
            Assert.AreEqual(0f, board.transform.eulerAngles.x, 0.5f);

            board.EndCarry();
            board.FinishMotion();
            Assert.AreEqual(90f, board.transform.eulerAngles.y, 0.5f);
        }

        [Test]
        public void Rotate_IsIgnoredWhenNothingIsCarried()
        {
            var board = Comp(spawner.Breadboard);
            Quaternion before = board.transform.rotation;
            board.Rotate(90f);
            board.FinishMotion();
            Assert.AreEqual(0f, Quaternion.Angle(before, board.transform.rotation), 1e-3f);
        }

        [Test]
        public void FixedComponents_CannotBePickedUp()
        {
            var tl = Comp(spawner.TrafficLight);
            Vector3 before = tl.transform.position;
            tl.BeginCarry(RayTo(tl.transform.position));
            Assert.IsFalse(tl.IsCarried);
            Assert.AreEqual(0f, Vector3.Distance(before, tl.transform.position), 1e-6f);
        }

        // ---------- Snapping: LEDs ----------

        [Test]
        public void Led_SnapsIntoItsCompartment_AndIsRecordedInTheCircuit()
        {
            var led = Led(LedColor.Red);
            SnapPoint slot = Snap(CircuitNames.LedSlot(LedColor.Red));

            CarryTo(led, slot.transform.position);

            Assert.AreSame(slot, led.InstalledIn);
            Assert.AreSame(led, slot.Occupant);
            Assert.AreEqual(0f, Vector3.Distance(slot.transform.position, led.transform.position), 1e-4f);
            Assert.AreEqual(0f, Quaternion.Angle(slot.transform.rotation, led.transform.rotation), 0.5f);

            PlacementData placement = context.Circuit.GetPlacement(slot.Id);
            Assert.IsNotNull(placement);
            Assert.AreEqual("led-red", placement.ComponentId);
            Assert.AreEqual(ComponentType.Led, placement.ComponentType);
            Assert.IsFalse(placement.Reversed);
            CollectionAssert.Contains(messages, "LED vermelho encaixado.");
        }

        [Test]
        public void Led_TurnedHalfwayAround_SnapsWithReversedPolarity()
        {
            var led = Led(LedColor.Green);
            SnapPoint slot = Snap(CircuitNames.LedSlot(LedColor.Green));

            CarryTo(led, slot.transform.position, turnDegrees: 180f);

            Assert.AreSame(slot, led.InstalledIn);
            Assert.IsTrue(context.Circuit.GetPlacement(slot.Id).Reversed);
            // The dome still points out of the front, only the legs are swapped.
            Assert.AreEqual(1f, Vector3.Dot(led.transform.up, slot.transform.up), 1e-3f);
            Assert.AreEqual(-1f, Vector3.Dot(led.transform.right, slot.transform.right), 1e-3f);
        }

        [Test]
        public void Led_Polarity_FollowsTheLegsNotTheAngleSteps()
        {
            var led = Led(LedColor.Yellow);
            SnapPoint slot = Snap(CircuitNames.LedSlot(LedColor.Yellow));

            // 15 degree steps: 75 degrees is still on the normal side, 105 is on the reversed side.
            CarryTo(led, slot.transform.position, turnDegrees: 75f);
            Assert.IsFalse(context.Circuit.GetPlacement(slot.Id).Reversed);

            CarryTo(led, slot.transform.position, turnDegrees: 105f - 0f);
            Assert.IsTrue(context.Circuit.GetPlacement(slot.Id).Reversed);
        }

        [Test]
        public void Led_OfTheWrongColor_IsRejected_AndStaysAvailable()
        {
            var yellow = Led(LedColor.Yellow);
            SnapPoint redSlot = Snap(CircuitNames.LedSlot(LedColor.Red));

            CarryTo(yellow, redSlot.transform.position);

            Assert.IsNull(yellow.InstalledIn);
            Assert.IsTrue(redSlot.IsFree);
            Assert.IsNull(context.Circuit.GetPlacement(redSlot.Id));
            Assert.IsTrue(yellow.CanGrab);
            Assert.IsTrue(messages.Any(m => m.Contains("Este compartimento é do LED vermelho") && m.Contains("amarelo")), string.Join(" | ", messages));
            Assert.IsTrue(messages.Any(m => m.Contains("continua disponível")));
        }

        [Test]
        public void Component_OfTheWrongType_IsRejected()
        {
            var board = Comp(spawner.Breadboard);
            SnapPoint slot = Snap(CircuitNames.LedSlot(LedColor.Red));

            CarryTo(board, slot.transform.position);

            Assert.IsNull(board.InstalledIn);
            Assert.IsTrue(messages.Any(m => m.Contains("Este local é para o LED vermelho")), string.Join(" | ", messages));
        }

        [Test]
        public void Led_CannotBeInstalledInATakenCompartment()
        {
            var first = Comp(spawner.Resistors[0]);
            var second = Comp(spawner.Resistors[1]);
            SnapPoint pose = Snap(CircuitNames.ResistorSlot(LedColor.Yellow));

            CarryTo(first, pose.transform.position);
            Assert.AreSame(pose, first.InstalledIn);

            CarryTo(second, pose.transform.position);
            Assert.IsNull(second.InstalledIn);
            Assert.AreSame(first, pose.Occupant);
            Assert.IsTrue(messages.Any(m => m.Contains("já está ocupado")));
        }

        [Test]
        public void PickingUpAnInstalledComponent_RemovesItFromTheCircuit()
        {
            var led = Led(LedColor.Red);
            SnapPoint slot = Snap(CircuitNames.LedSlot(LedColor.Red));
            CarryTo(led, slot.transform.position);
            Assert.IsNotNull(context.Circuit.GetPlacement(slot.Id));

            led.BeginCarry(RayTo(led.transform.position));

            Assert.IsNull(led.InstalledIn);
            Assert.IsTrue(slot.IsFree);
            Assert.IsNull(context.Circuit.GetPlacement(slot.Id));
        }

        // ---------- Snapping: resistors and bench areas ----------

        [Test]
        public void Resistor_SnapsOntoItsPositionWithTheLegsOnThePads()
        {
            var resistor = Comp(spawner.Resistors[2]);
            SnapPoint pose = Snap(CircuitNames.ResistorSlot(LedColor.Green));

            CarryTo(resistor, pose.transform.position);

            Assert.AreSame(pose, resistor.InstalledIn);
            var model = spawner.Resistors[2];
            float legTipY = model.Terminal1.position.y;
            Assert.AreEqual(spawner.TrafficLight.transform.position.y + LabScale.Mm(4f), legTipY, 1e-3f); // base top
            Assert.AreEqual(model.Terminal1.position.z, model.Terminal2.position.z, 1e-4f);
        }

        [Test]
        public void Breadboard_SnapsIntoItsArea_AndOnlyTheBreadboardFits()
        {
            var board = Comp(spawner.Breadboard);
            var esp = Comp(spawner.Esp32);
            SnapPoint boardArea = Snap(CircuitNames.BreadboardArea);
            SnapPoint espArea = Snap(CircuitNames.Esp32Area);

            CarryTo(esp, boardArea.transform.position);
            Assert.IsNull(esp.InstalledIn, "the ESP32 must not fit the breadboard area");

            CarryTo(board, boardArea.transform.position);
            Assert.AreSame(boardArea, board.InstalledIn);
            Assert.AreEqual(lab.BenchSurfaceY, board.GetBounds().min.y, 1e-3f);

            CarryTo(esp, espArea.transform.position);
            Assert.AreSame(espArea, esp.InstalledIn);
            Assert.AreEqual(2, context.Circuit.Placements.Count);
        }

        [Test]
        public void Guides_ShowOnlyForMatchingFreePlaces_WhileCarrying()
        {
            var led = Led(LedColor.Red);
            led.BeginCarry(RayTo(led.transform.position));

            foreach (var snap in context.SnapPoints)
                Assert.AreEqual(snap.Accepts == ComponentType.Led ? GuideState.Available : GuideState.Hidden, snap.Guide, snap.Id);

            led.UpdateCarry(RayTo(Snap(CircuitNames.LedSlot(LedColor.Red)).transform.position));
            Assert.AreEqual(GuideState.Active, Snap(CircuitNames.LedSlot(LedColor.Red)).Guide);

            led.UpdateCarry(RayTo(Snap(CircuitNames.LedSlot(LedColor.Green)).transform.position));
            Assert.AreEqual(GuideState.Rejected, Snap(CircuitNames.LedSlot(LedColor.Green)).Guide);

            led.EndCarry();
            Assert.IsTrue(context.SnapPoints.All(s => s.Guide == GuideState.Hidden));
        }

        // ---------- Cables ----------

        [Test]
        public void Cable_StartsLyingOnTheBenchWithBothEndsFree()
        {
            foreach (var cable in spawner.CableControllers)
            {
                Assert.IsFalse(cable.IsConnected(CableEnd.A));
                Assert.IsFalse(cable.IsConnected(CableEnd.B));
                Assert.AreEqual(lab.BenchSurfaceY + CableController.LyingHeight, cable.GetTipPosition(CableEnd.A).y, 1e-4f);
            }
        }

        [Test]
        public void Plug_ConnectsToAnEsp32Pin_AndOccupiesIt()
        {
            var cable = Cable(JumperColor.Yellow);
            DragPlug(cable.GetPlug(CableEnd.A), PinPosition("GPIO25"));

            Assert.IsTrue(cable.IsConnected(CableEnd.A));
            Assert.AreEqual("esp32:GPIO25", cable.GetTarget(CableEnd.A).PointKey);
            Assert.IsTrue(context.Circuit.IsPointOccupied(CircuitNames.Esp32Point("GPIO25")));
            Assert.AreEqual(0f, Vector3.Distance(PinPosition("GPIO25"), cable.GetTipPosition(CableEnd.A)), 1e-5f);
            Assert.IsEmpty(context.Circuit.Connections, "one end alone is not a connection");
        }

        [Test]
        public void Cable_WithBothEndsPlugged_IsRecordedAsAConnection()
        {
            var cable = Cable(JumperColor.Yellow);
            DragPlug(cable.GetPlug(CableEnd.A), PinPosition("GPIO25"));
            DragPlug(cable.GetPlug(CableEnd.B), spawner.TrafficLight.GetResistorJack(LedColor.Red).position);

            Assert.IsTrue(cable.IsFullyConnected);
            ConnectionData connection = context.Circuit.Connections.Single();
            Assert.AreEqual("cable-yellow", connection.CableId);
            Assert.AreEqual("esp32:GPIO25", connection.NodeA);
            Assert.AreEqual("jack:Red", connection.NodeB);
            Assert.IsTrue(context.Circuit.AreNodesConnected("esp32:GPIO25", "jack:Red"));
            Assert.IsFalse(context.Circuit.AreNodesConnected("esp32:GPIO26", "jack:Red"));
            Assert.IsTrue(messages.Any(m => m.Contains("Cabo ligado nas duas pontas")));
        }

        [Test]
        public void Gnd_PinsOfTheEsp32_ShareOneNode()
        {
            var cable = Cable(JumperColor.Black);
            DragPlug(cable.GetPlug(CableEnd.A), PinPosition("GND_2"));
            Assert.AreEqual("esp32:GND", cable.GetTarget(CableEnd.A).NodeId);
            Assert.AreEqual("esp32:GND_2", cable.GetTarget(CableEnd.A).PointKey);
        }

        [Test]
        public void Cables_CanBeJoinedThroughTheBreadboardStrips()
        {
            Vector3 a8 = spawner.Breadboard.GetHoleWorldPosition('a', 8);
            Vector3 c8 = spawner.Breadboard.GetHoleWorldPosition('c', 8);
            Vector3 f8 = spawner.Breadboard.GetHoleWorldPosition('f', 8);

            var first = Cable(JumperColor.Yellow);
            DragPlug(first.GetPlug(CableEnd.A), PinPosition("GPIO25"));
            DragPlug(first.GetPlug(CableEnd.B), a8);

            var second = Cable(JumperColor.Orange);
            DragPlug(second.GetPlug(CableEnd.A), c8);
            DragPlug(second.GetPlug(CableEnd.B), spawner.TrafficLight.GetResistorJack(LedColor.Red).position);

            Assert.IsTrue(context.Circuit.AreNodesConnected("esp32:GPIO25", "jack:Red"));
            Assert.AreEqual("breadboard:col8-top", first.GetTarget(CableEnd.B).NodeId);
            Assert.AreEqual("breadboard:col8-top", second.GetTarget(CableEnd.A).NodeId);

            // The other half of the column is a different strip, and the channel in the middle separates them.
            var third = Cable(JumperColor.Green);
            DragPlug(third.GetPlug(CableEnd.A), f8);
            Assert.AreEqual("breadboard:col8-bottom", third.GetTarget(CableEnd.A).NodeId);
            Assert.IsFalse(context.Circuit.AreNodesConnected("breadboard:col8-top", "breadboard:col8-bottom"));
        }

        [Test]
        public void Rails_AreOneNodeAlongTheirWholeLength()
        {
            var cable = Cable(JumperColor.Red);
            DragPlug(cable.GetPlug(CableEnd.A), spawner.Breadboard.GetRailHoleWorldPosition(BreadboardRail.TopPlus, 3));
            var other = Cable(JumperColor.Black);
            DragPlug(other.GetPlug(CableEnd.A), spawner.Breadboard.GetRailHoleWorldPosition(BreadboardRail.TopPlus, 20));
            Assert.AreEqual(cable.GetTarget(CableEnd.A).NodeId, other.GetTarget(CableEnd.A).NodeId);
            Assert.AreNotEqual(cable.GetTarget(CableEnd.A).PointKey, other.GetTarget(CableEnd.A).PointKey);
        }

        [Test]
        public void Plug_CannotUseAPointThatIsAlreadyTaken()
        {
            DragPlug(Cable(JumperColor.Yellow).GetPlug(CableEnd.A), PinPosition("GPIO25"));

            var second = Cable(JumperColor.Orange);
            DragPlug(second.GetPlug(CableEnd.A), PinPosition("GPIO25"));

            Assert.IsFalse(second.IsConnected(CableEnd.A));
            Assert.IsTrue(messages.Any(m => m.Contains("já está em uso")), string.Join(" | ", messages));
            Assert.IsEmpty(context.Circuit.Connections);
        }

        [Test]
        public void TwoEndsOfOneCable_CannotShareAPoint()
        {
            var cable = Cable(JumperColor.Green);
            DragPlug(cable.GetPlug(CableEnd.A), PinPosition("GPIO27"));
            DragPlug(cable.GetPlug(CableEnd.B), PinPosition("GPIO27"));
            Assert.IsFalse(cable.IsConnected(CableEnd.B));
        }

        [Test]
        public void PullingAPlugOut_RemovesTheConnectionAndFreesThePoint()
        {
            var cable = Cable(JumperColor.Yellow);
            DragPlug(cable.GetPlug(CableEnd.A), PinPosition("GPIO25"));
            DragPlug(cable.GetPlug(CableEnd.B), spawner.TrafficLight.GetResistorJack(LedColor.Red).position);
            Assert.IsNotEmpty(context.Circuit.Connections);

            CablePlug plug = cable.GetPlug(CableEnd.A);
            plug.BeginCarry(RayTo(PinPosition("GPIO25")));

            Assert.IsFalse(cable.IsConnected(CableEnd.A));
            Assert.IsTrue(cable.IsCarried(CableEnd.A));
            Assert.IsEmpty(context.Circuit.Connections);
            Assert.IsFalse(context.Circuit.IsPointOccupied(CircuitNames.Esp32Point("GPIO25")));
            Assert.IsTrue(cable.IsConnected(CableEnd.B), "the other end stays plugged");
        }

        [Test]
        public void Plug_ShowsTheMarkerOverAPoint_AndHidesItElsewhere()
        {
            var cable = Cable(JumperColor.Yellow);
            CablePlug plug = cable.GetPlug(CableEnd.A);
            plug.BeginCarry(RayTo(plug.transform.position));

            plug.UpdateCarry(RayTo(PinPosition("GPIO26")));
            Assert.IsTrue(context.Marker.IsVisible);
            Assert.AreEqual(0f, Vector3.Distance(PinPosition("GPIO26"), context.Marker.transform.position), 1e-5f);

            plug.UpdateCarry(RayTo(new Vector3(0.5f, lab.BenchSurfaceY + 0.05f, -0.2f)));
            Assert.IsFalse(context.Marker.IsVisible);

            plug.EndCarry();
            Assert.IsFalse(context.Marker.IsVisible);
        }

        [Test]
        public void Plug_ReleasedAwayFromAnyPoint_LiesOnTheBench()
        {
            var cable = Cable(JumperColor.Red);
            DragPlug(cable.GetPlug(CableEnd.A), new Vector3(0.6f, lab.BenchSurfaceY + 0.06f, -0.2f));

            Assert.IsFalse(cable.IsConnected(CableEnd.A));
            Assert.IsFalse(cable.IsCarried(CableEnd.A));
            Assert.AreEqual(lab.BenchSurfaceY + CableController.LyingHeight, cable.GetTipPosition(CableEnd.A).y, 1e-3f);
        }

        [Test]
        public void Plug_ReleasedOverTheBreadboard_LiesOnTopOfIt()
        {
            var board = Comp(spawner.Breadboard);
            var cable = Cable(JumperColor.Red);
            // Aim at the hover height above the middle of the board. The ray reaches the board plane further away,
            // outside the board, so no hole is within reach and the plug is simply dropped.
            Vector3 over = board.GetBounds().center;
            over.y = lab.BenchSurfaceY + LabContext.PlugHoverHeight;
            DragPlug(cable.GetPlug(CableEnd.A), over);

            Assert.IsFalse(cable.IsConnected(CableEnd.A));
            Assert.AreEqual(board.GetBounds().max.y + CableController.LyingHeight, cable.GetTipPosition(CableEnd.A).y, 0.003f);
        }

        [Test]
        public void ConnectedPlug_FollowsTheComponentWhenItMoves()
        {
            var cable = Cable(JumperColor.Green);
            DragPlug(cable.GetPlug(CableEnd.A), PinPosition("GPIO27"));

            var esp = Comp(spawner.Esp32);
            esp.transform.position += new Vector3(0.1f, 0f, 0.05f);
            cable.Refresh();

            Assert.AreEqual(0f, Vector3.Distance(PinPosition("GPIO27"), cable.Model.TipA.position), 1e-5f);
            Assert.AreEqual(0f, Vector3.Distance(PinPosition("GPIO27"), cable.GetTipPosition(CableEnd.A)), 1e-5f);
        }

        [Test]
        public void Wire_ReachesBothPlugs_AfterConnecting()
        {
            var cable = Cable(JumperColor.Yellow);
            DragPlug(cable.GetPlug(CableEnd.A), PinPosition("GPIO25"));
            DragPlug(cable.GetPlug(CableEnd.B), spawner.TrafficLight.GetResistorJack(LedColor.Red).position);

            cable.Refresh(); // in the game, LateUpdate does this every frame
            float plugLength = LabScale.Mm(17f);
            Bounds wire = cable.Model.WireMesh.bounds;
            Vector3 a = PinPosition("GPIO25") + Vector3.up * plugLength;
            Vector3 b = spawner.TrafficLight.GetResistorJack(LedColor.Red).position + Vector3.up * plugLength;
            Assert.IsTrue(wire.Contains(a) || wire.SqrDistance(a) < 1e-4f);
            Assert.IsTrue(wire.Contains(b) || wire.SqrDistance(b) < 1e-4f);
        }

        // ---------- Pointer: ObjectGrabber ----------

        [Test]
        public void Grabber_HoversWhatItPointsAt_AndTintsIt()
        {
            var grabber = new GameObject("Grabber").AddComponent<ObjectGrabber>();
            try
            {
                var led = Led(LedColor.Green);
                Material original = spawner.Leds.First(l => l.LedColor == LedColor.Green).Dome.sharedMaterial;

                grabber.Tick(new FakePointer(), RayTo(led.GetBounds().center));
                Assert.AreSame(led, grabber.Hovered);
                Assert.AreNotSame(original, spawner.Leds.First(l => l.LedColor == LedColor.Green).Dome.sharedMaterial);

                grabber.Tick(new FakePointer(), RayTo(new Vector3(0.1f, lab.BenchSurfaceY, -0.38f)));
                Assert.IsNull(grabber.Hovered);
                Assert.AreSame(original, spawner.Leds.First(l => l.LedColor == LedColor.Green).Dome.sharedMaterial);
            }
            finally
            {
                Object.DestroyImmediate(grabber.gameObject);
            }
        }

        [Test]
        public void Grabber_PicksCarriesAndDrops_WithTheButton()
        {
            var grabber = new GameObject("Grabber").AddComponent<ObjectGrabber>();
            try
            {
                var led = Led(LedColor.Red);
                SnapPoint slot = Snap(CircuitNames.LedSlot(LedColor.Red));

                grabber.Tick(new FakePointer { GrabPressed = true, GrabHeld = true }, RayTo(led.GetBounds().center));
                Assert.AreSame(led, grabber.Carried);
                Assert.IsTrue(led.IsCarried);

                grabber.Tick(new FakePointer { GrabHeld = true, RotateDegrees = 15f }, RayTo(slot.transform.position));
                Assert.IsTrue(led.IsCarried);

                grabber.Tick(new FakePointer { GrabReleased = true }, RayTo(slot.transform.position));
                Assert.IsNull(grabber.Carried);
                Assert.AreSame(slot, led.InstalledIn);
            }
            finally
            {
                Object.DestroyImmediate(grabber.gameObject);
            }
        }

        [Test]
        public void Grabber_DoesNotPickWhileTheCameraIsTurning()
        {
            var grabber = new GameObject("Grabber").AddComponent<ObjectGrabber>();
            try
            {
                var led = Led(LedColor.Red);
                grabber.Tick(new FakePointer { GrabPressed = true, GrabHeld = true, CameraLookActive = true }, RayTo(led.GetBounds().center));
                Assert.IsNull(grabber.Carried);
                Assert.IsNull(grabber.Hovered);
            }
            finally
            {
                Object.DestroyImmediate(grabber.gameObject);
            }
        }

        [Test]
        public void Grabber_SeesThroughTheTrafficLight_ToPickAnInstalledLed()
        {
            var led = Led(LedColor.Red);
            SnapPoint slot = Snap(CircuitNames.LedSlot(LedColor.Red));
            CarryTo(led, slot.transform.position);
            Assert.AreSame(slot, led.InstalledIn);

            // The traffic light's own box is in front of the LED but cannot be picked, so it must be skipped.
            Assert.AreSame(led, ObjectGrabber.FindGrabbable(RayTo(led.GetBounds().center)));
        }

        [Test]
        public void Grabber_TheBenchBlocksTheRay()
        {
            // A ray that goes down to the bench far from any component finds nothing.
            Assert.IsNull(ObjectGrabber.FindGrabbable(RayTo(new Vector3(0.1f, lab.BenchSurfaceY, -0.38f))));
        }

        [Test]
        public void Grabber_PicksACablePlug()
        {
            var plug = Cable(JumperColor.Red).GetPlug(CableEnd.A);
            IGrabbable found = ObjectGrabber.FindGrabbable(RayTo(plug.transform.position + plug.transform.up * LabScale.Mm(9f)));
            Assert.AreSame(plug, found);
        }

        // ---------- Context lookups ----------

        [Test]
        public void Context_FindsPinsJacksAndHoles_ByThePointerRay()
        {
            Assert.IsTrue(context.TryFindTarget(RayTo(PinPosition("GPIO26")), out var pin));
            Assert.AreEqual("esp32:GPIO26", pin.PointKey);

            Vector3 jack = spawner.TrafficLight.GetResistorJack(LedColor.Yellow).position;
            Assert.IsTrue(context.TryFindTarget(RayTo(jack), out var jackTarget));
            Assert.AreEqual("jack:Yellow", jackTarget.PointKey);

            Assert.IsTrue(context.TryFindTarget(RayTo(spawner.TrafficLight.ReturnTerminal.position), out var ret));
            Assert.AreEqual(CircuitNames.ReturnNode, ret.NodeId);

            Assert.IsTrue(context.TryFindTarget(RayTo(spawner.Breadboard.GetHoleWorldPosition('d', 12)), out var hole));
            Assert.AreEqual("breadboard:d12", hole.PointKey);
            Assert.AreEqual("protoboard d12", hole.Label);

            Assert.IsFalse(context.TryFindTarget(RayTo(new Vector3(0.6f, lab.BenchSurfaceY, -0.4f)), out _));
        }

        [Test]
        public void Breadboard_NearestHole_FindsTheClosestHoleAndRespectsTheLimit()
        {
            var board = spawner.Breadboard;
            Vector3 near = board.GetHoleWorldPosition('g', 21) + new Vector3(0.001f, 0.05f, -0.001f); // above the hole
            Assert.IsTrue(board.TryGetNearestHole(near, 0.006f, out BreadboardHole hole));
            Assert.AreEqual('g', hole.Row);
            Assert.AreEqual(21, hole.Column);
            Assert.AreEqual("col21-bottom", hole.StripId);

            Assert.IsTrue(board.TryGetNearestHole(board.GetRailHoleWorldPosition(BreadboardRail.BottomMinus, 7), 0.006f, out hole));
            Assert.IsTrue(hole.IsRail);
            Assert.AreEqual(BreadboardRail.BottomMinus, hole.Rail);
            Assert.AreEqual(7, hole.Index);

            Vector3 between = board.GetHoleWorldPosition('e', 5) + new Vector3(0f, 0f, -LabScale.Mm(3.81f)); // channel
            Assert.IsFalse(board.TryGetNearestHole(between, 0.002f, out _));
        }

        [Test]
        public void Breadboard_NearestHole_WorksWhenTheBoardIsTurned()
        {
            var board = spawner.Breadboard;
            board.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Vector3 target = board.GetHoleWorldPosition('b', 3);
            Assert.IsTrue(board.TryGetNearestHole(target, 0.004f, out BreadboardHole hole));
            Assert.AreEqual("b3", hole.Key);
        }

        // ---------- Circuit data ----------

        [Test]
        public void CircuitManager_TracksPlacementsPointsAndConnectivity()
        {
            var circuit = new CircuitManager();
            int changes = 0;
            circuit.Changed += () => changes++;

            circuit.SetPlacement("s1", new PlacementData("c1", ComponentType.Led, "s1", false));
            Assert.AreEqual("c1", circuit.GetPlacement("s1").ComponentId);
            Assert.IsTrue(circuit.RemovePlacement("s1"));
            Assert.IsFalse(circuit.RemovePlacement("s1"));

            Assert.IsTrue(circuit.TryOccupyPoint("p", "cableA"));
            Assert.IsTrue(circuit.TryOccupyPoint("p", "cableA"));
            Assert.IsFalse(circuit.TryOccupyPoint("p", "cableB"));
            circuit.ReleasePoint("p", "cableB");
            Assert.IsTrue(circuit.IsPointOccupied("p"));
            circuit.ReleasePoint("p", "cableA");
            Assert.IsFalse(circuit.IsPointOccupied("p"));

            ConnectionTarget T(string node) => new ConnectionTarget(node, node, node, "o", null, Vector3.zero);
            circuit.SetConnection(new ConnectionData("w1", T("a"), T("b")));
            circuit.SetConnection(new ConnectionData("w2", T("b"), T("c")));
            Assert.IsTrue(circuit.AreNodesConnected("a", "c"));
            Assert.IsFalse(circuit.AreNodesConnected("a", "d"));
            Assert.IsTrue(circuit.AreNodesConnected("a", "a"));
            Assert.AreEqual(2, circuit.ConnectionsAt("b").Count());

            circuit.RemoveConnection("w1");
            Assert.IsFalse(circuit.AreNodesConnected("a", "c"));
            Assert.Greater(changes, 5);

            circuit.Clear();
            Assert.IsEmpty(circuit.Connections);
        }

        [Test]
        public void BreadboardStrips_JoinFiveHolesOfAColumnHalf()
        {
            Assert.AreEqual(BreadboardModel.GetStripId('a', 10), BreadboardModel.GetStripId('e', 10));
            Assert.AreEqual(BreadboardModel.GetStripId('f', 10), BreadboardModel.GetStripId('j', 10));
            Assert.AreNotEqual(BreadboardModel.GetStripId('e', 10), BreadboardModel.GetStripId('f', 10));
            Assert.AreNotEqual(BreadboardModel.GetStripId('a', 10), BreadboardModel.GetStripId('a', 11));
        }

        // ---------- Helpers: ray math, clamping, tint ----------

        [Test]
        public void RayMath_PlaneAndDistance()
        {
            var ray = new Ray(new Vector3(0f, 2f, 0f), new Vector3(1f, -1f, 0f).normalized);
            Assert.IsTrue(RayMath.RayPlane(ray, 1f, out Vector3 hit));
            Assert.AreEqual(1f, hit.x, 1e-5f);
            Assert.AreEqual(1f, hit.y, 1e-5f);

            Assert.IsFalse(RayMath.RayPlane(ray, 3f, out _), "plane behind the ray");
            Assert.IsFalse(RayMath.RayPlane(new Ray(Vector3.zero, Vector3.right), 1f, out _), "parallel ray");

            Assert.AreEqual(0f, RayMath.DistanceToPoint(ray, new Vector3(2f, 0f, 0f)), 1e-5f);
            Assert.AreEqual(1f, RayMath.DistanceToPoint(new Ray(Vector3.zero, Vector3.forward), new Vector3(1f, 0f, 5f)), 1e-5f);
            Assert.AreEqual(2f, RayMath.DistanceToPoint(new Ray(Vector3.zero, Vector3.forward), new Vector3(0f, 0f, -2f)), 1e-5f);
        }

        [Test]
        public void ObjectMovement_ClampKeepsTheWholeObjectInsideTheArea()
        {
            var area = new Bounds(Vector3.zero, new Vector3(2f, 0f, 1f));
            var bounds = new Bounds(new Vector3(0.1f, 0f, 0f), new Vector3(0.4f, 0.1f, 0.2f)); // pivot 0.1 left of center

            Vector3 result = ObjectMovement.ClampToArea(new Vector3(9f, 1f, 9f), Vector3.zero, bounds, area);
            Assert.AreEqual(1f - 0.2f - 0.1f, result.x, 1e-5f);
            Assert.AreEqual(0.5f - 0.1f, result.z, 1e-5f);
            Assert.AreEqual(1f, result.y, 1e-6f);

            Vector3 inside = ObjectMovement.ClampToArea(new Vector3(0.2f, 0f, 0.1f), Vector3.zero, bounds, area);
            Assert.AreEqual(0.2f, inside.x, 1e-5f);
        }

        [Test]
        public void VisualStateTinter_RestoresTheOriginalMaterials()
        {
            var led = spawner.Leds[0];
            var tinter = new VisualStateTinter(led.transform);
            Material before = led.Dome.sharedMaterial;

            tinter.Set(VisualState.SnapValid);
            Material tinted = led.Dome.sharedMaterial;
            Assert.AreNotSame(before, tinted);
            tinter.Set(VisualState.SnapValid);
            Assert.AreSame(tinted, led.Dome.sharedMaterial);

            tinter.Set(VisualState.Normal);
            Assert.AreSame(before, led.Dome.sharedMaterial);
        }

        [Test]
        public void Tint_KeepsTheOriginalMaterialsUntouched_AndSharesCopies()
        {
            Material original = MaterialFactory.Get(new Color(0.3f, 0.4f, 0.5f));
            Color originalColor = original.color;
            Material a = MaterialFactory.GetTinted(original, Color.red, 0.5f, 0.3f);
            Material b = MaterialFactory.GetTinted(original, Color.red, 0.5f, 0.3f);
            Assert.AreSame(a, b);
            Assert.AreEqual(originalColor, original.color);
            Assert.AreNotEqual(originalColor, a.color);
        }

        // ---------- Models changed in this phase ----------

        [Test]
        public void TrafficLight_HasResistorPositionsJacksAndAReturnPost()
        {
            var tl = spawner.TrafficLight;
            Assert.IsNotNull(tl.ReturnTerminal);

            float red = tl.GetResistorPose(LedColor.Red).position.z;
            float yellow = tl.GetResistorPose(LedColor.Yellow).position.z;
            float green = tl.GetResistorPose(LedColor.Green).position.z;
            Assert.Less(red, yellow);   // red is the closest to the user (-Z)
            Assert.Less(yellow, green);
            Assert.AreEqual(LabScale.Mm(6f), yellow - red, 1e-4f);

            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
            {
                Assert.AreEqual(tl.GetResistorPose(color).position.z, tl.GetResistorJack(color).position.z, 1e-5f);
                Assert.Greater(tl.GetResistorJack(color).position.x, tl.GetResistorPose(color).position.x);
            }
        }

        [Test]
        public void Resistors_FitBetweenThePole_AndTheJacks()
        {
            // The pole is at the center with a 3 mm radius. The resistor body (6.3 mm long) must stay clear of it.
            var tl = spawner.TrafficLight;
            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
            {
                float z = tl.GetResistorPose(color).localPosition.z;
                Assert.Greater(Mathf.Abs(z), LabScale.Mm(3f + 1.4f), color.ToString());
            }
        }

        [Test]
        public void InterfaceManager_ShowsMessagesFromTheLab()
        {
            var go = new GameObject("UI");
            try
            {
                var ui = go.AddComponent<InterfaceManager>();
                Assert.IsNull(ui.CurrentMessage);
                ui.ShowMessage("teste", MessageKind.Info);
                Assert.AreEqual("teste", ui.CurrentMessage);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
