using System.Linq;
using NUnit.Framework;

namespace IoTLab.Tests
{
    /// <summary>
    /// The ESP32 program: its lines, the checks that explain mistakes, and the timeline the simulation plays.
    /// These tests need no scene. They work on plain objects.
    /// </summary>
    public class EspProgramTests
    {
        private static EspSketch Sketch(params (EspSection section, EspInstruction line)[] lines)
        {
            var sketch = new EspSketch();
            foreach (var (section, line) in lines) sketch.Add(section, line);
            return sketch;
        }

        private static EspInstruction Mode(int pin, bool output = true) => EspInstruction.PinMode(pin, output);

        private static EspInstruction Write(int pin, bool high) => EspInstruction.DigitalWrite(pin, high);

        private static EspInstruction Wait(int ms) => EspInstruction.Delay(ms);

        // ---------- Lines ----------

        [Test]
        public void ALine_IsWrittenAsArduinoCode()
        {
            Assert.AreEqual("pinMode(25, OUTPUT);", Mode(25).ToCode());
            Assert.AreEqual("pinMode(4, INPUT);", Mode(4, false).ToCode());
            Assert.AreEqual("digitalWrite(26, HIGH);", Write(26, true).ToCode());
            Assert.AreEqual("digitalWrite(26, LOW);", Write(26, false).ToCode());
            Assert.AreEqual("delay(5000);", Wait(5000).ToCode());
        }

        [Test]
        public void EveryLine_HasAnExplanationInPortuguese()
        {
            StringAssert.Contains("SAÍDA", Mode(25).Explain());
            StringAssert.Contains("ENTRADA", Mode(25, false).Explain());
            StringAssert.Contains("3,3 V", Write(25, true).Explain());
            StringAssert.Contains("0 V", Write(25, false).Explain());
            StringAssert.Contains("5 s", Wait(5000).Explain());
            StringAssert.Contains("1,5 s", Wait(1500).Explain());
        }

        [Test]
        public void EditingALine_ReturnsAChangedCopy()
        {
            EspInstruction line = Write(25, true);

            Assert.AreEqual(26, line.WithNextPin(1).Pin);
            Assert.AreEqual(4, line.WithNextPin(-1).Pin, "going back from 25 reaches 4 in the list of pins");
            Assert.IsFalse(line.Toggled().Flag);
            Assert.AreEqual(25, line.Pin, "the original is not changed");
            Assert.AreEqual(Wait(1000), Wait(1000));
            Assert.AreNotEqual(Write(25, true), Write(25, false));
        }

        [Test]
        public void ThePinList_WrapsAround()
        {
            Assert.AreEqual(EspPins.Available[0], EspPins.Step(EspPins.Available.Last(), 1));
            Assert.AreEqual(EspPins.Available.Last(), EspPins.Step(EspPins.Available[0], -1));
            Assert.AreEqual(EspPins.Available[0], EspPins.Step(99, 1), "an unknown pin goes back to the start");
        }

        [Test]
        public void ADelay_StaysInsideTheAllowedRange_InStepsOfHalfASecond()
        {
            Assert.AreEqual(500, Wait(100).Milliseconds);
            Assert.AreEqual(10000, Wait(99999).Milliseconds);
            Assert.AreEqual(1500, Wait(1000).WithDelayChangedBy(500).Milliseconds);
            Assert.AreEqual(500, Wait(500).WithDelayChangedBy(-500).Milliseconds, "it does not go below the minimum");
            Assert.AreEqual(2000, Wait(1900).Milliseconds, "values are rounded to the step");
        }

        [Test]
        public void ThePinsOfTheProgram_AreTheOnesOfTheWiring()
        {
            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
            {
                Assert.AreEqual(CircuitNames.GpioFor(color), "GPIO" + EspPins.PinFor(color), color.ToString());
                Assert.AreEqual(color, EspPins.LedFor(EspPins.PinFor(color)));
            }
            Assert.IsNull(EspPins.LedFor(2));
        }

        // ---------- Sketch ----------

        [Test]
        public void ASection_HoldsAMaximumNumberOfLines()
        {
            var sketch = new EspSketch();
            for (int i = 0; i < EspSketch.MaxSetupLines; i++) Assert.IsTrue(sketch.Add(EspSection.Setup, Mode(25)));
            Assert.IsFalse(sketch.Add(EspSection.Setup, Mode(25)));
            Assert.AreEqual(EspSketch.MaxSetupLines, sketch.Count(EspSection.Setup));

            for (int i = 0; i < EspSketch.MaxLoopLines; i++) Assert.IsTrue(sketch.Add(EspSection.Loop, Wait(500)));
            Assert.IsFalse(sketch.Add(EspSection.Loop, Wait(500)));
        }

