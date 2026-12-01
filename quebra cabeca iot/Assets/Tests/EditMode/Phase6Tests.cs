using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>
    /// Phase 6 checks: the traffic light simulation. They assemble the real lab with the same pointer logic the user
    /// triggers, validate it, and drive the simulation clock by hand with <see cref="TrafficLightController.Tick"/>.
    /// </summary>
    public class Phase6Tests
    {
        private static readonly Vector3 CameraPosition = new Vector3(0f, 1.55f, -1.6f);
        private static readonly LedColor[] Colors = { LedColor.Red, LedColor.Yellow, LedColor.Green };

        private GameObject labObject;
        private ComponentSpawner spawner;
        private LabContext context;
        private TrafficLightController simulation;

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            labObject.AddComponent<LabEnvironment>().Build();
            spawner = labObject.AddComponent<ComponentSpawner>();
            spawner.Spawn();
            context = spawner.Context;
            simulation = spawner.Simulation;
        }

        [TearDown]
        public void TearDown()
        {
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

        private void Assemble(float greenLedTurn = 0f)
        {
            CarryTo(spawner.Breadboard, CircuitNames.BreadboardArea);
            CarryTo(spawner.Esp32, CircuitNames.Esp32Area);
            foreach (LEDModel led in spawner.Leds)
                CarryTo(led, CircuitNames.LedSlot(led.LedColor), led.LedColor == LedColor.Green ? greenLedTurn : 0f);
            for (int i = 0; i < 3; i++) CarryTo(spawner.Resistors[i], CircuitNames.ResistorSlot(Colors[i]));

            var gpios = new[] { ("cable-red", LedColor.Red), ("cable-yellow", LedColor.Yellow), ("cable-green", LedColor.Green) };
            foreach (var (cableId, color) in gpios)
            {
                CableController cable = CableById(cableId);
                Plug(cable, CableEnd.A, spawner.Esp32.GetPin(CircuitNames.GpioFor(color)).position);
                Plug(cable, CableEnd.B, spawner.TrafficLight.GetResistorJack(color).position);
            }

            CableController first = CableById("cable-black");
            Plug(first, CableEnd.A, spawner.Esp32.GetPin("GND").position);
            Plug(first, CableEnd.B, spawner.Breadboard.GetRailHoleWorldPosition(BreadboardRail.BottomMinus, 2));
            CableController second = CableById("cable-black-2");
            Plug(second, CableEnd.A, spawner.Breadboard.GetRailHoleWorldPosition(BreadboardRail.BottomMinus, 9));
            Plug(second, CableEnd.B, spawner.TrafficLight.ReturnTerminal.position);
        }

        /// <summary>A correct assembly that was validated, so the simulation may start.</summary>
        private void AssembleAndValidate()
        {
            Assemble();
            Assert.IsTrue(context.Circuit.Validate().IsValid);
            UploadExample();
        }

        /// <summary>Writes the example program at the lab computer and sends it to the board, which is on the bench by now.</summary>
        private void UploadExample()
        {
            context.Esp.LoadExample();
            Assert.IsTrue(context.Esp.TryUpload(out string message), message);
        }

        /// <summary>Sends a program made of the given lines, as the user would at the computer.</summary>
        private void Upload(params (EspSection section, EspInstruction line)[] lines)
        {
            context.Esp.Draft.Clear();
            foreach (var (section, line) in lines) context.Esp.Draft.Add(section, line);
            Assert.IsTrue(context.Esp.TryUpload(out string message), message);
        }

        private LedController Led(LedColor color) => spawner.LedControllers.First(l => l.LedColor == color);

        private LedColor[] LitLeds() => spawner.LedControllers.Where(l => l.IsOn).Select(l => l.LedColor).ToArray();

        // ---------- The sequence ----------

        [Test]
        public void TheSequenceIsTheOneInTheProjectDocument()
        {
            var sequence = TrafficLightController.Sequence;
            Assert.AreEqual(3, sequence.Count);
            Assert.AreEqual((LedColor.Red, 5f), (sequence[0].Led, sequence[0].Seconds));
            Assert.AreEqual((LedColor.Green, 5f), (sequence[1].Led, sequence[1].Seconds));
            Assert.AreEqual((LedColor.Yellow, 2f), (sequence[2].Led, sequence[2].Seconds));
        }

        [Test]
        public void TheLabHasOneControllerPerLed_AllOffAtTheStart()
        {
            Assert.IsNotNull(simulation);
            Assert.AreEqual(3, spawner.LedControllers.Count);
            CollectionAssert.AreEquivalent(Colors, spawner.LedControllers.Select(l => l.LedColor).ToArray());
            Assert.IsEmpty(LitLeds());
            Assert.IsFalse(simulation.IsRunning);
            Assert.IsNull(simulation.CurrentLed);
        }

        [Test]
        public void ARunningSimulationShowsRedThenGreenThenYellow_AndRepeats()
        {
            AssembleAndValidate();
            Assert.IsTrue(simulation.TryStart(out string reason), reason);

            CollectionAssert.AreEqual(new[] { LedColor.Red }, LitLeds());
            simulation.Tick(4.9f);
            CollectionAssert.AreEqual(new[] { LedColor.Red }, LitLeds(), "red lasts 5 seconds");

            simulation.Tick(0.2f);
            CollectionAssert.AreEqual(new[] { LedColor.Green }, LitLeds());
            simulation.Tick(4.8f);
            CollectionAssert.AreEqual(new[] { LedColor.Green }, LitLeds(), "green lasts 5 seconds");

            simulation.Tick(0.3f);
            CollectionAssert.AreEqual(new[] { LedColor.Yellow }, LitLeds());
            simulation.Tick(1.7f);
            CollectionAssert.AreEqual(new[] { LedColor.Yellow }, LitLeds(), "yellow lasts 2 seconds");

            simulation.Tick(0.3f);
            CollectionAssert.AreEqual(new[] { LedColor.Red }, LitLeds(), "the sequence starts over");
            Assert.IsTrue(simulation.IsRunning);
        }

        [Test]
        public void ALongStepCrossesSeveralStatesAtOnce()
        {
            AssembleAndValidate();
            simulation.TryStart(out _);

            simulation.Tick(13f); // red 5 + green 5 + yellow 2, then 1 second into red again

            Assert.AreEqual(LedColor.Red, simulation.CurrentLed);
            Assert.AreEqual(0, simulation.PhaseIndex);
            Assert.AreEqual(1f, simulation.PhaseElapsed, 1e-3f);
            Assert.AreEqual(4f, simulation.PhaseRemaining, 1e-3f);

            simulation.Tick(5f + 0.5f); // 4 s of red left, then green
            Assert.AreEqual(LedColor.Green, simulation.CurrentLed);
        }

        [Test]
        public void OnlyOneLedIsLitAtAnyMoment()
        {
            AssembleAndValidate();
            simulation.TryStart(out _);

            for (int i = 0; i < 100; i++)
            {
                simulation.Tick(0.37f);
                Assert.AreEqual(1, LitLeds().Length, $"after {i + 1} steps");
                Assert.AreEqual(simulation.CurrentLed.Value, LitLeds()[0]);
            }
        }

        [Test]
        public void ATimeStepOfZeroOrLessChangesNothing()
        {
            AssembleAndValidate();
            simulation.TryStart(out _);
            simulation.Tick(2f);

            simulation.Tick(0f);
            simulation.Tick(-3f);

            Assert.AreEqual(2f, simulation.PhaseElapsed, 1e-4f);
        }

        // ---------- Locked until validated ----------

        [Test]
        public void TheSimulationDoesNotStartWithoutValidation()
        {
            Assemble();

            Assert.IsFalse(simulation.TryStart(out string reason));
            Assert.AreEqual("Valide a montagem antes de executar a simulação.", reason);
            Assert.IsFalse(simulation.IsRunning);
            Assert.IsEmpty(LitLeds());
        }

        [Test]
        public void TheSimulationDoesNotStartWhenTheValidationFoundProblems()
        {
            Assemble(greenLedTurn: 180f);
            Assert.IsFalse(context.Circuit.Validate().IsValid);

            Assert.IsFalse(simulation.TryStart(out string reason));
            StringAssert.Contains("ainda tem problemas", reason);
            Assert.IsEmpty(LitLeds());
        }

        [Test]
        public void AChangeAfterValidation_LocksTheSimulationAgain()
        {
            AssembleAndValidate();
            CarryTo(spawner.Leds.First(l => l.LedColor == LedColor.Red), CircuitNames.LedSlot(LedColor.Red));

            Assert.IsFalse(simulation.TryStart(out string reason));
            StringAssert.Contains("mudou depois da última validação", reason);
        }

        [Test]
        public void StartingTwiceDoesNotRestartTheSequence()
        {
            AssembleAndValidate();
            simulation.TryStart(out _);
            simulation.Tick(6f);

            Assert.IsTrue(simulation.TryStart(out _));

            Assert.AreEqual(LedColor.Green, simulation.CurrentLed);
        }

        // ---------- Stopping ----------

        [Test]
        public void Stop_TurnsEverythingOff_AndTheSimulationCanStartAgainFromTheBeginning()
        {
            AssembleAndValidate();
            var reasons = new List<StopReason>();
            simulation.Stopped += reasons.Add;
            simulation.TryStart(out _);
            simulation.Tick(6f);

            simulation.Stop();

            Assert.IsFalse(simulation.IsRunning);
            Assert.IsEmpty(LitLeds());
            CollectionAssert.AreEqual(new[] { StopReason.User }, reasons);
            simulation.Tick(10f);
            Assert.IsEmpty(LitLeds(), "a stopped simulation ignores time");

            Assert.IsTrue(simulation.TryStart(out _));
            Assert.AreEqual(LedColor.Red, simulation.CurrentLed, "it begins at red again");
        }

        [Test]
        public void ChangingTheAssemblyWhileRunning_StopsTheSimulationAndTurnsTheLedsOff()
        {
            AssembleAndValidate();
            var reasons = new List<StopReason>();
            simulation.Stopped += reasons.Add;
            simulation.TryStart(out _);
            simulation.Tick(1f);
            Assert.AreEqual(1, LitLeds().Length);

            // Take a LED out of the traffic light.
            ComponentBase led = spawner.Leds.First(l => l.LedColor == LedColor.Yellow).GetComponent<ComponentBase>();
            led.BeginCarry(RayTo(led.transform.position));

            Assert.IsFalse(simulation.IsRunning);
            Assert.IsEmpty(LitLeds());
            CollectionAssert.AreEqual(new[] { StopReason.AssemblyChanged }, reasons);
            Assert.IsFalse(simulation.TryStart(out _), "it needs a new validation");
        }

        [Test]
        public void PullingOutACable_AlsoStopsTheSimulation()
        {
            AssembleAndValidate();
            simulation.TryStart(out _);

            CablePlug plug = CableById("cable-yellow").GetPlug(CableEnd.A);
            plug.BeginCarry(RayTo(spawner.Esp32.GetPin("GPIO26").position));

            Assert.IsFalse(simulation.IsRunning);
            Assert.IsEmpty(LitLeds());
        }

        [Test]
        public void ValidatingAgainWhileRunning_DoesNotInterruptIt()
        {
            AssembleAndValidate();
            simulation.TryStart(out _);
            simulation.Tick(6f);

            Assert.IsTrue(context.Circuit.Validate().IsValid);

            Assert.IsTrue(simulation.IsRunning);
            Assert.AreEqual(LedColor.Green, simulation.CurrentLed);
        }

        // ---------- The LED look ----------

        [Test]
        public void ALitLed_UsesTheGlowingMaterialAndALight_AnOffLedUsesTheDullOne()
        {
            LEDModel model = spawner.Leds.First(l => l.LedColor == LedColor.Green);
            LedController controller = Led(LedColor.Green);

            Assert.IsFalse(controller.IsOn);
            Assert.AreSame(model.OffMaterial, model.Dome.sharedMaterial);
            Assert.IsFalse(controller.Glow.enabled);
            Assert.AreNotSame(model.OffMaterial, model.LitMaterial);

            controller.SetOn(true);
            Assert.IsTrue(controller.IsOn);
            Assert.AreSame(model.LitMaterial, model.Dome.sharedMaterial);
            Assert.AreSame(model.LitMaterial, model.Body.sharedMaterial);
            Assert.IsTrue(controller.Glow.enabled);
            Assert.AreEqual(LightType.Point, controller.Glow.type);
            Assert.AreEqual(LedColor.Green.ToColor(), controller.Glow.color);

            controller.SetOn(false);
            Assert.AreSame(model.OffMaterial, model.Dome.sharedMaterial);
            Assert.IsFalse(controller.Glow.enabled);
        }

        [Test]
        public void TheGlowSurvivesHoveringAndCarrying()
        {
            LEDModel model = spawner.Leds.First(l => l.LedColor == LedColor.Red);
            ComponentBase component = model.GetComponent<ComponentBase>();
            LedController controller = Led(LedColor.Red);

            controller.SetOn(true);
            component.SetHover(true);
            Assert.AreNotSame(model.LitMaterial, model.Dome.sharedMaterial, "tinted while hovered");
            component.SetHover(false);
            Assert.AreSame(model.LitMaterial, model.Dome.sharedMaterial, "the lit look comes back, not the dull one");

            // Turning it off while it is tinted must also come back dull.
            component.SetHover(true);
            controller.SetOn(false);
            component.SetHover(false);
            Assert.AreSame(model.OffMaterial, model.Dome.sharedMaterial);
        }

        [Test]
        public void TheGlowLightIsPlacedAboveTheDome()
        {
            LEDModel model = spawner.Leds[0];
            Light glow = Led(model.LedColor).Glow;

            Vector3 local = model.transform.InverseTransformPoint(glow.transform.position);
            Assert.Greater(local.y, model.DomeTop);
            Assert.AreEqual(LightShadows.None, glow.shadows);
        }

        // ---------- Events ----------

        [Test]
        public void ThePhaseChangedEvent_FiresAtTheStartAtEachChangeAndAtTheStop()
        {
            AssembleAndValidate();
            int changes = 0;
            simulation.PhaseChanged += () => changes++;

            simulation.TryStart(out _);
            Assert.AreEqual(1, changes);

            simulation.Tick(1f); // still red
            Assert.AreEqual(1, changes);

            simulation.Tick(4.5f); // green
            Assert.AreEqual(2, changes);

            simulation.Stop();
            Assert.AreEqual(3, changes);
        }

        // ---------- Help and interface ----------

        [Test]
        public void TheLastHelpStep_FollowsTheSimulation()
        {
            AssembleAndValidate();
            using (var progress = new ProgressManager(context.Circuit))
            using (var help = new HelpManager(context, progress, simulation))
            {
                help.Open();
                help.GoTo(6);
                StringAssert.Contains("pode ser executada", help.Status);
                Assert.IsFalse(help.CurrentDone);

                int changes = 0;
                help.Changed += () => changes++;
                simulation.TryStart(out _);

                Assert.Greater(changes, 0);
                StringAssert.Contains("em execução", help.Status);
                Assert.IsTrue(help.CurrentDone);

                simulation.Stop();
                Assert.IsFalse(help.CurrentDone);
            }
        }

        [Test]
        public void TheSimulationButton_StartsAndStops_AndExplainsWhenItIsLocked()
        {
            var uiObject = new GameObject("UI");
            try
            {
                var ui = uiObject.AddComponent<InterfaceManager>();
                typeof(InterfaceManager).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);

                ui.ToggleSimulation();
                Assert.IsFalse(simulation.IsRunning);
                Assert.AreEqual("Valide a montagem antes de executar a simulação.", ui.CurrentMessage);

                Assemble();
                ui.ValidateAssembly();
                ui.ToggleSimulation();
                Assert.IsFalse(simulation.IsRunning, "the board has no program yet");
                StringAssert.Contains("computador", ui.CurrentMessage);

                UploadExample();
                ui.ToggleSimulation();
                Assert.IsTrue(simulation.IsRunning);
                StringAssert.Contains("Simulação iniciada", ui.CurrentMessage);

                ui.ToggleSimulation();
                Assert.IsFalse(simulation.IsRunning);
                Assert.AreEqual("Simulação parada.", ui.CurrentMessage);

                ui.ToggleSimulation();
                Assert.IsTrue(simulation.IsRunning);
                ComponentBase resistor = spawner.Resistors[0].GetComponent<ComponentBase>();
                resistor.BeginCarry(RayTo(resistor.transform.position));
                Assert.IsFalse(simulation.IsRunning);
                StringAssert.Contains("a simulação foi interrompida", ui.CurrentMessage);
            }
            finally
            {
                Object.DestroyImmediate(uiObject);
            }
        }

        [Test]
        public void TheSimulationButtonBlocksClicksOnTheLabBehindIt()
        {
            var uiObject = new GameObject("UI");
            try
            {
                var ui = uiObject.AddComponent<InterfaceManager>();
                typeof(InterfaceManager).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);

                MethodInfo runRect = typeof(InterfaceManager).GetMethod("RunButtonRect", BindingFlags.NonPublic | BindingFlags.Instance);
                var rect = (Rect)runRect.Invoke(ui, null);
                var guiCenter = rect.center;

                Assert.IsTrue(ui.IsPointerOverUi(new Vector2(guiCenter.x, Screen.height - guiCenter.y)));
            }
            finally
            {
                Object.DestroyImmediate(uiObject);
            }
        }

        // ---------- The program of the ESP32 ----------

        [Test]
        public void TheSimulationDoesNotStartWhileTheBoardHasNoProgram()
        {
            Assemble();
            Assert.IsTrue(context.Circuit.Validate().IsValid);

            Assert.IsFalse(simulation.TryStart(out string reason));
            StringAssert.Contains("ainda não tem programa", reason);
            StringAssert.Contains("computador", reason);
            Assert.IsFalse(simulation.CanStart);
            Assert.IsEmpty(LitLeds());
            Assert.IsNull(simulation.DescribeCurrentStep(), "nothing to describe while it is not running");
        }

        [Test]
        public void TheLeds_FollowTheProgramThatWasSent()
        {
            Assemble();
            Assert.IsTrue(context.Circuit.Validate().IsValid);
            Upload(
                (EspSection.Setup, EspInstruction.PinMode(25, true)),
                (EspSection.Setup, EspInstruction.PinMode(26, true)),
                (EspSection.Loop, EspInstruction.DigitalWrite(25, true)),
                (EspSection.Loop, EspInstruction.DigitalWrite(26, true)),
                (EspSection.Loop, EspInstruction.Delay(1000)),
                (EspSection.Loop, EspInstruction.DigitalWrite(25, false)),
                (EspSection.Loop, EspInstruction.DigitalWrite(26, false)),
                (EspSection.Loop, EspInstruction.Delay(500)));

            Assert.IsTrue(simulation.TryStart(out string reason), reason);
            CollectionAssert.AreEqual(new[] { LedColor.Red, LedColor.Yellow }, LitLeds(), "two LEDs at once");
            Assert.AreEqual("LEDs vermelho e amarelo acesos (1 s)", simulation.DescribeCurrentStep());

            simulation.Tick(1.1f);
            Assert.IsEmpty(LitLeds());
            Assert.IsNull(simulation.CurrentLed);
            Assert.AreEqual("Todos os LEDs apagados (1 s)", simulation.DescribeCurrentStep());

            simulation.Tick(0.5f);
            CollectionAssert.AreEqual(new[] { LedColor.Red, LedColor.Yellow }, LitLeds(), "the loop starts again");
        }

        [Test]
        public void AProgramOnTheWrongPin_LightsNoLed()
        {
            AssembleAndValidate();
            Upload(
                (EspSection.Setup, EspInstruction.PinMode(4, true)),
                (EspSection.Loop, EspInstruction.DigitalWrite(4, true)),
                (EspSection.Loop, EspInstruction.Delay(1000)));

            Assert.IsTrue(simulation.TryStart(out _));
            simulation.Tick(3f);

            Assert.IsEmpty(LitLeds(), "no cable is plugged in pin 4");
            Assert.AreEqual("Todos os LEDs apagados (1 s)", simulation.DescribeCurrentStep());
        }

        [Test]
        public void TheLinesOfTheSetup_PlayOnlyOnce()
        {
            AssembleAndValidate();
            Upload(
                (EspSection.Setup, EspInstruction.PinMode(25, true)),
                (EspSection.Setup, EspInstruction.DigitalWrite(25, true)),
                (EspSection.Setup, EspInstruction.Delay(2000)),
                (EspSection.Loop, EspInstruction.DigitalWrite(25, false)),
                (EspSection.Loop, EspInstruction.Delay(1000)),
                (EspSection.Loop, EspInstruction.DigitalWrite(25, true)),
                (EspSection.Loop, EspInstruction.Delay(1000)));

            Assert.IsTrue(simulation.TryStart(out _));
            Assert.AreEqual(0, simulation.PhaseIndex);
            CollectionAssert.AreEqual(new[] { LedColor.Red }, LitLeds());

            simulation.Tick(2.1f); // the 2 seconds of the setup are over
            Assert.AreEqual(1, simulation.PhaseIndex);

            for (int i = 0; i < 6; i++)
            {
                simulation.Tick(1.1f);
                Assert.AreNotEqual(0, simulation.PhaseIndex, "the 2 seconds of the setup do not come back");
            }
        }

        [Test]
        public void SendingAnotherProgram_StopsTheSimulation_AndTheNewOneCanRun()
        {
            AssembleAndValidate();
            var reasons = new List<StopReason>();
            simulation.Stopped += reasons.Add;
            simulation.TryStart(out _);
            simulation.Tick(1f);
            Assert.AreEqual(1, LitLeds().Length);

            UploadExample();

            CollectionAssert.AreEqual(new[] { StopReason.ProgramChanged }, reasons);
            Assert.IsFalse(simulation.IsRunning);
            Assert.IsEmpty(LitLeds());
            Assert.IsTrue(simulation.TryStart(out _), "the validation still holds, only the program changed");
        }

        [Test]
        public void ErasingTheBoard_StopsTheSimulation_AndItNeedsAProgramAgain()
        {
            AssembleAndValidate();
            simulation.TryStart(out _);

            context.Esp.EraseBoard();

            Assert.IsFalse(simulation.IsRunning);
            Assert.IsEmpty(LitLeds());
            Assert.IsFalse(simulation.TryStart(out string reason));
            StringAssert.Contains("ainda não tem programa", reason);
        }

        [Test]
        public void TheLastHelpStep_PointsAtTheComputer_UntilTheBoardHasAProgram()
        {
            Assemble();
            Assert.IsTrue(context.Circuit.Validate().IsValid);
            context.ComputerScreen = labObject.transform;
            using (var progress = new ProgressManager(context.Circuit))
            using (var help = new HelpManager(context, progress, simulation))
            {
                help.Open();
                help.GoTo(6);

                CollectionAssert.Contains(help.Pending.ToList(), "O ESP32 ainda não tem programa. Escreva o programa no computador e envie para a placa.");
                Assert.IsTrue(help.Targets.Any(t => t.Label == "computador" && t.Anchor == labObject.transform));
                StringAssert.Contains("Falta enviar um programa", help.Status);

                UploadExample();

                Assert.IsEmpty(help.Pending);
                Assert.IsEmpty(help.Targets);
                StringAssert.Contains("ESP32 programado", help.Status);
            }
        }
    }
}
