using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace IoTLab
{
    /// <summary>
    /// The controls of the lab for someone wearing the headset: validate the assembly, run the simulation, read the messages and the
    /// validation problems, and follow the step-by-step help. It is the world-panel version of what <see cref="InterfaceManager"/>
    /// draws on a flat screen, and it asks that same object to do the work, so both always agree.
    /// The panel stays where it was put in the room. The Y button on the left controller brings it back in front of the user.
    /// It also serves the simulated VR of the Editor (no headset), where the same thing is done with the Y key.
    /// </summary>
    public sealed class VrHud : MonoBehaviour
    {
        private const float PanelWidth = 1000f;
        private const float PanelHeight = 720f;
        private const float LeftX = 20f, LeftWidth = 470f;
        private const float RightX = 510f, RightWidth = 470f;

        private static readonly Color PanelColor = new Color(0.08f, 0.1f, 0.14f, 0.96f);
        private static readonly Color Muted = new Color(1f, 1f, 1f, 0.75f);
        private static readonly Color ActionColor = new Color(0.12f, 0.5f, 0.3f);

        private InterfaceManager ui;
        private Transform head;
        private Func<bool> recenterRequested;
        private Func<bool> toggleRequested;
        private bool simulated;
        private VrNavigation navigation;
        private PanelButton movementButton, postureButton;
        private WorldPanel panel;

        private Image progressFill;
        private Text progressText;
        private PanelButton validateButton, helpButton, runButton, previousButton, nextButton, closeButton;
        private Text simulationText, validationText, helpHeader, helpBody, hintsText;
        private Image messageBox;
        private Text messageText;

        public WorldPanel Panel => panel;

        /// <param name="interfaceManager">The object that does the work the buttons ask for.</param>
        /// <param name="headTransform">The head (the camera). The panel is placed relative to where it looks.</param>
        /// <param name="recenterPressed">Asks to bring the panel back in front of the user. Called every frame.</param>
        /// <param name="simulatedVr">True in the Editor without a headset. Only the text of the controls changes.</param>
        /// <param name="nav">Moving around: the jumps to the bench and the computer, the way of moving and the posture. Optional.</param>
        /// <param name="togglePressed">Shows or hides the panel when it returns true. Called every frame. Optional.</param>
        public static VrHud Create(InterfaceManager interfaceManager, Transform headTransform, Func<bool> recenterPressed, bool simulatedVr = false, VrNavigation nav = null, Func<bool> togglePressed = null)
        {
            var go = new GameObject("VrHud");
            var hud = go.AddComponent<VrHud>();
            hud.toggleRequested = togglePressed;
            hud.Build(interfaceManager, headTransform, recenterPressed, simulatedVr, nav);
            return hud;
        }

        /// <summary>Gives the panel its navigation after it was created. The panel needs the rig, and the rig needs the panel to jump to.</summary>
        public void SetNavigation(VrNavigation nav)
        {
            navigation = nav;
            BuildNavigationButtons();
        }

        private void Build(InterfaceManager interfaceManager, Transform headTransform, Func<bool> recenterPressed, bool simulatedVr, VrNavigation nav)
        {
            ui = interfaceManager;
            head = headTransform;
            recenterRequested = recenterPressed;
            simulated = simulatedVr;
            navigation = nav;

            panel = WorldPanel.Create("Panel", transform, PanelWidth, PanelHeight, PanelColor);
            panel.AddLabel(20f, 10f, 340f, 46f, "Painel de montagem", 30, Color.white);

            // Progress bar.
            panel.AddBox(LeftX, 64f, LeftWidth, 34f, new Color(0f, 0f, 0f, 0.55f));
            progressFill = panel.AddBox(LeftX, 64f, 0f, 34f, new Color(0.15f, 0.6f, 0.25f, 0.9f));
            progressText = panel.AddLabel(LeftX, 64f, LeftWidth, 34f, "", 21, Color.white, TextAnchor.MiddleCenter);

            validateButton = panel.AddButton(LeftX, 110f, LeftWidth, 64f, "Validar montagem", () => ui.ValidateAssembly(), 28);
            helpButton = panel.AddButton(LeftX, 182f, 225f, 64f, "Ajuda", () => ui.ToggleHelp(), 28);
            runButton = panel.AddButton(LeftX + 235f, 182f, 235f, 64f, "Executar simulação", () => ui.ToggleSimulation(), 24, ActionColor);

            simulationText = panel.AddLabel(LeftX, 256f, LeftWidth, 40f, "", 22, new Color(0.7f, 1f, 0.75f));

            messageBox = panel.AddBox(LeftX, 304f, LeftWidth, 96f, Color.clear);
            messageText = panel.AddLabel(LeftX + 8f, 304f, LeftWidth - 16f, 96f, "", 23, Color.white, TextAnchor.MiddleLeft);

            validationText = panel.AddLabel(LeftX, 412f, LeftWidth, 290f, "", 22, Color.white);

            // Right column: the help while it is open, the controls of the controllers otherwise.
            helpHeader = panel.AddLabel(RightX, 64f, RightWidth - 130f, 44f, "", 24, new Color(1f, 0.82f, 0.25f), TextAnchor.MiddleLeft);
            closeButton = panel.AddButton(RightX + RightWidth - 120f, 62f, 120f, 46f, "Fechar", () => ui.Help?.Close(), 22);
            helpBody = panel.AddLabel(RightX, 116f, RightWidth, 508f, "", 22, Color.white);
            previousButton = panel.AddButton(RightX, 638f, 225f, 64f, "< Anterior", () => ui.Help?.Previous(), 26);
            nextButton = panel.AddButton(RightX + 245f, 638f, 225f, 64f, "Próxima >", () => ui.Help?.Next(), 26);
            hintsText = panel.AddLabel(RightX, 64f, RightWidth, 640f, simulated ? SimulatedControlsText() : ControlsText(), 24, Muted);

            BuildNavigationButtons();
            Place(true);
        }

        // The four buttons on the title bar: two jumps, the way of moving and the posture.
        private const float NavX = 372f, NavY = 8f, NavWidth = 150f, NavHeight = 46f, NavGap = 6f;
        private bool navigationBuilt;

        private void BuildNavigationButtons()
        {
            if (navigation == null || navigationBuilt) return;
            navigationBuilt = true;
            float x = NavX;
            if (navigation.GoToBench != null)
            {
                panel.AddButton(x, NavY, NavWidth, NavHeight, "Bancada", () => navigation.GoToBench(), 22, ActionColor);
                x += NavWidth + NavGap;
            }
            if (navigation.GoToComputer != null)
            {
                panel.AddButton(x, NavY, NavWidth, NavHeight, "Computador", () => navigation.GoToComputer(), 22, ActionColor);
                x += NavWidth + NavGap;
            }
            if (navigation.ToggleMovement != null)
            {
                movementButton = panel.AddButton(x, NavY, NavWidth, NavHeight, navigation.MovementLabel?.Invoke() ?? "Mover", () => navigation.ToggleMovement(), 22);
                x += NavWidth + NavGap;
            }
            if (navigation.TogglePosture != null)
                postureButton = panel.AddButton(x, NavY, NavWidth, NavHeight, navigation.PostureLabel?.Invoke() ?? "Postura", () => navigation.TogglePosture(), 22);
        }

        private static string ControlsText()
        {
            return "<b>Controles</b>\n\n" +
                   "• Gatilho direito: pegar, soltar e apertar botões\n" +
                   "• A / B: girar a peça que está na mão\n" +
                   "• Analógico esquerdo para a frente: mirar. Solte para teleportar\n" +
                   "• Analógico direito: virar a visão em passos\n" +
                   "• Botão Y: trazer este painel para perto\n" +
                   "• Botão X: esconder ou mostrar este painel\n" +
                   "• Botão lateral (aperto) apontando para o painel: segurar e mover. Analógico direito para a frente ou para trás: afastar ou aproximar\n\n" +
                   "<b>Botões do topo</b>\n\n" +
                   "• Bancada e Computador: vão direto para lá\n" +
                   "• Teleporte / Contínuo: troca o jeito de andar\n" +
                   "• Em pé / Sentado: ajusta a altura\n\n" +
                   "<b>Programar o ESP32</b>\n\n" +
                   "Depois de montar e validar, vá até o computador da sala e escreva o programa da placa.";
        }

        private static string SimulatedControlsText()
        {
            return "<b>VR simulado (sem headset)</b>\n\n" +
                   "• Mouse: apontar com o controle direito\n" +
                   "• Botão esquerdo: pegar, soltar e apertar botões\n" +
                   "• R: girar a peça (Shift para o outro lado)\n" +
                   "• W A S D e Q E: andar. Botão direito + mouse: olhar\n" +
                   "• Y: trazer este painel para perto\n" +
                   "• H: esconder ou mostrar este painel\n" +
                   "• Botão do meio do mouse sobre o painel: segurar e mover\n" +
                   "• Bancada e Computador (no topo): vão direto para lá\n" +
                   "• F2: voltar para a tela comum\n\n" +
                   "<b>Programar o ESP32</b>\n\n" +
                   "Depois de montar e validar, vá até o computador da sala e escreva o programa da placa.";
        }

        /// <summary>
        /// Puts the panel in front of the user. At the start it goes to the left of the bench, so it does not hide the work area;
        /// after that it comes straight in front, a little below eye level.
        /// </summary>
        public void Place(bool atStart)
        {
            PlaceAside(atStart ? SideYaw : 0f);
        }

        /// <summary>Where the panel stands at the bench: to the left of the work area, so it does not hide it.</summary>
        public const float SideYaw = -40f;

        /// <summary>
        /// Where the panel stands at the computer: farther to the left. The screen of the computer fills about 24 degrees to each side of the view,
        /// and the panel about 22, so at -40 degrees the two overlapped and the panel hid the left part of the screen.
        /// </summary>
        public const float SideYawAtComputer = -75f;

        /// <summary>
        /// Puts the panel at the given angle from where the user looks (0 is straight ahead, negative is to the left), a little below eye level,
        /// turned toward the user.
        /// </summary>
        public void PlaceAside(float yawOffsetDegrees)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();

            forward = Quaternion.Euler(0f, yawOffsetDegrees, 0f) * forward;
            Vector3 position = head.position + forward * 1.05f;
            position.y = Mathf.Max(head.position.y - 0.1f, 1.0f);
            transform.position = position;
            // The panel is readable from the side its forward points away from, so it looks the way the user looks.
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        private void Update()
        {
            if (toggleRequested != null && toggleRequested()) SetVisible(!IsVisible);
            if (recenterRequested != null && recenterRequested())
            {
                SetVisible(true); // asking for it to come closer also brings it back when it was hidden
                Place(false);
            }
        }

        /// <summary>True while the panel is shown. A hidden panel cannot be pointed at, so it never blocks the view or a click.</summary>
        public bool IsVisible => panel != null && panel.gameObject.activeSelf;

        public void SetVisible(bool visible)
        {
            if (panel != null) panel.gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (ui == null || ui.Progress == null) return;
            UpdateProgress();
            UpdateButtons();
            UpdateMessage();
            UpdateValidation();
            UpdateHelp();
            UpdateNavigation();
        }

        private void UpdateNavigation()
        {
            if (navigation == null) return;
            if (movementButton != null && navigation.MovementLabel != null) movementButton.Text = navigation.MovementLabel();
            if (postureButton != null && navigation.PostureLabel != null) postureButton.Text = navigation.PostureLabel();
        }

        private void UpdateProgress()
        {
            float progress = ui.Progress.Progress;
            float width = LeftWidth * Mathf.Clamp01(progress);
            RectTransform rect = progressFill.rectTransform;
            rect.sizeDelta = new Vector2(width, 34f);
            rect.anchoredPosition = new Vector2(LeftX + width * 0.5f - PanelWidth * 0.5f, PanelHeight * 0.5f - 64f - 17f);
            SetText(progressText, $"Montagem: {ui.Progress.DoneSteps} de {ProgressManager.TotalSteps} etapas");
        }

        private void UpdateButtons()
        {
            TrafficLightController simulation = ui.Simulation;
            if (simulation == null) return;
            runButton.Text = simulation.IsRunning ? "Parar simulação" : "Executar simulação";
            runButton.Dimmed = !simulation.IsRunning && !simulation.CanStart;
            SetText(simulationText, simulation.IsRunning ? "Simulação: " + simulation.DescribeCurrentStep() : string.Empty);
        }

        private void UpdateMessage()
        {
            string message = ui.CurrentMessage;
            messageBox.gameObject.SetActive(message != null);
            if (message == null)
            {
                SetText(messageText, string.Empty);
                return;
            }
            messageBox.color = ColorOf(ui.CurrentMessageKind);
            SetText(messageText, message);
        }

        private void UpdateValidation()
        {
            LabContext context = ui.Context;
            ValidationResult result = context?.Circuit.LastValidation;
            if (result == null)
            {
                SetText(validationText, string.Empty);
                return;
            }

            var text = new StringBuilder();
            if (!context.Circuit.IsValidationCurrent)
            {
                text.Append("A montagem mudou depois da última validação. Valide de novo.");
            }
            else
            {
                text.AppendLine($"<b>{result.Summary}</b>");
                foreach (ValidationIssue issue in result.Issues)
                    text.AppendLine("• " + issue.Message);
            }
            SetText(validationText, text.ToString());
        }

        private void UpdateHelp()
        {
            HelpManager help = ui.Help;
            bool open = help != null && help.IsOpen;
            hintsText.gameObject.SetActive(!open);
            helpHeader.gameObject.SetActive(open);
            helpBody.gameObject.SetActive(open);
            closeButton.IsShown = previousButton.IsShown = nextButton.IsShown = open;
            if (!open) return;

            previousButton.Interactable = help.HasPrevious;
            nextButton.Interactable = help.HasNext;
            SetText(helpHeader, $"Ajuda  |  Etapa {help.CurrentIndex + 1} de {HelpManager.Steps.Count}");

            HelpStep step = help.Current;
            var text = new StringBuilder();
            text.AppendLine($"<b>{step.Title}</b>");
            if (help.Status != null) text.AppendLine($"<i>{help.Status}</i>");
            text.AppendLine();
            text.AppendLine(step.Instruction);
            text.AppendLine();
            text.AppendLine($"<color=#9ad0ff>{step.Feedback}</color>");
            if (help.Pending.Count > 0)
            {
                text.AppendLine();
                text.AppendLine(step.Kind == HelpStepKind.Verify ? "<b>Problemas encontrados:</b>" : "<b>Falta fazer:</b>");
                foreach (string line in help.Pending) text.AppendLine("• " + line);
            }
            SetText(helpBody, text.ToString());
        }

        private static void SetText(Text label, string value)
        {
            // Assigning the same text again would rebuild the text mesh every frame.
            if (label.text != value) label.text = value;
        }

        private static Color ColorOf(MessageKind kind)
        {
            switch (kind)
            {
                case MessageKind.Success: return new Color(0.1f, 0.5f, 0.2f, 0.95f);
                case MessageKind.Warning: return new Color(0.7f, 0.45f, 0.05f, 0.95f);
                case MessageKind.Error: return new Color(0.65f, 0.1f, 0.1f, 0.95f);
                default: return new Color(0.1f, 0.25f, 0.5f, 0.95f);
            }
        }
    }
}
