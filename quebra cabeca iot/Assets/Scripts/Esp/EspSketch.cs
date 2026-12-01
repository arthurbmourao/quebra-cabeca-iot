using System;
using System.Collections.Generic;
using System.Text;

namespace IoTLab
{
    /// <summary>The two parts of an Arduino program.</summary>
    public enum EspSection
    {
        /// <summary>Runs once, when the board starts. It is where pins are configured.</summary>
        Setup,

        /// <summary>Runs again and again, forever, after the setup.</summary>
        Loop
    }

    /// <summary>
    /// The program the user writes for the ESP32: a setup() and a loop(), each a short list of lines.
    /// It only holds and edits the lines. <see cref="EspCompiler"/> checks it and <see cref="EspDevice"/> sends it to the board.
    /// </summary>
    public sealed class EspSketch
    {
        public const int MaxSetupLines = 6;
        public const int MaxLoopLines = 12;
        public const int MinDelayMilliseconds = 500;
        public const int MaxDelayMilliseconds = 10000;
        public const int DelayStepMilliseconds = 500;

        private readonly List<EspInstruction> setup = new List<EspInstruction>();
        private readonly List<EspInstruction> loop = new List<EspInstruction>();

        /// <summary>Raised after any change to the lines.</summary>
        public event Action Changed;

        public IReadOnlyList<EspInstruction> Setup => setup;

        public IReadOnlyList<EspInstruction> Loop => loop;

        public IReadOnlyList<EspInstruction> Lines(EspSection section) => section == EspSection.Setup ? setup : loop;

        public static int MaxLines(EspSection section) => section == EspSection.Setup ? MaxSetupLines : MaxLoopLines;

        public int Count(EspSection section) => Lines(section).Count;

        public bool IsEmpty => setup.Count == 0 && loop.Count == 0;

        // ---------- Editing ----------

        /// <summary>Adds a line at the given position (the end when the index is out of range). False when the section is full.</summary>
        public bool Insert(EspSection section, int index, EspInstruction line)
        {
            List<EspInstruction> list = Editable(section);
            if (list.Count >= MaxLines(section)) return false;
            if (index < 0 || index > list.Count) index = list.Count;
            list.Insert(index, line);
            Changed?.Invoke();
            return true;
        }

        public bool Add(EspSection section, EspInstruction line) => Insert(section, -1, line);

        public bool RemoveAt(EspSection section, int index)
        {
            List<EspInstruction> list = Editable(section);
            if (index < 0 || index >= list.Count) return false;
            list.RemoveAt(index);
            Changed?.Invoke();
            return true;
        }

        public bool Replace(EspSection section, int index, EspInstruction line)
        {
            List<EspInstruction> list = Editable(section);
            if (index < 0 || index >= list.Count) return false;
            if (list[index].Equals(line)) return true;
            list[index] = line;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Swaps the line with the one above (direction -1) or below (direction 1). Returns the new index, or the same one when it cannot move.</summary>
        public int Move(EspSection section, int index, int direction)
        {
            List<EspInstruction> list = Editable(section);
            int target = index + (direction < 0 ? -1 : 1);
            if (index < 0 || index >= list.Count || target < 0 || target >= list.Count) return index;
            EspInstruction line = list[index];
            list[index] = list[target];
            list[target] = line;
            Changed?.Invoke();
            return target;
        }

        public void Clear()
        {
            if (IsEmpty) return;
            setup.Clear();
            loop.Clear();
            Changed?.Invoke();
        }

        /// <summary>Replaces all the lines with the ones of another sketch.</summary>
        public void CopyFrom(EspSketch other)
        {
            setup.Clear();
            loop.Clear();
            setup.AddRange(other.setup);
            loop.AddRange(other.loop);
            Changed?.Invoke();
        }

        public EspSketch Clone()
        {
            var copy = new EspSketch();
            copy.setup.AddRange(setup);
            copy.loop.AddRange(loop);
            return copy;
        }

        private List<EspInstruction> Editable(EspSection section) => section == EspSection.Setup ? setup : loop;

        // ---------- Text ----------

        /// <summary>The whole program as it would be written in the Arduino IDE.</summary>
        public string ToCode()
        {
            var text = new StringBuilder();
            text.AppendLine("void setup() {");
            foreach (EspInstruction line in setup) text.AppendLine("  " + line.ToCode());
            text.AppendLine("}");
            text.AppendLine();
            text.AppendLine("void loop() {");
            foreach (EspInstruction line in loop) text.AppendLine("  " + line.ToCode());
            text.Append("}");
            return text.ToString();
        }

        public bool SameCodeAs(EspSketch other)
        {
            return other != null && ToCode() == other.ToCode();
        }

        // ---------- Example ----------

        /// <summary>
        /// The traffic light of the project document written as a program: setup() sets the three pins as outputs, and
        /// loop() lights red for 5 s, green for 5 s and yellow for 2 s, turning each LED off after its time.
        /// </summary>
        public static EspSketch TrafficLightExample()
        {
            var sketch = new EspSketch();
            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
                sketch.Add(EspSection.Setup, EspInstruction.PinMode(EspPins.PinFor(color), true));
            foreach (TrafficLightController.Phase phase in TrafficLightController.Sequence)
            {
                int pin = EspPins.PinFor(phase.Led);
                sketch.Add(EspSection.Loop, EspInstruction.DigitalWrite(pin, true));
                sketch.Add(EspSection.Loop, EspInstruction.Delay((int)(phase.Seconds * 1000f)));
                sketch.Add(EspSection.Loop, EspInstruction.DigitalWrite(pin, false));
            }
            return sketch;
        }

        // ---------- Helpers ----------

        internal static int ClampDelay(int milliseconds)
        {
            int rounded = (int)Math.Round(milliseconds / (double)DelayStepMilliseconds) * DelayStepMilliseconds;
            return Math.Max(MinDelayMilliseconds, Math.Min(MaxDelayMilliseconds, rounded));
        }

        /// <summary>Seconds with a comma, as written in Portuguese: 5000 becomes "5" and 1500 becomes "1,5".</summary>
        public static string FormatSeconds(int milliseconds)
        {
            int whole = milliseconds / 1000;
            int rest = milliseconds % 1000;
            return rest == 0 ? whole.ToString() : $"{whole},{rest / 100}";
        }
    }
}
