using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace IoTLab
{
    /// <summary>
    /// The screen of the lab computer, where the user writes the program of the ESP32 and sends it to the board, like the Arduino IDE.
    /// There is no typing: the program is a short list of lines (pinMode, digitalWrite and delay), and the user selects a line and
    /// changes its pin, value or time with buttons. That keeps it simple, works with a VR controller, and still shows real code.
    /// Every line can be explained, the "Verificar" button explains mistakes in Portuguese, and the result of a check says what the LEDs
    /// will do before the program is sent.
    /// It only edits <see cref="LabContext.Esp"/>. What the traffic light does with the program is done by <see cref="TrafficLightController"/>.
    /// </summary>
    public sealed class EspComputerPanel : MonoBehaviour
    {
        // Panel size and layout, in panel units (millimeters). The origin is the top left corner.
        private const float PanelWidth = 1200f;
        private const float PanelHeight = 840f;
        private const float CodeX = 20f, CodeY = 70f, CodeWidth = 700f, CodeHeight = 640f;
        private const float RowHeight = 27f;
        private const float RowsTop = 78f;
        private const float SideX = 740f, SideWidth = 440f;

        /// <summary>The most rows the code view can show: both functions, with their braces, and a blank line.</summary>
        private const int RowCount = 1 + EspSketch.MaxSetupLines + 1 + 1 + 1 + EspSketch.MaxLoopLines + 1;

        private static readonly Color PanelColor = new Color(0.08f, 0.1f, 0.14f, 0.97f);
        private static readonly Color CodeBackground = new Color(0.04f, 0.05f, 0.07f, 1f);
        private static readonly Color KeywordColor = new Color(0.55f, 0.75f, 1f);
        private static readonly Color CodeColor = new Color(0.92f, 0.95f, 1f);
        private static readonly Color ErrorColor = new Color(1f, 0.55f, 0.5f);
        private static readonly Color WarningColor = new Color(1f, 0.85f, 0.4f);
        private static readonly Color OkColor = new Color(0.5f, 1f, 0.6f);
        private static readonly Color ActionColor = new Color(0.12f, 0.5f, 0.3f);
        private static readonly Color DangerColor = new Color(0.55f, 0.2f, 0.2f);
        private static readonly Color NoColor = new Color(0f, 0f, 0f, 0f);

        private struct Row
        {
            public string Text;
            public bool Selectable;
            public EspSection Section;
            public int Index;
            public Color TextColor;
        }

        private LabContext context;
        private EspDevice device;
        private EspSketch sketch;
        private WorldPanel panel;
        private readonly List<PanelButton> rowButtons = new List<PanelButton>();
        private readonly List<Row> rows = new List<Row>();

        private PanelButton pinMinus, pinPlus, toggleValue, timeMinus, timePlus, moveUp, moveDown, deleteLine;
        private PanelButton addPinMode, addWrite, addDelay;
        private Text statusText, explainText, resultText;

        private EspSection selectedSection = EspSection.Loop;
        private int selectedIndex = -1;
        private string feedback;
        private bool dirty = true;

        /// <summary>The panel that shows everything. Hidden panels cannot be pointed at.</summary>
        public WorldPanel Panel => panel;

        public EspSection SelectedSection => selectedSection;

        /// <summary>Index of the selected line inside its section, or -1 when none is selected.</summary>
        public int SelectedIndex => selectedIndex;

        public bool HasSelection => selectedIndex >= 0 && selectedIndex < sketch.Count(selectedSection);

        /// <summary>The last thing the panel told the user after a button (also sent to the lab messages).</summary>
        public string Feedback => feedback;

        /// <summary>The text of the status box (is the board on the bench, does it have a program).</summary>
        public string StatusText => statusText.text;

        /// <summary>The text that explains the selected line.</summary>
        public string ExplanationText => explainText.text;

        /// <summary>The text with the result of the last check, or the hint to run one.</summary>
        public string ResultText => resultText.text;

        /// <summary>The code lines shown on the screen, top to bottom, as the user reads them.</summary>
        public IEnumerable<string> VisibleRows => rowButtons.Where(b => b.IsShown).Select(b => b.Text);

        /// <summary>Creates the panel as a child of <paramref name="parent"/>, centered on its origin and readable from -Z.</summary>
        public static EspComputerPanel Create(LabContext labContext, Transform parent)
        {
            var go = new GameObject("EspComputerPanel");
            go.transform.SetParent(parent, false);
            var component = go.AddComponent<EspComputerPanel>();
            component.Build(labContext);
            return component;
        }

        /// <summary>How far in front of the glass the panel is drawn, so the two surfaces do not flicker into each other.</summary>
        private const float DistanceFromScreen = 0.006f;

        /// <summary>
        /// Draws the panel on the screen of the computer, with the size of the screen. The monitor then shows the program, and nothing floats
        /// in front of it. The screen is a flat box that looks into the room along its forward axis.
        /// </summary>
        public void PlaceOn(Transform screen)
        {
            Vector3 size = screen.lossyScale;
            transform.position = screen.position + screen.forward * (size.z * 0.5f + DistanceFromScreen);
            transform.rotation = Quaternion.LookRotation(-screen.forward, screen.up);
            transform.localScale = Vector3.one * (size.x / (PanelWidth * WorldPanel.UnitsToMeters));
        }

        private void Build(LabContext labContext)
        {
            context = labContext;
            device = labContext.Esp;
            sketch = device.Draft;

            panel = WorldPanel.Create("Panel", transform, PanelWidth, PanelHeight, PanelColor);

            panel.AddLabel(20f, 12f, 1160f, 50f, "Computador do laboratório  |  Programar o ESP32 (linguagem Arduino)", 32, Color.white);
            panel.AddBox(CodeX, CodeY, CodeWidth, CodeHeight, CodeBackground);

            for (int i = 0; i < RowCount; i++)
            {
                int row = i;
                PanelButton button = panel.AddButton(CodeX + 6f, RowsTop + i * RowHeight, CodeWidth - 12f, RowHeight - 1f, "",
                    () => OnRowClicked(row), 21, NoColor);
                button.Alignment = TextAnchor.MiddleLeft;
                rowButtons.Add(button);
            }

            BuildToolbar();
            BuildSide();

            sketch.Changed += MarkDirty;
            device.CheckChanged += MarkDirty;
            device.ProgramChanged += MarkDirty;
            context.Circuit.Changed += MarkDirty;
            Refresh();
        }

        private void BuildToolbar()
        {
            const float y = 720f, h = 56f, w = 82f, gap = 6f;
            float x = CodeX;
            pinMinus = ToolbarButton(ref x, y, w, h, gap, "Pino -", () => ChangePin(-1));
            pinPlus = ToolbarButton(ref x, y, w, h, gap, "Pino +", () => ChangePin(1));
            toggleValue = ToolbarButton(ref x, y, w, h, gap, "Valor", ToggleValue);
            timeMinus = ToolbarButton(ref x, y, w, h, gap, "Tempo -", () => ChangeTime(-1));
            timePlus = ToolbarButton(ref x, y, w, h, gap, "Tempo +", () => ChangeTime(1));
            moveUp = ToolbarButton(ref x, y, w, h, gap, "Subir", () => MoveSelected(-1));
            moveDown = ToolbarButton(ref x, y, w, h, gap, "Descer", () => MoveSelected(1));
            deleteLine = ToolbarButton(ref x, y, w, h, gap, "Apagar", DeleteSelected);
            panel.AddLabel(CodeX, 782f, CodeWidth, 46f,
                "Aponte para uma linha do programa e clique (ou aperte o gatilho) para selecioná-la.", 19, new Color(1f, 1f, 1f, 0.7f));
        }

        private PanelButton ToolbarButton(ref float x, float y, float w, float h, float gap, string text, System.Action onClick)
        {
            PanelButton button = panel.AddButton(x, y, w, h, text, onClick, 20);
            x += w + gap;
            return button;
        }

        private void BuildSide()
        {
            statusText = panel.AddLabel(SideX, 70f, SideWidth, 112f, "", 22, Color.white);
            explainText = panel.AddLabel(SideX, 190f, SideWidth, 176f, "", 22, new Color(0.85f, 0.92f, 1f));

            const float w = 140f, gap = 10f;
            addPinMode = panel.AddButton(SideX, 372f, w, 48f, "+ pinMode", () => AddLine(EspInstructionKind.PinMode), 20, ActionColor);
            addWrite = panel.AddButton(SideX + w + gap, 372f, w, 48f, "+ digitalWrite", () => AddLine(EspInstructionKind.DigitalWrite), 18, ActionColor);
            addDelay = panel.AddButton(SideX + 2f * (w + gap), 372f, w, 48f, "+ delay", () => AddLine(EspInstructionKind.Delay), 20, ActionColor);

            resultText = panel.AddLabel(SideX, 430f, SideWidth, 214f, "", 21, Color.white);

            panel.AddButton(SideX, 652f, 215f, 56f, "Verificar", Verify, 24);
            panel.AddButton(SideX + 225f, 652f, 215f, 56f, "Enviar para o ESP32", Upload, 22, ActionColor);
            panel.AddButton(SideX, 720f, 140f, 48f, "Carregar exemplo", LoadExample, 17);
            panel.AddButton(SideX + 150f, 720f, 140f, 48f, "Limpar", ClearProgram, 20);
            panel.AddButton(SideX + 300f, 720f, 140f, 48f, "Apagar placa", EraseBoard, 19, DangerColor);
            panel.AddLabel(SideX, 776f, SideWidth, 56f,
                "Dica: o pino do programa tem que ser o pino onde o cabo está ligado. Olhe as cores e os números no ESP32.", 18,
                new Color(1f, 1f, 1f, 0.7f));
        }

        private void OnDestroy()
        {
            if (sketch != null) sketch.Changed -= MarkDirty;
            if (device != null)
            {
                device.CheckChanged -= MarkDirty;
                device.ProgramChanged -= MarkDirty;
            }
            if (context != null) context.Circuit.Changed -= MarkDirty;
        }

        private void MarkDirty()
        {
            dirty = true;
        }

        private void LateUpdate()
        {
            if (dirty) Refresh();
        }

        // ---------- Selection ----------

        /// <summary>Selects a line of the program, or clears the selection with an index of -1.</summary>
        public void Select(EspSection section, int index)
        {
            selectedSection = section;
            selectedIndex = index >= 0 && index < sketch.Count(section) ? index : -1;
            Refresh();
        }

        private void OnRowClicked(int rowIndex)
        {
            if (rowIndex >= rows.Count || !rows[rowIndex].Selectable) return;
            Select(rows[rowIndex].Section, rows[rowIndex].Index);
        }

        private bool TryGetSelected(out EspInstruction line)
        {
            line = default;
            if (!HasSelection) return false;
            line = sketch.Lines(selectedSection)[selectedIndex];
            return true;
        }

        // ---------- Editing ----------

        /// <summary>Adds a line after the selected one, or at the end of the right part when nothing is selected.</summary>
        public void AddLine(EspInstructionKind kind)
        {
            EspSection section;
            int index;
            int pin = 25;
            if (TryGetSelected(out EspInstruction selected))
            {
                section = selectedSection;
                index = selectedIndex + 1;
                if (selected.UsesPin) pin = selected.Pin;
            }
            else
            {
                section = kind == EspInstructionKind.PinMode ? EspSection.Setup : EspSection.Loop;
                index = -1;
            }

            EspInstruction line;
            switch (kind)
            {
                case EspInstructionKind.PinMode: line = EspInstruction.PinMode(pin, true); break;
                case EspInstructionKind.DigitalWrite: line = EspInstruction.DigitalWrite(pin, true); break;
                default: line = EspInstruction.Delay(1000); break;
            }

            if (!sketch.Insert(section, index, line))
            {
                Say($"Essa parte do programa está cheia (no máximo {EspSketch.MaxLines(section)} linhas).", MessageKind.Warning);
                return;
            }
            selectedSection = section;
            selectedIndex = index < 0 ? sketch.Count(section) - 1 : index;
            feedback = null;
            Refresh();
        }

        public void ChangePin(int direction)
        {
            if (TryGetSelected(out EspInstruction line) && line.UsesPin)
            {
                sketch.Replace(selectedSection, selectedIndex, line.WithNextPin(direction));
                Refresh();
            }
        }

        public void ToggleValue()
        {
            if (TryGetSelected(out EspInstruction line) && line.UsesPin)
            {
                sketch.Replace(selectedSection, selectedIndex, line.Toggled());
                Refresh();
            }
        }

        public void ChangeTime(int direction)
        {
            if (TryGetSelected(out EspInstruction line) && line.Kind == EspInstructionKind.Delay)
            {
                sketch.Replace(selectedSection, selectedIndex, line.WithDelayChangedBy(direction * EspSketch.DelayStepMilliseconds));
                Refresh();
            }
        }

        public void MoveSelected(int direction)
        {
            if (!HasSelection) return;
            selectedIndex = sketch.Move(selectedSection, selectedIndex, direction);
            Refresh();
        }

        public void DeleteSelected()
        {
            if (!HasSelection) return;
            sketch.RemoveAt(selectedSection, selectedIndex);
            int count = sketch.Count(selectedSection);
            if (selectedIndex >= count) selectedIndex = count - 1;
            Refresh();
        }

        // ---------- Board actions ----------

        /// <summary>"Verificar": checks the program and shows what is wrong, without sending it.</summary>
        public void Verify()
        {
            EspCompileResult result = device.Check();
            Say(result.Summary, result.Success ? MessageKind.Success : MessageKind.Error);
        }

        /// <summary>"Enviar para o ESP32": checks the program and stores it in the board.</summary>
        public void Upload()
        {
            bool sent = device.TryUpload(out string message);
            Say(message, sent ? MessageKind.Success : MessageKind.Warning);
        }

        public void LoadExample()
        {
            device.LoadExample();
            selectedIndex = -1;
            Say("Exemplo carregado: o sinaleiro da especificação. Leia cada linha e depois envie para o ESP32.", MessageKind.Info);
        }

        public void ClearProgram()
        {
            device.ClearDraft();
            selectedIndex = -1;
            Say("Programa limpo. A placa continua com o programa que já tinha.", MessageKind.Info);
        }

        public void EraseBoard()
        {
            if (!device.HasProgram)
            {
                Say("A placa já está sem programa.", MessageKind.Info);
                return;
            }
            device.EraseBoard();
            Say("Placa apagada. Ela voltou a ficar sem programa.", MessageKind.Info);
        }

        private void Say(string text, MessageKind kind)
        {
            feedback = text;
            context.Notify(text, kind);
            Refresh();
        }

        // ---------- Drawing ----------

        /// <summary>Redraws everything from the program and the board. Called when something changes.</summary>
        public void Refresh()
        {
            dirty = false;
            if (sketch.Count(selectedSection) <= selectedIndex) selectedIndex = sketch.Count(selectedSection) - 1;

            BuildRows();
            for (int i = 0; i < rowButtons.Count; i++)
            {
                PanelButton button = rowButtons[i];
                bool used = i < rows.Count;
                button.IsShown = used;
                if (!used) continue;
                Row row = rows[i];
                button.Text = row.Text;
                button.LabelColor = row.TextColor;
                button.Hoverable = row.Selectable;
                button.Selected = row.Selectable && row.Section == selectedSection && row.Index == selectedIndex;
            }

            bool has = TryGetSelected(out EspInstruction line);
            pinMinus.Interactable = pinPlus.Interactable = has && line.UsesPin;
            toggleValue.Interactable = has && line.UsesPin;
            toggleValue.Text = has && line.Kind == EspInstructionKind.PinMode ? "IN/OUT" : has && line.Kind == EspInstructionKind.DigitalWrite ? "HIGH/LOW" : "Valor";
            timeMinus.Interactable = timePlus.Interactable = has && line.Kind == EspInstructionKind.Delay;
            moveUp.Interactable = has && selectedIndex > 0;
            moveDown.Interactable = has && selectedIndex < sketch.Count(selectedSection) - 1;
            deleteLine.Interactable = has;

            statusText.text = BuildStatus();
            explainText.text = BuildExplanation(has, line);
            resultText.text = BuildResult();
        }

        private void BuildRows()
        {
            rows.Clear();
            AddSection(EspSection.Setup, "void setup() {");
            rows.Add(new Row { Text = "", TextColor = CodeColor });
            AddSection(EspSection.Loop, "void loop() {");
        }

        private void AddSection(EspSection section, string header)
        {
            rows.Add(new Row { Text = header, TextColor = KeywordColor });
            IReadOnlyList<EspInstruction> lines = sketch.Lines(section);
            for (int i = 0; i < lines.Count; i++)
            {
                rows.Add(new Row
                {
                    Text = $"      {lines[i].ToCode()}",
                    Selectable = true,
                    Section = section,
                    Index = i,
                    TextColor = CodeColor
                });
            }
            if (lines.Count == 0)
                rows.Add(new Row { Text = "      // vazio", TextColor = new Color(0.5f, 0.55f, 0.6f) });
            rows.Add(new Row { Text = "}", TextColor = KeywordColor });
        }

        private string BuildStatus()
        {
            var text = new StringBuilder();
            text.AppendLine(device.IsBoardOnBench
                ? Colored("Placa ESP32: conectada (está na bancada)", OkColor)
                : Colored("Placa ESP32: fora da bancada. Coloque-a na área indicada para poder enviar.", WarningColor));
            if (!device.HasProgram) text.AppendLine("Programa na placa: nenhum");
            else if (device.DraftDiffersFromBoard) text.AppendLine(Colored("Programa na placa: enviado, mas o texto aqui mudou depois", WarningColor));
            else text.AppendLine(Colored("Programa na placa: enviado", OkColor));
            return text.ToString().TrimEnd();
        }

        private string BuildExplanation(bool has, EspInstruction line)
        {
            if (!has)
            {
                return "<b>Como funciona</b>\nO setup() roda uma vez, quando a placa liga: é onde se configuram os pinos. " +
                       "O loop() repete para sempre.\nSelecione uma linha para ver o que ela faz.";
            }
            string part = selectedSection == EspSection.Setup ? "setup()" : "loop()";
            return $"<b>{line.ToCode()}</b>   <i>({part})</i>\n{line.Explain()}";
        }

        private string BuildResult()
        {
            EspCompileResult result = device.LastCheck;
            if (result == null)
            {
                return feedback != null
                    ? feedback + "\n\nUse \"Verificar\" para o ESP32 conferir o programa e mostrar o que os LEDs vão fazer."
                    : "Use \"Verificar\" para o ESP32 conferir o programa e mostrar o que os LEDs vão fazer.";
            }

            var text = new StringBuilder();
            foreach (EspIssue issue in result.Issues)
            {
                bool error = issue.Severity == IssueSeverity.Error;
                text.AppendLine(Colored((error ? "Erro  " : "Aviso  ") + issue.Text, error ? ErrorColor : WarningColor));
            }
            if (result.Success)
            {
                text.AppendLine(Colored("Sem erros.", OkColor));
                text.Append(DescribeBehavior(result));
            }
            return text.ToString().TrimEnd();
        }

        /// <summary>What the LEDs will do, in one or two lines: "vermelho 5 s, verde 5 s, amarelo 2 s, e repete".</summary>
        public static string DescribeBehavior(EspCompileResult result)
        {
            if (result.Steps.Count == 0) return string.Empty;
            string once = string.Join(", ", result.Steps.Take(result.LoopStart).Select(StepText));
            string forever = string.Join(", ", result.Steps.Skip(result.LoopStart).Select(StepText));
            var text = new StringBuilder("O que vai acontecer: ");
            if (once.Length > 0) text.Append(once + "; depois, sempre: ");
            text.Append(forever + ", e repete.");
            return text.ToString();
        }

        private static string StepText(SimStep step)
        {
            var names = new List<string>();
            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
                if (step.IsLit(color)) names.Add(color.ToPortuguese());
            string what = names.Count == 0 ? "tudo apagado" : string.Join(" e ", names);
            return $"{what} {EspSketch.FormatSeconds((int)System.Math.Round(step.Seconds * 1000f))} s";
        }

        private static string Colored(string text, Color color)
        {
            return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";
        }
    }
}
