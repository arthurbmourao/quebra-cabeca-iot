namespace IoTLab
{
    /// <summary>
    /// Names of the electrical nodes and physical points of the circuit. The interaction code creates them and the
    /// validator (next phase) looks them up, so both use these helpers instead of writing strings by hand.
    /// A point is one physical spot where a plug fits. A node is a group of points joined by metal.
    /// </summary>
    public static class CircuitNames
    {
        /// <summary>Common return (GND) of the traffic light LEDs.</summary>
        public const string ReturnNode = "return";

        /// <summary>Common GND node of the ESP32. Both GND pins of the board share it.</summary>
        public const string Esp32GroundNode = "esp32:GND";

        public static string Esp32Point(string pinName) => "esp32:" + pinName;

        public static string Esp32Node(string pinName) => pinName.StartsWith("GND") ? Esp32GroundNode : "esp32:" + pinName;

        /// <summary>The free end of the resistor of this LED, where the GPIO cable arrives.</summary>
        public static string JackPoint(LedColor color) => "jack:" + color;

        public static string JackNode(LedColor color) => "jack:" + color;

        public static string BreadboardPoint(string breadboardId, string holeKey) => breadboardId + ":" + holeKey;

        public static string BreadboardNode(string breadboardId, string stripId) => breadboardId + ":" + stripId;

        /// <summary>The ESP32 pin that drives the LED of this color.</summary>
        public static string GpioFor(LedColor color)
        {
            switch (color)
            {
                case LedColor.Red: return ESP32Model.PinGpio25;
                case LedColor.Yellow: return ESP32Model.PinGpio26;
                default: return ESP32Model.PinGpio27;
            }
        }

        /// <summary>Pin name as shown to the user: "GPIO25" becomes "GPIO 25" and "GND_2" becomes "GND".</summary>
        public static string PinLabel(string pinName)
        {
            if (pinName.StartsWith("GPIO")) return "GPIO " + pinName.Substring(4);
            if (pinName.StartsWith("GND")) return "GND";
            return pinName;
        }

        /// <summary>Cable name in Portuguese from its id: "cable-black-2" becomes "preto".</summary>
        public static string CableLabel(string cableId)
        {
            string name = cableId.StartsWith("cable-") ? cableId.Substring(6) : cableId;
            int dash = name.IndexOf('-');
            if (dash > 0) name = name.Substring(0, dash);
            switch (name)
            {
                case "red": return "vermelho";
                case "black": return "preto";
                case "yellow": return "amarelo";
                case "orange": return "laranja";
                case "green": return "verde";
                default: return name;
            }
        }

        public static string LedSlot(LedColor color) => "slot-led-" + color;

        public static string ResistorSlot(LedColor color) => "slot-resistor-" + color;

        public const string Esp32Area = "area-esp32";
        public const string BreadboardArea = "area-breadboard";
    }
}
