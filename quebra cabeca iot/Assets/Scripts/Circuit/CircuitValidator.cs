using System.Collections.Generic;
using System.Linq;

namespace IoTLab
{
    /// <summary>
    /// Checks the assembly against the project requirements and explains every problem in Portuguese.
    /// It reads only the logical state kept by <see cref="CircuitManager"/> (what is installed where, which cables join
    /// which nodes). It does not simulate electricity: a logical check is enough for this lab.
    ///
    /// Rules:
    /// 1. The breadboard and the ESP32 are in their bench areas.
    /// 2. Each LED is in its compartment with the right polarity, and each LED has its resistor in place.
    /// 3. GPIO 25, 26 and 27 reach the resistors of the red, yellow and green LEDs. A direct cable is expected,
    ///    but a path through the breadboard is accepted.
    /// 4. The GND of the ESP32 reaches the common return of the traffic light through the breadboard
    ///    (a single cable between them is not accepted).
    /// 5. Nothing incompatible is connected: no short circuits, no unused pin, no resistor on the wrong line.
    /// </summary>
    public static class CircuitValidator
    {
        private static readonly LedColor[] Colors = { LedColor.Red, LedColor.Yellow, LedColor.Green };

        private const string Esp32Prefix = "esp32:";
        private const string JackPrefix = "jack:";
        private const string BreadboardPrefix = "breadboard:";
        private const string SupplyNode = "esp32:3V3";

        public static ValidationResult Validate(CircuitManager circuit)
        {
            var issues = new List<ValidationIssue>();
            var graph = new Graph(circuit.Connections);

            CheckPlacements(circuit, issues);
            CheckGpioLinks(graph, issues);
            CheckGround(graph, issues);
            CheckNets(graph, issues);
            CheckDanglingCables(circuit, issues);

            // Stable sort: problems come in the order the assembly is taught.
            issues = issues.OrderBy(i => (int)i.Step).ToList();

            var done = new HashSet<AssemblyStep>();
            foreach (AssemblyStep step in new[]
                     {
                         AssemblyStep.Breadboard, AssemblyStep.Leds, AssemblyStep.Resistors,
                         AssemblyStep.Esp32, AssemblyStep.Connections
                     })
            {
                if (!issues.Any(i => i.Step == step && i.Severity == IssueSeverity.Error)) done.Add(step);
            }
            return new ValidationResult(issues, done);
        }

        // ---------- Positioning ----------

        private static void CheckPlacements(CircuitManager circuit, List<ValidationIssue> issues)
        {
            if (circuit.GetPlacement(CircuitNames.BreadboardArea) == null)
            {
                issues.Add(Error(IssueCode.BreadboardNotPlaced, AssemblyStep.Breadboard,
                    "A protoboard ainda não está posicionada na área indicada da bancada.", CircuitNames.BreadboardArea));
            }

            foreach (LedColor color in Colors)
            {
                string slot = CircuitNames.LedSlot(color);
                PlacementData led = circuit.GetPlacement(slot);
                if (led == null)
                {
                    issues.Add(Error(IssueCode.LedMissing, AssemblyStep.Leds,
                        $"O LED {color.ToPortuguese()} ainda não foi conectado.", slot));
                }
                else if (led.Reversed)
                {
                    issues.Add(Error(IssueCode.LedReversed, AssemblyStep.Leds,
                        $"A polaridade do LED {color.ToPortuguese()} está invertida.", slot));
                }
            }

            foreach (LedColor color in Colors)
            {
                string slot = CircuitNames.ResistorSlot(color);
                if (circuit.GetPlacement(slot) == null)
                {
                    issues.Add(Error(IssueCode.ResistorMissing, AssemblyStep.Resistors,
                        $"O resistor do LED {color.ToPortuguese()} está ausente.", slot));
                }
            }

            if (circuit.GetPlacement(CircuitNames.Esp32Area) == null)
            {
                issues.Add(Error(IssueCode.Esp32NotPlaced, AssemblyStep.Esp32,
                    "A placa ESP32 ainda não está posicionada na área indicada da bancada.", CircuitNames.Esp32Area));
            }
        }

