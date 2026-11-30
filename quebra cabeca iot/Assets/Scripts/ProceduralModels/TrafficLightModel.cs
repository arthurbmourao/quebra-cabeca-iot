using System;
using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Procedural 3D model of the traffic light structure: base, pole and a vertical housing with three round compartments.
    /// Red is on top, yellow in the middle and green at the bottom. The front faces -Z (toward the user).
    /// The housing is open at the back, so each LED is pushed in from behind with its dome through the front hole.
    /// The front plates and hoods are generated meshes (see <see cref="ProceduralMeshes"/>).
    /// On the base there are three resistor positions (one per LED color), each with a colored jack for a jumper cable,
    /// and a GND post that is the common return of the LEDs.
    /// The origin is the center of the bottom of the base. Real size: housing 22 x 58 x 20 mm.
    /// </summary>
    public class TrafficLightModel : MonoBehaviour
    {
        // Dimensions in real millimeters.
        private const float BaseWidth = 40f;
        private const float BaseDepth = 44f;
        private const float BaseHeight = 4f;
        private const float PoleRadius = 3f;
        private const float PoleHeight = 30f;
        private const float CellSize = 18f;
        private const float WallThickness = 2f;
        private const float HousingDepth = 20f;
        private const float PlateThickness = 2f;
        private const float HoleRadius = 3.4f;
        private const float HoodOuterRadius = 4.8f;
        private const float HoodLength = 6f;
        private const float JackX = 13.5f;

        /// <summary>Z position of each resistor row on the base (red is the closest to the user).</summary>
        private static float RowZ(LedColor color)
        {
            switch (color)
            {
                case LedColor.Red: return -20f;
                case LedColor.Yellow: return -14f;
                default: return -8f;
            }
        }

        private readonly Dictionary<LedColor, Transform> slots = new Dictionary<LedColor, Transform>();
        private readonly Dictionary<LedColor, Transform> resistorPoses = new Dictionary<LedColor, Transform>();
        private readonly Dictionary<LedColor, Transform> resistorJacks = new Dictionary<LedColor, Transform>();

        public bool IsBuilt { get; private set; }

        /// <summary>
        /// Anchor at the top of the GND post on the base. All installed LED cathodes are wired to this common return.
        /// </summary>
        public Transform ReturnTerminal { get; private set; }

        /// <summary>
        /// Anchor where an LED belongs: at the back face of the front plate, with the LED's up axis (+Y)
        /// pointing out of the front. Placing an LED's origin on this anchor, with the same rotation, installs it.
        /// </summary>
        public Transform GetSlot(LedColor color)
        {
            return Get(slots, color);
        }

        /// <summary>
        /// Anchor where the resistor of this LED belongs: the resistor origin (body axis) goes here,
        /// with the resistor axis along X. Its legs touch the base 6.35 mm to each side.
        /// </summary>
        public Transform GetResistorPose(LedColor color)
        {
            return Get(resistorPoses, color);
        }

        /// <summary>Anchor of the jack where a jumper cable connects to the free end of this LED's resistor.</summary>
        public Transform GetResistorJack(LedColor color)
        {
            return Get(resistorJacks, color);
        }

        /// <summary>Height of the whole structure in meters.</summary>
        public float TotalHeight => LabScale.Mm(BaseHeight + PoleHeight + 3f * CellSize + 2f * WallThickness);

        private static Transform Get(Dictionary<LedColor, Transform> map, LedColor color)
        {
            if (!map.TryGetValue(color, out var anchor))
                throw new InvalidOperationException("The traffic light was not built yet.");
            return anchor;
        }

        private void Awake()
        {
            Build();
        }

        public void Build()
        {
            if (IsBuilt) return;
            IsBuilt = true;

            var baseMat = MaterialFactory.Get(new Color(0.35f, 0.36f, 0.38f), 0.3f, 0.4f);
            var metal = MaterialFactory.Get(new Color(0.6f, 0.62f, 0.66f), 0.9f, 0.55f);
            var housingMat = MaterialFactory.Get(new Color(0.12f, 0.13f, 0.14f), 0.1f, 0.35f);

            ProceduralShapes.Box("Base", transform, V(0, BaseHeight * 0.5f, 0), V(BaseWidth, BaseHeight, BaseDepth), baseMat);
            ProceduralShapes.Cylinder("Pole", transform, V(0, BaseHeight + PoleHeight * 0.5f, 0),
                LabScale.Mm(PoleRadius), LabScale.Mm(PoleHeight), metal);

            BuildReturnPost(metal);
            BuildResistorPositions();
            BuildHousing(housingMat);
        }

        private void BuildReturnPost(Material metal)
        {
            // Common return (GND) terminal: a small post at the back of the base.
            const float postX = 13f;
            const float postZ = 14f;
            const float postHeight = 8f;
            ProceduralShapes.Cylinder("ReturnPost", transform, V(postX, BaseHeight + postHeight * 0.5f, postZ),
                LabScale.Mm(1.2f), LabScale.Mm(postHeight), metal);
            ProceduralShapes.Cylinder("ReturnCap", transform, V(postX, BaseHeight + postHeight + 0.5f, postZ),
                LabScale.Mm(1.9f), LabScale.Mm(1f), MaterialFactory.Get(new Color(0.1f, 0.1f, 0.12f), 0f, 0.4f));
            ProceduralLabel.Create("ReturnLabel", transform, V(postX, BaseHeight + 0.1f, postZ - 5.5f), "GND",
                LabScale.Mm(2.6f), Color.white);

            var anchor = new GameObject("ReturnTerminal").transform;
            anchor.SetParent(transform, false);
            anchor.localPosition = V(postX, BaseHeight + postHeight + 1f, postZ);
            ReturnTerminal = anchor;
        }

        private void BuildResistorPositions()
        {
            var padMat = MaterialFactory.Get(new Color(0.05f, 0.05f, 0.06f), 0f, 0.3f);
            float legOffset = ResistorModel.LegSpanMm * 0.5f;

            foreach (LedColor color in new[] { LedColor.Red, LedColor.Yellow, LedColor.Green })
            {
                float z = RowZ(color);
                var tint = MaterialFactory.Get(color.ToColor() * 0.7f, 0f, 0.4f);

                // Colored strip under the resistor and the two holes for its legs.
                ProceduralShapes.Box($"RowStrip_{color}", transform, V(0, BaseHeight + 0.05f, z), V(2f * legOffset + 4f, 0.1f, 1.2f), tint);
                ProceduralShapes.Box($"LegPadA_{color}", transform, V(-legOffset, BaseHeight + 0.15f, z), V(1.8f, 0.3f, 1.8f), padMat);
                ProceduralShapes.Box($"LegPadB_{color}", transform, V(legOffset, BaseHeight + 0.15f, z), V(1.8f, 0.3f, 1.8f), padMat);

                // Jack for the jumper cable, painted with the LED color.
                ProceduralShapes.Box($"Jack_{color}", transform, V(JackX, BaseHeight + 0.15f, z), V(3f, 0.3f, 3f), tint);
                ProceduralShapes.Box($"JackHole_{color}", transform, V(JackX, BaseHeight + 0.32f, z), V(1.4f, 0.1f, 1.4f), padMat);

                var pose = new GameObject($"ResistorPose_{color}").transform;
                pose.SetParent(transform, false);
                pose.localPosition = V(0, BaseHeight + ResistorModel.LegDropMm, z);
                resistorPoses[color] = pose;

                var jack = new GameObject($"ResistorJack_{color}").transform;
                jack.SetParent(transform, false);
                jack.localPosition = V(JackX, BaseHeight + 0.35f, z);
                resistorJacks[color] = jack;
            }
        }

        private void BuildHousing(Material housingMat)
        {
            float innerHeight = 3f * CellSize;
            float outerWidth = CellSize + 2f * WallThickness;
            float outerHeight = innerHeight + 2f * WallThickness;
            float centerY = BaseHeight + PoleHeight + outerHeight * 0.5f;

            var housing = new GameObject("Housing").transform;
            housing.SetParent(transform, false);
            housing.localPosition = V(0, centerY, 0);

            // Walls: top, bottom, left and right. The back stays open.
            ProceduralShapes.Box("WallTop", housing, V(0, innerHeight * 0.5f + WallThickness * 0.5f, 0),
                V(outerWidth, WallThickness, HousingDepth), housingMat);
            ProceduralShapes.Box("WallBottom", housing, V(0, -innerHeight * 0.5f - WallThickness * 0.5f, 0),
                V(outerWidth, WallThickness, HousingDepth), housingMat);
            ProceduralShapes.Box("WallLeft", housing, V(-CellSize * 0.5f - WallThickness * 0.5f, 0, 0),
                V(WallThickness, innerHeight, HousingDepth), housingMat);
            ProceduralShapes.Box("WallRight", housing, V(CellSize * 0.5f + WallThickness * 0.5f, 0, 0),
                V(WallThickness, innerHeight, HousingDepth), housingMat);

            float plateCenterZ = -HousingDepth * 0.5f + PlateThickness * 0.5f;
            float plateBackZ = -HousingDepth * 0.5f + PlateThickness;
            float hoodCenterZ = -HousingDepth * 0.5f - HoodLength * 0.5f;

            Mesh plate = ProceduralMeshes.PlateWithRoundHole(LabScale.Mm(CellSize), LabScale.Mm(HoleRadius),
                LabScale.Mm(PlateThickness));
            Mesh hood = ProceduralMeshes.Tube(LabScale.Mm(HoleRadius), LabScale.Mm(HoodOuterRadius), LabScale.Mm(HoodLength));

            // Red on top, yellow in the middle, green at the bottom.
            var order = new[] { LedColor.Red, LedColor.Yellow, LedColor.Green };
            for (int i = 0; i < order.Length; i++)
            {
                LedColor color = order[i];
                float cellY = (1 - i) * CellSize;

                var plateObject = new GameObject($"FrontPlate_{color}");
                plateObject.transform.SetParent(housing, false);
                plateObject.transform.localPosition = V(0, cellY, plateCenterZ);
                plateObject.AddComponent<MeshFilter>().sharedMesh = plate;
                plateObject.AddComponent<MeshRenderer>().sharedMaterial = housingMat;

                // The hood tint tells the user which color belongs in this compartment.
                var hoodMat = MaterialFactory.Get(color.ToColor() * 0.55f, 0f, 0.4f);
                var hoodObject = new GameObject($"Hood_{color}");
                hoodObject.transform.SetParent(housing, false);
                hoodObject.transform.localPosition = V(0, cellY, hoodCenterZ);
                hoodObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // tube axis Y -> -Z
                hoodObject.AddComponent<MeshFilter>().sharedMesh = hood;
                hoodObject.AddComponent<MeshRenderer>().sharedMaterial = hoodMat;

                var slot = new GameObject($"Slot_{color}").transform;
                slot.SetParent(housing, false);
                slot.localPosition = V(0, cellY, plateBackZ);
                slot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                slots[color] = slot;
            }
        }

        private static Vector3 V(float x, float y, float z) => LabScale.Mm(x, y, z);
    }
}
