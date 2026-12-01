using System;
using System.Collections.Generic;

namespace IoTLab
{
    public enum EspInstructionKind
    {
        /// <summary>pinMode(pin, OUTPUT or INPUT): says what the pin is used for.</summary>
        PinMode,

        /// <summary>digitalWrite(pin, HIGH or LOW): puts 3.3 V or 0 V on an output pin.</summary>
        DigitalWrite,

        /// <summary>delay(milliseconds): waits before running the next line.</summary>
        Delay
    }

    /// <summary>
    /// One line of the ESP32 program. The language is a tiny part of the Arduino language, the same one real ESP32 boards
    /// use: only pinMode, digitalWrite and delay. That is enough to teach the basic ideas of a microcontroller.
    /// It is immutable: the editing helpers return a changed copy.
    /// </summary>
    public readonly struct EspInstruction : IEquatable<EspInstruction>
    {
        public EspInstructionKind Kind { get; }

        /// <summary>The GPIO number. Used by PinMode and DigitalWrite.</summary>
        public int Pin { get; }

        /// <summary>PinMode: true is OUTPUT, false is INPUT. DigitalWrite: true is HIGH, false is LOW.</summary>
        public bool Flag { get; }

        /// <summary>The wait, in milliseconds. Used by Delay.</summary>
        public int Milliseconds { get; }

        private EspInstruction(EspInstructionKind kind, int pin, bool flag, int milliseconds)
        {
            Kind = kind;
            Pin = pin;
            Flag = flag;
            Milliseconds = milliseconds;
        }

        public static EspInstruction PinMode(int pin, bool output) =>
            new EspInstruction(EspInstructionKind.PinMode, pin, output, 0);

        public static EspInstruction DigitalWrite(int pin, bool high) =>
            new EspInstruction(EspInstructionKind.DigitalWrite, pin, high, 0);

        public static EspInstruction Delay(int milliseconds) =>
            new EspInstruction(EspInstructionKind.Delay, 0, false, EspSketch.ClampDelay(milliseconds));

        public bool UsesPin => Kind != EspInstructionKind.Delay;

        // ---------- Editing helpers ----------

        /// <summary>The same line on the next pin of the list (or the previous one, with a negative direction).</summary>
        public EspInstruction WithNextPin(int direction)
        {
            if (!UsesPin) return this;
            return new EspInstruction(Kind, EspPins.Step(Pin, direction), Flag, Milliseconds);
        }

        /// <summary>OUTPUT becomes INPUT and the other way, or HIGH becomes LOW and the other way.</summary>
        public EspInstruction Toggled()
        {
            if (!UsesPin) return this;
            return new EspInstruction(Kind, Pin, !Flag, Milliseconds);
        }

        /// <summary>The same delay, longer or shorter by the given milliseconds, kept inside the allowed range.</summary>
        public EspInstruction WithDelayChangedBy(int deltaMilliseconds)
        {
            if (Kind != EspInstructionKind.Delay) return this;
            return Delay(Milliseconds + deltaMilliseconds);
        }

        // ---------- Text ----------

        /// <summary>The line as it would be written in the Arduino IDE.</summary>
        public string ToCode()
        {
            switch (Kind)
            {
                case EspInstructionKind.PinMode: return $"pinMode({Pin}, {(Flag ? "OUTPUT" : "INPUT")});";
                case EspInstructionKind.DigitalWrite: return $"digitalWrite({Pin}, {(Flag ? "HIGH" : "LOW")});";
                default: return $"delay({Milliseconds});";
            }
        }

        /// <summary>What the line does, in plain Portuguese, for someone who is learning.</summary>
        public string Explain()
        {
            switch (Kind)
            {
                case EspInstructionKind.PinMode:
                    return Flag
                        ? $"Configura o pino {Pin} como SAÍDA (OUTPUT). A partir daqui o ESP32 pode mandar tensão por esse pino. " +
                          "Todo pino que vai acender um LED precisa ser configurado assim no setup()."
                        : $"Configura o pino {Pin} como ENTRADA (INPUT). O ESP32 só lê o que chega nesse pino e não manda tensão por ele. " +
                          "Um LED ligado nesse pino não acende.";
                case EspInstructionKind.DigitalWrite:
                    return Flag
                        ? $"Coloca 3,3 V no pino {Pin} (nível ALTO, HIGH). Um LED ligado nesse pino acende. O pino precisa ser uma saída."
                        : $"Coloca 0 V no pino {Pin} (nível BAIXO, LOW). Um LED ligado nesse pino apaga. O pino precisa ser uma saída.";
                default:
                    return $"Espera {EspSketch.FormatSeconds(Milliseconds)} s ({Milliseconds} ms) antes de ir para a próxima linha. " +
                           "O tempo do delay() é em milissegundos: 1000 ms são 1 segundo.";
            }
        }

        public bool Equals(EspInstruction other) =>
            Kind == other.Kind && Pin == other.Pin && Flag == other.Flag && Milliseconds == other.Milliseconds;

        public override bool Equals(object obj) => obj is EspInstruction other && Equals(other);

        public override int GetHashCode() => (((int)Kind * 397 ^ Pin) * 397 ^ (Flag ? 1 : 0)) * 397 ^ Milliseconds;

        public override string ToString() => ToCode();
    }

    /// <summary>The GPIO pins the program can choose, and which of them have an LED wired to them in this circuit.</summary>
    public static class EspPins
    {
        /// <summary>The pins offered in the editor. Three of them drive the traffic light LEDs, the others have nothing wired.</summary>
        public static readonly IReadOnlyList<int> Available = new[] { 2, 4, 25, 26, 27, 32, 33 };

        private static readonly LedColor[] Leds = { LedColor.Red, LedColor.Yellow, LedColor.Green };

        /// <summary>The GPIO number of the pin that drives the LED of this color (25, 26 or 27).</summary>
        public static int PinFor(LedColor color)
        {
            switch (color)
            {
                case LedColor.Red: return 25;
                case LedColor.Yellow: return 26;
                default: return 27;
            }
        }

        /// <summary>The LED wired to this pin in the circuit, or null when nothing is wired to it.</summary>
        public static LedColor? LedFor(int pin)
        {
            foreach (LedColor color in Leds)
                if (PinFor(color) == pin) return color;
            return null;
        }

        /// <summary>The next pin of <see cref="Available"/> in the given direction, wrapping around.</summary>
        public static int Step(int pin, int direction)
        {
            int index = -1;
            for (int i = 0; i < Available.Count; i++)
                if (Available[i] == pin) index = i;
            if (index < 0) return Available[0];
            int step = direction >= 0 ? 1 : -1;
            return Available[(index + step + Available.Count) % Available.Count];
        }
    }
}