        // ---------- GPIO to resistor ----------

        private static void CheckGpioLinks(Graph graph, List<ValidationIssue> issues)
        {
            foreach (LedColor color in Colors)
            {
                string gpio = CircuitNames.GpioFor(color);
                string gpioNode = CircuitNames.Esp32Node(gpio);
                string jackNode = CircuitNames.JackNode(color);
                string gpioLabel = CircuitNames.PinLabel(gpio);
                string resistor = $"resistor do LED {color.ToPortuguese()}";

                HashSet<string> net = graph.NetOf(gpioNode);
                if (net.Contains(jackNode)) continue;

                LedColor? wrong = net.Where(IsJackNode).Select(JackColor).Where(c => c != color).Cast<LedColor?>().FirstOrDefault();
                if (wrong != null)
                {
                    issues.Add(Error(IssueCode.GpioWrongTarget, AssemblyStep.Connections,
                        $"O {gpioLabel} está ligado ao resistor do LED {wrong.Value.ToPortuguese()}, mas deveria ir ao {resistor}.", gpioNode));
                }
                else if (!graph.HasCables(gpioNode) || !graph.HasCables(jackNode))
                {
                    issues.Add(Error(IssueCode.GpioNotConnected, AssemblyStep.Connections,
                        $"O {gpioLabel} ainda não está conectado ao {resistor}.", gpioNode));
                }
                else
                {
                    issues.Add(Error(IssueCode.GpioUnreachable, AssemblyStep.Connections,
                        $"O {gpioLabel} não chega ao {resistor}. Confira o caminho dos cabos.", gpioNode));
                }
            }
        }

        // ---------- GND through the breadboard ----------

        private static void CheckGround(Graph graph, List<ValidationIssue> issues)
        {
            string esp = CircuitNames.Esp32GroundNode;
            string ret = CircuitNames.ReturnNode;
            bool espHasCable = graph.HasCables(esp);
            bool returnHasCable = graph.HasCables(ret);

            if (!espHasCable && !returnHasCable)
            {
                issues.Add(Error(IssueCode.GndNotConnected, AssemblyStep.Connections,
                    "O GND do circuito não está conectado.", ret));
                return;
            }
            if (!espHasCable)
            {
                issues.Add(Error(IssueCode.GndEspNotConnected, AssemblyStep.Connections,
                    "O pino GND da placa ESP32 ainda não está conectado.", esp));
                return;
            }
            if (!returnHasCable)
            {
                issues.Add(Error(IssueCode.GndReturnNotConnected, AssemblyStep.Connections,
                    "O retorno comum (GND) do sinaleiro ainda não está conectado.", ret));
                return;
            }

            List<string> path = graph.ShortestPath(esp, ret);
            if (path == null)
            {
                issues.Add(Error(IssueCode.GndNotJoined, AssemblyStep.Connections,
                    "O GND da placa ESP32 e o retorno do sinaleiro não estão ligados entre si. Una os dois usando a protoboard.", ret));
            }
            else if (path.Count == 2)
            {
                issues.Add(Error(IssueCode.GndDirect, AssemblyStep.Connections,
                    "O GND está ligado direto ao sinaleiro. O caminho do GND deve passar pela protoboard.", ret));
            }
            else if (!path.Skip(1).Take(path.Count - 2).Any(IsBreadboardNode))
            {
                issues.Add(Error(IssueCode.GndBypassesBreadboard, AssemblyStep.Connections,
                    "O caminho do GND não passa pela protoboard. Ligue o GND da placa a um furo da protoboard e, de lá, ao retorno do sinaleiro.", ret));
            }
        }

        // ---------- Incompatible connections ----------