        [Test]
        public void TheLines_CanBeInsertedMovedReplacedAndRemoved()
        {
            var sketch = Sketch((EspSection.Loop, Write(25, true)), (EspSection.Loop, Wait(1000)));
            int changes = 0;
            sketch.Changed += () => changes++;

            Assert.IsTrue(sketch.Insert(EspSection.Loop, 1, Write(26, true)));
            CollectionAssert.AreEqual(new[] { "digitalWrite(25, HIGH);", "digitalWrite(26, HIGH);", "delay(1000);" },
                sketch.Loop.Select(l => l.ToCode()).ToArray());

            Assert.AreEqual(0, sketch.Move(EspSection.Loop, 1, -1));
            Assert.AreEqual("digitalWrite(26, HIGH);", sketch.Loop[0].ToCode());
            Assert.AreEqual(0, sketch.Move(EspSection.Loop, 0, -1), "the first line cannot go up");

            Assert.IsTrue(sketch.Replace(EspSection.Loop, 0, Write(27, false)));
            Assert.IsTrue(sketch.RemoveAt(EspSection.Loop, 2));
            Assert.IsFalse(sketch.RemoveAt(EspSection.Loop, 9));
            Assert.AreEqual(2, sketch.Count(EspSection.Loop));
            Assert.AreEqual(4, changes, "one event per real change");
        }

        [Test]
        public void ACopy_DoesNotShareLinesWithTheOriginal()
        {
            EspSketch original = EspSketch.TrafficLightExample();
            EspSketch copy = original.Clone();
            copy.Clear();

            Assert.IsTrue(copy.IsEmpty);
            Assert.IsFalse(original.IsEmpty);
            Assert.IsTrue(original.SameCodeAs(EspSketch.TrafficLightExample()));
        }

        [Test]
        public void TheExample_IsTheTrafficLightOfTheProjectDocument()
        {
            const string expected =
                "void setup() {\r\n  pinMode(25, OUTPUT);\r\n  pinMode(26, OUTPUT);\r\n  pinMode(27, OUTPUT);\r\n}\r\n\r\n" +
                "void loop() {\r\n" +
                "  digitalWrite(25, HIGH);\r\n  delay(5000);\r\n  digitalWrite(25, LOW);\r\n" +
                "  digitalWrite(27, HIGH);\r\n  delay(5000);\r\n  digitalWrite(27, LOW);\r\n" +
                "  digitalWrite(26, HIGH);\r\n  delay(2000);\r\n  digitalWrite(26, LOW);\r\n" +
                "}";
            Assert.AreEqual(expected.Replace("\r\n", "\n"), EspSketch.TrafficLightExample().ToCode().Replace("\r\n", "\n"));
        }

        // ---------- Checking ----------

        [Test]
        public void TheExample_HasNoProblems_AndPlaysRedGreenYellow()
        {
            EspCompileResult result = EspCompiler.Compile(EspSketch.TrafficLightExample());

            Assert.IsTrue(result.Success);
            Assert.IsEmpty(result.Issues.ToList());
            Assert.AreEqual(3, result.Steps.Count);
            Assert.AreEqual(0, result.LoopStart);
            Assert.AreEqual((LedColor.Red, 5f), (result.Steps[0].FirstLit.Value, result.Steps[0].Seconds));
            Assert.AreEqual((LedColor.Green, 5f), (result.Steps[1].FirstLit.Value, result.Steps[1].Seconds));
            Assert.AreEqual((LedColor.Yellow, 2f), (result.Steps[2].FirstLit.Value, result.Steps[2].Seconds));
            CollectionAssert.AreEqual(new[] { LedColor.Red, LedColor.Yellow, LedColor.Green }, result.LedsUsed.ToArray());
            Assert.AreEqual("Programa verificado, sem erros.", result.Summary);
        }

        [Test]
        public void AnEmptyLoop_IsAnError()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch((EspSection.Setup, Mode(25))));

