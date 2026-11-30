using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace IoTLab.Tests
{
    /// <summary>Phase 2 checks: procedural models, their anchors, proportions and mesh quality.</summary>
    public class Phase2Tests
    {
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
        }

        private T Make<T>(string name, System.Action<T> configure = null) where T : MonoBehaviour
        {
            var go = new GameObject(name);
            created.Add(go);
            var model = go.AddComponent<T>();
            configure?.Invoke(model);
            return model;
        }

        private static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<MeshRenderer>().Where(r => !(r.GetComponent<TextMesh>())).ToArray();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        private static float Mm(float v) => LabScale.Mm(v);

        // ---------- Common rules ----------

        [Test]
        public void AllModels_HaveNoColliders_AndEveryRendererHasMaterialAndMesh()
        {
            var models = new List<GameObject>
            {
                Make<ESP32Model>("esp", m => m.Build()).gameObject,
                Make<LEDModel>("led", m => m.Build()).gameObject,
                Make<ResistorModel>("res", m => m.Build()).gameObject,
                Make<BreadboardModel>("bb", m => m.Build()).gameObject,
                Make<TrafficLightModel>("tl", m => m.Build()).gameObject,
                Make<CableModel>("cab", m => m.Build()).gameObject
            };

            foreach (var model in models)
            {
                Assert.IsEmpty(model.GetComponentsInChildren<Collider>(), model.name + " has colliders (added in the interaction phase)");
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
                {
                    Assert.IsNotNull(r.sharedMaterial, model.name + "/" + r.name);
                    var filter = r.GetComponent<MeshFilter>();
                    if (filter != null) Assert.IsNotNull(filter.sharedMesh, model.name + "/" + r.name);
                }
            }
        }

        [Test]
        public void AllModels_BuildIsIdempotent()
        {
            var esp = Make<ESP32Model>("esp", m => m.Build());
            int before = esp.GetComponentsInChildren<Transform>().Length;
            esp.Build();
            Assert.AreEqual(before, esp.GetComponentsInChildren<Transform>().Length);
        }

        // ---------- ESP32 ----------

        [Test]
        public void Esp32_HasThirtyPins_AndTheFourUsedOnesAreFindable()
        {
            var esp = Make<ESP32Model>("esp", m => m.Build());
            Assert.AreEqual(30, esp.PinNames.Count());
            foreach (var name in new[] { "GPIO25", "GPIO26", "GPIO27", "GND" })
                Assert.IsNotNull(esp.GetPin(name), name);
            Assert.IsNull(esp.GetPin("GPIO99"));
            CollectionAssert.AreEquivalent(new[] { "GPIO25", "GPIO26", "GPIO27", "GND" }, ESP32Model.UsedPins);
        }

        [Test]
        public void Esp32_PinsFollowRealPitchAndOrder()
        {
            var esp = Make<ESP32Model>("esp", m => m.Build());
            Vector3 p25 = esp.GetPin("GPIO25").position;
            Vector3 p26 = esp.GetPin("GPIO26").position;
            Vector3 p27 = esp.GetPin("GPIO27").position;
            Assert.AreEqual(Mm(2.54f), p25.z - p26.z, 1e-5f);
            Assert.AreEqual(Mm(2.54f), p26.z - p27.z, 1e-5f);
            Assert.AreEqual(p25.x, p27.x, 1e-5f);
            // The two rows are 25.4 mm apart.
            Assert.AreEqual(Mm(25.4f), esp.GetPin("GPIO23").position.x - esp.GetPin("EN").position.x, 1e-5f);
        }

        [Test]
        public void Esp32_HasRealisticProportions_AndPinTipsAreAtOrigin()
        {
            var esp = Make<ESP32Model>("esp", m => m.Build());
            Bounds b = BoundsOf(esp.gameObject);
            Assert.AreEqual(0f, b.min.y, 1e-5f);                       // pin tips on the origin plane
            Assert.AreEqual(Mm(51.5f) + Mm(1.3f), b.size.z, Mm(0.2f)); // board plus the USB overhang
            Assert.AreEqual(Mm(28.3f), b.size.x, Mm(0.2f));
        }

        // ---------- LED ----------

        [Test]
        public void Led_AnodeLegIsLongerThanCathodeLeg()
        {
            var led = Make<LEDModel>("led", m => { m.SetColor(LedColor.Green); m.Build(); });
            Assert.Less(led.Anode.position.y, led.Cathode.position.y); // anode tip is lower, so its leg is longer
            Assert.AreEqual(Mm(24f), -led.Anode.position.y, 1e-5f);
            Assert.AreEqual(Mm(21f), -led.Cathode.position.y, 1e-5f);
            Assert.Greater(led.Anode.position.x, led.Cathode.position.x);
            Assert.AreEqual(LedColor.Green, led.LedColor);
        }

        [Test]
        public void Led_HasRealisticSizeAndSeparatedParts()
        {
            var led = Make<LEDModel>("led", m => m.Build());
            Assert.IsNotNull(led.Dome);
            Assert.IsNotNull(led.Body);
            Assert.AreNotSame(led.Dome.gameObject, led.Body.gameObject);
            Bounds b = BoundsOf(led.gameObject);
            Assert.AreEqual(Mm(5.8f), b.size.x, Mm(0.2f));             // flange diameter
            Assert.AreEqual(Mm(8.5f + 24f), b.size.y, Mm(0.2f));       // dome top to anode tip
        }

        [Test]
        public void Led_ColorCannotChangeAfterBuild()
        {
            var led = Make<LEDModel>("led", m => m.Build());
            Assert.Throws<System.InvalidOperationException>(() => led.SetColor(LedColor.Red));
        }

        [Test]
        public void Led_ColorsAreDistinct()
        {
            Assert.AreNotEqual(LedColor.Red.ToColor(), LedColor.Yellow.ToColor());
            Assert.AreNotEqual(LedColor.Yellow.ToColor(), LedColor.Green.ToColor());
        }

        // ---------- Resistor ----------

        [Test]
        public void Resistor_220Ohm_HasRedRedBrownGold()
        {
            CollectionAssert.AreEqual(
                new[] { ResistorBand.Red, ResistorBand.Red, ResistorBand.Brown, ResistorBand.Gold },
                ResistorModel.BandsFor(220));
        }

        [Test]
        public void Resistor_ColorCodeWorksForOtherValues()
        {
            CollectionAssert.AreEqual(new[] { ResistorBand.Brown, ResistorBand.Black, ResistorBand.Red, ResistorBand.Gold }, ResistorModel.BandsFor(1000));
            CollectionAssert.AreEqual(new[] { ResistorBand.Yellow, ResistorBand.Violet, ResistorBand.Black, ResistorBand.Gold }, ResistorModel.BandsFor(47));
            CollectionAssert.AreEqual(new[] { ResistorBand.Brown, ResistorBand.Black, ResistorBand.Brown, ResistorBand.Gold }, ResistorModel.BandsFor(100));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => ResistorModel.BandsFor(5));
        }

        [Test]
        public void Resistor_HasFourBandsAndTwoTerminalsOnOppositeSides()
        {
            var res = Make<ResistorModel>("res", m => m.Build());
            Assert.AreEqual(220, res.Ohms);
            Assert.AreEqual(4, res.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Band_")));
            Assert.Less(res.Terminal1.localPosition.x, 0f);
            Assert.Greater(res.Terminal2.localPosition.x, 0f);
            Assert.AreEqual(Mm(12.7f), res.Terminal2.position.x - res.Terminal1.position.x, 1e-5f);
            // The legs are bent down, so both tips are 6 mm below the body axis.
            Assert.AreEqual(-Mm(ResistorModel.LegDropMm), res.Terminal1.position.y, 1e-5f);
            Assert.AreEqual(-Mm(ResistorModel.LegDropMm), res.Terminal2.position.y, 1e-5f);
        }

        // ---------- Breadboard ----------

        [Test]
        public void Breadboard_Has400HolesAndRealSize()
        {
            var bb = Make<BreadboardModel>("bb", m => m.Build());
            Assert.AreEqual(400, bb.HoleCount);
            var holes = bb.transform.Find("Holes").GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(400 * 4, holes.vertexCount);
            Bounds b = BoundsOf(bb.gameObject);
            Assert.AreEqual(Mm(82.6f), b.size.x, Mm(0.3f));
            Assert.AreEqual(Mm(54.6f), b.size.z, Mm(0.3f));
            Assert.AreEqual(0f, b.min.y, 1e-5f);
        }

        [Test]
        public void Breadboard_HolePositionsFollowThePitch()
        {
            var bb = Make<BreadboardModel>("bb", m => m.Build());
            Assert.AreEqual(Mm(2.54f), bb.GetHolePosition('a', 2).x - bb.GetHolePosition('a', 1).x, 1e-5f);
            Assert.AreEqual(Mm(2.54f), bb.GetHolePosition('a', 1).z - bb.GetHolePosition('b', 1).z, 1e-5f);
            Assert.AreEqual(Mm(7.62f), bb.GetHolePosition('e', 1).z - bb.GetHolePosition('f', 1).z, 1e-5f);
            Assert.AreEqual(bb.TopSurfaceY, bb.GetHolePosition('c', 10).y, 1e-6f);
            // Symmetric about the center.
            Assert.AreEqual(0f, bb.GetHolePosition('a', 1).x + bb.GetHolePosition('a', 30).x, 1e-5f);
            Assert.AreEqual(0f, bb.GetHolePosition('a', 1).z + bb.GetHolePosition('j', 1).z, 1e-5f);
        }

        [Test]
        public void Breadboard_AllHolesAreInsideTheBoard_AndAreUnique()
        {
            var bb = Make<BreadboardModel>("bb", m => m.Build());
            var seen = new HashSet<Vector3>();
            float halfX = Mm(82.6f) * 0.5f;
            float halfZ = Mm(54.6f) * 0.5f;

            void Check(Vector3 p)
            {
                Assert.LessOrEqual(Mathf.Abs(p.x), halfX - Mm(1f));
                Assert.LessOrEqual(Mathf.Abs(p.z), halfZ - Mm(1f));
                Assert.IsTrue(seen.Add(new Vector3(Mathf.Round(p.x * 1e5f), Mathf.Round(p.z * 1e5f), 0)), "duplicate hole " + p);
            }

            foreach (char row in BreadboardModel.RowNames)
                for (int c = 1; c <= BreadboardModel.Columns; c++) Check(bb.GetHolePosition(row, c));
            foreach (BreadboardRail rail in System.Enum.GetValues(typeof(BreadboardRail)))
                for (int i = 0; i < BreadboardModel.RailHoles; i++) Check(bb.GetRailHolePosition(rail, i));
            Assert.AreEqual(400, seen.Count);
        }

        [Test]
        public void Breadboard_RejectsInvalidHoles()
        {
            var bb = Make<BreadboardModel>("bb", m => m.Build());
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bb.GetHolePosition('k', 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bb.GetHolePosition('a', 0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bb.GetHolePosition('a', 31));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => bb.GetRailHolePosition(BreadboardRail.TopPlus, 25));
        }

        [Test]
        public void Breadboard_HasRowAndColumnLabels()
        {
            var bb = Make<BreadboardModel>("bb", m => m.Build());
            var texts = bb.GetComponentsInChildren<TextMesh>().Select(t => t.text).ToList();
            foreach (char row in BreadboardModel.RowNames) CollectionAssert.Contains(texts, row.ToString());
            foreach (var column in new[] { "1", "5", "10", "15", "20", "25", "30" }) CollectionAssert.Contains(texts, column);
        }

        // ---------- Traffic light ----------

        [Test]
        public void TrafficLight_SlotsAreStackedRedYellowGreenAndEvenlySpaced()
        {
            var tl = Make<TrafficLightModel>("tl", m => m.Build());
            float red = tl.GetSlot(LedColor.Red).position.y;
            float yellow = tl.GetSlot(LedColor.Yellow).position.y;
            float green = tl.GetSlot(LedColor.Green).position.y;
            Assert.Greater(red, yellow);
            Assert.Greater(yellow, green);
            Assert.AreEqual(Mm(18f), red - yellow, 1e-5f);
            Assert.AreEqual(Mm(18f), yellow - green, 1e-5f);
            Assert.AreEqual(tl.GetSlot(LedColor.Red).position.x, tl.GetSlot(LedColor.Green).position.x, 1e-6f);
        }

        [Test]
        public void TrafficLight_LedPlacedOnSlotPointsOutOfTheFront()
        {
            var tl = Make<TrafficLightModel>("tl", m => m.Build());
            var slot = tl.GetSlot(LedColor.Red);
            // The LED's up axis (+Y) must point toward -Z, the front.
            Vector3 up = slot.rotation * Vector3.up;
            Assert.AreEqual(-1f, up.z, 1e-5f);
        }

        [Test]
        public void TrafficLight_HasThreeFrontPlatesWithHolesAndThreeHoods()
        {
            var tl = Make<TrafficLightModel>("tl", m => m.Build());
            var names = tl.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            foreach (var color in new[] { "Red", "Yellow", "Green" })
            {
                CollectionAssert.Contains(names, "FrontPlate_" + color);
                CollectionAssert.Contains(names, "Hood_" + color);
            }
        }

        [Test]
        public void TrafficLight_LedFitsTheHole()
        {
            // LED flange radius 2.9 mm must fit the 3.4 mm hole, and the dome must not exceed the hood.
            var plate = ProceduralMeshes.PlateWithRoundHole(Mm(18f), Mm(3.4f), Mm(2f));
            float innermost = plate.vertices.Select(v => new Vector2(v.x, v.y).magnitude).Min();
            Assert.Greater(innermost, Mm(2.9f));
        }

        [Test]
        public void TrafficLight_StandsOnItsBase()
        {
            var tl = Make<TrafficLightModel>("tl", m => m.Build());
            Bounds b = BoundsOf(tl.gameObject);
            Assert.AreEqual(0f, b.min.y, 1e-5f);
            Assert.AreEqual(tl.TotalHeight, b.size.y, Mm(0.5f));
        }

        // ---------- Cable ----------

        [Test]
        public void Cable_PlugsFollowEndpoints()
        {
            var cable = Make<CableModel>("cab", m => { m.SetColor(JumperColor.Green); m.Build(); });
            var a = new Vector3(0.1f, 0.9f, 0.2f);
            var b = new Vector3(0.4f, 0.9f, 0.1f);
            cable.SetEndpoints(a, b);
            Assert.AreEqual(0f, Vector3.Distance(a, cable.TipA.position), 1e-6f);
            Assert.AreEqual(0f, Vector3.Distance(b, cable.TipB.position), 1e-6f);
            Assert.AreEqual(JumperColor.Green, cable.JumperColor);
        }

        [Test]
        public void Cable_WireLengthGrowsWithDistance_AndMeshReachesBothPlugs()
        {
            var cable = Make<CableModel>("cab", m => m.Build());
            cable.SetEndpoints(new Vector3(0, 1, 0), new Vector3(0.1f, 1, 0));
            float shortLength = cable.WireLength;
            cable.SetEndpoints(new Vector3(0, 1, 0), new Vector3(0.5f, 1, 0));
            float longLength = cable.WireLength;
            Assert.Greater(longLength, shortLength);
            Assert.GreaterOrEqual(longLength, 0.5f - 2f * Mm(17f)); // at least the straight distance between plug tops

            Bounds wire = cable.WireMesh.bounds;
            Assert.Greater(wire.max.x, 0.5f - Mm(17f) - 0.01f);
            Assert.Greater(wire.max.y, 1f + Mm(17f)); // starts above the plugs
        }

        [Test]
        public void Cable_CanLieFlat_WithHorizontalPlugs()
        {
            var cable = Make<CableModel>("cab", m => m.Build());
            cable.SetEndpoints(new Vector3(0, 1, 0), Vector3.forward, new Vector3(0.15f, 1, 0), Vector3.forward);
            Assert.AreEqual(1f, cable.TipA.up.z, 1e-5f);
            Bounds wire = cable.WireMesh.bounds;
            Assert.Less(wire.size.y, Mm(5f)); // stays in one horizontal plane (only the wire thickness)
            Assert.GreaterOrEqual(wire.min.z, Mm(17f) - Mm(1f)); // the wire starts after the plug (pin + housing = 17 mm)
            Assert.Greater(wire.size.z, Mm(10f));                // and then bows out as a U
        }

        [Test]
        public void Cable_MeshMovesWithTheObject()
        {
            var cable = Make<CableModel>("cab", m => m.Build());
            cable.SetEndpoints(new Vector3(0, 1, 0), new Vector3(0.2f, 1, 0));
            var wireRenderer = cable.transform.Find("Wire").GetComponent<MeshRenderer>();
            Vector3 centerBefore = wireRenderer.bounds.center;
            // Local-space mesh: moving the parent moves the wire without rebuilding.
            cable.transform.position += new Vector3(1f, 0f, 0f);
            Assert.AreEqual(centerBefore.x + 1f, wireRenderer.bounds.center.x, 1e-4f);
        }

        // ---------- Generated meshes ----------

        [Test]
        public void GeneratedMeshes_AreWellFormed_WindingMatchesNormals()
        {
            var cable = Make<CableModel>("cab", m => m.Build());
            cable.SetEndpoints(new Vector3(0, 1, 0), new Vector3(0.3f, 1, 0.1f));
            var bb = Make<BreadboardModel>("bb", m => m.Build());

            var meshes = new Dictionary<string, Mesh>
            {
                ["plate"] = ProceduralMeshes.PlateWithRoundHole(Mm(18f), Mm(3.4f), Mm(2f)),
                ["tube"] = ProceduralMeshes.Tube(Mm(3.4f), Mm(4.8f), Mm(6f)),
                ["wire"] = cable.WireMesh,
                ["holes"] = bb.transform.Find("Holes").GetComponent<MeshFilter>().sharedMesh
            };

            foreach (var pair in meshes)
            {
                Mesh mesh = pair.Value;
                var v = mesh.vertices;
                var n = mesh.normals;
                var t = mesh.triangles;
                Assert.AreEqual(0, t.Length % 3, pair.Key);
                Assert.AreEqual(v.Length, n.Length, pair.Key);
                foreach (var vertex in v) Assert.IsFalse(float.IsNaN(vertex.x + vertex.y + vertex.z), pair.Key + " has NaN");

                int wrong = 0;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    Vector3 normal = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
                    if (Vector3.Dot(face, normal) <= 0f) wrong++;
                }
                Assert.AreEqual(0, wrong, pair.Key + ": triangles facing away from their normals");
            }
        }

        [Test]
        public void PlateWithHole_RejectsInvalidParameters()
        {
            Assert.Throws<System.ArgumentException>(() => ProceduralMeshes.PlateWithRoundHole(1f, 0.2f, 0.1f, 12));
            Assert.Throws<System.ArgumentException>(() => ProceduralMeshes.PlateWithRoundHole(1f, 0.6f, 0.1f));
            Assert.Throws<System.ArgumentException>(() => ProceduralMeshes.Tube(0.5f, 0.4f, 1f));
        }

        [Test]
        public void GeneratedMeshes_AreSharedBetweenInstances()
        {
            var a = ProceduralMeshes.PlateWithRoundHole(Mm(18f), Mm(3.4f), Mm(2f));
            var b = ProceduralMeshes.PlateWithRoundHole(Mm(18f), Mm(3.4f), Mm(2f));
            Assert.AreSame(a, b);
        }

        // ---------- Spawner ----------

        [Test]
        public void Spawner_PlacesEveryComponentOnTheBenchWithoutOverlap()
        {
            var lab = Make<LabEnvironment>("Lab", e => e.Build());
            var spawner = lab.gameObject.AddComponent<ComponentSpawner>();
            spawner.Spawn();

            Assert.IsNotNull(spawner.Esp32);
            Assert.IsNotNull(spawner.Breadboard);
            Assert.IsNotNull(spawner.TrafficLight);
            Assert.AreEqual(3, spawner.Leds.Count);
            Assert.AreEqual(3, spawner.Resistors.Count);
            Assert.AreEqual(6, spawner.Cables.Count);

            var all = new List<GameObject> { spawner.Esp32.gameObject, spawner.Breadboard.gameObject, spawner.TrafficLight.gameObject };
            all.AddRange(spawner.Leds.Select(l => l.gameObject));
            all.AddRange(spawner.Resistors.Select(r => r.gameObject));
            all.AddRange(spawner.Cables.Select(c => c.gameObject));

            Rect benchArea = Rect.MinMaxRect(-1.2f, -0.5f, 1.2f, 0.5f);
            var boundsList = new List<Bounds>();
            foreach (var go in all)
            {
                Bounds b = BoundsOf(go);
                Assert.AreEqual(lab.BenchSurfaceY, b.min.y, 0.003f, go.name + " is not resting on the bench");
                Assert.IsTrue(benchArea.Contains(new Vector2(b.min.x, b.min.z)) && benchArea.Contains(new Vector2(b.max.x, b.max.z)),
                    go.name + " is outside the bench");
                boundsList.Add(b);
            }

            for (int i = 0; i < boundsList.Count; i++)
                for (int j = i + 1; j < boundsList.Count; j++)
                    Assert.IsFalse(boundsList[i].Intersects(boundsList[j]), $"{all[i].name} overlaps {all[j].name}");
        }

        [Test]
        public void Spawner_LedsAreRedYellowGreen_AndCableColorsFollowTheDocument()
        {
            var lab = Make<LabEnvironment>("Lab", e => e.Build());
            var spawner = lab.gameObject.AddComponent<ComponentSpawner>();
            spawner.Spawn();

            CollectionAssert.AreEqual(new[] { LedColor.Red, LedColor.Yellow, LedColor.Green }, spawner.Leds.Select(l => l.LedColor));
            CollectionAssert.AreEqual(
                new[] { JumperColor.Red, JumperColor.Black, JumperColor.Black, JumperColor.Yellow, JumperColor.Orange, JumperColor.Green },
                spawner.Cables.Select(c => c.JumperColor));
            Assert.IsTrue(spawner.Resistors.All(r => r.Ohms == 220));

            int before = lab.GetComponentsInChildren<Transform>().Length;
            spawner.Spawn();
            Assert.AreEqual(before, lab.GetComponentsInChildren<Transform>().Length);
        }
    }
}
