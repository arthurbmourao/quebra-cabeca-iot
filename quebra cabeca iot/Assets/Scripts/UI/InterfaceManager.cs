using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// The on-screen interface: the control hints, the messages sent by the lab, the live assembly progress, the
    /// "Validar montagem" button, the panel that lists what is wrong, the "Ajuda" button with its step-by-step
    /// panel, and the button that runs or stops the traffic light simulation. The restart button is added in a later phase.
    /// It draws with Unity's immediate-mode GUI, which needs no assets and works in WebGL, and its sizes follow the
    /// screen height so it stays readable at any window size.
    /// </summary>
    public class InterfaceManager : MonoBehaviour
    {
        private const float MessageSeconds = 4f;

        [SerializeField] private ComponentSpawner spawner;
        [SerializeField] private ObjectGrabber grabber;

        private LabContext context;
        private ProgressManager progress;
        private TrafficLightController simulation;
        private HelpManager help;
        private HelpPanel helpPanel;
        private HelpHighlighter helpHighlighter;
        private bool helpToggleRequested;
        private bool simulationToggleRequested;
        private string message;
        private MessageKind messageKind;
        private float messageTime = float.NegativeInfinity;

        private GUIStyle hintStyle;
        private GUIStyle messageStyle;
        private GUIStyle panelStyle;
        private GUIStyle buttonStyle;
        private int styleHeight;

        /// <summary>The message on screen, or null when none is showing. Exposed for tests and for the help system.</summary>
        public string CurrentMessage => Time.unscaledTime - messageTime < MessageSeconds ? message : null;

        /// <summary>The kind of the message on screen (success, warning, error or info).</summary>
        public MessageKind CurrentMessageKind => messageKind;

        /// <summary>Live progress of the assembly, or null before the lab exists.</summary>
        public ProgressManager Progress => progress;

        /// <summary>The step-by-step help, or null before the lab exists.</summary>
        public HelpManager Help => help;

        /// <summary>The traffic light simulation, or null before the lab exists.</summary>
        public TrafficLightController Simulation => simulation;

        /// <summary>What the lab shares (circuit, ESP32, messages), or null before the lab exists.</summary>
        public LabContext Context => context;

        /// <summary>
        /// False hides the flat on-screen interface. The headset cannot show it, so in VR the world panels draw the same
        /// controls and this object only keeps the state (messages, progress, help).
        /// </summary>
        public bool DrawGui { get; set; } = true;

        private void Start()
        {
            if (spawner == null) spawner = FindAnyObjectByType<ComponentSpawner>();
            if (grabber == null) grabber = FindAnyObjectByType<ObjectGrabber>();
            if (spawner == null) return;

            // Start of different objects runs in no fixed order, and this needs the simulation that Spawn creates.
            // Spawn does nothing when it already ran.
            spawner.Spawn();
            context = spawner.Context;
            context.MessageRaised += OnMessage;
            progress = new ProgressManager(context.Circuit);

            // The help is created after the progress, so it always sees the progress already updated.
            simulation = spawner.Simulation;
            if (simulation != null) simulation.Stopped += OnSimulationStopped;
            help = new HelpManager(context, progress, simulation);
            helpPanel = new HelpPanel(help);
            helpHighlighter = new GameObject("HelpHighlighter").AddComponent<HelpHighlighter>();
            helpHighlighter.transform.SetParent(transform, false);
            helpHighlighter.Bind(help);

            // Clicks on the interface must not also pick objects behind it.
            if (grabber != null) grabber.PointerBlocker = IsPointerOverUi;
        }

        private void Update()
        {
            // Clicks made in OnGUI are applied here, outside the GUI pass.
            if (helpToggleRequested)
            {
                helpToggleRequested = false;
                help?.Toggle();
            }
            if (simulationToggleRequested)
            {
                simulationToggleRequested = false;
                ToggleSimulation();
            }
            helpPanel?.ApplyRequests();
        }

        private void OnDestroy()
        {
            if (context != null) context.MessageRaised -= OnMessage;
            if (simulation != null) simulation.Stopped -= OnSimulationStopped;
            help?.Dispose();
            progress?.Dispose();
            if (grabber != null && grabber.PointerBlocker == (System.Func<Vector2, bool>)IsPointerOverUi) grabber.PointerBlocker = null;
        }

        /// <summary>Shows a message for a few seconds.</summary>
        public void ShowMessage(string text, MessageKind kind)
        {
            OnMessage(text, kind);
        }

        /// <summary>Checks the assembly and tells the user the result. Called by the "Validar montagem" button.</summary>
        public ValidationResult ValidateAssembly()
        {
            if (context == null) return null;

            ValidationResult result = context.Circuit.Validate();
            ShowMessage(result.Summary, result.IsValid ? MessageKind.Success : MessageKind.Error);
            return result;
        }

        /// <summary>True when the screen position (pixels, origin at the bottom left) is over a button or panel.</summary>
        public bool IsPointerOverUi(Vector2 screenPosition)
        {
            if (!DrawGui) return false;
            var guiPoint = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            if (ButtonRect().Contains(guiPoint) || HelpButtonRect().Contains(guiPoint) || RunButtonRect().Contains(guiPoint)) return true;
            if (helpPanel != null && helpPanel.Contains(guiPoint)) return true;
            return HasPanel && PanelRect().Contains(guiPoint);
        }

        /// <summary>Opens the help, or closes it when it is open. Called by the "Ajuda" button.</summary>
        public void ToggleHelp()
        {
            help?.Toggle();
        }

        /// <summary>
        /// Starts the traffic light simulation, or stops it when it is running. Called by the simulation button.
        /// While the circuit is not validated, it does not start and tells the user why.
        /// </summary>
        public void ToggleSimulation()
        {
            if (simulation == null) return;

            if (simulation.IsRunning)
            {
                simulation.Stop();
                return;
            }

            if (simulation.TryStart(out string reason))
                ShowMessage("Simulação iniciada. O sinaleiro repete a sequência até você parar.", MessageKind.Success);
            else
                ShowMessage(reason, MessageKind.Warning);
        }

        private void OnSimulationStopped(StopReason reason)
        {
            if (reason == StopReason.AssemblyChanged)
                ShowMessage("A montagem mudou, então a simulação foi interrompida. Valide de novo para executar.", MessageKind.Warning);
            else if (reason == StopReason.ProgramChanged)
                ShowMessage("O programa do ESP32 mudou, então a simulação foi interrompida. Execute de novo para ver o novo programa.", MessageKind.Info);
            else
                ShowMessage("Simulação parada.", MessageKind.Info);
        }

        private void OnMessage(string text, MessageKind kind)
        {
            message = text;
            messageKind = kind;
            messageTime = Time.unscaledTime;
        }

        // ---------- Layout ----------

        private float Margin => Screen.height * 0.015f;

        private Rect ButtonRect()
        {
            float width = Mathf.Max(Screen.width * 0.16f, 150f);
            float height = Screen.height * 0.055f;
            return new Rect(Screen.width - width - Margin, Margin, width, height);
        }

        /// <summary>The help button sits to the left of the validate button, so it is always reachable.</summary>
        private Rect HelpButtonRect()
        {
            Rect validate = ButtonRect();
            float width = Mathf.Max(Screen.width * 0.08f, 80f);
            return new Rect(validate.x - width - Margin * 0.5f, validate.y, width, validate.height);
        }

        /// <summary>The simulation button sits to the left of the help button.</summary>
        private Rect RunButtonRect()
        {
            Rect helpButton = HelpButtonRect();
            float width = Mathf.Max(Screen.width * 0.16f, 150f);
            return new Rect(helpButton.x - width - Margin * 0.5f, helpButton.y, width, helpButton.height);
        }

        private bool HasPanel => context != null && context.Circuit.LastValidation != null;

        private float PanelWidth => Mathf.Max(Screen.width * 0.32f, 300f);

        private Rect PanelRect()
        {
            Rect button = ButtonRect();
            float width = PanelWidth;
            float height = Mathf.Min(PanelContentHeight(width) + Margin * 2f, Screen.height * 0.6f);
            return new Rect(Screen.width - width - Margin, button.yMax + Margin * 0.5f, width, height);
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            if (!DrawGui) return;
            EnsureStyles();
            float width = Screen.width;
            float height = Screen.height;

            DrawProgress();
            DrawValidateButton();
            DrawHelpButton();
            DrawSimulationButton();
            DrawSimulationStatus();
            if (HasPanel) DrawPanel();
            // Under the progress bar, on the left.
            helpPanel?.Draw(Margin, Margin * 1.5f + height * 0.035f);

            float barHeight = height * 0.05f;
            DrawStrip(new Rect(0f, height - barHeight, width, barHeight), new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(new Rect(0f, height - barHeight, width, barHeight), HintText(), hintStyle);

            string current = CurrentMessage;
            if (current != null)
            {
                float messageHeight = height * 0.07f;
                var area = new Rect(width * 0.1f, height - barHeight - messageHeight - height * 0.01f, width * 0.8f, messageHeight);
                DrawStrip(area, ColorOf(messageKind));
                GUI.Label(area, current, messageStyle);
            }
        }

        private void DrawProgress()
        {
            if (progress == null) return;

            float width = Screen.width * 0.2f;
            float height = Screen.height * 0.035f;
            var area = new Rect(Margin, Margin, width, height);
            DrawStrip(area, new Color(0f, 0f, 0f, 0.55f));

            var fill = new Rect(area.x, area.y, area.width * progress.Progress, area.height);
            DrawStrip(fill, new Color(0.15f, 0.6f, 0.25f, 0.85f));
            GUI.Label(area, $"Montagem: {progress.DoneSteps} de {ProgressManager.TotalSteps} etapas", hintStyle);
        }

        private void DrawValidateButton()
        {
            if (GUI.Button(ButtonRect(), "Validar montagem", buttonStyle)) ValidateAssembly();
        }

        private void DrawHelpButton()
        {
            // Applied in Update, not here, so the help panel never changes in the middle of a GUI pass.
            if (GUI.Button(HelpButtonRect(), "Ajuda", buttonStyle)) helpToggleRequested = true;
        }

        private void DrawSimulationButton()
        {
            if (simulation == null) return;

            // Dimmed while locked. It still answers a click, to explain what is missing.
            bool locked = !simulation.IsRunning && !simulation.CanStart;
            Color previous = GUI.color;
            if (locked) GUI.color = new Color(1f, 1f, 1f, 0.55f);
            string label = simulation.IsRunning ? "Parar simulação" : "Executar simulação";
            if (GUI.Button(RunButtonRect(), label, buttonStyle)) simulationToggleRequested = true;
            GUI.color = previous;
        }

        /// <summary>While the simulation runs: which LED is lit and for how many more seconds.</summary>
        private void DrawSimulationStatus()
        {
            if (simulation == null || !simulation.IsRunning) return;

            float left = Margin * 2f + Screen.width * 0.2f;
            float right = RunButtonRect().x - Margin;
            if (right - left < 120f) return;

            var area = new Rect(left, Margin, right - left, Screen.height * 0.035f);
            DrawStrip(area, new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(area, "Simulação: " + simulation.DescribeCurrentStep(), hintStyle);
        }

        private void DrawPanel()
        {
            ValidationResult result = context.Circuit.LastValidation;
            bool current = context.Circuit.IsValidationCurrent;
            Rect area = PanelRect();
            DrawStrip(area, new Color(0f, 0f, 0f, 0.75f));

            var inner = new Rect(area.x + Margin, area.y + Margin, area.width - Margin * 2f, area.height - Margin * 2f);
            GUI.BeginGroup(inner);
            float y = 0f;

            string header = current ? result.Summary : "A montagem mudou depois da última validação. Valide de novo.";
            y = DrawLine(header, current ? (result.IsValid ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.65f, 0.6f)) : new Color(1f, 0.85f, 0.4f),
                inner.width, y, bold: true);

            if (current)
            {
                foreach (ValidationIssue issue in result.Issues)
                {
                    Color color = issue.Severity == IssueSeverity.Error ? new Color(1f, 0.7f, 0.65f) : new Color(1f, 0.88f, 0.5f);
                    y = DrawLine("• " + issue.Message, color, inner.width, y, bold: false);
                    if (y > inner.height) break;
                }
            }
            GUI.EndGroup();
        }

        private float DrawLine(string text, Color color, float width, float y, bool bold)
        {
            panelStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            panelStyle.normal.textColor = color;
            float lineHeight = panelStyle.CalcHeight(new GUIContent(text), width);
            GUI.Label(new Rect(0f, y, width, lineHeight), text, panelStyle);
            return y + lineHeight + Screen.height * 0.004f;
        }

        private float PanelContentHeight(float width)
        {
            if (!HasPanel || panelStyle == null) return 0f;
            ValidationResult result = context.Circuit.LastValidation;
            float inner = width - Margin * 2f;
            float gap = Screen.height * 0.004f;

            panelStyle.fontStyle = FontStyle.Bold;
            float total = panelStyle.CalcHeight(new GUIContent(result.Summary), inner) + gap;
            panelStyle.fontStyle = FontStyle.Normal;
            if (!context.Circuit.IsValidationCurrent) return total;

            foreach (ValidationIssue issue in result.Issues)
                total += panelStyle.CalcHeight(new GUIContent("• " + issue.Message), inner) + gap;
            return total;
        }

        private string HintText()
        {
            if (grabber != null && grabber.Carried != null)
                return $"Segurando: {grabber.Carried.DisplayName}   |   Roda do mouse ou R: girar   |   Solte para encaixar";
            if (grabber != null && grabber.Hovered != null)
                return $"{grabber.Hovered.DisplayName}   |   Botão esquerdo: pegar";
            return "WASD: andar   |   Q/E: descer e subir   |   Botão direito + mouse: olhar   |   Botão esquerdo: pegar";
        }

        private static void DrawStrip(Rect area, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void EnsureStyles()
        {
            if (hintStyle != null && styleHeight == Screen.height) return;
            styleHeight = Screen.height;

            hintStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.022f))
            };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.92f);

            messageStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontSize = Mathf.Max(14, Mathf.RoundToInt(Screen.height * 0.028f)),
                fontStyle = FontStyle.Bold
            };
            messageStyle.normal.textColor = Color.white;

            panelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.021f))
            };

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Max(13, Mathf.RoundToInt(Screen.height * 0.024f)),
                fontStyle = FontStyle.Bold
            };
        }

        private static Color ColorOf(MessageKind kind)
        {
            switch (kind)
            {
                case MessageKind.Success: return new Color(0.1f, 0.5f, 0.2f, 0.92f);
                case MessageKind.Warning: return new Color(0.7f, 0.45f, 0.05f, 0.92f);
                case MessageKind.Error: return new Color(0.65f, 0.1f, 0.1f, 0.92f);
                default: return new Color(0.1f, 0.25f, 0.5f, 0.92f);
            }
        }
    }
}