        private static void CheckNets(Graph graph, List<ValidationIssue> issues)
        {
            foreach (HashSet<string> net in graph.Nets())
            {
                List<string> pins = net.Where(IsEspNode).OrderBy(n => n).ToList();
                List<LedColor> jacks = net.Where(IsJackNode).Select(JackColor).OrderBy(c => (int)c).ToList();
                bool hasReturn = net.Contains(CircuitNames.ReturnNode);
                bool hasGround = pins.Contains(CircuitNames.Esp32GroundNode);

                foreach (string pin in pins.Where(p => !IsKnownPin(p)))
                {
                    issues.Add(Error(IssueCode.UnusedPin, AssemblyStep.Connections,
                        $"O pino {PinLabel(pin)} do ESP32 não é usado neste circuito. Tire o cabo desse pino.", pin));
                }

                for (int i = 0; i < pins.Count; i++)
                {
                    for (int j = i + 1; j < pins.Count; j++)
                        issues.Add(Error(IssueCode.ShortCircuit, AssemblyStep.Connections, ShortMessage(pins[i], pins[j]), pins[i]));
                }

                if (hasReturn && !hasGround)
                {
                    foreach (string pin in pins)
                    {
                        issues.Add(Error(IssueCode.ReturnOnNonGnd, AssemblyStep.Connections,
                            $"O retorno comum (GND) do sinaleiro está ligado ao pino {PinLabel(pin)}, que não é GND.", CircuitNames.ReturnNode));
                    }
                }

                if (jacks.Count >= 2)
                {
                    issues.Add(Error(IssueCode.ResistorJoined, AssemblyStep.Connections,
                        $"Os resistores dos LEDs {JoinColors(jacks)} estão ligados entre si.", CircuitNames.JackNode(jacks[0])));
                }

                foreach (LedColor color in jacks)
                {
                    string subject = CircuitNames.JackNode(color);
                    if (hasGround)
                    {
                        issues.Add(Error(IssueCode.ResistorOnGnd, AssemblyStep.Connections,
                            $"O resistor do LED {color.ToPortuguese()} está ligado ao GND, e o LED nunca acenderia.", subject));
                    }
                    if (pins.Contains(SupplyNode))
                    {
                        issues.Add(Error(IssueCode.ResistorOnSupply, AssemblyStep.Connections,
                            $"O resistor do LED {color.ToPortuguese()} está ligado ao 3V3. O GPIO é que deve controlar o LED.", subject));
                    }
                    if (hasReturn)
                    {
                        issues.Add(Error(IssueCode.ResistorOnReturn, AssemblyStep.Connections,
                            $"O resistor do LED {color.ToPortuguese()} está ligado direto ao retorno (GND) do sinaleiro.", subject));
                    }
                }
            }
        }

        private static string ShortMessage(string a, string b)
        {
            string la = PinLabel(a);
            string lb = PinLabel(b);
            if (a == CircuitNames.Esp32GroundNode || b == CircuitNames.Esp32GroundNode)
            {
                string other = a == CircuitNames.Esp32GroundNode ? lb : la;
                return $"Curto-circuito: o pino {other} está ligado ao GND.";
            }
            if (a == SupplyNode || b == SupplyNode)
            {
                string other = a == SupplyNode ? lb : la;
                return $"Curto-circuito: o pino {other} está ligado ao 3V3.";
            }
            return $"Os pinos {la} e {lb} do ESP32 estão ligados entre si.";
        }

        // ---------- Loose cables ----------

        private static void CheckDanglingCables(CircuitManager circuit, List<ValidationIssue> issues)
        {
            var complete = new HashSet<string>(circuit.Connections.Select(c => c.CableId));
            foreach (string cableId in circuit.OccupiedPoints.Values.Distinct().Where(id => !complete.Contains(id)).OrderBy(id => id))
            {
                issues.Add(new ValidationIssue(IssueCode.DanglingCable, IssueSeverity.Warning, AssemblyStep.Connections,
                    $"O cabo {CircuitNames.CableLabel(cableId)} tem uma ponta solta.", cableId));
            }
        }

