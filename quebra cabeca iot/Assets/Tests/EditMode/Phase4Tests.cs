using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>Phase 4 checks: the validation rules, their messages, progress and the unlocking of the simulation.</summary>
    public class Phase4Tests
    {
        private const string RailMinus = "breadboard:rail-BottomMinus";
        private const string RailPlus = "breadboard:rail-TopPlus";

        // ---------- Helpers: circuits built from data ----------

        private static ConnectionTarget Target(string node) =>
            new ConnectionTarget(node + "#point", node, node, "owner", null, Vector3.zero);

        private static void Cable(CircuitManager circuit, string cableId, string nodeA, string nodeB)
        {
            circuit.SetConnection(new ConnectionData(cableId, Target(nodeA), Target(nodeB)));
        }

        private static void Place(CircuitManager circuit, string snapId, ComponentType type, bool reversed = false)
        {
            circuit.SetPlacement(snapId, new PlacementData("component-of-" + snapId, type, snapId, reversed));
        }

        private static string Gpio(LedColor color) => CircuitNames.Esp32Node(CircuitNames.GpioFor(color));

        /// <summary>A complete and correct assembly.</summary>
        private static CircuitManager Perfect()
        {
            var circuit = new CircuitManager();
            Place(circuit, CircuitNames.BreadboardArea, ComponentType.Breadboard);
            Place(circuit, CircuitNames.Esp32Area, ComponentType.Esp32);
            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
            {
                Place(circuit, CircuitNames.LedSlot(color), ComponentType.Led);
                Place(circuit, CircuitNames.ResistorSlot(color), ComponentType.Resistor);
                Cable(circuit, "cable-" + color, Gpio(color), CircuitNames.JackNode(color));
            }
            Cable(circuit, "cable-black", CircuitNames.Esp32GroundNode, RailMinus);
            Cable(circuit, "cable-black-2", RailMinus, CircuitNames.ReturnNode);
            return circuit;
        }

        private static ValidationResult Validate(CircuitManager circuit) => CircuitValidator.Validate(circuit);

        private static List<string> Messages(ValidationResult result) => result.Issues.Select(i => i.Message).ToList();

        // ---------- The correct assembly ----------

        [Test]
        public void CorrectAssembly_HasNoIssues_AndAllStepsDone()
        {
            ValidationResult result = Validate(Perfect());

            Assert.IsTrue(result.IsValid, string.Join(" | ", Messages(result)));
            Assert.IsEmpty(result.Issues);
            Assert.AreEqual(5, result.DoneStepCount);
            Assert.AreEqual(1f, result.Progress, 1e-6f);
            Assert.AreEqual("Montagem correta! A execução do sinaleiro foi liberada.", result.Summary);
        }

        [Test]
        public void GpioPath_ThroughTheBreadboard_IsAccepted()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-Red");
            Cable(circuit, "cable-a", Gpio(LedColor.Red), "breadboard:col3-top");
            Cable(circuit, "cable-b", "breadboard:col3-top", CircuitNames.JackNode(LedColor.Red));

            Assert.IsTrue(Validate(circuit).IsValid);
        }

        [Test]
        public void OptionalSupplyCable_To3V3AndThePlusRail_IsAccepted()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-red", "esp32:3V3", RailPlus);

            Assert.IsTrue(Validate(circuit).IsValid);
        }

        // ---------- Empty and partial assemblies ----------

        [Test]
        public void EmptyAssembly_ExplainsEveryMissingPart_WithTheDocumentMessages()
        {
            ValidationResult result = Validate(new CircuitManager());
            List<string> messages = Messages(result);

            Assert.IsFalse(result.IsValid);
            Assert.AreEqual(0, result.DoneStepCount);
            Assert.AreEqual(0f, result.Progress, 1e-6f);
            CollectionAssert.Contains(messages, "O LED vermelho ainda não foi conectado.");
            CollectionAssert.Contains(messages, "O LED amarelo ainda não foi conectado.");
            CollectionAssert.Contains(messages, "O LED verde ainda não foi conectado.");
            CollectionAssert.Contains(messages, "O resistor do LED vermelho está ausente.");
            CollectionAssert.Contains(messages, "O resistor do LED amarelo está ausente.");
            CollectionAssert.Contains(messages, "O resistor do LED verde está ausente.");
            CollectionAssert.Contains(messages, "O GND do circuito não está conectado.");
            CollectionAssert.Contains(messages, "A protoboard ainda não está posicionada na área indicada da bancada.");
            CollectionAssert.Contains(messages, "A placa ESP32 ainda não está posicionada na área indicada da bancada.");
            CollectionAssert.Contains(messages, "O GPIO 25 ainda não está conectado ao resistor do LED vermelho.");
            CollectionAssert.Contains(messages, "O GPIO 26 ainda não está conectado ao resistor do LED amarelo.");
            CollectionAssert.Contains(messages, "O GPIO 27 ainda não está conectado ao resistor do LED verde.");
            Assert.AreEqual(12, result.ErrorCount);
            Assert.AreEqual("Há 12 problemas na montagem.", result.Summary);
        }

        [Test]
        public void Issues_AreListedInTheOrderOfTheSteps()
        {
            var steps = Validate(new CircuitManager()).Issues.Select(i => (int)i.Step).ToList();
            CollectionAssert.AreEqual(steps.OrderBy(s => s).ToList(), steps);
        }

        [Test]
        public void ReversedLed_IsReportedWithItsColor()
        {
            var circuit = Perfect();
            Place(circuit, CircuitNames.LedSlot(LedColor.Green), ComponentType.Led, reversed: true);

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            Assert.AreEqual(1, result.ErrorCount);
            Assert.AreEqual(IssueCode.LedReversed, result.Issues[0].Code);
            Assert.AreEqual("A polaridade do LED verde está invertida.", result.Issues[0].Message);
            Assert.AreEqual(CircuitNames.LedSlot(LedColor.Green), result.Issues[0].SubjectId);
            Assert.IsFalse(result.IsStepDone(AssemblyStep.Leds));
            Assert.IsTrue(result.IsStepDone(AssemblyStep.Connections));
        }

        [Test]
        public void MissingResistor_IsReported()
        {
            var circuit = Perfect();
            circuit.RemovePlacement(CircuitNames.ResistorSlot(LedColor.Yellow));

            ValidationResult result = Validate(circuit);

            Assert.AreEqual(1, result.ErrorCount);
            Assert.AreEqual("O resistor do LED amarelo está ausente.", result.Issues[0].Message);
            Assert.IsFalse(result.IsStepDone(AssemblyStep.Resistors));
            Assert.AreEqual(4, result.DoneStepCount);
        }

        [Test]
        public void MissingLedBreadboardAndEsp32_AreReported()
        {
            var circuit = Perfect();
            circuit.RemovePlacement(CircuitNames.LedSlot(LedColor.Red));
            circuit.RemovePlacement(CircuitNames.BreadboardArea);
            circuit.RemovePlacement(CircuitNames.Esp32Area);

            List<string> messages = Messages(Validate(circuit));

            CollectionAssert.Contains(messages, "O LED vermelho ainda não foi conectado.");
            CollectionAssert.Contains(messages, "A protoboard ainda não está posicionada na área indicada da bancada.");
            CollectionAssert.Contains(messages, "A placa ESP32 ainda não está posicionada na área indicada da bancada.");
            Assert.AreEqual(3, messages.Count);
        }

        // ---------- GPIO links ----------

        [Test]
        public void GpioWithoutCable_IsReported()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-Red");

            ValidationResult result = Validate(circuit);

            Assert.AreEqual(1, result.ErrorCount);
            Assert.AreEqual(IssueCode.GpioNotConnected, result.Issues[0].Code);
            Assert.AreEqual("O GPIO 25 ainda não está conectado ao resistor do LED vermelho.", result.Issues[0].Message);
            Assert.IsFalse(result.IsStepDone(AssemblyStep.Connections));
        }

        [Test]
        public void SwappedGpios_AreReportedAsWrongTargets()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-Red");
            circuit.RemoveConnection("cable-Yellow");
            Cable(circuit, "cable-x", Gpio(LedColor.Red), CircuitNames.JackNode(LedColor.Yellow));
            Cable(circuit, "cable-y", Gpio(LedColor.Yellow), CircuitNames.JackNode(LedColor.Red));

            List<string> messages = Messages(Validate(circuit));

            CollectionAssert.Contains(messages, "O GPIO 25 está ligado ao resistor do LED amarelo, mas deveria ir ao resistor do LED vermelho.");
            CollectionAssert.Contains(messages, "O GPIO 26 está ligado ao resistor do LED vermelho, mas deveria ir ao resistor do LED amarelo.");
            Assert.AreEqual(2, messages.Count);
        }

        [Test]
        public void GpioThatDoesNotReachTheResistor_IsReportedWithAHint()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-Red");
            Cable(circuit, "cable-a", Gpio(LedColor.Red), "breadboard:col3-top");
            Cable(circuit, "cable-b", "breadboard:col4-top", CircuitNames.JackNode(LedColor.Red));

            ValidationResult result = Validate(circuit);

            Assert.AreEqual(1, result.ErrorCount);
            Assert.AreEqual(IssueCode.GpioUnreachable, result.Issues[0].Code);
            Assert.AreEqual("O GPIO 25 não chega ao resistor do LED vermelho. Confira o caminho dos cabos.", result.Issues[0].Message);
        }

        // ---------- GND must go through the breadboard (option A) ----------

        [Test]
        public void Gnd_WithOnlyTheEspSideConnected_AsksForTheReturn()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black-2");

            ValidationResult result = Validate(circuit);

            Assert.AreEqual(1, result.ErrorCount);
            Assert.AreEqual(IssueCode.GndReturnNotConnected, result.Issues[0].Code);
            Assert.AreEqual("O retorno comum (GND) do sinaleiro ainda não está conectado.", result.Issues[0].Message);
        }

        [Test]
        public void Gnd_WithOnlyTheReturnConnected_AsksForTheEspPin()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black");

            ValidationResult result = Validate(circuit);

            Assert.AreEqual(IssueCode.GndEspNotConnected, result.Issues.Single().Code);
            Assert.AreEqual("O pino GND da placa ESP32 ainda não está conectado.", result.Issues.Single().Message);
        }

        [Test]
        public void Gnd_WithNothingConnected_UsesTheDocumentMessage()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black");
            circuit.RemoveConnection("cable-black-2");

            ValidationResult result = Validate(circuit);

            Assert.AreEqual(IssueCode.GndNotConnected, result.Issues.Single().Code);
            Assert.AreEqual("O GND do circuito não está conectado.", result.Issues.Single().Message);
        }

        [Test]
        public void Gnd_PlugsOnDifferentBreadboardStrips_AreNotJoined()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black-2");
            Cable(circuit, "cable-black-2", "breadboard:col9-top", CircuitNames.ReturnNode);

            ValidationResult result = Validate(circuit);

            Assert.AreEqual(IssueCode.GndNotJoined, result.Issues.Single().Code);
            StringAssert.Contains("Una os dois usando a protoboard", result.Issues.Single().Message);
        }

        [Test]
        public void Gnd_WithASingleCableBetweenThem_IsRejectedBecauseItSkipsTheBreadboard()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black");
            circuit.RemoveConnection("cable-black-2");
            Cable(circuit, "cable-black", CircuitNames.Esp32GroundNode, CircuitNames.ReturnNode);

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            Assert.AreEqual(IssueCode.GndDirect, result.Issues.Single().Code);
            Assert.AreEqual("O GND está ligado direto ao sinaleiro. O caminho do GND deve passar pela protoboard.", result.Issues.Single().Message);
        }

        [Test]
        public void Gnd_ThroughAnotherPinInsteadOfTheBreadboard_IsRejected()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black");
            circuit.RemoveConnection("cable-black-2");
            Cable(circuit, "cable-a", CircuitNames.Esp32GroundNode, "esp32:3V3");
            Cable(circuit, "cable-b", "esp32:3V3", CircuitNames.ReturnNode);

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.Has(IssueCode.GndBypassesBreadboard));
            Assert.IsTrue(result.Has(IssueCode.ShortCircuit), "3V3 joined to GND is also a short circuit");
        }

        [Test]
        public void Gnd_ThroughSeveralBreadboardCables_IsAccepted()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black-2");
            Cable(circuit, "cable-b1", RailMinus, "breadboard:col5-bottom");
            Cable(circuit, "cable-b2", "breadboard:col5-bottom", CircuitNames.ReturnNode);

            Assert.IsTrue(Validate(circuit).IsValid);
        }

        // ---------- Incompatible connections ----------

        [Test]
        public void TwoGpiosJoined_AreReported()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-extra", Gpio(LedColor.Red), Gpio(LedColor.Yellow));

            List<string> messages = Messages(Validate(circuit));

            CollectionAssert.Contains(messages, "Os pinos GPIO 25 e GPIO 26 do ESP32 estão ligados entre si.");
            CollectionAssert.Contains(messages, "Os resistores dos LEDs vermelho e amarelo estão ligados entre si.");
        }

        [Test]
        public void GpioJoinedToGnd_IsAShortCircuit()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-extra", Gpio(LedColor.Green), RailMinus);

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            CollectionAssert.Contains(Messages(result), "Curto-circuito: o pino GPIO 27 está ligado ao GND.");
            Assert.IsTrue(result.Has(IssueCode.ResistorOnGnd));
        }

        [Test]
        public void SupplyJoinedToTheGndRail_IsAShortCircuit()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-red", "esp32:3V3", RailMinus);

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            CollectionAssert.Contains(Messages(result), "Curto-circuito: o pino 3V3 está ligado ao GND.");
        }

        [Test]
        public void UnusedEspPin_WithACable_IsReported()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-extra", "esp32:VIN", "breadboard:col1-top");

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            Assert.AreEqual("O pino VIN do ESP32 não é usado neste circuito. Tire o cabo desse pino.", result.Issues.Single().Message);
        }

        [Test]
        public void ResistorJoinedToTheSupply_IsReported()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-red", "esp32:3V3", CircuitNames.JackNode(LedColor.Yellow));

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.Has(IssueCode.ResistorOnSupply));
            CollectionAssert.Contains(Messages(result), "O resistor do LED amarelo está ligado ao 3V3. O GPIO é que deve controlar o LED.");
        }

        [Test]
        public void ReturnJoinedToAPinThatIsNotGnd_IsReported()
        {
            var circuit = Perfect();
            circuit.RemoveConnection("cable-black"); // keep the GND pin out of this net, so only the return is wrong
            Cable(circuit, "cable-red", "esp32:3V3", CircuitNames.ReturnNode);

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.Has(IssueCode.ReturnOnNonGnd));
            CollectionAssert.Contains(Messages(result), "O retorno comum (GND) do sinaleiro está ligado ao pino 3V3, que não é GND.");
        }

        [Test]
        public void ResistorJoinedDirectlyToTheReturn_IsReported()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-extra", CircuitNames.JackNode(LedColor.Green), CircuitNames.ReturnNode);

            ValidationResult result = Validate(circuit);

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.Has(IssueCode.ResistorOnReturn));
        }

        [Test]
        public void ACableWithALooseEnd_IsOnlyAWarning()
        {
            var circuit = Perfect();
            circuit.TryOccupyPoint("breadboard:a1", "cable-red");

            ValidationResult result = Validate(circuit);

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(1, result.Warnings.Count());
            Assert.AreEqual(IssueSeverity.Warning, result.Issues[0].Severity);
            Assert.AreEqual("O cabo vermelho tem uma ponta solta.", result.Issues[0].Message);
        }

        [Test]
        public void ACableBetweenTwoHolesOfTheSameStrip_IsHarmless()
        {
            var circuit = Perfect();
            Cable(circuit, "cable-extra", "breadboard:col2-top", "breadboard:col2-top");
            Assert.IsTrue(Validate(circuit).IsValid);
        }

        // ---------- Unlocking the simulation ----------

        [Test]
        public void Simulation_IsLockedUntilTheUserValidatesACorrectAssembly()
        {
            CircuitManager circuit = Perfect();
            Assert.IsFalse(circuit.CanRunSimulation, "a correct assembly alone does not unlock it");
            Assert.IsNull(circuit.LastValidation);

            ValidationResult result = circuit.Validate();
            Assert.IsTrue(result.IsValid);
            Assert.IsTrue(circuit.CanRunSimulation);
            Assert.IsTrue(circuit.IsValidationCurrent);
        }

        [Test]
        public void Simulation_StaysLockedWhenTheAssemblyHasErrors()
        {
            CircuitManager circuit = Perfect();
            circuit.RemovePlacement(CircuitNames.Esp32Area);

            circuit.Validate();

            Assert.IsFalse(circuit.CanRunSimulation);
            Assert.IsFalse(circuit.LastValidation.IsValid);
        }

        [Test]
        public void AnyChange_LocksTheSimulationAgain_AndNotifies()
        {
            CircuitManager circuit = Perfect();
            int notifications = 0;
            circuit.ValidationChanged += () => notifications++;

            circuit.Validate();
            Assert.AreEqual(1, notifications);
            Assert.IsTrue(circuit.CanRunSimulation);

            circuit.RemoveConnection("cable-black-2");
            Assert.IsFalse(circuit.CanRunSimulation);
            Assert.IsFalse(circuit.IsValidationCurrent);
            Assert.AreEqual(2, notifications);
            Assert.IsNotNull(circuit.LastValidation, "the old result is kept, marked as outdated");

            circuit.RemovePlacement(CircuitNames.Esp32Area);
            Assert.AreEqual(2, notifications, "already outdated, no new notification");

            Cable(circuit, "cable-black-2", RailMinus, CircuitNames.ReturnNode);
            Place(circuit, CircuitNames.Esp32Area, ComponentType.Esp32);
            circuit.Validate();
            Assert.IsTrue(circuit.CanRunSimulation);
        }

        [Test]
        public void Clear_ForgetsTheValidation()
        {
            CircuitManager circuit = Perfect();
            circuit.Validate();

            circuit.Clear();

            Assert.IsNull(circuit.LastValidation);
            Assert.IsFalse(circuit.CanRunSimulation);
        }

        // ---------- Progress ----------

        [Test]
        public void Progress_FollowsTheAssemblyWithoutValidating()
        {
            var circuit = new CircuitManager();
            using (var progress = new ProgressManager(circuit))
            {
                int updates = 0;
                progress.Updated += () => updates++;

                Assert.AreEqual(0, progress.DoneSteps);
                Assert.AreEqual(AssemblyStep.Breadboard, progress.NextStep);

                Place(circuit, CircuitNames.BreadboardArea, ComponentType.Breadboard);
                Assert.AreEqual(1, progress.DoneSteps);
                Assert.IsTrue(progress.IsStepDone(AssemblyStep.Breadboard));
                Assert.AreEqual(AssemblyStep.Leds, progress.NextStep);
                Assert.AreEqual(0.2f, progress.Progress, 1e-6f);
                Assert.Greater(updates, 0);
            }
        }

        [Test]
        public void Progress_ReachesFiveOfFive_WhenCorrect()
        {
            CircuitManager circuit = Perfect();
            using (var progress = new ProgressManager(circuit))
            {
                Assert.AreEqual(5, progress.DoneSteps);
                Assert.IsNull(progress.NextStep);
                Assert.AreEqual(1f, progress.Progress, 1e-6f);

                Place(circuit, CircuitNames.LedSlot(LedColor.Red), ComponentType.Led, reversed: true);
                Assert.AreEqual(4, progress.DoneSteps);
                Assert.AreEqual(AssemblyStep.Leds, progress.NextStep);
            }
        }

        [Test]
        public void Progress_StopsListeningAfterDispose()
        {
            var circuit = new CircuitManager();
            var progress = new ProgressManager(circuit);
            progress.Dispose();
            Place(circuit, CircuitNames.BreadboardArea, ComponentType.Breadboard);
            Assert.AreEqual(0, progress.DoneSteps);
        }

        [Test]
        public void StepTitles_MatchTheHelpSteps()
        {
            Assert.AreEqual("Posicionar a protoboard", ProgressManager.Title(AssemblyStep.Breadboard));
            Assert.AreEqual("Instalar os LEDs", ProgressManager.Title(AssemblyStep.Leds));
            Assert.AreEqual("Posicionar os resistores", ProgressManager.Title(AssemblyStep.Resistors));
            Assert.AreEqual("Posicionar o ESP32", ProgressManager.Title(AssemblyStep.Esp32));
            Assert.AreEqual("Realizar as conexões", ProgressManager.Title(AssemblyStep.Connections));
        }

        // ---------- Names ----------

        [Test]
        public void CircuitNames_AreReadableInPortuguese()
        {
            Assert.AreEqual("preto", CircuitNames.CableLabel("cable-black-2"));
            Assert.AreEqual("amarelo", CircuitNames.CableLabel("cable-yellow"));
            Assert.AreEqual("GPIO 25", CircuitNames.PinLabel("GPIO25"));
            Assert.AreEqual("GND", CircuitNames.PinLabel("GND_2"));
            Assert.AreEqual("3V3", CircuitNames.PinLabel("3V3"));
            Assert.AreEqual("GPIO25", CircuitNames.GpioFor(LedColor.Red));
            Assert.AreEqual("GPIO26", CircuitNames.GpioFor(LedColor.Yellow));
            Assert.AreEqual("GPIO27", CircuitNames.GpioFor(LedColor.Green));
        }
    }

    /// <summary>Phase 4 checks that use the real objects: assemble the lab with the pointer logic and validate it.</summary>
    public class Phase4IntegrationTests
    {
        private static readonly Vector3 CameraPosition = new Vector3(0f, 1.55f, -1.6f);

        private GameObject labObject;
        private LabEnvironment lab;
        private ComponentSpawner spawner;
        private LabContext context;

        [SetUp]
        public void SetUp()
        {
            labObject = new GameObject("Lab");
            lab = labObject.AddComponent<LabEnvironment>();
            lab.Build();
            spawner = labObject.AddComponent<ComponentSpawner>();
            spawner.Spawn();
            context = spawner.Context;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(labObject);
        }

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

        private void InstallEverything(float ledTurn = 0f)
        {
            CarryTo(spawner.Breadboard, CircuitNames.BreadboardArea);
            CarryTo(spawner.Esp32, CircuitNames.Esp32Area);
            foreach (LEDModel led in spawner.Leds)
                CarryTo(led, CircuitNames.LedSlot(led.LedColor), led.LedColor == LedColor.Green ? ledTurn : 0f);

            var colors = new[] { LedColor.Red, LedColor.Yellow, LedColor.Green };
            for (int i = 0; i < 3; i++) CarryTo(spawner.Resistors[i], CircuitNames.ResistorSlot(colors[i]));
        }

        private void WireGpios()
        {
            var colors = new[] { ("cable-yellow", LedColor.Red), ("cable-orange", LedColor.Yellow), ("cable-green", LedColor.Green) };
            foreach (var (cableId, color) in colors)
            {
                CableController cable = CableById(cableId);
                Plug(cable, CableEnd.A, spawner.Esp32.GetPin(CircuitNames.GpioFor(color)).position);
                Plug(cable, CableEnd.B, spawner.TrafficLight.GetResistorJack(color).position);
            }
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

        [Test]
        public void Spawner_HasTwoBlackCablesWithDistinctIds()
        {
            Assert.AreEqual(6, spawner.CableControllers.Count);
            Assert.IsNotNull(CableById("cable-black"));
            Assert.IsNotNull(CableById("cable-black-2"));
            Assert.AreEqual(2, spawner.CableControllers.Count(c => c.JumperColor == JumperColor.Black));
        }

        [Test]
        public void TheLabStartsLockedWithZeroProgress()
        {
            Assert.IsFalse(context.Circuit.CanRunSimulation);
            using (var progress = new ProgressManager(context.Circuit))
                Assert.AreEqual(0, progress.DoneSteps);
        }

        [Test]
        public void AssemblingTheLabCorrectly_UnlocksTheSimulation()
        {
            InstallEverything();
            WireGpios();
            WireGnd();

            ValidationResult result = context.Circuit.Validate();

            Assert.IsTrue(result.IsValid, string.Join(" | ", result.Issues.Select(i => i.Message)));
            Assert.IsEmpty(result.Issues);
            Assert.IsTrue(context.Circuit.CanRunSimulation);
            Assert.AreEqual(5, context.Circuit.Connections.Count); // the red cable is optional and stays unused
        }

        [Test]
        public void ALedPlacedBackwards_IsCaughtWithTheRightMessage()
        {
            InstallEverything(ledTurn: 180f);
            WireGpios();
            WireGnd();

            ValidationResult result = context.Circuit.Validate();

            Assert.IsFalse(result.IsValid);
            Assert.AreEqual("A polaridade do LED verde está invertida.", result.Issues.Single().Message);
            Assert.IsFalse(context.Circuit.CanRunSimulation);
        }

        [Test]
        public void FixingTheProblem_AndValidatingAgain_UnlocksIt()
        {
            InstallEverything(ledTurn: 180f);
            WireGpios();
            WireGnd();
            Assert.IsFalse(context.Circuit.Validate().IsValid);

            // Take the LED out and put it back the right way.
            CarryTo(spawner.Leds.First(l => l.LedColor == LedColor.Green), CircuitNames.LedSlot(LedColor.Green), turnDegrees: 180f);
            Assert.IsFalse(context.Circuit.IsValidationCurrent, "the change outdated the old result");
            Assert.IsFalse(context.Circuit.CanRunSimulation);

            Assert.IsTrue(context.Circuit.Validate().IsValid);
            Assert.IsTrue(context.Circuit.CanRunSimulation);
        }

        [Test]
        public void PullingOutAnyCable_LocksTheSimulationAndNamesTheProblem()
        {
            InstallEverything();
            WireGpios();
            WireGnd();
            Assert.IsTrue(context.Circuit.Validate().IsValid);

            CableController cable = CableById("cable-orange");
            cable.GetPlug(CableEnd.A).BeginCarry(RayTo(spawner.Esp32.GetPin("GPIO26").position));

            Assert.IsFalse(context.Circuit.CanRunSimulation);
            ValidationResult result = context.Circuit.Validate();
            CollectionAssert.Contains(result.Issues.Select(i => i.Message).ToList(), "O GPIO 26 ainda não está conectado ao resistor do LED amarelo.");
            Assert.AreEqual(IssueSeverity.Warning, result.Warnings.Single().Severity); // the orange cable has a loose end
        }

        [Test]
        public void GndJoinedDirectlyWithOneCable_IsRejectedInTheRealLab()
        {
            InstallEverything();
            WireGpios();
            CableController cable = CableById("cable-black");
            Plug(cable, CableEnd.A, spawner.Esp32.GetPin("GND").position);
            Plug(cable, CableEnd.B, spawner.TrafficLight.ReturnTerminal.position);

            ValidationResult result = context.Circuit.Validate();

            Assert.IsFalse(result.IsValid);
            Assert.AreEqual(IssueCode.GndDirect, result.Issues.Single().Code);
        }

        [Test]
        public void ProgressGrowsAsTheUserAssembles()
        {
            using (var progress = new ProgressManager(context.Circuit))
            {
                CarryTo(spawner.Breadboard, CircuitNames.BreadboardArea);
                Assert.AreEqual(1, progress.DoneSteps);

                foreach (LEDModel led in spawner.Leds) CarryTo(led, CircuitNames.LedSlot(led.LedColor));
                Assert.AreEqual(2, progress.DoneSteps);

                var colors = new[] { LedColor.Red, LedColor.Yellow, LedColor.Green };
                for (int i = 0; i < 3; i++) CarryTo(spawner.Resistors[i], CircuitNames.ResistorSlot(colors[i]));
                Assert.AreEqual(3, progress.DoneSteps);

                CarryTo(spawner.Esp32, CircuitNames.Esp32Area);
                Assert.AreEqual(4, progress.DoneSteps);
                Assert.AreEqual(AssemblyStep.Connections, progress.NextStep);

                WireGpios();
                Assert.AreEqual(4, progress.DoneSteps, "the ground is still missing");
                WireGnd();
                Assert.AreEqual(5, progress.DoneSteps);
            }
        }

        [Test]
        public void InterfaceManager_ValidatesAndReportsTheResult()
        {
            var uiObject = new GameObject("UI");
            try
            {
                var ui = uiObject.AddComponent<InterfaceManager>();
                typeof(InterfaceManager).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(ui, null);
                Assert.IsNotNull(ui.Progress);

                ValidationResult empty = ui.ValidateAssembly();
                Assert.IsFalse(empty.IsValid);
                Assert.AreEqual(empty.Summary, ui.CurrentMessage);

                InstallEverything();
                WireGpios();
                WireGnd();
                ValidationResult full = ui.ValidateAssembly();
                Assert.IsTrue(full.IsValid);
                Assert.AreEqual("Montagem correta! A execução do sinaleiro foi liberada.", ui.CurrentMessage);
                Assert.AreEqual(5, ui.Progress.DoneSteps);
            }
            finally
            {
                Object.DestroyImmediate(uiObject);
            }
        }
    }
}
