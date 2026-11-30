using System.Collections.Generic;
using System.Linq;

namespace IoTLab
{
    /// <summary>The stages of the assembly, in the order the help system teaches them.</summary>
    public enum AssemblyStep
    {
        Breadboard = 1,
        Leds = 2,
        Resistors = 3,
        Esp32 = 4,
        Connections = 5
    }

    public enum IssueSeverity
    {
        /// <summary>Does not stop the simulation, but the user should know.</summary>
        Warning,

        /// <summary>The circuit is wrong or incomplete. The simulation stays locked.</summary>
        Error
    }

    /// <summary>What went wrong. Stable names, so the help system and tests do not depend on the message text.</summary>
    public enum IssueCode
    {
        BreadboardNotPlaced,
        Esp32NotPlaced,
        LedMissing,
        LedReversed,
        ResistorMissing,

        GpioNotConnected,
        GpioWrongTarget,
        GpioUnreachable,

        GndNotConnected,
        GndEspNotConnected,
        GndReturnNotConnected,
        GndNotJoined,
        GndDirect,
        GndBypassesBreadboard,

        ShortCircuit,
        ReturnOnNonGnd,
        ResistorJoined,
        ResistorOnGnd,
        ResistorOnSupply,
        ResistorOnReturn,
        UnusedPin,

        DanglingCable
    }

    /// <summary>One problem found by the validator, with a message that explains it to the user.</summary>
    public sealed class ValidationIssue
    {
        public IssueCode Code { get; }
        public IssueSeverity Severity { get; }
        public AssemblyStep Step { get; }

        /// <summary>Text in Portuguese, written for the user.</summary>
        public string Message { get; }

        /// <summary>
        /// What the problem is about: a snap point id, a node id or a cable id. The help system uses it to know
        /// what to highlight.
        /// </summary>
        public string SubjectId { get; }

        public ValidationIssue(IssueCode code, IssueSeverity severity, AssemblyStep step, string message, string subjectId)
        {
            Code = code;
            Severity = severity;
            Step = step;
            Message = message;
            SubjectId = subjectId;
        }
    }

    /// <summary>The outcome of checking the assembly against the project requirements.</summary>
    public sealed class ValidationResult
    {
        private readonly List<ValidationIssue> issues;
        private readonly HashSet<AssemblyStep> doneSteps;

        public ValidationResult(List<ValidationIssue> issues, HashSet<AssemblyStep> doneSteps)
        {
            this.issues = issues;
            this.doneSteps = doneSteps;
        }

        public IReadOnlyList<ValidationIssue> Issues => issues;

        public IEnumerable<ValidationIssue> Errors => issues.Where(i => i.Severity == IssueSeverity.Error);

        public IEnumerable<ValidationIssue> Warnings => issues.Where(i => i.Severity == IssueSeverity.Warning);

        public int ErrorCount => Errors.Count();

        /// <summary>True when there is no error. Warnings do not block the simulation.</summary>
        public bool IsValid => ErrorCount == 0;

        public bool IsStepDone(AssemblyStep step) => doneSteps.Contains(step);

        public int DoneStepCount => doneSteps.Count;

        /// <summary>Fraction of the assembly steps that are complete, from 0 to 1.</summary>
        public float Progress => doneSteps.Count / 5f;

        public bool Has(IssueCode code) => issues.Any(i => i.Code == code);

        public string Summary
        {
            get
            {
                if (IsValid) return "Montagem correta! A execução do sinaleiro foi liberada.";
                int count = ErrorCount;
                return count == 1 ? "Há 1 problema na montagem." : $"Há {count} problemas na montagem.";
            }
        }
    }
}