            Assert.IsFalse(result.Success);
            Assert.AreEqual(1, result.Errors.Count());
            StringAssert.Contains("loop() está vazio", result.Errors.Single().Text);
            Assert.IsEmpty(result.Steps.ToList(), "nothing is played when there are errors");
        }

        [Test]
        public void ALoopWithoutDelay_IsAnError_AndTheMessageExplainsWhy()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25)), (EspSection.Loop, Write(25, true)), (EspSection.Loop, Write(25, false))));

            Assert.IsFalse(result.Success);
            string message = result.Errors.Single().Text;
            StringAssert.Contains("falta um delay()", message);
            StringAssert.Contains("milhares de vezes por segundo", message);
        }

        [Test]
        public void WritingToAPinThatWasNotConfigured_IsAnError_WithTheLineToAdd()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Loop, Write(25, true)), (EspSection.Loop, Wait(1000))));

            Assert.IsFalse(result.Success);
            EspIssue issue = result.Errors.Single();
            Assert.AreEqual(EspSection.Loop, issue.Section);
            Assert.AreEqual(1, issue.Line);
            StringAssert.Contains("digitalWrite(25, HIGH)", issue.Message);
            StringAssert.Contains("pinMode(25, OUTPUT)", issue.Message);
            StringAssert.StartsWith("loop(), linha 1:", issue.Text);
        }

        [Test]
        public void WritingToAnInputPin_IsAnError()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25, false)), (EspSection.Loop, Write(25, true)), (EspSection.Loop, Wait(1000))));

            Assert.IsFalse(result.Success);
            StringAssert.Contains("INPUT", result.Errors.Single().Message);
        }

        [Test]
        public void TheSamePinMistake_IsReportedOnlyOnce()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Loop, Write(25, true)), (EspSection.Loop, Wait(1000)),
                (EspSection.Loop, Write(25, false)), (EspSection.Loop, Wait(1000))));

            Assert.AreEqual(1, result.Errors.Count());
        }

        [Test]
        public void APinWithNothingWired_OnlyGetsAWarning_AndNoLedLights()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(4)), (EspSection.Loop, Write(4, true)), (EspSection.Loop, Wait(1000))));

            Assert.IsTrue(result.Success, "the program is valid, it just does nothing useful");
            Assert.AreEqual(2, result.Warnings.Count());
            Assert.IsTrue(result.Warnings.Any(w => w.Message.Contains("pino 4 não está ligado a nenhum LED")));
            Assert.IsTrue(result.Warnings.Any(w => w.Message.Contains("Nenhum LED chega a acender")));
            Assert.IsEmpty(result.LedsUsed.ToList());
            Assert.AreEqual(1, result.Steps.Count);
            Assert.AreEqual(0, result.Steps[0].LitMask);
        }

        [Test]
        public void TwoLedsCanBeLitAtTheSameTime()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25)), (EspSection.Setup, Mode(26)),
                (EspSection.Loop, Write(25, true)), (EspSection.Loop, Write(26, true)), (EspSection.Loop, Wait(1000)),
                (EspSection.Loop, Write(25, false)), (EspSection.Loop, Write(26, false)), (EspSection.Loop, Wait(1000))));

            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.Steps[0].IsLit(LedColor.Red));
            Assert.IsTrue(result.Steps[0].IsLit(LedColor.Yellow));
            Assert.IsFalse(result.Steps[0].IsLit(LedColor.Green));
            Assert.AreEqual(0, result.Steps[1].LitMask);
        }

        [Test]
        public void ALedLeftOn_MakesTheFirstPassDifferentFromTheOthers()
        {
            // loop(): wait, then turn on. The first wait has the LED off. Nothing turns it off again, so every later wait has it on.
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25)), (EspSection.Loop, Wait(1000)), (EspSection.Loop, Write(25, true))));

            Assert.IsTrue(result.Success);
            Assert.AreEqual(2, result.Steps.Count);
            Assert.AreEqual(0, result.Steps[0].LitMask);
            Assert.IsTrue(result.Steps[1].IsLit(LedColor.Red));
            Assert.AreEqual(1, result.LoopStart, "only the second step repeats");
        }

        [Test]
        public void ARepeatedStep_IsCutBackToItsShortestForm()
        {
            // loop(): turn on, wait. The first and the following passes look the same, so there is a single step.
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25)), (EspSection.Loop, Write(25, true)), (EspSection.Loop, Wait(1000))));

            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.Steps.Count);
            Assert.AreEqual(0, result.LoopStart);
            Assert.IsTrue(result.Steps[0].IsLit(LedColor.Red));
        }

        [Test]
        public void Delays_InTheSetup_RunOnlyOnce()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25)), (EspSection.Setup, Write(25, true)), (EspSection.Setup, Wait(2000)),
                (EspSection.Loop, Write(25, false)), (EspSection.Loop, Wait(1000)),
                (EspSection.Loop, Write(25, true)), (EspSection.Loop, Wait(1000))));

            Assert.IsTrue(result.Success);
            Assert.AreEqual(3, result.Steps.Count);
            Assert.AreEqual(2f, result.Steps[0].Seconds);
            Assert.AreEqual(1, result.LoopStart, "the 2 seconds of the setup are not repeated");
            Assert.IsTrue(result.Steps[0].IsLit(LedColor.Red));
            Assert.AreEqual(0, result.Steps[1].LitMask);
            Assert.IsTrue(result.Steps[2].IsLit(LedColor.Red));
        }

        [Test]
        public void ThePinMode_OfAnInputPin_TurnsTheLedOff()
        {
            EspCompileResult result = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25)), (EspSection.Setup, Write(25, true)), (EspSection.Setup, Mode(25, false)),
                (EspSection.Loop, Wait(1000))));

            Assert.IsTrue(result.Success);
            Assert.AreEqual(0, result.Steps[0].LitMask, "an input pin does not push voltage out");
        }

        [Test]
        public void TheBehaviorText_SaysWhatTheLedsWillDo()
        {
            EspCompileResult example = EspCompiler.Compile(EspSketch.TrafficLightExample());
            Assert.AreEqual("O que vai acontecer: vermelho 5 s, verde 5 s, amarelo 2 s, e repete.",
                EspComputerPanel.DescribeBehavior(example));

            EspCompileResult setupDelay = EspCompiler.Compile(Sketch(
                (EspSection.Setup, Mode(25)), (EspSection.Setup, Write(25, true)), (EspSection.Setup, Wait(1500)),
                (EspSection.Loop, Write(25, false)), (EspSection.Loop, Wait(1000))));
            Assert.AreEqual("O que vai acontecer: vermelho 1,5 s; depois, sempre: tudo apagado 1 s, e repete.",
                EspComputerPanel.DescribeBehavior(setupDelay));
        }

        // ---------- The board ----------

        private static CircuitManager CircuitWithBoard(bool boardOnBench)
        {
            var circuit = new CircuitManager();
            if (boardOnBench)
                circuit.SetPlacement(CircuitNames.Esp32Area, new PlacementData("esp32", ComponentType.Esp32, CircuitNames.Esp32Area, false));
            return circuit;
        }

        [Test]
        public void ANewBoard_HasNoProgram()
        {
            var device = new EspDevice(CircuitWithBoard(true));

            Assert.IsFalse(device.HasProgram);
            Assert.IsNull(device.Program);
            Assert.IsNull(device.LastCheck);
            Assert.IsTrue(device.IsBoardOnBench);
        }

        [Test]
        public void Uploading_NeedsAProgramWithoutErrors()
        {
            var device = new EspDevice(CircuitWithBoard(true));
            int uploads = 0;
            device.ProgramChanged += () => uploads++;

            Assert.IsFalse(device.TryUpload(out string message), "an empty program has no loop()");
            StringAssert.Contains("erros", message);
            Assert.IsFalse(device.HasProgram);
            Assert.AreEqual(0, uploads);
            Assert.IsNotNull(device.LastCheck, "the check that failed is kept, so the screen can show it");
        }

        [Test]
        public void Uploading_NeedsTheBoardOnTheBench()
        {
            var device = new EspDevice(CircuitWithBoard(false));
            device.LoadExample();

            Assert.IsFalse(device.TryUpload(out string message));
            StringAssert.Contains("não está conectada", message);
            Assert.IsFalse(device.HasProgram);
        }

        [Test]
        public void ACorrectProgram_IsStoredInTheBoard()
        {
            var device = new EspDevice(CircuitWithBoard(true));
            device.LoadExample();
            int uploads = 0;
            device.ProgramChanged += () => uploads++;

            Assert.IsTrue(device.TryUpload(out string message), message);
            Assert.AreEqual("Programa enviado ao ESP32.", message);
            Assert.IsTrue(device.HasProgram);
            Assert.AreEqual(1, uploads);
            Assert.AreEqual(3, device.Program.Steps.Count);
            Assert.IsFalse(device.DraftDiffersFromBoard);
        }

        [Test]
        public void ChangingTheDraft_DoesNotChangeTheBoard_UntilTheNextUpload()
        {
            var device = new EspDevice(CircuitWithBoard(true));
            device.LoadExample();
            device.TryUpload(out _);

            device.Draft.RemoveAt(EspSection.Loop, 0);

            Assert.IsTrue(device.HasProgram);
            Assert.AreEqual(3, device.Program.Steps.Count, "the board still runs what was sent");
            Assert.IsTrue(device.DraftDiffersFromBoard);
        }

        [Test]
        public void AnEdit_MakesTheLastCheckOutdated()
        {
            var device = new EspDevice(CircuitWithBoard(true));
            device.LoadExample();
            device.Check();
            Assert.IsNotNull(device.LastCheck);
            int changes = 0;
            device.CheckChanged += () => changes++;

            device.Draft.Add(EspSection.Loop, Wait(500));

            Assert.IsNull(device.LastCheck);
            Assert.AreEqual(1, changes);
        }

        [Test]
        public void ErasingTheBoard_RemovesTheProgram_ButKeepsTheDraft()
        {
            var device = new EspDevice(CircuitWithBoard(true));
            device.LoadExample();
            device.TryUpload(out _);
            int changes = 0;
            device.ProgramChanged += () => changes++;

            device.EraseBoard();
            device.EraseBoard(); // nothing left to erase

            Assert.IsFalse(device.HasProgram);
            Assert.AreEqual(1, changes);
            Assert.IsFalse(device.Draft.IsEmpty);
        }
    }
}
