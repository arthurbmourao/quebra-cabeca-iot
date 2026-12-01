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
        AssemblyChanged
    }

    /// <summary>
    /// Runs the traffic light: red for 5 seconds, green for 5 seconds, yellow for 2 seconds, and again, until the user
    /// stops it. It is a logical simulation. It does not calculate electricity: it is allowed to start only when the
    /// circuit was validated (<see cref="CircuitManager.CanRunSimulation"/>), and it stops by itself as soon as the user
    /// changes the assembly, so a broken circuit never shows a working traffic light.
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

        /// <summary>The sequence of the project document. After the last state it starts over.</summary>
        public static IReadOnlyList<Phase> Sequence { get; } = new[]
        {
            new Phase(LedColor.Red, 5f),
            new Phase(LedColor.Green, 5f),
            new Phase(LedColor.Yellow, 2f)
        };

        private CircuitManager circuit;
        private readonly List<LedController> leds = new List<LedController>();
        private int phaseIndex;
        private float elapsed;

        public bool IsRunning { get; private set; }

        /// <summary>Index in <see cref="Sequence"/> of the state that is showing. Only meaningful while running.</summary>
        public int PhaseIndex => phaseIndex;

        /// <summary>Seconds since the current state began.</summary>
        public float PhaseElapsed => elapsed;

        /// <summary>Seconds left in the current state.</summary>
        public float PhaseRemaining => Sequence[phaseIndex].Seconds - elapsed;

        /// <summary>The LED that is lit, or null when the simulation is not running.</summary>
        public LedColor? CurrentLed => IsRunning ? Sequence[phaseIndex].Led : (LedColor?)null;

        /// <summary>Raised when the simulation starts.</summary>
        public event Action Started;

        /// <summary>Raised when it stops, with the reason.</summary>
        public event Action<StopReason> Stopped;

        /// <summary>Raised when the lit LED changes, including at the start.</summary>
        public event Action PhaseChanged;

        public void Initialize(CircuitManager circuitManager, IEnumerable<LedController> ledControllers)
        {
            circuit = circuitManager;
            leds.AddRange(ledControllers);
            circuit.ValidationChanged += OnValidationChanged;
        }

        private void OnDestroy()
        {
            if (circuit != null) circuit.ValidationChanged -= OnValidationChanged;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>The message that says why the simulation cannot start now, or null when it can.</summary>
        public string WhyLocked()
        {
            if (circuit.CanRunSimulation) return null;
            if (circuit.LastValidation == null) return "Valide a montagem antes de executar a simulação.";
            if (!circuit.IsValidationCurrent) return "A montagem mudou depois da última validação. Valide de novo para executar a simulação.";
            return "A montagem ainda tem problemas. Corrija e valide de novo para executar a simulação.";
        }

        /// <summary>Starts the sequence from the first state. Fails, and says why, when the circuit is not validated.</summary>
        public bool TryStart(out string reason)
        {
            reason = WhyLocked();
            if (reason != null) return false;
            if (IsRunning) return true;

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
            while (elapsed >= Sequence[phaseIndex].Seconds)
            {
                elapsed -= Sequence[phaseIndex].Seconds;
                phaseIndex = (phaseIndex + 1) % Sequence.Count;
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

        /// <summary>Lights the LED of the current state and turns off the others.</summary>
        private void ShowPhase()
        {
            LedColor lit = Sequence[phaseIndex].Led;
            foreach (LedController led in leds) led.SetOn(led.LedColor == lit);
        }
    }
}
