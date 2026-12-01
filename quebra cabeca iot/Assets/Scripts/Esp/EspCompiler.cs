using System.Collections.Generic;
using System.Linq;

namespace IoTLab
{
    /// <summary>One thing the checker found in the program.</summary>
    public sealed class EspIssue
    {
        public IssueSeverity Severity { get; }

        /// <summary>The part of the program the problem is in, or null when it concerns the whole program.</summary>
        public EspSection? Section { get; }

        /// <summary>Line number inside the section, starting at 1, or 0 when it concerns the whole section.</summary>
        public int Line { get; }

        public string Message { get; }

        public EspIssue(IssueSeverity severity, EspSection? section, int line, string message)
        {
            Severity = severity;
            Section = section;
            Line = line;
            Message = message;
        }

        /// <summary>The message with its place, for example "loop(), linha 2: ...".</summary>
        public string Text
        {
            get
            {
                if (Section == null) return Message;
                string name = Section == EspSection.Setup ? "setup()" : "loop()";
                return Line > 0 ? $"{name}, linha {Line}: {Message}" : $"{name}: {Message}";
            }
        }
    }

    /// <summary>
    /// What the board does for a while: which LEDs are lit, and for how long. A program is a list of these, played in
    /// order, with the last part repeating forever (see <see cref="EspCompileResult.LoopStart"/>).
    /// </summary>
    public readonly struct SimStep
    {
        /// <summary>Bit (1 &lt;&lt; LedColor) set for each LED that is lit.</summary>
        public readonly int LitMask;

        public readonly float Seconds;

        public SimStep(int litMask, float seconds)
        {
            LitMask = litMask;
            Seconds = seconds;
        }

        public bool IsLit(LedColor color) => (LitMask & (1 << (int)color)) != 0;

        /// <summary>The first lit LED in the order red, yellow, green, or null when all are off.</summary>
        public LedColor? FirstLit
        {
            get
            {
                foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
                    if (IsLit(color)) return color;
                return null;
            }
        }

        public static int MaskOf(IEnumerable<LedColor> colors)
        {
            int mask = 0;
            foreach (LedColor color in colors) mask |= 1 << (int)color;
            return mask;
        }
    }

    /// <summary>The answer of <see cref="EspCompiler.Compile"/>.</summary>
    public sealed class EspCompileResult
    {
        public IReadOnlyList<EspIssue> Issues { get; }

        /// <summary>What the board will do when running. Empty when there are errors.</summary>
        public IReadOnlyList<SimStep> Steps { get; }

        /// <summary>Index in <see cref="Steps"/> where the repeating part starts. Before it, the steps run only once.</summary>
        public int LoopStart { get; }

        /// <summary>The program that was checked, as text. Shown as what is "in the board" after the upload.</summary>
        public string Code { get; }

        public bool Success => !Issues.Any(i => i.Severity == IssueSeverity.Error);

        public IEnumerable<EspIssue> Errors => Issues.Where(i => i.Severity == IssueSeverity.Error);

        public IEnumerable<EspIssue> Warnings => Issues.Where(i => i.Severity == IssueSeverity.Warning);

        /// <summary>The LEDs that light at some point, in the order red, yellow, green.</summary>
        public IReadOnlyList<LedColor> LedsUsed { get; }

        public EspCompileResult(IReadOnlyList<EspIssue> issues, IReadOnlyList<SimStep> steps, int loopStart, string code)
        {
            Issues = issues;
            Steps = steps;
            LoopStart = loopStart;
            Code = code;
            var used = new List<LedColor>();
            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
                if (steps.Any(s => s.IsLit(color))) used.Add(color);
            LedsUsed = used;
        }

        public string Summary
        {
            get
            {
                int errors = Errors.Count();
                if (errors > 0) return errors == 1 ? "O programa tem 1 erro." : $"O programa tem {errors} erros.";
                int warnings = Warnings.Count();
                return warnings == 0 ? "Programa verificado, sem erros." : $"Programa sem erros e com {warnings} aviso(s).";
            }
        }
    }

