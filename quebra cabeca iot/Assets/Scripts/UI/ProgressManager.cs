using System;

namespace IoTLab
{
    /// <summary>
    /// Tells how far the assembly has gone, live, without the user pressing "validate".
    /// It re-checks the circuit every time it changes (the check is a few small graph searches, so it is cheap)
    /// and counts the steps that have no error. The user never sees the error list from here, only the progress.
    /// </summary>
    public sealed class ProgressManager : IDisposable
    {
        public const int TotalSteps = 5;

        private readonly CircuitManager circuit;
        private ValidationResult current;

        public ProgressManager(CircuitManager circuit)
        {
            this.circuit = circuit;
            circuit.Changed += Recalculate;
            Recalculate();
        }

        /// <summary>Raised after the progress was recalculated.</summary>
        public event Action Updated;

        public int DoneSteps => current.DoneStepCount;

        /// <summary>From 0 to 1.</summary>
        public float Progress => current.Progress;

        public bool IsStepDone(AssemblyStep step) => current.IsStepDone(step);

        /// <summary>The first step that is not done yet, or null when all are.</summary>
        public AssemblyStep? NextStep
        {
            get
            {
                foreach (AssemblyStep step in (AssemblyStep[])Enum.GetValues(typeof(AssemblyStep)))
                {
                    if (!current.IsStepDone(step)) return step;
                }
                return null;
            }
        }

        public static string Title(AssemblyStep step)
        {
            switch (step)
            {
                case AssemblyStep.Breadboard: return "Posicionar a protoboard";
                case AssemblyStep.Leds: return "Instalar os LEDs";
                case AssemblyStep.Resistors: return "Posicionar os resistores";
                case AssemblyStep.Esp32: return "Posicionar o ESP32";
                default: return "Realizar as conexões";
            }
        }

        public void Dispose()
        {
            circuit.Changed -= Recalculate;
        }

        private void Recalculate()
        {
            current = CircuitValidator.Validate(circuit);
            Updated?.Invoke();
        }
    }
}
