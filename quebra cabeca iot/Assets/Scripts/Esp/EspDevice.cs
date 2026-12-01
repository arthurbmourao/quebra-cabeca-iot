using System;

namespace IoTLab
{
    /// <summary>
    /// The ESP32 board seen from the computer: the program being written (the draft), the program stored in the board, and
    /// the "Verificar" and "Enviar" actions of the Arduino IDE.
    /// A new board has no program. The traffic light only runs after the user writes one and sends it, which is the point of
    /// the exercise: the code has to match the wires (a pin set in the program must be the pin the cable is plugged in).
    /// </summary>
    public sealed class EspDevice
    {
        private readonly CircuitManager circuit;

        public EspDevice(CircuitManager circuit)
        {
            this.circuit = circuit;
            Draft = new EspSketch();
            // A check describes the lines as they were, so any edit makes it outdated.
            Draft.Changed += ForgetCheck;
        }

        private void ForgetCheck()
        {
            if (LastCheck == null) return;
            LastCheck = null;
            CheckChanged?.Invoke();
        }

        /// <summary>The program the user is writing at the computer.</summary>
        public EspSketch Draft { get; }

        /// <summary>The result of the last "Verificar" or "Enviar", or null before the first one.</summary>
        public EspCompileResult LastCheck { get; private set; }

        /// <summary>The program stored in the board, or null while the board is blank.</summary>
        public EspCompileResult Program { get; private set; }

        public bool HasProgram => Program != null;

        /// <summary>True when the board was placed on the bench, which is where the "USB cable" of the computer reaches.</summary>
        public bool IsBoardOnBench => circuit.GetPlacement(CircuitNames.Esp32Area) != null;

        /// <summary>True when the draft is not the program that is in the board.</summary>
        public bool DraftDiffersFromBoard => Program == null || Program.Code != Draft.ToCode();

        /// <summary>Raised when the program stored in the board changes (upload or erase).</summary>
        public event Action ProgramChanged;

        /// <summary>Raised when the result of the last check changes.</summary>
        public event Action CheckChanged;

        /// <summary>Checks the draft without sending it.</summary>
        public EspCompileResult Check()
        {
            LastCheck = EspCompiler.Compile(Draft);
            CheckChanged?.Invoke();
            return LastCheck;
        }

        /// <summary>Checks the draft and, if it is correct and the board is on the bench, stores it in the board.</summary>
        public bool TryUpload(out string message)
        {
            EspCompileResult result = Check();
            if (!result.Success)
            {
                message = "O programa tem erros e não foi enviado. Corrija e tente de novo.";
                return false;
            }
            if (!IsBoardOnBench)
            {
                message = "A placa ESP32 não está conectada. Coloque-a na área indicada da bancada e envie de novo.";
                return false;
            }

            Program = result;
            ProgramChanged?.Invoke();
            message = "Programa enviado ao ESP32.";
            return true;
        }

        /// <summary>Wipes the board, so it has no program again.</summary>
        public void EraseBoard()
        {
            if (Program == null) return;
            Program = null;
            ProgramChanged?.Invoke();
        }

        /// <summary>Puts the traffic light example in the draft.</summary>
        public void LoadExample()
        {
            Draft.CopyFrom(EspSketch.TrafficLightExample());
        }

        /// <summary>Empties the draft. The program in the board is not touched.</summary>
        public void ClearDraft()
        {
            Draft.Clear();
        }
    }
}