    /// <summary>
    /// Checks a program the way the Arduino IDE does before it sends it to the board ("Verificar"): it finds mistakes, explains
    /// them in Portuguese, and works out what the program will do, so the simulation can play it.
    /// The language has no variables or conditions, so what the program does can be worked out without running it for real.
    /// </summary>
    public static class EspCompiler
    {
        /// <summary>How many times loop() is walked through to find the part that repeats. Two are enough; the third is a safety margin.</summary>
        private const int MaxPasses = 4;

        private sealed class PinState
        {
            public bool Output;
            public bool High;
        }

        public static EspCompileResult Compile(EspSketch sketch)
        {
            var issues = new List<EspIssue>();
            CheckStructure(sketch, issues);
            CheckPins(sketch, issues);

            if (issues.Any(i => i.Severity == IssueSeverity.Error))
                return new EspCompileResult(issues, new SimStep[0], 0, sketch.ToCode());

            var steps = new List<SimStep>();
            int loopStart = BuildSteps(sketch, steps);

            if (!steps.Any(s => s.LitMask != 0))
            {
                issues.Add(new EspIssue(IssueSeverity.Warning, null, 0,
                    "Nenhum LED chega a acender neste programa. Confira se você usou digitalWrite(pino, HIGH) nos pinos 25, 26 ou 27."));
            }
            return new EspCompileResult(issues, steps, loopStart, sketch.ToCode());
        }

        // ---------- Checks ----------

        private static void CheckStructure(EspSketch sketch, List<EspIssue> issues)
        {
            if (sketch.Count(EspSection.Loop) == 0)
            {
                issues.Add(new EspIssue(IssueSeverity.Error, EspSection.Loop, 0,
                    "o loop() está vazio. É ele que repete para sempre; sem linhas ali o ESP32 não faz nada depois de ligar."));
                return;
            }
            if (!sketch.Loop.Any(l => l.Kind == EspInstructionKind.Delay))
            {
                issues.Add(new EspIssue(IssueSeverity.Error, EspSection.Loop, 0,
                    "falta um delay(). Sem esperar, o ESP32 repetiria o loop() milhares de vezes por segundo e você não veria o LED mudar."));
            }
        }

        private static void CheckPins(EspSketch sketch, List<EspIssue> issues)
        {
            var modes = new Dictionary<int, bool>(); // pin -> true when configured as OUTPUT
            var reported = new HashSet<(int, string)>();
            var unwired = new HashSet<int>();

            foreach (EspSection section in new[] { EspSection.Setup, EspSection.Loop })
            {
                IReadOnlyList<EspInstruction> lines = sketch.Lines(section);
                for (int i = 0; i < lines.Count; i++)
                {
                    EspInstruction line = lines[i];
                    if (!line.UsesPin) continue;

                    if (EspPins.LedFor(line.Pin) == null && unwired.Add(line.Pin))
                    {
                        issues.Add(new EspIssue(IssueSeverity.Warning, section, i + 1,
                            $"o pino {line.Pin} não está ligado a nenhum LED neste circuito. Os LEDs estão nos pinos 25, 26 e 27."));
                    }

                    if (line.Kind == EspInstructionKind.PinMode)
                    {
                        modes[line.Pin] = line.Flag;
                        continue;
                    }

                    // digitalWrite
                    if (modes.TryGetValue(line.Pin, out bool output))
                    {
                        if (!output && reported.Add((line.Pin, "input")))
                        {
                            issues.Add(new EspIssue(IssueSeverity.Error, section, i + 1,
                                $"o pino {line.Pin} está como INPUT, e digitalWrite só funciona em pinos OUTPUT. Troque para pinMode({line.Pin}, OUTPUT)."));
                        }
                    }
                    else if (reported.Add((line.Pin, "missing")))
                    {
                        issues.Add(new EspIssue(IssueSeverity.Error, section, i + 1,
                            $"{line.ToCode().TrimEnd(';')} usa o pino {line.Pin}, mas ele não foi configurado antes. " +
                            $"Acrescente pinMode({line.Pin}, OUTPUT) no setup()."));
                    }
                }
            }
        }

