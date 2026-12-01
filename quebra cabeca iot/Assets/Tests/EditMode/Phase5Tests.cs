using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>
    /// Phase 5 checks: the step-by-step help. They use the real lab objects, assemble the circuit with the same pointer
    /// logic the user triggers, and check what the help says is pending and what it highlights.
    /// </summary>
    public class Phase5Tests
    {
        private static readonly Vector3 CameraPosition = new Vector3(0f, 1.55f, -1.6f);
        private static readonly LedColor[] Colors = { LedColor.Red, LedColor.Yellow, LedColor.Green };

        private GameObject labObject;
        private LabEnvironment lab;
        private ComponentSpawner spawner;
        private LabContext context;
        private ProgressManager progress;
        private HelpManager help;

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            lab = labObject.AddComponent<LabEnvironment>();
            lab.Build();
            spawner = labObject.AddComponent<ComponentSpawner>();
            spawner.Spawn();
            context = spawner.Context;
            progress = new ProgressManager(context.Circuit);
            help = new HelpManager(context, progress);
        }

        [TearDown]
        public void TearDown()
        {
            help.Dispose();
            progress.Dispose();
            Object.DestroyImmediate(labObject);
        }

        // ---------- Helpers ----------

        private static Ray RayTo(Vector3 point) => new Ray(CameraPosition, (point - CameraPosition).normalized);

        private SnapPoint Snap(string id) => context.SnapPoints.First(s => s.Id == id);

        private void CarryTo(Component model, string snapId, float turnDegrees = 0f)
        {
            ComponentBase component = model.GetComponent<ComponentBase>();
            component.BeginCarry(RayTo(component.transform.position));
            if (turnDegrees != 0f) component.Rotate(turnDegrees);
            component.UpdateCarry(RayTo(Snap(snapId).transform.position));
            component.EndCarry();
            component.FinishMotion();
        }

        private void Plug(CableController cable, CableEnd end, Vector3 target)
        {
            CablePlug plug = cable.GetPlug(end);
            plug.BeginCarry(RayTo(plug.transform.position));
            plug.UpdateCarry(RayTo(target));
            plug.EndCarry();
        }

        private CableController CableById(string id) => spawner.CableControllers.First(c => c.Id == id);

        private void InstallBreadboard() => CarryTo(spawner.Breadboard, CircuitNames.BreadboardArea);

        private void InstallLeds(float greenTurn = 0f)
        {
            foreach (LEDModel led in spawner.Leds)
                CarryTo(led, CircuitNames.LedSlot(led.LedColor), led.LedColor == LedColor.Green ? greenTurn : 0f);
        }

        private void InstallResistors()
        {
            for (int i = 0; i < 3; i++) CarryTo(spawner.Resistors[i], CircuitNames.ResistorSlot(Colors[i]));
        }

        private void InstallEsp32() => CarryTo(spawner.Esp32, CircuitNames.Esp32Area);

        private void WireGpio(string cableId, LedColor color)
        {
            CableController cable = CableById(cableId);
            Plug(cable, CableEnd.A, spawner.Esp32.GetPin(CircuitNames.GpioFor(color)).position);
            Plug(cable, CableEnd.B, spawner.TrafficLight.GetResistorJack(color).position);
        }

        private void WireGpios()
        {
            WireGpio("cable-red", LedColor.Red);
            WireGpio("cable-yellow", LedColor.Yellow);
            WireGpio("cable-green", LedColor.Green);
        }

        private void WireGnd()
        {
            CableController first = CableById("cable-black");
            Plug(first, CableEnd.A, spawner.Esp32.GetPin("GND").position);
            Plug(first, CableEnd.B, spawner.Breadboard.GetRailHoleWorldPosition(BreadboardRail.BottomMinus, 2));

            CableController second = CableById("cable-black-2");
            Plug(second, CableEnd.A, spawner.Breadboard.GetRailHoleWorldPosition(BreadboardRail.BottomMinus, 9));
            Plug(second, CableEnd.B, spawner.TrafficLight.ReturnTerminal.position);
        }

        private void AssembleEverything()
        {
            InstallBreadboard();
            InstallEsp32();
            InstallLeds();
            InstallResistors();
            WireGpios();
            WireGnd();
        }

        private static bool GuideVisible(SnapPoint snap)
        {
            Transform guide = snap.transform.Find("Guide");
            return guide != null && guide.gameObject.activeSelf;
        }

        // ---------- Steps ----------

        [Test]
        public void TheHelpHasTheSevenStepsOfTheProjectDocument()
        {
            Assert.AreEqual(7, HelpManager.Steps.Count);

            // The first five are the assembly stages, in the same order and with the same titles as the progress.
            for (int i = 0; i < 5; i++)
            {
                HelpStep step = HelpManager.Steps[i];
                Assert.AreEqual(HelpStepKind.Assembly, step.Kind);
                Assert.AreEqual(i, HelpManager.IndexOf(step.Assembly));
                Assert.AreEqual(ProgressManager.Title(step.Assembly), step.Title);
            }
            Assert.AreEqual(HelpStepKind.Verify, HelpManager.Steps[5].Kind);
            Assert.AreEqual(HelpStepKind.Run, HelpManager.Steps[6].Kind);

            foreach (HelpStep step in HelpManager.Steps)
            {
                Assert.IsNotEmpty(step.Title);
                Assert.IsNotEmpty(step.Instruction);
                Assert.IsNotEmpty(step.Feedback);
            }
        }

        // ---------- Navigation and progress ----------

        [Test]
        public void TheHelpStartsClosedOnTheFirstStep()
        {
            Assert.IsFalse(help.IsOpen);
            Assert.AreEqual(0, help.CurrentIndex);
            Assert.IsFalse(help.HasPrevious);
            Assert.IsTrue(help.HasNext);
        }

        [Test]
        public void TheUserCanGoForwardAndBack_ButNotPastTheEnds()
        {
            help.Open();
            help.Previous();
            Assert.AreEqual(0, help.CurrentIndex);

            help.Next();
            help.Next();
            Assert.AreEqual(2, help.CurrentIndex);
            help.Previous();
            Assert.AreEqual(1, help.CurrentIndex);

            help.GoTo(99);
            Assert.AreEqual(6, help.CurrentIndex);
            Assert.IsFalse(help.HasNext);
            help.Next();
            Assert.AreEqual(6, help.CurrentIndex);

            help.GoTo(-5);
            Assert.AreEqual(0, help.CurrentIndex);
        }

        [Test]
        public void ClosingAndReopening_KeepsTheStepTheUserWasReading()
        {
            help.Open();
            help.GoTo(3);

            help.Close();
            Assert.IsFalse(help.IsOpen);
            Assert.AreEqual(3, help.CurrentIndex);

            help.Open();
            Assert.IsTrue(help.IsOpen);
            Assert.AreEqual(3, help.CurrentIndex);

            help.Toggle();
            Assert.IsFalse(help.IsOpen);
            help.Toggle();
            Assert.IsTrue(help.IsOpen);
        }

        [Test]
        public void TheFirstTimeItOpens_ItGoesToTheFirstStepNotDoneYet()
        {
            InstallBreadboard();
            InstallLeds();

            help.Open();

            Assert.AreEqual(HelpManager.IndexOf(AssemblyStep.Resistors), help.CurrentIndex);
        }

        [Test]
        public void ItDoesNotJumpAroundAfterTheFirstOpening()
        {
            help.Open();
            Assert.AreEqual(0, help.CurrentIndex);
            help.Close();

            InstallBreadboard();
            InstallLeds();

            help.Open();
            Assert.AreEqual(0, help.CurrentIndex, "the user chose to stay on this step");
        }

        [Test]
        public void WhenTheWholeAssemblyIsDone_TheFirstOpeningSuggestsValidating()
        {
            InstallBreadboard();
            InstallEsp32();
            InstallLeds();
            InstallResistors();
            WireGpios();
            WireGnd();

            Assert.AreEqual(5, help.SuggestedIndex());

            context.Circuit.Validate();
            Assert.AreEqual(6, help.SuggestedIndex());
        }

        [Test]
        public void TheHelpOnlyGuides_ItNeverChangesTheCircuit()
        {
            help.Open();
            for (int i = 0; i < 10; i++) help.Next();
            for (int i = 0; i < 10; i++) help.Previous();
            help.Close();

            Assert.IsEmpty(context.Circuit.Placements);
            Assert.IsEmpty(context.Circuit.Connections);
            Assert.IsEmpty(context.Circuit.OccupiedPoints);
            Assert.IsTrue(context.Components.All(c => c.InstalledIn == null || c.IsFixed));
        }

        [Test]
        public void TheUserCanDoTheStepsAloneInAnyOrder_WhileTheHelpIsOpen()
        {
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Breadboard));

            // Working on a different step than the one shown is allowed.
            InstallEsp32();
            InstallLeds();

            Assert.AreEqual(0, help.CurrentIndex, "the help does not move the user");
            Assert.IsTrue(progress.IsStepDone(AssemblyStep.Esp32));
            Assert.IsTrue(progress.IsStepDone(AssemblyStep.Leds));
            Assert.IsFalse(help.CurrentDone);
        }

        // ---------- Step 1: breadboard ----------

        [Test]
        public void Step1_PointsAtTheBreadboardAndItsArea_ThenStopsWhenItIsInPlace()
        {
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Breadboard));

            CollectionAssert.AreEquivalent(
                new[] { "protoboard", "área da protoboard" },
                help.Targets.Select(t => t.Label).ToArray());
            Assert.AreEqual(1, help.Pending.Count);
            Assert.AreSame(Snap(CircuitNames.BreadboardArea), help.Targets.Single(t => t.Snap != null).Snap);

            InstallBreadboard();

            Assert.IsTrue(help.CurrentDone);
            Assert.IsEmpty(help.Targets);
            Assert.IsEmpty(help.Pending);
            Assert.AreEqual("Etapa concluída.", help.Status);
        }

        [Test]
        public void ClosedHelp_HighlightsNothing()
        {
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Breadboard));
            Assert.IsEmpty(help.Targets);

            help.Open();
            Assert.IsNotEmpty(help.Targets);

            help.Close();
            Assert.IsEmpty(help.Targets);
        }

        // ---------- Step 2: LEDs ----------

        [Test]
        public void Step2_PointsAtEachMissingLedAndItsCompartment()
        {
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Leds));

            Assert.AreEqual(3, help.Pending.Count);
            Assert.AreEqual(6, help.Targets.Count); // three LEDs and three compartments
            Assert.AreEqual(3, help.Targets.Count(t => t.Snap != null));

            CarryTo(spawner.Leds.First(l => l.LedColor == LedColor.Yellow), CircuitNames.LedSlot(LedColor.Yellow));

            Assert.AreEqual(2, help.Pending.Count);
            Assert.AreEqual(4, help.Targets.Count);
            Assert.IsFalse(help.Targets.Any(t => t.Snap != null && t.Snap.Id == CircuitNames.LedSlot(LedColor.Yellow)));
            StringAssert.Contains("vermelho", help.Pending[0]);
            StringAssert.Contains("verde", help.Pending[1]);
        }

        [Test]
        public void Step2_ALedPlacedBackwards_IsReportedAndItsCompartmentIsHighlighted()
        {
            InstallLeds(greenTurn: 180f);
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Leds));

            Assert.IsFalse(help.CurrentDone);
            string line = help.Pending.Single();
            StringAssert.Contains("LED verde", line);
            StringAssert.Contains("polaridade invertida", line);

            HelpTarget target = help.Targets.Single();
            Assert.AreSame(Snap(CircuitNames.LedSlot(LedColor.Green)), target.Snap);
        }

        // ---------- Step 3: resistors ----------

        [Test]
        public void Step3_PointsAtTheResistorPositionsStillEmpty()
        {
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Resistors));

            Assert.AreEqual(3, help.Pending.Count);
            Assert.AreEqual(3, help.Targets.Count(t => t.Snap != null));
            Assert.AreEqual(3, help.Targets.Count(t => t.Snap == null), "the three loose resistors");

            CarryTo(spawner.Resistors[0], CircuitNames.ResistorSlot(LedColor.Red));

            Assert.AreEqual(2, help.Pending.Count);
            Assert.AreEqual(2, help.Targets.Count(t => t.Snap != null));
            Assert.AreEqual(2, help.Targets.Count(t => t.Snap == null));
        }

        // ---------- Step 4: ESP32 ----------

        [Test]
        public void Step4_PointsAtTheEsp32AndItsArea()
        {
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Esp32));

            Assert.AreEqual(2, help.Targets.Count);
            Assert.AreSame(Snap(CircuitNames.Esp32Area), help.Targets.Single(t => t.Snap != null).Snap);

            InstallEsp32();
            Assert.IsEmpty(help.Targets);
        }

        // ---------- Step 5: connections ----------

        [Test]
        public void Step5_PointsAtBothEndsOfEveryMissingCable()
        {
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Connections));

            // Three GPIO cables and the GND route, two ends each.
            Assert.AreEqual(4, help.Pending.Count);
            Assert.AreEqual(8, help.Targets.Count);
            StringAssert.Contains("GPIO 25", help.Pending[0]);
            StringAssert.Contains("vermelho", help.Pending[0]);
            StringAssert.Contains("GND", help.Pending[3]);

            Transform gpio25 = spawner.Esp32.GetPin(ESP32Model.PinGpio25);
            Transform redJack = spawner.TrafficLight.GetResistorJack(LedColor.Red);
            HelpTarget origin = help.Targets.Single(t => t.Anchor == gpio25);
            HelpTarget destination = help.Targets.Single(t => t.Anchor == redJack);
            Assert.AreEqual(JumperColor.Red.ToColor(), origin.Color, "the beacon uses the suggested cable color");
            Assert.AreEqual(origin.Color, destination.Color);
        }

        [Test]
        public void Step5_ForgetsTheCablesThatAreAlreadyConnected()
        {
            help.Open();
            help.GoTo(HelpManager.IndexOf(AssemblyStep.Connections));

            WireGpio("cable-yellow", LedColor.Yellow);

            Assert.AreEqual(3, help.Pending.Count);
            Assert.AreEqual(6, help.Targets.Count);
            Assert.IsFalse(help.Pending.Any(p => p.Contains("GPIO 26")));

            WireGpio("cable-red", LedColor.Red);
            WireGpio("cable-green", LedColor.Green);
            Assert.AreEqual(1, help.Pending.Count);
            Assert.AreEqual(2, help.Targets.Count, "only the GND route remains");

            InstallBreadboard();
            WireGnd();
            Assert.IsEmpty(help.Pending);
            Assert.IsEmpty(help.Targets);
            Assert.IsTrue(help.CurrentDone);
        }

        // ---------- Steps 6 and 7: validate and run ----------

        [Test]
        public void Step6_ListsTheProblemsTheValidationFound()
        {
            help.Open();
            help.GoTo(5);
            Assert.AreEqual("A montagem ainda não foi validada.", help.Status);
            Assert.IsEmpty(help.Pending);

            context.Circuit.Validate();
            Assert.IsNotEmpty(help.Pending);
            Assert.LessOrEqual(help.Pending.Count, 5, "four problems and a pointer to the full list");
            Assert.AreEqual(context.Circuit.LastValidation.Errors.First().Message, help.Pending[0]);
            Assert.IsFalse(help.CurrentDone);

            InstallBreadboard();
            Assert.AreEqual("A montagem mudou depois da última validação. Valide de novo.", help.Status);
            Assert.IsEmpty(help.Pending, "the old result no longer applies");
        }

        [Test]
        public void Step6And7_UnlockWhenTheAssemblyIsValid()
        {
            AssembleEverything();
            help.Open();
            help.GoTo(5);

            Assert.IsFalse(help.CurrentDone);
            context.Circuit.Validate();

            Assert.IsTrue(help.CurrentDone);
            Assert.AreEqual("Montagem validada.", help.Status);
            Assert.IsEmpty(help.Pending);
            Assert.IsEmpty(help.Targets);

            help.GoTo(6);
            StringAssert.Contains("Falta enviar um programa ao ESP32", help.Status);

            context.Esp.LoadExample();
            Assert.IsTrue(context.Esp.TryUpload(out string message), message);
            StringAssert.Contains("pode ser executada", help.Status);
        }

        [Test]
        public void Step7_ExplainsThatTheSimulationIsLockedUntilValidated()
        {
            help.Open();
            help.GoTo(6);
            StringAssert.Contains("só é liberada", help.Status);
        }

        // ---------- Events ----------

        [Test]
        public void TheHelpRaisesChanged_WhenTheStepOrTheAssemblyChanges()
        {
            int changes = 0;
            help.Changed += () => changes++;

            help.Open();
            Assert.AreEqual(1, changes);

            help.Next();
            Assert.AreEqual(2, changes);

            help.Next();
            help.GoTo(help.CurrentIndex); // no change, no event
            Assert.AreEqual(3, changes);

            int before = changes;
            InstallBreadboard();
            Assert.Greater(changes, before, "installing a component changes what is pending");

            help.Close();
            int afterClose = changes;
            help.Close(); // already closed
            Assert.AreEqual(afterClose, changes);
        }

        // ---------- Snap point outline ----------

        [Test]
        public void ASnapPoint_ShowsTheHelpOutline_EvenAfterACarryGuideHides()
        {
            SnapPoint snap = Snap(CircuitNames.BreadboardArea);
            Assert.IsFalse(GuideVisible(snap));

            snap.SetHelpHighlight(true);
            Assert.IsTrue(snap.IsHelpHighlighted);
            Assert.IsTrue(GuideVisible(snap));

            snap.SetGuide(GuideState.Active);
            Assert.IsTrue(GuideVisible(snap));
            snap.SetGuide(GuideState.Hidden);
            Assert.IsTrue(GuideVisible(snap), "the help outline stays after a component is dropped");

            snap.SetHelpHighlight(false);
            Assert.IsFalse(GuideVisible(snap));
        }

        [Test]
        public void ACarryGuide_DoesNotTurnOnWithoutAnyHelp()
        {
            SnapPoint snap = Snap(CircuitNames.Esp32Area);
            snap.SetGuide(GuideState.Available);
            Assert.IsTrue(GuideVisible(snap));
            snap.SetGuide(GuideState.Hidden);
            Assert.IsFalse(GuideVisible(snap));
            Assert.IsFalse(snap.IsHelpHighlighted);
        }

        // ---------- 3D highlight ----------

        [Test]
        public void TheHighlighter_ShowsOneBeaconPerTarget_AndOutlinesTheSnapPoints()
        {
            var go = new GameObject("Highlighter");
            try
            {
                var highlighter = go.AddComponent<HelpHighlighter>();
                highlighter.Bind(help);
                Assert.AreEqual(0, highlighter.ActiveBeaconCount, "closed help shows nothing");

                help.Open();
                help.GoTo(HelpManager.IndexOf(AssemblyStep.Breadboard));
                Assert.AreEqual(2, highlighter.ActiveBeaconCount);
                Assert.IsTrue(Snap(CircuitNames.BreadboardArea).IsHelpHighlighted);
                Assert.IsTrue(GuideVisible(Snap(CircuitNames.BreadboardArea)));

                help.GoTo(HelpManager.IndexOf(AssemblyStep.Esp32));
                Assert.AreEqual(2, highlighter.ActiveBeaconCount);
                Assert.IsFalse(Snap(CircuitNames.BreadboardArea).IsHelpHighlighted, "the old outline is removed");
                Assert.IsTrue(Snap(CircuitNames.Esp32Area).IsHelpHighlighted);

                help.GoTo(HelpManager.IndexOf(AssemblyStep.Connections));
                Assert.AreEqual(8, highlighter.ActiveBeaconCount);
                Assert.IsFalse(Snap(CircuitNames.Esp32Area).IsHelpHighlighted);

                help.Close();
                Assert.AreEqual(0, highlighter.ActiveBeaconCount);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheBeacons_FloatAboveTheirTargetAndHaveNoColliders()
        {
            var go = new GameObject("Highlighter");
            try
            {
                var highlighter = go.AddComponent<HelpHighlighter>();
                highlighter.Bind(help);
                help.Open();
                help.GoTo(HelpManager.IndexOf(AssemblyStep.Esp32));

                Assert.IsEmpty(go.GetComponentsInChildren<Collider>(), "a beacon must never block a click on the object under it");

                HelpTarget target = help.Targets.First(t => t.Snap == null);
                Transform beacon = go.transform.Cast<Transform>().First(t => t.gameObject.activeSelf && t.name == "Beacon_" + target.Label);
                Assert.AreEqual(target.Anchor.position.y + target.Lift, beacon.position.y, 1e-4f);

                // It follows the object when it moves.
                target.Anchor.position += new Vector3(0.3f, 0.2f, 0f);
                typeof(HelpHighlighter).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(highlighter, null);
                Assert.AreEqual(target.Anchor.position.x, beacon.position.x, 1e-4f);
                Assert.AreEqual(target.Anchor.position.y + target.Lift, beacon.position.y, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheBeaconsDoNotBlockPickingUpComponents()
        {
            var go = new GameObject("Highlighter");
            try
            {
                var highlighter = go.AddComponent<HelpHighlighter>();
                highlighter.Bind(help);
                help.Open();
                help.GoTo(HelpManager.IndexOf(AssemblyStep.Esp32));

                // A ray straight down onto the ESP32 passes through the beacon above it.
                ComponentBase esp = spawner.Esp32.GetComponent<ComponentBase>();
                Vector3 above = esp.GetBounds().center + Vector3.up * 0.5f;
                IGrabbable found = ObjectGrabber.FindGrabbable(new Ray(above, Vector3.down));

                Assert.AreSame(esp, found);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---------- Interface ----------

        [Test]
        public void InterfaceManager_CreatesTheHelp_AndTheButtonOpensIt()
        {
            var uiObject = new GameObject("UI");
            try
            {
                var ui = uiObject.AddComponent<InterfaceManager>();
                typeof(InterfaceManager).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);

                Assert.IsNotNull(ui.Help);
                Assert.IsFalse(ui.Help.IsOpen);

                ui.ToggleHelp();
                Assert.IsTrue(ui.Help.IsOpen);
                Assert.IsNotEmpty(ui.Help.Targets);
                Assert.IsNotNull(uiObject.GetComponentInChildren<HelpHighlighter>());

                // The help follows the live assembly shown by the interface.
                CarryTo(spawner.Breadboard, CircuitNames.BreadboardArea);
                Assert.AreEqual(1, ui.Progress.DoneSteps);
                Assert.IsTrue(ui.Help.IsStepDone(0));

                ui.ToggleHelp();
                Assert.IsFalse(ui.Help.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(uiObject);
            }
        }
    }
}
