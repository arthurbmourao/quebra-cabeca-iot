using UnityEngine;

namespace IoTLab
{
    public enum HelpStepKind
    {
        /// <summary>One of the five assembly stages tracked by <see cref="AssemblyStep"/>.</summary>
        Assembly,

        /// <summary>Review the circuit and press "Validar montagem".</summary>
        Verify,

        /// <summary>Run the traffic light simulation.</summary>
        Run
    }

    /// <summary>
    /// One page of the step-by-step help: what to do, and what the lab shows to guide the user.
    /// It is plain data. <see cref="HelpManager"/> decides what is pending and what to highlight.
    /// </summary>
    public sealed class HelpStep
    {
        public HelpStepKind Kind { get; }

        /// <summary>The assembly stage this step teaches. Only meaningful when <see cref="Kind"/> is Assembly.</summary>
        public AssemblyStep Assembly { get; }

        public string Title { get; }

        /// <summary>What the user should do.</summary>
        public string Instruction { get; }

        /// <summary>What the lab highlights to help.</summary>
        public string Feedback { get; }

        public HelpStep(AssemblyStep assembly, string title, string instruction, string feedback)
            : this(HelpStepKind.Assembly, assembly, title, instruction, feedback)
        {
        }

        public HelpStep(HelpStepKind kind, string title, string instruction, string feedback)
            : this(kind, default, title, instruction, feedback)
        {
        }

        private HelpStep(HelpStepKind kind, AssemblyStep assembly, string title, string instruction, string feedback)
        {
            Kind = kind;
            Assembly = assembly;
            Title = title;
            Instruction = instruction;
            Feedback = feedback;
        }
    }

    /// <summary>Something in the 3D lab that the help system points at.</summary>
    public readonly struct HelpTarget
    {
        /// <summary>The object the beacon follows.</summary>
        public readonly Transform Anchor;

        /// <summary>How far above the anchor (meters, world up) the beacon floats.</summary>
        public readonly float Lift;

        public readonly Color Color;

        /// <summary>When set, the place itself is also outlined (see <see cref="SnapPoint.SetHelpHighlight"/>).</summary>
        public readonly SnapPoint Snap;

        /// <summary>What it is, in Portuguese. Used by tests and debugging.</summary>
        public readonly string Label;

        public HelpTarget(Transform anchor, float lift, Color color, string label, SnapPoint snap = null)
        {
            Anchor = anchor;
            Lift = lift;
            Color = color;
            Label = label;
            Snap = snap;
        }
    }
}