        // ---------- Timeline ----------

        /// <summary>
        /// Plays setup() once and loop() several times on paper, and writes down how long each combination of lit LEDs lasts.
        /// Returns where the repeating part begins. The first pass of loop() can differ from the next ones when it leaves a pin
        /// as it was (for example it turns an LED on and never off), so passes are compared by the state of the pins.
        /// </summary>
        private static int BuildSteps(EspSketch sketch, List<SimStep> steps)
        {
            var pins = new Dictionary<int, PinState>();
            Run(sketch.Setup, pins, steps);

            var startStates = new List<(string state, int stepIndex)>();
            for (int pass = 0; pass < MaxPasses; pass++)
            {
                string state = Describe(pins);
                int seen = startStates.FindIndex(s => s.state == state);
                if (seen >= 0) return Trim(steps, startStates[seen].stepIndex);

                startStates.Add((state, steps.Count));
                Run(sketch.Loop, pins, steps);
            }
            return Trim(steps, startStates[startStates.Count - 1].stepIndex);
        }

        /// <summary>
        /// Walking loop() twice can give the same lit LEDs twice in a row, because a pin that nobody sees (or a LED left on) changed
        /// the state between the passes. The repeating part is cut back to its shortest form, so "red 1 s, red 1 s" becomes "red 1 s".
        /// </summary>
        private static int Trim(List<SimStep> steps, int loopStart)
        {
            int length = steps.Count - loopStart;
            while (length > 0 && loopStart >= length && SameSteps(steps, loopStart - length, loopStart, length))
            {
                steps.RemoveRange(loopStart, length);
                loopStart -= length;
            }
            return loopStart;
        }

        private static bool SameSteps(List<SimStep> steps, int first, int second, int length)
        {
            for (int i = 0; i < length; i++)
            {
                if (steps[first + i].LitMask != steps[second + i].LitMask) return false;
                if (steps[first + i].Seconds != steps[second + i].Seconds) return false;
            }
            return true;
        }

        private static void Run(IReadOnlyList<EspInstruction> lines, Dictionary<int, PinState> pins, List<SimStep> steps)
        {
            foreach (EspInstruction line in lines)
            {
                switch (line.Kind)
                {
                    case EspInstructionKind.PinMode:
                        PinState state = State(pins, line.Pin);
                        state.Output = line.Flag;
                        if (!line.Flag) state.High = false; // an input does not push voltage out
                        break;
                    case EspInstructionKind.DigitalWrite:
                        PinState target = State(pins, line.Pin);
                        if (target.Output) target.High = line.Flag;
                        break;
                    default:
                        steps.Add(new SimStep(LitMask(pins), line.Milliseconds / 1000f));
                        break;
                }
            }
        }

        private static PinState State(Dictionary<int, PinState> pins, int pin)
        {
            if (!pins.TryGetValue(pin, out PinState state))
            {
                state = new PinState();
                pins[pin] = state;
            }
            return state;
        }

        private static int LitMask(Dictionary<int, PinState> pins)
        {
            int mask = 0;
            foreach (KeyValuePair<int, PinState> pair in pins)
            {
                LedColor? led = EspPins.LedFor(pair.Key);
                if (led != null && pair.Value.Output && pair.Value.High) mask |= 1 << (int)led.Value;
            }
            return mask;
        }

        private static string Describe(Dictionary<int, PinState> pins)
        {
            return string.Join(";", pins.OrderBy(p => p.Key).Select(p => $"{p.Key}:{(p.Value.Output ? "o" : "i")}{(p.Value.High ? "1" : "0")}"));
        }
    }
}