        // ---------- Node helpers ----------

        private static ValidationIssue Error(IssueCode code, AssemblyStep step, string message, string subject)
        {
            return new ValidationIssue(code, IssueSeverity.Error, step, message, subject);
        }

        private static bool IsEspNode(string node) => node.StartsWith(Esp32Prefix);

        private static bool IsJackNode(string node) => node.StartsWith(JackPrefix);

        private static bool IsBreadboardNode(string node) => node.StartsWith(BreadboardPrefix);

        private static LedColor JackColor(string node)
        {
            return (LedColor)System.Enum.Parse(typeof(LedColor), node.Substring(JackPrefix.Length));
        }

        private static string PinLabel(string node) => CircuitNames.PinLabel(node.Substring(Esp32Prefix.Length));

        private static bool IsKnownPin(string node)
        {
            return node == SupplyNode
                   || node == CircuitNames.Esp32GroundNode
                   || Colors.Any(c => node == CircuitNames.Esp32Node(CircuitNames.GpioFor(c)));
        }

        private static string JoinColors(List<LedColor> colors)
        {
            List<string> names = colors.Select(c => c.ToPortuguese()).ToList();
            if (names.Count == 1) return names[0];
            return string.Join(", ", names.Take(names.Count - 1)) + " e " + names[names.Count - 1];
        }

        // ---------- Cable graph ----------

        /// <summary>Nodes are electrical nodes and edges are cables that are plugged at both ends.</summary>
        private sealed class Graph
        {
            private readonly Dictionary<string, HashSet<string>> adjacency = new Dictionary<string, HashSet<string>>();

            public Graph(IEnumerable<ConnectionData> cables)
            {
                foreach (ConnectionData cable in cables)
                {
                    Add(cable.NodeA, cable.NodeB);
                    Add(cable.NodeB, cable.NodeA);
                }
            }

            public bool HasCables(string node) => adjacency.ContainsKey(node);

            /// <summary>All nodes joined to this one by cables, including itself.</summary>
            public HashSet<string> NetOf(string start)
            {
                var net = new HashSet<string> { start };
                var queue = new Queue<string>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    if (!adjacency.TryGetValue(queue.Dequeue(), out HashSet<string> neighbors)) continue;
                    foreach (string next in neighbors)
                    {
                        if (net.Add(next)) queue.Enqueue(next);
                    }
                }
                return net;
            }

            /// <summary>Every separate group of nodes joined by cables.</summary>
            public IEnumerable<HashSet<string>> Nets()
            {
                var seen = new HashSet<string>();
                foreach (string node in adjacency.Keys.OrderBy(n => n))
                {
                    if (seen.Contains(node)) continue;
                    HashSet<string> net = NetOf(node);
                    seen.UnionWith(net);
                    yield return net;
                }
            }

            /// <summary>The nodes along the shortest route between two nodes, both included. Null when they are not joined.</summary>
            public List<string> ShortestPath(string from, string to)
            {
                var previous = new Dictionary<string, string> { { from, null } };
                var queue = new Queue<string>();
                queue.Enqueue(from);
                while (queue.Count > 0)
                {
                    string current = queue.Dequeue();
                    if (current == to) break;
                    if (!adjacency.TryGetValue(current, out HashSet<string> neighbors)) continue;
                    foreach (string next in neighbors)
                    {
                        if (previous.ContainsKey(next)) continue;
                        previous[next] = current;
                        queue.Enqueue(next);
                    }
                }

                if (!previous.ContainsKey(to)) return null;
                var path = new List<string>();
                for (string node = to; node != null; node = previous[node]) path.Add(node);
                path.Reverse();
                return path;
            }

            private void Add(string a, string b)
            {
                if (!adjacency.TryGetValue(a, out HashSet<string> set))
                {
                    set = new HashSet<string>();
                    adjacency[a] = set;
                }
                set.Add(b);
            }
        }
    }
}
