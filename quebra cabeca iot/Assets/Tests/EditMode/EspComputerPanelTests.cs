using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>The lab computer: writing the ESP32 program with buttons, checking it and sending it to the board.</summary>
    public class EspComputerPanelTests
    {
        private GameObject root;
        private LabContext context;
        private EspComputerPanel computer;
        private List<(string text, MessageKind kind)> messages;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Root");
            context = new LabContext();
            messages = new List<(string, MessageKind)>();
            context.MessageRaised += (text, kind) => messages.Add((text, kind));
            computer = EspComputerPanel.Create(context, root.transform);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        private EspSketch Draft => context.Esp.Draft;

        private PanelButton Button(string text) => computer.Panel.Buttons.First(b => b.IsShown && b.Text == text);

        private void PlaceBoardOnBench()
        {
            context.Circuit.SetPlacement(CircuitNames.Esp32Area, new PlacementData("esp32", ComponentType.Esp32, CircuitNames.Esp32Area, false));
        }

        private static string Code(EspSketch sketch, EspSection section) => string.Join(" ", sketch.Lines(section).Select(l => l.ToCode()));

        // ---------- Screen ----------

        [Test]
        public void ANewComputer_ShowsAnEmptyProgramAndABlankBoard()
        {
            string[] rows = computer.VisibleRows.ToArray();

            Assert.AreEqual("void setup() {", rows[0]);
            Assert.AreEqual(2, rows.Count(r => r.Contains("// vazio")));
            Assert.AreEqual(2, rows.Count(r => r == "}"));
            StringAssert.Contains("fora da bancada", computer.StatusText);
            StringAssert.Contains("Programa na placa: nenhum", computer.StatusText);
            StringAssert.Contains("Como funciona", computer.ExplanationText);
            StringAssert.Contains("Verificar", computer.ResultText);
        }

        [Test]
        public void TheExample_IsShownLineByLine()
        {
            Button("Carregar exemplo").Click();

            string[] rows = computer.VisibleRows.ToArray();
            Assert.AreEqual(17, rows.Length, "two headers, two closing braces, a blank line and twelve code lines");
            CollectionAssert.Contains(rows, "      pinMode(25, OUTPUT);");
            CollectionAssert.Contains(rows, "      delay(5000);");
            CollectionAssert.Contains(rows, "void loop() {");
            Assert.IsTrue(messages.Any(m => m.text.Contains("Exemplo carregado")));
        }

        [Test]
        public void SelectingALine_ExplainsIt_AndHighlightsOnlyThatRow()
        {
            context.Esp.LoadExample();

            computer.Select(EspSection.Setup, 0);

            Assert.AreEqual(1, computer.Panel.Buttons.Count(b => b.Selected));
            StringAssert.Contains("pinMode(25, OUTPUT);", computer.ExplanationText);
            StringAssert.Contains("SAÍDA", computer.ExplanationText);

            computer.Select(EspSection.Loop, 1);
            StringAssert.Contains("delay(5000);", computer.ExplanationText);
            StringAssert.Contains("5 s", computer.ExplanationText);
        }

        [Test]
        public void ClickingARow_SelectsIt_ButNotTheHeaders()
        {
            context.Esp.LoadExample();
            computer.Refresh();

            Button("      pinMode(26, OUTPUT);").Click();
            Assert.AreEqual(EspSection.Setup, computer.SelectedSection);
            Assert.AreEqual(1, computer.SelectedIndex);

            Button("void loop() {").Click();
            Assert.AreEqual(1, computer.SelectedIndex, "a header is not a line of the program");
        }

        [Test]
        public void NoButtonClipsItsText_SoTheCodeRowsAreNeverBlank()
        {
            // A line that is taller than its button is dropped whole by Unity. The code rows are the shortest buttons of the
            // panel, so this is what once made the program text invisible on the screen.
            Assert.IsTrue(computer.Panel.Buttons.Count > 0);
            foreach (PanelButton button in computer.Panel.Buttons)
                Assert.IsFalse(button.ClipsText, $"the button '{button.Text}' would lose its text");
        }

        [Test]
        public void TheCodeRows_AreTallEnoughForTheirFont()
        {
            context.Esp.LoadExample();
            computer.Refresh();

            PanelButton row = computer.Panel.Buttons.First(b => b.IsShown && b.Text == "      delay(5000);");
            // A line of text is about 1.2 times the font size tall, and a row cannot be shorter than that without overflowing its neighbors.
            Assert.LessOrEqual(row.FontSize * 1.2f, row.Area.height + 4f, "the font is too big for the row");
        }

        // ---------- Editing with the toolbar ----------

        [Test]
        public void TheToolbar_ChangesPinValueAndTimeOfTheSelectedLine()
        {
            context.Esp.LoadExample();

            computer.Select(EspSection.Loop, 0); // digitalWrite(25, HIGH);
            Button("Pino +").Click();
            Assert.AreEqual("digitalWrite(26, HIGH);", Draft.Loop[0].ToCode());
            Button("Pino -").Click();
            Button("HIGH/LOW").Click();
            Assert.AreEqual("digitalWrite(25, LOW);", Draft.Loop[0].ToCode());

            computer.Select(EspSection.Loop, 1); // delay(5000);
            Button("Tempo +").Click();
            Assert.AreEqual("delay(5500);", Draft.Loop[1].ToCode());
            Button("Tempo -").Click();
            Button("Tempo -").Click();
            Assert.AreEqual("delay(4500);", Draft.Loop[1].ToCode());

            computer.Select(EspSection.Setup, 0); // pinMode(25, OUTPUT);
            Button("IN/OUT").Click();
            Assert.AreEqual("pinMode(25, INPUT);", Draft.Setup[0].ToCode());
        }

        [Test]
        public void TheToolbarButtons_AreOnlyAvailableWhereTheyMakeSense()
        {
            context.Esp.LoadExample();

            Assert.IsFalse(Button("Pino +").Interactable, "nothing selected");
            Assert.IsFalse(Button("Apagar").Interactable);

            computer.Select(EspSection.Loop, 1); // a delay
            Assert.IsFalse(Button("Pino +").Interactable, "a delay has no pin");
            Assert.IsTrue(Button("Tempo +").Interactable);

            computer.Select(EspSection.Loop, 0); // a digitalWrite
            Assert.IsTrue(Button("Pino +").Interactable);
            Assert.IsFalse(Button("Tempo +").Interactable, "a digitalWrite has no time");
            Assert.IsFalse(Button("Subir").Interactable, "it is the first line");

            computer.Select(EspSection.Loop, 8); // the last line
            Assert.IsFalse(Button("Descer").Interactable);
        }

        [Test]
        public void AddingLines_WithNothingSelected_GoesToTheRightPart()
        {
            Button("+ pinMode").Click();
            Assert.AreEqual("pinMode(25, OUTPUT);", Code(Draft, EspSection.Setup));
            Assert.AreEqual(EspSection.Setup, computer.SelectedSection);

            computer.Select(EspSection.Setup, -1);
            Button("+ digitalWrite").Click();
            Assert.AreEqual("digitalWrite(25, HIGH);", Code(Draft, EspSection.Loop));

            computer.Select(EspSection.Setup, -1);
            Button("+ delay").Click();
            Assert.AreEqual("digitalWrite(25, HIGH); delay(1000);", Code(Draft, EspSection.Loop));
        }

        [Test]
        public void AddingALine_PutsItAfterTheSelectedOne_WithTheSamePin()
        {
            Draft.Add(EspSection.Loop, EspInstruction.DigitalWrite(27, true));
            Draft.Add(EspSection.Loop, EspInstruction.Delay(2000));
            computer.Select(EspSection.Loop, 0);

            Button("+ digitalWrite").Click();

            Assert.AreEqual("digitalWrite(27, HIGH); digitalWrite(27, HIGH); delay(2000);", Code(Draft, EspSection.Loop));
            Assert.AreEqual(1, computer.SelectedIndex, "the new line is selected, so it can be edited right away");
        }

        [Test]
        public void AFullPart_RefusesMoreLines_AndSaysSo()
        {
            for (int i = 0; i < EspSketch.MaxSetupLines; i++) Draft.Add(EspSection.Setup, EspInstruction.PinMode(25, true));

            Button("+ pinMode").Click();

            Assert.AreEqual(EspSketch.MaxSetupLines, Draft.Count(EspSection.Setup));
            StringAssert.Contains("cheia", computer.Feedback);
        }

        [Test]
        public void MovingAndDeleting_KeepTheSelectionOnAValidLine()
        {
            context.Esp.LoadExample();
            computer.Select(EspSection.Loop, 1);

            Button("Subir").Click();
            Assert.AreEqual(0, computer.SelectedIndex);
            Assert.AreEqual("delay(5000);", Draft.Loop[0].ToCode());

            Button("Descer").Click();
            Button("Descer").Click();
            Assert.AreEqual(2, computer.SelectedIndex);

            computer.Select(EspSection.Loop, 8);
            Button("Apagar").Click();
            Assert.AreEqual(8, Draft.Count(EspSection.Loop));
            Assert.AreEqual(7, computer.SelectedIndex, "the selection moves to the line before");
        }

        // ---------- Board ----------

        [Test]
        public void Checking_AnEmptyProgram_ExplainsTheError()
        {
            Button("Verificar").Click();

            Assert.IsFalse(context.Esp.LastCheck.Success);
            StringAssert.Contains("Erro", computer.ResultText);
            StringAssert.Contains("loop() está vazio", computer.ResultText);
            Assert.AreEqual("O programa tem 1 erro.", computer.Feedback);
            Assert.AreEqual(MessageKind.Error, messages.Last().kind);
        }

        [Test]
        public void Checking_TheExample_SaysWhatTheLedsWillDo()
        {
            Button("Carregar exemplo").Click();
            Button("Verificar").Click();

            Assert.IsTrue(context.Esp.LastCheck.Success);
            StringAssert.Contains("Sem erros.", computer.ResultText);
            StringAssert.Contains("O que vai acontecer: vermelho 5 s, verde 5 s, amarelo 2 s, e repete.", computer.ResultText);
        }

        [Test]
        public void AWrongPin_ShowsTheWiringHintOnTheScreen()
        {
            Draft.Add(EspSection.Setup, EspInstruction.PinMode(4, true));
            Draft.Add(EspSection.Loop, EspInstruction.DigitalWrite(4, true));
            Draft.Add(EspSection.Loop, EspInstruction.Delay(1000));

            Button("Verificar").Click();

            StringAssert.Contains("Aviso", computer.ResultText);
            StringAssert.Contains("pino 4 não está ligado a nenhum LED", computer.ResultText);
            StringAssert.Contains("Nenhum LED chega a acender", computer.ResultText);
        }

        [Test]
        public void Sending_NeedsTheBoardOnTheBench()
        {
            Button("Carregar exemplo").Click();

            Button("Enviar para o ESP32").Click();
            Assert.IsFalse(context.Esp.HasProgram);
            StringAssert.Contains("não está conectada", computer.Feedback);
            Assert.AreEqual(MessageKind.Warning, messages.Last().kind);

            PlaceBoardOnBench();
            Button("Enviar para o ESP32").Click();
            Assert.IsTrue(context.Esp.HasProgram);
            Assert.AreEqual("Programa enviado ao ESP32.", computer.Feedback);
            Assert.AreEqual(MessageKind.Success, messages.Last().kind);
        }

        [Test]
        public void TheStatus_FollowsTheBoardAndTheProgram()
        {
            PlaceBoardOnBench();
            computer.Refresh();
            StringAssert.Contains("conectada", computer.StatusText);

            Button("Carregar exemplo").Click();
            Button("Enviar para o ESP32").Click();
            StringAssert.Contains("Programa na placa: enviado", computer.StatusText);
            StringAssert.DoesNotContain("mudou depois", computer.StatusText);

            Draft.Add(EspSection.Loop, EspInstruction.Delay(500));
            computer.Refresh();
            StringAssert.Contains("mudou depois", computer.StatusText);

            Button("Apagar placa").Click();
            StringAssert.Contains("Programa na placa: nenhum", computer.StatusText);
            Assert.IsFalse(context.Esp.HasProgram);
        }

        [Test]
        public void ClearingTheProgram_KeepsWhatIsInTheBoard()
        {
            PlaceBoardOnBench();
            Button("Carregar exemplo").Click();
            Button("Enviar para o ESP32").Click();

            Button("Limpar").Click();

            Assert.IsTrue(Draft.IsEmpty);
            Assert.IsTrue(context.Esp.HasProgram);
            Assert.AreEqual(-1, computer.SelectedIndex);
        }
    }
}
