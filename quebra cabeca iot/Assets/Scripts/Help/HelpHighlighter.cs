using System.Collections.Generic;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Shows in the 3D lab what the current help step points at. Each <see cref="HelpTarget"/> gets a beacon: a glowing
    /// ball that pulses above the object, joined to it by a thin line. A target that is a snap point also gets its
    /// place outlined. Beacons have no colliders, so they never get in the way of picking things up.
    /// It owns no help logic. It only draws what <see cref="HelpManager"/> asks for.
    /// </summary>
    public class HelpHighlighter : MonoBehaviour
    {
        private const float BallRadius = 0.006f;
        private const float LineRadius = 0.0012f;
        private const float PulseHertz = 1.6f;
        private const float PulseAmount = 0.3f;
        private const float GlowIntensity = 1.8f;

        private sealed class Beacon
        {
            public GameObject Root;
            public Transform Ball;
            public Transform Line;
            public Renderer BallRenderer;
            public Renderer LineRenderer;
            public Transform Anchor;
            public float Lift;
        }

        private readonly List<Beacon> beacons = new List<Beacon>();
        private readonly List<SnapPoint> outlined = new List<SnapPoint>();
        private HelpManager help;
        private int activeCount;

        /// <summary>How many beacons are showing now.</summary>
        public int ActiveBeaconCount => activeCount;

        /// <summary>Starts following a help manager. Call it once.</summary>
        public void Bind(HelpManager manager)
        {
            Unbind();
            help = manager;
            help.Changed += Rebuild;
            Rebuild();
        }

        private void Unbind()
        {
            if (help == null) return;
            help.Changed -= Rebuild;
            help = null;
            ClearOutlines();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        /// <summary>Makes the beacons and outlines match the targets of the current step.</summary>
        private void Rebuild()
        {
            ClearOutlines();
            IReadOnlyList<HelpTarget> targets = help.Targets;

            for (int i = 0; i < targets.Count; i++)
            {
                HelpTarget target = targets[i];
                if (i == beacons.Count) beacons.Add(CreateBeacon());
                Configure(beacons[i], target);

                if (target.Snap != null)
                {
                    target.Snap.SetHelpHighlight(true);
                    outlined.Add(target.Snap);
                }
            }

            for (int i = targets.Count; i < beacons.Count; i++) beacons[i].Root.SetActive(false);
            activeCount = targets.Count;
            PositionBeacons();
        }

        private void ClearOutlines()
        {
            foreach (SnapPoint snap in outlined)
            {
                if (snap != null) snap.SetHelpHighlight(false);
            }
            outlined.Clear();
        }

        private void LateUpdate()
        {
            PositionBeacons();
        }

        /// <summary>The target objects can move (the user carries them), so the beacons follow every frame.</summary>
        private void PositionBeacons()
        {
            float pulse = 1f + PulseAmount * Mathf.Sin(Time.unscaledTime * PulseHertz * Mathf.PI * 2f);

            for (int i = 0; i < activeCount; i++)
            {
                Beacon beacon = beacons[i];
                if (beacon.Anchor == null)
                {
                    beacon.Root.SetActive(false);
                    continue;
                }
                beacon.Root.transform.position = beacon.Anchor.position + Vector3.up * beacon.Lift;
                beacon.Ball.localScale = Vector3.one * (BallRadius * 2f * pulse);
            }
        }

        private Beacon CreateBeacon()
        {
            var root = new GameObject("Beacon");
            root.transform.SetParent(transform, false);
            Material material = MaterialFactory.GetGlowing(SnapPoint.HelpColor, GlowIntensity);

            GameObject ball = ProceduralShapes.Sphere("Ball", root.transform, Vector3.zero, BallRadius, material);
            GameObject line = ProceduralShapes.Cylinder("Line", root.transform, Vector3.zero, LineRadius, 1f, material);

            return new Beacon
            {
                Root = root,
                Ball = ball.transform,
                Line = line.transform,
                BallRenderer = ball.GetComponent<Renderer>(),
                LineRenderer = line.GetComponent<Renderer>()
            };
        }

        private static void Configure(Beacon beacon, HelpTarget target)
        {
            beacon.Anchor = target.Anchor;
            beacon.Lift = target.Lift;
            beacon.Root.name = "Beacon_" + target.Label;

            // The line reaches from the ball down to the anchor. The built-in cylinder is 2 units tall.
            beacon.Line.localScale = new Vector3(LineRadius * 2f, target.Lift * 0.5f, LineRadius * 2f);
            beacon.Line.localPosition = new Vector3(0f, -target.Lift * 0.5f, 0f);

            Material material = MaterialFactory.GetGlowing(target.Color, GlowIntensity);
            beacon.BallRenderer.sharedMaterial = material;
            beacon.LineRenderer.sharedMaterial = material;
            beacon.Root.SetActive(true);
        }
    }
}
