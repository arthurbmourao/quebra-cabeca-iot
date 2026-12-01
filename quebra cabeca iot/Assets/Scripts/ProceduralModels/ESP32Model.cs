using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Procedural 3D model of an ESP32 DevKit (30 pins, 2 rows of 15).
    /// Real dimensions: board 28.3 x 51.5 mm, pin pitch 2.54 mm. Scaled by <see cref="LabScale"/>.
    /// The USB connector points to -Z and the antenna to +Z. The origin is the plane of the pin tips (y = 0).
    /// Every pin has an anchor transform at its top tip (see <see cref="GetPin"/>), which later phases use as a connection point.
    /// The four pins used by the traffic light (GPIO25, GPIO26, GPIO27, GND) are marked with a colored disc and a label.
    /// </summary>
    public class ESP32Model : MonoBehaviour
    {
        public const string PinGpio25 = "GPIO25";
        public const string PinGpio26 = "GPIO26";
        public const string PinGpio27 = "GPIO27";
        public const string PinGnd = "GND";

        // Pin names from the antenna end (+Z) to the USB end (-Z).
        private static readonly string[] LeftPins =
        {
            "EN", "VP", "VN", "GPIO34", "GPIO35", "GPIO32", "GPIO33", "GPIO25",
            "GPIO26", "GPIO27", "GPIO14", "GPIO12", "GPIO13", "GND", "VIN"
        };

        private static readonly string[] RightPins =
        {
            "GPIO23", "GPIO22", "TX0", "RX0", "GPIO21", "GPIO19", "GPIO18", "GPIO5",
            "TX2", "RX2", "GPIO4", "GPIO2", "GPIO15", "GND_2", "3V3"
        };

        // Dimensions in real millimeters.
        private const float BoardWidth = 28.3f;
        private const float BoardLength = 51.5f;
        private const float BoardThickness = 1.6f;
        private const float PinsBelowBoard = 6f;
        private const float HeaderHeight = 2.5f;
        private const float PinAboveHeader = 2.5f;
        private const float Pitch = 2.54f;
        private const float RowOffset = 12.7f;     // distance from the board axis to each pin row
        private const float FirstPinZ = 19.05f;

        private readonly Dictionary<string, Transform> pins = new Dictionary<string, Transform>();

        /// <summary>True after <see cref="Build"/> has created the geometry.</summary>
        public bool IsBuilt { get; private set; }

        /// <summary>Pins the traffic light circuit uses.</summary>
        public static IReadOnlyList<string> UsedPins { get; } = new[] { PinGpio25, PinGpio26, PinGpio27, PinGnd };

        /// <summary>Names of all 30 pins.</summary>
        public IEnumerable<string> PinNames => pins.Keys;

        /// <summary>Anchor at the top tip of the pin, or null if the name does not exist.</summary>
        public Transform GetPin(string pinName)
        {
            return pins.TryGetValue(pinName, out var pin) ? pin : null;
        }

        private void Awake()
        {
            Build();
        }

        /// <summary>Creates the geometry. Later calls do nothing.</summary>
        public void Build()
        {
            if (IsBuilt) return;
            IsBuilt = true;

            var pcb = MaterialFactory.Get(new Color(0.08f, 0.27f, 0.55f), 0f, 0.55f);
            var silver = MaterialFactory.Get(new Color(0.78f, 0.8f, 0.83f), 0.9f, 0.65f);
            var black = MaterialFactory.Get(new Color(0.04f, 0.04f, 0.05f), 0f, 0.35f);
            var gold = MaterialFactory.Get(new Color(0.9f, 0.7f, 0.25f), 0.9f, 0.7f);
            var gray = MaterialFactory.Get(new Color(0.3f, 0.3f, 0.32f), 0.2f, 0.4f);
            var red = MaterialFactory.Get(new Color(0.9f, 0.1f, 0.1f), 0f, 0.5f);

            float boardBottom = PinsBelowBoard;
            float boardCenterY = boardBottom + BoardThickness * 0.5f;
            float boardTop = boardBottom + BoardThickness;
            float headerTop = boardTop + HeaderHeight;
            float pinTipY = headerTop + PinAboveHeader;
            float halfLength = BoardLength * 0.5f;

            ProceduralShapes.Box("PCB", transform, V(0, boardCenterY, 0), V(BoardWidth, BoardThickness, BoardLength), pcb);

            BuildWifiModule(silver, black, gold, boardTop, halfLength);
            BuildUsbAndControls(silver, black, gray, red, boardTop, halfLength);
            BuildPins(black, gold, gray, boardTop, headerTop, pinTipY);

            ProceduralLabel.Create("Title", transform, V(0, boardTop + 0.1f, -4f), "ESP32", LabScale.Mm(3.2f),
                new Color(0.95f, 0.95f, 0.95f));
        }

        private void BuildWifiModule(Material silver, Material black, Material gold, float boardTop, float halfLength)
        {
            // Metal shield of the Wi-Fi module (18 x 15.5 mm) and the antenna area (black PCB with gold traces).
            ProceduralShapes.Box("WifiModule", transform, V(0, boardTop + 1.5f, 8.25f), V(18f, 3f, 15.5f), silver);
            ProceduralLabel.Create("ModuleLabel", transform, V(0, boardTop + 3.05f, 8.25f), "WROOM-32",
                LabScale.Mm(1.8f), new Color(0.12f, 0.12f, 0.14f));

            float antennaZ = halfLength - 5.25f;
            ProceduralShapes.Box("AntennaPcb", transform, V(0, boardTop + 0.5f, antennaZ), V(18f, 1f, 9.5f), black);
            float traceY = boardTop + 1.08f;
            for (int i = 0; i < 4; i++)
            {
                float z = antennaZ - 3.3f + i * 2.2f;
                ProceduralShapes.Box($"AntennaTrace_{i}", transform, V(0, traceY, z), V(14f, 0.16f, 0.8f), gold);
            }
            ProceduralShapes.Box("AntennaLinkA", transform, V(-6.6f, traceY, antennaZ - 2.2f), V(0.8f, 0.16f, 2.2f), gold);
            ProceduralShapes.Box("AntennaLinkB", transform, V(6.6f, traceY, antennaZ), V(0.8f, 0.16f, 2.2f), gold);
            ProceduralShapes.Box("AntennaLinkC", transform, V(-6.6f, traceY, antennaZ + 2.2f), V(0.8f, 0.16f, 2.2f), gold);
        }

        private void BuildUsbAndControls(Material silver, Material black, Material gray, Material red,
            float boardTop, float halfLength)
        {
            // Micro USB connector protruding 1.3 mm past the board edge.
            float usbZ = -halfLength + 2.8f - 1.3f;
            ProceduralShapes.Box("UsbConnector", transform, V(0, boardTop + 1.25f, usbZ), V(7.5f, 2.5f, 5.6f), silver);
            ProceduralShapes.Box("UsbOpening", transform, V(0, boardTop + 1.25f, usbZ - 2.75f), V(5.8f, 1.1f, 0.2f), black);

            // USB-serial chip, status LED and the two buttons (EN and BOOT).
            ProceduralShapes.Box("UsbSerialChip", transform, V(0, boardTop + 0.45f, -13.5f), V(5f, 0.9f, 5f), black);
            ProceduralShapes.Box("PowerLed", transform, V(4.5f, boardTop + 0.3f, -9f), V(1.6f, 0.6f, 0.8f), red);

            foreach (float side in new[] { -1f, 1f })
            {
                string tag = side < 0f ? "En" : "Boot";
                ProceduralShapes.Box($"Button{tag}Base", transform, V(side * 8f, boardTop + 1f, -21f), V(6f, 2f, 3.6f), gray);
                ProceduralShapes.Cylinder($"Button{tag}Cap", transform, V(side * 8f, boardTop + 2.5f, -21f),
                    LabScale.Mm(1.2f), LabScale.Mm(1f), black);
            }
        }

        private void BuildPins(Material black, Material gold, Material gray, float boardTop, float headerTop, float pinTipY)
        {
            float headerLength = 15f * Pitch;
            float headerCenterZ = FirstPinZ - 7f * Pitch;
            foreach (float side in new[] { -1f, 1f })
            {
                ProceduralShapes.Box(side < 0f ? "HeaderLeft" : "HeaderRight", transform,
                    V(side * RowOffset, boardTop + HeaderHeight * 0.5f, headerCenterZ),
                    V(Pitch, HeaderHeight, headerLength), black);
            }

            BuildPinRow(LeftPins, -1f, gold, gray, headerTop, pinTipY);
            BuildPinRow(RightPins, 1f, gold, gray, headerTop, pinTipY);
        }

        private void BuildPinRow(string[] names, float side, Material gold, Material gray, float headerTop, float pinTipY)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string pinName = names[i];
                float x = side * RowOffset;
                float z = FirstPinZ - i * Pitch;

                ProceduralShapes.Box($"PinMetal_{pinName}", transform, V(x, pinTipY * 0.5f, z), V(0.64f, pinTipY, 0.64f), gold);

                var anchor = new GameObject($"Pin_{pinName}").transform;
                anchor.SetParent(transform, false);
                anchor.localPosition = V(x, pinTipY, z);
                pins[pinName] = anchor;

                if (side < 0f) MarkIfUsed(pinName, x, z, headerTop, gray);
            }
        }

        private void MarkIfUsed(string pinName, float x, float z, float headerTop, Material gray)
        {
            Color markerColor;
            string label;
            switch (pinName)
            {
                // Same colors as the jumper cables and as the traffic light jacks of the LEDs these pins drive.
                case PinGpio25: markerColor = JumperColor.Red.ToColor(); label = "GPIO 25"; break;     // red LED, red jumper
                case PinGpio26: markerColor = JumperColor.Yellow.ToColor(); label = "GPIO 26"; break;  // yellow LED, yellow jumper
                case PinGpio27: markerColor = JumperColor.Green.ToColor(); label = "GPIO 27"; break;   // green LED, green jumper
                case PinGnd: markerColor = new Color(0.5f, 0.5f, 0.55f); label = "GND"; break;        // black jumper
                default: return;
            }

            var material = pinName == PinGnd ? gray : MaterialFactory.Get(markerColor, 0f, 0.5f);
            ProceduralShapes.Cylinder($"Marker_{pinName}", transform, V(x, headerTop + 0.25f, z),
                LabScale.Mm(1.5f), LabScale.Mm(0.5f), material);

            ProceduralLabel.Create($"Label_{pinName}", transform, V(x - 2.2f, headerTop - 2.4f, z), label,
                LabScale.Mm(1.6f), new Color(1f, 1f, 1f), TextAnchor.MiddleRight);
        }

        private static Vector3 V(float x, float y, float z)
        {
            return LabScale.Mm(x, y, z);
        }
    }
}
