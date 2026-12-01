using System;
using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// The state of the step-by-step help: whether it is open, which step is showing, and for that step what is
    /// still missing and what the lab should highlight.
    /// It only guides. It never moves a component or plugs a cable, and it never blocks the user from doing the steps
    /// alone, in any order. The current step is kept when the help is closed and opened again.
    /// It reads the logical circuit and the lab lists, so it does not depend on the screen. Drawing the panel is
    /// done by <see cref="HelpPanel"/> and the 3D highlight by <see cref="HelpHighlighter"/>.
    /// </summary>
    public sealed class HelpManager : IDisposable
    {
        /// <summary>How high a beacon floats above the top of a component, in meters.</summary>
        private const float ComponentLift = 0.03f;

        /// <summary>How high a beacon floats above a snap point or a plug point, in meters.</summary>
        private const float PlaceLift = 0.05f;

        /// <summary>The bench areas are large, so their beacon floats higher to be seen from afar.</summary>
        private const float AreaLift = 0.10f;

        /// <summary>The computer screen is high and the program panel floats in front of it, so its beacon floats above both.</summary>
        private const float ComputerLift = 0.65f;

        private static readonly LedColor[] LedOrder = { LedColor.Red, LedColor.Yellow, LedColor.Green };

        // Black glows too dark to be seen, so the GND cable is shown in light gray.
        private static readonly Color GroundColor = new Color(0.85f, 0.85f, 0.9f);

        /// <summary>The seven steps, in the order of the project document.</summary>
        public static IReadOnlyList<HelpStep> Steps { get; } = new[]
        {
            new HelpStep(AssemblyStep.Breadboard, "Posicionar a protoboard",
                "Localize a protoboard e posicione-a na bancada.",
                "A posição correta de encaixe fica destacada na bancada."),
            new HelpStep(AssemblyStep.Leds, "Instalar os LEDs",
                "Posicione os três LEDs na estrutura do sinaleiro, respeitando a ordem das cores: vermelho em cima, amarelo no meio e verde embaixo. " +
                "Se o aviso disser que a polaridade está invertida, pegue o LED e gire-o meia-volta.",
                "O compartimento de cada LED que ainda falta fica destacado."),
            new HelpStep(AssemblyStep.Resistors, "Posicionar os resistores",
                "Conecte um resistor em série com cada LED, nas posições da base do sinaleiro.",
                "Os pontos de conexão dos resistores que ainda faltam ficam destacados."),
            new HelpStep(AssemblyStep.Esp32, "Posicionar o ESP32",
                "Instale a placa ESP32 na área indicada da bancada.",
                "A posição correta da placa fica destacada."),
            new HelpStep(AssemblyStep.Connections, "Realizar as conexões",
                "Conecte os GPIOs 25, 26 e 27 aos resistores dos LEDs vermelho, amarelo e verde. " +
                "Conecte o GND da placa a um furo da protoboard e, de lá, ao retorno comum do sinaleiro.",
                "Os terminais de origem e de destino de cada cabo que falta ficam destacados, na cor do cabo sugerido."),
            new HelpStep(HelpStepKind.Verify, "Verificar o circuito",
                "Revise as conexões e clique em \"Validar montagem\".",
                "Se houver erros, o painel de validação mostra o que está errado."),
            new HelpStep(HelpStepKind.Run, "Programar o ESP32 e executar o sinaleiro",
                "A placa nova não tem programa. Vá ao computador da sala, escreva o programa (ou use \"Carregar exemplo\") e envie para o ESP32. " +
                "Depois da validação e do envio, clique em \"Executar simulação\".",
                "A tela do computador fica destacada. O sinaleiro segue o programa que você enviou. No exemplo: vermelho por 5 s, verde por 5 s e amarelo por 2 s.")
        };

        private const int MaxListedErrors = 4;

        private readonly LabContext context;
        private readonly ProgressManager progress;
        private readonly TrafficLightController simulation;
        private readonly List<string> pending = new List<string>();
        private readonly List<HelpTarget> targets = new List<HelpTarget>();
        private bool hasBeenOpened;
        private bool dirty = true;

        /// <param name="simulation">The traffic light simulation, so the last step can tell whether it is running. Optional.</param>
        public HelpManager(LabContext context, ProgressManager progress, TrafficLightController simulation = null)
        {
            this.context = context;
            this.progress = progress;
            this.simulation = simulation;
            progress.Updated += Invalidate;
            context.Circuit.ValidationChanged += Invalidate;
            context.Esp.ProgramChanged += Invalidate;
            if (simulation != null) simulation.PhaseChanged += Invalidate;
        }

        /// <summary>Raised when the help opens or closes, the step changes, or the assembly changes what is pending.</summary>
        public event Action Changed;

        public bool IsOpen { get; private set; }

        public int CurrentIndex { get; private set; }

        public HelpStep Current => Steps[CurrentIndex];

        public bool HasPrevious => CurrentIndex > 0;

        public bool HasNext => CurrentIndex < Steps.Count - 1;

        // ---------- Navigation ----------

        /// <summary>
        /// Opens the help. The first time, it goes to the first step the user has not completed yet.
        /// Later it returns to the step the user was reading.
        /// </summary>
        public void Open()
        {
            if (!hasBeenOpened)
            {
                hasBeenOpened = true;
                CurrentIndex = SuggestedIndex();
            }
            if (IsOpen) return;
            IsOpen = true;
            Invalidate();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Invalidate();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Next()
        {
            if (HasNext) GoTo(CurrentIndex + 1);
        }

        public void Previous()
        {
            if (HasPrevious) GoTo(CurrentIndex - 1);
        }

        public void GoTo(int index)
        {
            index = Mathf.Clamp(index, 0, Steps.Count - 1);
            if (index == CurrentIndex) return;
            CurrentIndex = index;
            Invalidate();
        }

        /// <summary>Index of the step to show to someone opening the help for the first time.</summary>
        public int SuggestedIndex()
        {
            AssemblyStep? next = progress.NextStep;
            if (next != null) return IndexOf(next.Value);
            return context.Circuit.CanRunSimulation ? Steps.Count - 1 : Steps.Count - 2;
        }

        public static int IndexOf(AssemblyStep step) => (int)step - 1;

        // ---------- What the current step needs ----------

        /// <summary>True when the work of this step is complete.</summary>
        public bool IsStepDone(int index)
        {
            HelpStep step = Steps[index];
            switch (step.Kind)
            {
                case HelpStepKind.Assembly: return progress.IsStepDone(step.Assembly);
                case HelpStepKind.Verify: return context.Circuit.CanRunSimulation;
                default: return simulation != null && simulation.IsRunning;
            }
        }

        public bool CurrentDone => IsStepDone(CurrentIndex);

        /// <summary>What is still missing in the current step, one line each. Empty when the step is complete.</summary>
        public IReadOnlyList<string> Pending
        {
            get
            {
                Refresh();
                return pending;
            }
        }

        /// <summary>What to highlight in the 3D lab. Empty while the help is closed.</summary>
        public IReadOnlyList<HelpTarget> Targets
        {
            get
            {
                Refresh();
                return targets;
            }
        }

        /// <summary>A one-line state of the current step, or null when there is nothing to add.</summary>
        public string Status
        {
            get
            {
                HelpStep step = Current;
                if (step.Kind == HelpStepKind.Assembly) return CurrentDone ? "Etapa concluída." : null;

                CircuitManager circuit = context.Circuit;
                if (step.Kind == HelpStepKind.Verify)
                {
                    if (circuit.LastValidation == null) return "A montagem ainda não foi validada.";
                    if (!circuit.IsValidationCurrent) return "A montagem mudou depois da última validação. Valide de novo.";
                    return circuit.LastValidation.IsValid ? "Montagem validada." : circuit.LastValidation.Summary;
                }

                if (simulation != null && simulation.IsRunning) return "Simulação em execução. Observe a sequência do sinaleiro.";
                if (!circuit.CanRunSimulation) return "A simulação só é liberada depois que a montagem for validada sem problemas.";
                return context.Esp.HasProgram
                    ? "Montagem validada e ESP32 programado. A simulação pode ser executada."
                    : "Montagem validada. Falta enviar um programa ao ESP32, no computador.";
            }
        }

        // ---------- Internals ----------

        private void Invalidate()
        {
            dirty = true;
            Changed?.Invoke();
        }

        public void Dispose()
        {
            progress.Updated -= Invalidate;
            context.Circuit.ValidationChanged -= Invalidate;
            context.Esp.ProgramChanged -= Invalidate;
            if (simulation != null) simulation.PhaseChanged -= Invalidate;
        }

        private void Refresh()
        {
            if (!dirty) return;
            dirty = false;
            pending.Clear();
            targets.Clear();

            HelpStep step = Current;
            if (step.Kind == HelpStepKind.Verify)
            {
                ListValidationErrors();
                return;
            }
            if (step.Kind == HelpStepKind.Run)
            {
                CollectProgram();
                if (!IsOpen) targets.Clear();
                return;
            }
            if (step.Kind != HelpStepKind.Assembly || CurrentDone)
                return;

            switch (step.Assembly)
            {
                case AssemblyStep.Breadboard:
                    CollectArea(CircuitNames.BreadboardArea, ComponentType.Breadboard,
                        "A protoboard ainda não está na área indicada.", "área da protoboard");
                    break;
                case AssemblyStep.Leds:
                    CollectLeds();
                    break;
                case AssemblyStep.Resistors:
                    CollectResistors();
                    break;
                case AssemblyStep.Esp32:
                    CollectArea(CircuitNames.Esp32Area, ComponentType.Esp32,
                        "A placa ESP32 ainda não está na área indicada.", "área do ESP32");
                    break;
                default:
                    CollectConnections();
                    break;
            }

            // The help is only a guide while it is open. Closed, it highlights nothing.
            if (!IsOpen) targets.Clear();
        }

        /// <summary>Last step: while the board has no program, points at the computer where it is written.</summary>
        private void CollectProgram()
        {
            if (context.Esp.HasProgram || (simulation != null && simulation.IsRunning)) return;
            pending.Add("O ESP32 ainda não tem programa. Escreva o programa no computador e envie para a placa.");
            if (context.ComputerScreen != null)
                targets.Add(new HelpTarget(context.ComputerScreen, ComputerLift, SnapPoint.HelpColor, "computador"));
        }

        private void ListValidationErrors()
        {
            CircuitManager circuit = context.Circuit;
            if (!circuit.IsValidationCurrent || circuit.LastValidation.IsValid) return;

            int listed = 0;
            foreach (ValidationIssue issue in circuit.LastValidation.Errors)
            {
                if (listed++ == MaxListedErrors)
                {
                    pending.Add("E mais: veja a lista completa no painel de validação.");
                    break;
                }
                pending.Add(issue.Message);
            }
        }

        private void CollectArea(string snapId, ComponentType type, string message, string label)
        {
            if (context.Circuit.GetPlacement(snapId) != null) return;
            pending.Add(message);
            AddFreeComponents(type, null);
            AddSnap(snapId, label, AreaLift);
        }

        private void CollectLeds()
        {
            foreach (LedColor color in LedOrder)
            {
                string slot = CircuitNames.LedSlot(color);
                PlacementData placement = context.Circuit.GetPlacement(slot);
                string name = "LED " + color.ToPortuguese();

                if (placement == null)
                {
                    pending.Add($"O {name} ainda não está no sinaleiro.");
                    AddFreeComponents(ComponentType.Led, color);
                    AddSnap(slot, "compartimento do " + name, PlaceLift);
                }
                else if (placement.Reversed)
                {
                    pending.Add($"O {name} está com a polaridade invertida. Pegue-o e gire-o meia-volta.");
                    AddSnap(slot, "compartimento do " + name, PlaceLift);
                }
            }
        }

        private void CollectResistors()
        {
            bool anyMissing = false;
            foreach (LedColor color in LedOrder)
            {
                string slot = CircuitNames.ResistorSlot(color);
                if (context.Circuit.GetPlacement(slot) != null) continue;

                anyMissing = true;
                pending.Add($"Falta o resistor do LED {color.ToPortuguese()}.");
                AddSnap(slot, "posição do resistor do LED " + color.ToPortuguese(), PlaceLift);
            }
            if (anyMissing) AddFreeComponents(ComponentType.Resistor, null);
        }

        private void CollectConnections()
        {
            CircuitManager circuit = context.Circuit;
            var cableColors = new Dictionary<LedColor, JumperColor>
            {
                { LedColor.Red, JumperColor.Red },
                { LedColor.Yellow, JumperColor.Yellow },
                { LedColor.Green, JumperColor.Green }
            };

            foreach (LedColor color in LedOrder)
            {
                string gpio = CircuitNames.GpioFor(color);
                if (circuit.AreNodesConnected(CircuitNames.Esp32Node(gpio), CircuitNames.JackNode(color))) continue;

                JumperColor cable = cableColors[color];
                string led = color.ToPortuguese();
                pending.Add($"{CircuitNames.PinLabel(gpio)} até o resistor do LED {led} (cabo {cable.ToPortuguese()}).");
                AddPoint(CircuitNames.Esp32Point(gpio), cable.ToColor(), "pino " + CircuitNames.PinLabel(gpio));
                AddPoint(CircuitNames.JackPoint(color), cable.ToColor(), "terminal do resistor do LED " + led);
            }

            if (!circuit.AreNodesConnected(CircuitNames.Esp32GroundNode, CircuitNames.ReturnNode))
            {
                pending.Add("GND da placa até a protoboard, e dela até o retorno comum do sinaleiro (cabos pretos).");
                AddPoint(CircuitNames.Esp32Point(ESP32Model.PinGnd), GroundColor, "pino GND");
                AddPoint(CircuitNames.ReturnNode, GroundColor, "retorno comum do sinaleiro");
            }
        }

        // ---------- Target helpers ----------

        /// <summary>Points at the components of a type that are lying loose on the bench.</summary>
        private void AddFreeComponents(ComponentType type, LedColor? color)
        {
            foreach (ComponentBase component in context.Components)
            {
                if (component.Type != type || component.InstalledIn != null) continue;
                if (color != null && !(component.TryGetLedColor(out LedColor ledColor) && ledColor == color.Value)) continue;

                float top = component.GetBounds().max.y - component.transform.position.y;
                targets.Add(new HelpTarget(component.transform, top + ComponentLift, SnapPoint.HelpColor, component.DisplayName));
            }
        }

        private void AddSnap(string snapId, string label, float lift)
        {
            SnapPoint snap = context.SnapPoints.Find(s => s.Id == snapId);
            if (snap != null) targets.Add(new HelpTarget(snap.transform, lift, SnapPoint.HelpColor, label, snap));
        }

        private void AddPoint(string pointKey, Color color, string label)
        {
            ConnectionPoint point = context.ConnectionPoints.Find(p => p.PointKey == pointKey);
            if (point != null) targets.Add(new HelpTarget(point.transform, PlaceLift, color, label));
        }
    }
}
