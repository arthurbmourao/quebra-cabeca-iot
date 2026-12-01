using System;
using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>Why the simulation stopped.</summary>
    public enum StopReason
    {
        /// <summary>The user pressed stop.</summary>
        User,

        /// <summary>The user changed the assembly, so the last validation no longer applies.</summary>
        AssemblyChanged,

        /// <summary>A new program was sent to the ESP32 (or the board was erased), so the old one stopped.</summary>
        ProgramChanged
    }

    /// <summary>
    /// Plays on the LEDs the program that is stored in the ESP32 (see <see cref="EspDevice"/>), until the user stops it.
    /// With the example program that is red for 5 seconds, green for 5 seconds, yellow for 2 seconds, and again.
    /// It is a logical simulation. It does not calculate electricity: it is allowed to start only when the circuit was
    /// validated (<see cref="CircuitManager.CanRunSimulation"/>) and the board has a program, and it stops by itself as soon
    /// as the user changes the assembly or sends another program, so a broken circuit never shows a working traffic light.
    /// The time comes from <see cref="Tick"/>, which the Update of this component calls. Tests call it directly.
    /// </summary>
    public sealed class TrafficLightController : MonoBehaviour
    {
        /// <summary>One state of the sequence: which LED is lit and for how long.</summary>
        public readonly struct Phase
        {
            public readonly LedColor Led;
            public readonly float Seconds;

            public Phase(LedColor led, float seconds)
            {
                Led = led;
                Seconds = seconds;
            }
        }

        /// <summary>
        /// The sequence of the project document. The example program of <see cref="EspSketch.TrafficLightExample"/> is written
        /// from it, so the "Carregar exemplo" button of the computer gives exactly this behavior.
        /// </summary>
        public static IReadOnlyList<Phase> Sequence { get; } = new[]
        {
            new Phase(LedColor.Red, 5f),
            new Phase(LedColor.Green, 5f),
            new Phase(LedColor.Yellow, 2f)
        };

        private CircuitManager circuit;
        private EspDevice esp;
        private readonly List<LedController> leds = new List<LedController>();

        // The program being played. It is a copy taken when the simulation starts.
        private IReadOnlyList<SimStep> steps = new SimStep[0];
        private int loopStart;
        private int phaseIndex;
        private float elapsed;

        public bool IsRunning { get; private set; }

        /// <summary>Index of the state that is showing, in the steps of the program. Only meaningful while running.</summary>
        public int PhaseIndex => phaseIndex;

        /// <summary>Seconds since the current state began.</summary>
        public float PhaseElapsed => elapsed;

        /// <summary>Seconds left in the current state. Zero when the simulation is not running.</summary>
        public float PhaseRemaining => IsRunning ? steps[phaseIndex].Seconds - elapsed : 0f;

        /// <summary>The state that is showing, or null when the simulation is not running.</summary>
        public SimStep? CurrentStep => IsRunning ? steps[phaseIndex] : (SimStep?)null;

        /// <summary>
        /// The first LED that is lit (red, yellow, green), or null when the simulation is not running or all LEDs are off
        /// at this moment. A program can light more than one LED: see <see cref="CurrentStep"/>.
        /// </summary>
        public LedColor? CurrentLed => IsRunning ? steps[phaseIndex].FirstLit : null;

        /// <summary>Raised when the simulation starts.</summary>
        public event Action Started;

        /// <summary>Raised when it stops, with the reason.</summary>
        public event Action<StopReason> Stopped;

        /// <summary>Raised when the lit LED changes, including at the start.</summary>
        public event Action PhaseChanged;

        public void Initialize(CircuitManager circuitManager, IEnumerable<LedController> ledControllers, EspDevice espDevice)
        {
            circuit = circuitManager;
            esp = espDevice;
            leds.AddRange(ledControllers);
            circuit.ValidationChanged += OnValidationChanged;
            esp.ProgramChanged += OnProgramChanged;
        }

        private void OnDestroy()
        {
            if (circuit != null) circuit.ValidationChanged -= OnValidationChanged;
            if (esp != null) esp.ProgramChanged -= OnProgramChanged;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>The message that says why the simulation cannot start now, or null when it can.</summary>
        public string WhyLocked()
        {
            if (!circuit.CanRunSimulation)
            {
                if (circuit.LastValidation == null) return "Valide a montagem antes de executar a simulação.";
                if (!circuit.IsValidationCurrent) return "A montagem mudou depois da última validação. Valide de novo para executar a simulação.";
                return "A montagem ainda tem problemas. Corrija e valide de novo para executar a simulação.";
            }
            if (!esp.HasProgram)
                return "O ESP32 ainda não tem programa. Vá ao computador, escreva o programa e envie para a placa.";
            return null;
        }

        /// <summary>True when the simulation may start now.</summary>
        public bool CanStart => WhyLocked() == null;

        /// <summary>
        /// Starts the program stored in the ESP32 from its first state. Fails, and says why, when the circuit is not validated
        /// or the board has no program.
        /// </summary>
        public bool TryStart(out string reason)
        {
            reason = WhyLocked();
            if (reason != null) return false;
            if (IsRunning) return true;

            steps = esp.Program.Steps;
            loopStart = esp.Program.LoopStart;
            IsRunning = true;
            phaseIndex = 0;
            elapsed = 0f;
            ShowPhase();
            Started?.Invoke();
            PhaseChanged?.Invoke();
            return true;
        }

        public void Stop()
        {
            StopWith(StopReason.User);
        }

        /// <summary>Moves the simulation forward. Long steps cross several states correctly.</summary>
        public void Tick(float deltaTime)
        {
            if (!IsRunning || deltaTime <= 0f) return;

            elapsed += deltaTime;
            bool changed = false;
            while (elapsed >= steps[phaseIndex].Seconds)
            {
                elapsed -= steps[phaseIndex].Seconds;
                phaseIndex++;
                if (phaseIndex >= steps.Count) phaseIndex = loopStart; // the first lines (setup) are not played again
                changed = true;
            }

            if (!changed) return;
            ShowPhase();
            PhaseChanged?.Invoke();
        }

        private void OnValidationChanged()
        {
            // Any change to the assembly outdates the validation and locks the simulation.
            if (IsRunning && !circuit.CanRunSimulation) StopWith(StopReason.AssemblyChanged);
        }

        private void OnProgramChanged()
        {
            // The board runs one program at a time: a new upload (or an erase) replaces the one that was playing.
            if (IsRunning) StopWith(StopReason.ProgramChanged);
        }

        private void StopWith(StopReason reason)
        {
            if (!IsRunning) return;
            IsRunning = false;
            elapsed = 0f;
            phaseIndex = 0;
            foreach (LedController led in leds) led.SetOn(false);
            Stopped?.Invoke(reason);
            PhaseChanged?.Invoke();
        }

        /// <summary>
        /// A line for the screen: "LED vermelho aceso (5 s)", "LEDs vermelho e amarelo acesos (3 s)" or
        /// "Todos os LEDs apagados (2 s)". The number is the seconds left in this state. Null when not running.
        /// </summary>
        public string DescribeCurrentStep()
        {
            if (!IsRunning) return null;
            SimStep step = steps[phaseIndex];
            var lit = new List<string>();
            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
                if (step.IsLit(color)) lit.Add(color.ToPortuguese());

            string what;
            if (lit.Count == 0) what = "Todos os LEDs apagados";
            else if (lit.Count == 1) what = $"LED {lit[0]} aceso";
            else what = $"LEDs {string.Join(" e ", lit)} acesos";
            return $"{what} ({Mathf.CeilToInt(PhaseRemaining)} s)";
        }

        /// <summary>Lights the LEDs of the current state and turns off the others.</summary>
        private void ShowPhase()
        {
            SimStep step = steps[phaseIndex];
            foreach (LedController led in leds) led.SetOn(step.IsLit(led.LedColor));
        }
    }
}
