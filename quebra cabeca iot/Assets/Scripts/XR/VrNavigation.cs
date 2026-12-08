using System;
using System.Linq;
using UnityEngine;

namespace IoTLab
{
    /// <summary>A place to stand in the lab and the direction to face there.</summary>
    public readonly struct StationPose
    {
        /// <summary>A point on the floor, where the head should be.</summary>
        public readonly Vector3 Position;

        /// <summary>The direction to look, in degrees around the vertical axis. 0 looks toward +Z and 90 toward +X.</summary>
        public readonly float Yaw;

        public StationPose(Vector3 position, float yaw)
        {
            Position = position;
            Yaw = yaw;
        }

        /// <summary>The horizontal direction the pose faces.</summary>
        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
    }

    /// <summary>
    /// The places the user can jump to: at the bench, and at the lab computer. Each one is a comfortable standing spot, close to
    /// what the user works on, so that nobody needs a big room or a long walk. Both are also where the user starts.
    /// </summary>
    public static class VrStations
    {
        /// <summary>How far the head stays from the edge of the body of the bench. The bench is in reach and the whole top is in view.</summary>
        public const float BenchGap = 0.40f;

        /// <summary>How far in front of the program screen the user stands. The screen then fills a comfortable part of the view.</summary>
        public const float ComputerDistance = 1.15f;

        /// <summary>The spot in front of the bench, facing it.</summary>
        public static StationPose Bench(LabEnvironment environment)
        {
            // The body of the bench is the blocked volume that contains the middle of its top.
            Bounds bench = environment.BlockedVolumes.FirstOrDefault(v => v.Contains(new Vector3(0f, 0.1f, 0f)));
            float z = bench.size == Vector3.zero
                ? environment.CameraStartPosition.z
                : bench.min.z - VrLocomotion.BodyRadius - BenchGap;
            return new StationPose(new Vector3(0f, 0f, z), 0f);
        }

        /// <summary>The spot in front of the program screen, facing it. False when the room has no computer.</summary>
        public static bool TryComputer(Transform screen, out StationPose pose)
        {
            pose = default;
            if (screen == null) return false;

            // The panel floats 0.3 m in front of the screen (see LabBootstrap), and the user stands in front of the panel.
            Vector3 into = Vector3.ProjectOnPlane(screen.forward, Vector3.up).normalized;
            Vector3 stand = screen.position + into * (ComputerDistance + 0.3f);
            stand.y = 0f;
            float yaw = Mathf.Atan2(-into.x, -into.z) * Mathf.Rad2Deg;
            pose = new StationPose(stand, yaw);
            return true;
        }
    }

    /// <summary>
    /// What the VR panel can ask the lab to do about moving around. Every part is optional: a part that is null is left out of the
    /// panel. In the headset all of them exist. In the Editor without a headset only the two jumps exist.
    /// </summary>
    public sealed class VrNavigation
    {
        public Action GoToBench;
        public Action GoToComputer;

        /// <summary>Text for the button that changes how the user moves: "Teleporte" or "Contínuo".</summary>
        public Func<string> MovementLabel;
        public Action ToggleMovement;

        /// <summary>Text for the button that changes the posture: "Em pé" or "Sentado".</summary>
        public Func<string> PostureLabel;
        public Action TogglePosture;
    }
}
