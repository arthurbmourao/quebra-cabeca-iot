using UnityEngine;
using UnityEngine.Rendering;

namespace IoTLab
{
    /// <summary>
    /// Sets up lighting for the lab: ambient light, one shadow-casting directional light
    /// (reused from the scene if present) and one spot light over the bench.
    /// Kept deliberately small for WebGL: a single shadow caster, no baked data, no extra shadows.
    /// </summary>
    public class LabLighting : MonoBehaviour
    {
        [SerializeField] private LabEnvironment environment;

        [Header("Sun (directional)")]
        [SerializeField] private Color sunColor = new Color(1f, 0.96f, 0.9f);
        [SerializeField] private float sunIntensity = 0.8f;
        [SerializeField] private Vector3 sunEuler = new Vector3(50f, -30f, 0f);

        [Header("Bench spot")]
        [SerializeField] private Color spotColor = new Color(1f, 0.97f, 0.92f);
        [SerializeField] private float spotIntensity = 6f;
        [SerializeField] private float spotHeightAboveBench = 1.6f;
        [SerializeField] private float spotAngle = 110f;

        /// <summary>The light created for the bench. Null until Apply has run.</summary>
        public Light BenchSpot { get; private set; }

        private void Start()
        {
            Apply();
        }

        /// <summary>Configures ambient light, the sun and the bench spot. Safe to call more than once.</summary>
        public void Apply()
        {
            if (environment == null) environment = FindAnyObjectByType<LabEnvironment>();
            ApplyAmbient();
            ConfigureSun();
            if (BenchSpot == null) CreateBenchSpot();
        }

        private void ApplyAmbient()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.44f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.25f, 0.27f);
        }

        private void ConfigureSun()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var candidate in FindObjectsByType<Light>())
                {
                    if (candidate.type == LightType.Directional) { sun = candidate; break; }
                }
            }

            if (sun == null)
            {
                var go = new GameObject("Sun");
                go.transform.SetParent(transform, false);
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(sunEuler);
        }

        private void CreateBenchSpot()
        {
            Vector3 position = new Vector3(0f, 2.5f, 0f);
            if (environment != null && environment.BenchSurface != null)
                position = environment.BenchSurface.position + Vector3.up * spotHeightAboveBench;

            var go = new GameObject("BenchSpot");
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            BenchSpot = go.AddComponent<Light>();
            BenchSpot.type = LightType.Spot;
            BenchSpot.color = spotColor;
            BenchSpot.intensity = spotIntensity;
            BenchSpot.range = 6f;
            BenchSpot.spotAngle = spotAngle;
            BenchSpot.shadows = LightShadows.None; // extra shadows are costly in WebGL
        }
    }
}
