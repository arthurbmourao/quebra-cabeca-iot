using System;
using UnityEngine;

namespace IoTLab
{
    /// <summary>Colors of the resistor bands. The numeric value is the digit it represents (Gold and Silver are special).</summary>
    public enum ResistorBand
    {
        Black = 0,
        Brown = 1,
        Red = 2,
        Orange = 3,
        Yellow = 4,
        Green = 5,
        Blue = 6,
        Violet = 7,
        Gray = 8,
        White = 9,
        Gold = 10,
        Silver = 11
    }

    /// <summary>
    /// Procedural 3D model of an axial 1/4 W resistor: a cylindrical body with rounded ends, color bands and two metal leads.
    /// The bands follow the standard color code for the configured value (220 ohm = red, red, brown, gold).
    /// The leads are bent down like on an installed resistor, so it stands on its leg tips.
    /// The body axis is X, centered on the origin. <see cref="Terminal1"/> is at -X and <see cref="Terminal2"/> at +X,
    /// 12.7 mm apart, and both tips are <see cref="LegDropMm"/> below the body axis.
    /// Set the value with <see cref="SetOhms"/> before <see cref="Build"/>.
    /// </summary>
    public class ResistorModel : MonoBehaviour
    {
        public const int DefaultOhms = 220;

        private const float BodyLength = 6.3f;
        private const float BodyRadius = 1.2f;
        private const float LeadThickness = 0.5f;

        /// <summary>Distance between the two terminal tips, in real millimeters (5 breadboard pitches).</summary>
        public const float LegSpanMm = 12.7f;

        /// <summary>How far the bent legs reach below the body axis, in real millimeters.</summary>
        public const float LegDropMm = 6f;

        [SerializeField] private int ohms = DefaultOhms;

        public bool IsBuilt { get; private set; }

        public int Ohms => ohms;

        /// <summary>Anchor at the tip of the lead on the -X side.</summary>
        public Transform Terminal1 { get; private set; }

        /// <summary>Anchor at the tip of the lead on the +X side.</summary>
        public Transform Terminal2 { get; private set; }

        public void SetOhms(int value)
        {
            if (IsBuilt) throw new InvalidOperationException("The resistance cannot change after Build.");
            if (value < 10) throw new ArgumentOutOfRangeException(nameof(value), "Only values from 10 ohm up are supported.");
            ohms = value;
        }

        /// <summary>
        /// Four-band color code for a resistance: first digit, second digit, multiplier and tolerance (always gold, 5 percent).
        /// </summary>
        public static ResistorBand[] BandsFor(int value)
        {
            if (value < 10) throw new ArgumentOutOfRangeException(nameof(value), "Only values from 10 ohm up are supported.");

            int exponent = 0;
            int significant = value;
            while (significant >= 100)
            {
                significant /= 10;
                exponent++;
            }

            return new[]
            {
                (ResistorBand)(significant / 10),
                (ResistorBand)(significant % 10),
                (ResistorBand)exponent,
                ResistorBand.Gold
            };
        }

        public static Color ToColor(ResistorBand band)
        {
            switch (band)
            {
                case ResistorBand.Black: return new Color(0.05f, 0.05f, 0.05f);
                case ResistorBand.Brown: return new Color(0.4f, 0.2f, 0.07f);
                case ResistorBand.Red: return new Color(0.85f, 0.1f, 0.1f);
                case ResistorBand.Orange: return new Color(1f, 0.5f, 0.05f);
                case ResistorBand.Yellow: return new Color(1f, 0.9f, 0.1f);
                case ResistorBand.Green: return new Color(0.1f, 0.65f, 0.2f);
                case ResistorBand.Blue: return new Color(0.1f, 0.25f, 0.85f);
                case ResistorBand.Violet: return new Color(0.5f, 0.15f, 0.7f);
                case ResistorBand.Gray: return new Color(0.5f, 0.5f, 0.5f);
                case ResistorBand.White: return new Color(0.95f, 0.95f, 0.95f);
                case ResistorBand.Gold: return new Color(0.85f, 0.65f, 0.15f);
                default: return new Color(0.75f, 0.75f, 0.78f);
            }
        }

        private void Awake()
        {
            Build();
        }

        public void Build()
        {
            if (IsBuilt) return;
            IsBuilt = true;

            var bodyMat = MaterialFactory.Get(new Color(0.82f, 0.72f, 0.5f), 0f, 0.35f);
            var metal = MaterialFactory.Get(new Color(0.75f, 0.77f, 0.8f), 0.95f, 0.7f);

            // Body and the two slightly wider ends.
            var body = ProceduralShapes.Cylinder("Body", transform, Vector3.zero, M(BodyRadius), M(BodyLength - 2f), bodyMat);
            body.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (float side in new[] { -1f, 1f })
            {
                var end = ProceduralShapes.Cylinder(side < 0f ? "EndA" : "EndB", transform,
                    V(side * (BodyLength * 0.5f - 0.5f), 0, 0), M(BodyRadius + 0.2f), M(1f), bodyMat);
                end.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            // Three value bands close together on one side and the tolerance band on the other.
            ResistorBand[] bands = BandsFor(ohms);
            float[] bandX = { -1.9f, -1.0f, -0.1f, 1.7f };
            for (int i = 0; i < bands.Length; i++)
            {
                var bandMat = MaterialFactory.Get(ToColor(bands[i]), 0f, 0.4f);
                var band = ProceduralShapes.Cylinder($"Band_{i}", transform, V(bandX[i], 0, 0),
                    M(BodyRadius + 0.05f), M(0.55f), bandMat);
                band.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            // Leads: a short horizontal piece out of each end, then a leg bent down.
            float tipX = LegSpanMm * 0.5f;
            float horizontal = tipX - BodyLength * 0.5f;
            float horizontalCenter = BodyLength * 0.5f + horizontal * 0.5f;
            foreach (float side in new[] { -1f, 1f })
            {
                string tag = side < 0f ? "1" : "2";
                ProceduralShapes.Box($"Lead{tag}", transform, V(side * horizontalCenter, 0, 0),
                    V(horizontal + LeadThickness, LeadThickness, LeadThickness), metal);
                ProceduralShapes.Box($"Leg{tag}", transform, V(side * tipX, -LegDropMm * 0.5f, 0),
                    V(LeadThickness, LegDropMm, LeadThickness), metal);
            }

            Terminal1 = CreateAnchor("Terminal1", V(-tipX, -LegDropMm, 0));
            Terminal2 = CreateAnchor("Terminal2", V(tipX, -LegDropMm, 0));
        }
        private Transform CreateAnchor(string anchorName, Vector3 localPosition)
        {
            var t = new GameObject(anchorName).transform;
            t.SetParent(transform, false);
            t.localPosition = localPosition;
            return t;
        }

        private static float M(float mm) => LabScale.Mm(mm);

        private static Vector3 V(float x, float y, float z) => LabScale.Mm(x, y, z);
    }
}
