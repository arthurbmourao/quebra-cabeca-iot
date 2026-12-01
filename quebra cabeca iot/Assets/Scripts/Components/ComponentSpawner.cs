using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Creates the whole lab content and puts it on the bench in the initial state of the project document:
    /// the traffic light standing on the bench, and the ESP32, breadboard, three LEDs, three resistors and five
    /// jumper cables lying separated from each other.
    /// It also creates what makes them interactive: the snap points (bench areas, LED compartments, resistor positions),
    /// the connection points (ESP32 pins, resistor jacks, return post) and the shared <see cref="LabContext"/>.
    /// It also creates the LED controllers and the <see cref="TrafficLightController"/> that runs the simulation.
    /// It does not handle input. That is done by <see cref="ObjectGrabber"/>.
    /// </summary>
    public class ComponentSpawner : MonoBehaviour
    {
        // Final places on the bench, as offsets from the center of the work surface (meters).
        private static readonly Vector2 Esp32AreaCenter = new Vector2(-0.35f, 0.20f);
        private static readonly Vector2 BreadboardAreaCenter = new Vector2(0.20f, 0.20f);

        private const float LedSnapRadius = 0.03f;
        private const float ResistorSnapRadius = 0.025f;
        private const float AreaSnapRadius = 0.12f;

        [SerializeField] private LabEnvironment environment;

        // One cable per signal, in the color of the LED it drives, so the ESP32 pin, the cable and the traffic light jack
        // share one color: red = GPIO 25, yellow = GPIO 26, green = GPIO 27. The GND path needs two black cables:
        // ESP32 to the breadboard, and breadboard to the traffic light. No spare cables are created.
        private static readonly JumperColor[] CableColors =
        {
            JumperColor.Red, JumperColor.Black, JumperColor.Black, JumperColor.Yellow, JumperColor.Green
        };

        private static readonly LedColor[] LedOrder = { LedColor.Red, LedColor.Yellow, LedColor.Green };

        private LabContext context;
        private readonly List<LEDModel> leds = new List<LEDModel>();
        private readonly List<LedController> ledControllers = new List<LedController>();
        private readonly List<ResistorModel> resistors = new List<ResistorModel>();
        private readonly List<CableModel> cables = new List<CableModel>();
        private readonly List<CableController> cableControllers = new List<CableController>();

        /// <summary>State shared by all interactive objects. Created on first use, so other scripts can subscribe before Spawn runs.</summary>
        public LabContext Context => context ?? (context = new LabContext());

        public bool HasSpawned { get; private set; }
        public ESP32Model Esp32 { get; private set; }
        public BreadboardModel Breadboard { get; private set; }
        public TrafficLightModel TrafficLight { get; private set; }
        public IReadOnlyList<LEDModel> Leds => leds;
        public IReadOnlyList<LedController> LedControllers => ledControllers;

        /// <summary>Runs the traffic light sequence. Null before <see cref="Spawn"/>.</summary>
        public TrafficLightController Simulation { get; private set; }
        public IReadOnlyList<ResistorModel> Resistors => resistors;
        public IReadOnlyList<CableModel> Cables => cables;
        public IReadOnlyList<CableController> CableControllers => cableControllers;

        private void Start()
        {
            Spawn();
        }

        /// <summary>Creates all components. Later calls do nothing.</summary>
        public void Spawn()
        {
            if (HasSpawned) return;
            if (environment == null) environment = FindAnyObjectByType<LabEnvironment>();
            if (environment == null)
            {
                Debug.LogWarning("ComponentSpawner: no LabEnvironment found, components were not created.", this);
                return;
            }
            if (!environment.IsBuilt) environment.Build();
            HasSpawned = true;

            Vector3 origin = environment.BenchSurface.position;
            Bounds top = environment.BenchTopBounds;
            Context.SurfaceY = environment.BenchSurfaceY;
            // Keep a 10 cm margin from the bench edge so nothing is carried off the table.
            Context.BenchArea = new Bounds(top.center, new Vector3(top.size.x - 0.2f, 0f, top.size.z - 0.2f));
            Context.Marker = ConnectionMarker.Create(transform);

            var container = new GameObject("Components").transform;
            container.SetParent(transform, false);

            SpawnTrafficLight(container, origin);
            SpawnEsp32(container, origin);
            SpawnBreadboard(container, origin);
            SpawnLeds(container, origin);
            SpawnResistors(container, origin);
            SpawnCables(container, origin);

            CreateAreaSnapPoints(container, origin);
            CreateTrafficLightSnapPoints();
            CreateConnectionPoints();

            var simulation = new GameObject("TrafficLightSimulation");
            simulation.transform.SetParent(transform, false);
            Simulation = simulation.AddComponent<TrafficLightController>();
            Simulation.Initialize(Context.Circuit, ledControllers, Context.Esp);
        }

        // ---------- Components ----------

        private void SpawnTrafficLight(Transform container, Vector3 origin)
        {
            TrafficLight = CreateModel<TrafficLightModel>("TrafficLight", container);
            Activate(TrafficLight);
            TrafficLight.Build();
            // Two colliders: the base (low parts) and the pole with the housing, so things can rest on the base.
            AddComponentBase(TrafficLight.gameObject, "traffic-light", ComponentType.TrafficLight, "sinaleiro",
                isFixed: true, colliderSplitHeight: LabScale.Mm(14f));
            PlaceOnSurface(TrafficLight.gameObject, origin, 0.85f, 0.05f, Quaternion.identity);
        }

        private void SpawnEsp32(Transform container, Vector3 origin)
        {
            Esp32 = CreateModel<ESP32Model>("ESP32", container);
            Activate(Esp32);
            Esp32.Build();
            AddComponentBase(Esp32.gameObject, "esp32", ComponentType.Esp32, "placa ESP32");
            PlaceOnSurface(Esp32.gameObject, origin, -0.85f, 0.15f, Quaternion.identity);
        }

        private void SpawnBreadboard(Transform container, Vector3 origin)
        {
            Breadboard = CreateModel<BreadboardModel>("Breadboard", container);
            Activate(Breadboard);
            Breadboard.Build();
            AddComponentBase(Breadboard.gameObject, "breadboard", ComponentType.Breadboard, "protoboard");
            Context.Breadboards.Add(Breadboard);
            PlaceOnSurface(Breadboard.gameObject, origin, -0.45f, -0.10f, Quaternion.identity);
        }

        private void SpawnLeds(Transform container, Vector3 origin)
        {
            for (int i = 0; i < LedOrder.Length; i++)
            {
                LedColor color = LedOrder[i];
                var led = CreateModel<LEDModel>($"LED_{color}", container);
                led.SetColor(color);
                Activate(led);
                led.Build();
                AddComponentBase(led.gameObject, $"led-{color.ToString().ToLowerInvariant()}", ComponentType.Led, $"LED {color.ToPortuguese()}");
                // Rolled 90 degrees so the LED lies on the bench, dome toward +Z and legs toward -Z.
                PlaceOnSurface(led.gameObject, origin, -0.55f + i * 0.06f, -0.30f, Quaternion.Euler(90f, 0f, 0f));
                leds.Add(led);

                var controller = led.gameObject.AddComponent<LedController>();
                controller.Initialize(led, led.GetComponent<ComponentBase>());
                ledControllers.Add(controller);
            }
        }

        private void SpawnResistors(Transform container, Vector3 origin)
        {
            for (int i = 0; i < 3; i++)
            {
                var resistor = CreateModel<ResistorModel>($"Resistor_{i + 1}", container);
                resistor.SetOhms(ResistorModel.DefaultOhms);
                Activate(resistor);
                resistor.Build();
                AddComponentBase(resistor.gameObject, $"resistor-{i + 1}", ComponentType.Resistor, $"resistor {i + 1}");
                PlaceOnSurface(resistor.gameObject, origin, -0.15f, -0.30f + i * 0.06f, Quaternion.identity);
                resistors.Add(resistor);
            }
        }

        private void SpawnCables(Transform container, Vector3 origin)
        {
            for (int i = 0; i < CableColors.Length; i++)
            {
                JumperColor color = CableColors[i];
                int sameColorBefore = CableColors.Take(i).Count(c => c == color);
                string suffix = sameColorBefore == 0 ? string.Empty : "-" + (sameColorBefore + 1);
                var cable = CreateModel<CableModel>($"Cable_{color}{suffix.Replace("-", "_")}", container);
                cable.SetColor(color);
                Activate(cable);
                cable.Build();

                var controller = cable.gameObject.AddComponent<CableController>();
                controller.Initialize($"cable-{color.ToString().ToLowerInvariant()}{suffix}", Context);

                // Lying flat as a U-shaped loop, one cable behind the other.
                float y = Context.SurfaceY + CableController.LyingHeight;
                float z = origin.z - 0.33f + i * 0.11f;
                controller.SetFree(CableEnd.A, new Vector3(origin.x + 0.40f, y, z));
                controller.SetFree(CableEnd.B, new Vector3(origin.x + 0.55f, y, z));
                controller.Refresh();

                cables.Add(cable);
                cableControllers.Add(controller);
            }
        }

        // ---------- Snap points ----------

        private void CreateAreaSnapPoints(Transform container, Vector3 origin)
        {
            CreateArea(container, origin, CircuitNames.Esp32Area, ComponentType.Esp32, "a placa ESP32",
                Esp32AreaCenter, 0.095f, 0.17f);
            CreateArea(container, origin, CircuitNames.BreadboardArea, ComponentType.Breadboard, "a protoboard",
                BreadboardAreaCenter, 0.26f, 0.175f);
        }

        private void CreateArea(Transform container, Vector3 origin, string id, ComponentType accepts, string acceptedName,
            Vector2 center, float width, float depth)
        {
            var pose = new GameObject("Snap_" + id).transform;
            pose.SetParent(container, false);
            pose.position = new Vector3(origin.x + center.x, Context.SurfaceY, origin.z + center.y);
            SnapPoint.Create(pose, id, accepts, acceptedName, AreaSnapRadius, Context).AddFrameGuide(width, depth);
        }

        private void CreateTrafficLightSnapPoints()
        {
            float legOffset = LabScale.Mm(ResistorModel.LegSpanMm * 0.5f);
            foreach (LedColor color in LedOrder)
            {
                // LED compartment: the ring floats in front of the hood (plate 2 mm + hood 6 mm + a margin).
                SnapPoint.Create(TrafficLight.GetSlot(color), CircuitNames.LedSlot(color), ComponentType.Led,
                        $"o LED {color.ToPortuguese()}", LedSnapRadius, Context)
                    .RequireLed(color)
                    .AddRingGuide(LabScale.Mm(4.6f), LabScale.Mm(6.2f), LabScale.Mm(9f));

                // Resistor position: two pads under the leg tips. The pose is at body height, the legs reach the base.
                float legDrop = LabScale.Mm(ResistorModel.LegDropMm);
                SnapPoint.Create(TrafficLight.GetResistorPose(color), CircuitNames.ResistorSlot(color), ComponentType.Resistor,
                        $"um resistor (o do LED {color.ToPortuguese()})", ResistorSnapRadius, Context)
                    .AddPadGuide(new[] { new Vector3(-legOffset, -legDrop + 0.001f, 0f), new Vector3(legOffset, -legDrop + 0.001f, 0f) },
                        new Vector3(0.008f, 0.002f, 0.008f));
            }
        }

        // ---------- Connection points ----------

        private void CreateConnectionPoints()
        {
            foreach (string pin in Esp32.PinNames)
            {
                string label = pin.StartsWith("GPIO") ? "GPIO " + pin.Substring(4) : pin.StartsWith("GND") ? "GND" : pin;
                ConnectionPoint.Create(Esp32.GetPin(pin), CircuitNames.Esp32Point(pin), CircuitNames.Esp32Node(pin),
                    "pino " + label + " do ESP32", "esp32", Context);
            }

            foreach (LedColor color in LedOrder)
            {
                ConnectionPoint.Create(TrafficLight.GetResistorJack(color), CircuitNames.JackPoint(color), CircuitNames.JackNode(color),
                    $"terminal do resistor do LED {color.ToPortuguese()}", "traffic-light", Context);
            }

            ConnectionPoint.Create(TrafficLight.ReturnTerminal, CircuitNames.ReturnNode, CircuitNames.ReturnNode,
                "retorno comum (GND) do sinaleiro", "traffic-light", Context);
        }

        // ---------- Helpers ----------

        private void AddComponentBase(GameObject go, string id, ComponentType type, string displayName,
            bool isFixed = false, float colliderSplitHeight = 0f)
        {
            go.AddComponent<ComponentBase>().Initialize(id, type, displayName, Context, isFixed, colliderSplitHeight);
        }

        /// <summary>
        /// Creates the object inactive, so the model's Awake (which builds the geometry) does not run until
        /// the caller has chosen its color or value. Call <see cref="Activate"/> afterwards.
        /// </summary>
        private static T CreateModel<T>(string objectName, Transform parent) where T : Component
        {
            var go = new GameObject(objectName);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        private static void Activate(Component model)
        {
            model.gameObject.SetActive(true);
        }

        /// <summary>
        /// Rotates the object, puts it at the given bench position and lowers or raises it until its lowest point
        /// touches the bench surface.
        /// </summary>
        private void PlaceOnSurface(GameObject go, Vector3 benchOrigin, float x, float z, Quaternion rotation)
        {
            var t = go.transform;
            t.rotation = rotation;
            t.position = new Vector3(benchOrigin.x + x, benchOrigin.y, benchOrigin.z + z);

            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            t.position += Vector3.up * (benchOrigin.y - bounds.min.y);
            Physics.SyncTransforms();
        }
    }
}
