using UnityEngine;

namespace EnvironmentSystem
{
    /// <summary>
    /// Controls a continuous day/night lighting cycle using a directional light.
    /// Cycle: sunrise → noon → sunset → night → sunrise (configurable duration).
    /// </summary>
    public class DayNightCycleController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Light sunLight;

        [Header("Cycle Settings")]
        [SerializeField] private float cycleDuration = 480f; // Four minutes per half-cycle
        [SerializeField] private bool isRunning = false;

        [Header("Sun Rotation")]
        [Tooltip("Axis around which the sun rotates (east-west).")]
        [SerializeField] private Vector3 rotationAxis = new Vector3(1f, 0f, 0.3f);

        [Header("Lighting")]
        [SerializeField] private Color sunriseColor = new Color(1f, 0.65f, 0.35f);
        [SerializeField] private Color noonColor = new Color(1f, 0.96f, 0.9f);
        [SerializeField] private Color sunsetColor = new Color(1f, 0.45f, 0.2f);
        [SerializeField] private Color nightColor = new Color(0.08f, 0.08f, 0.15f);
        [SerializeField] private float maxIntensity = 1.5f;
        [SerializeField] private float minIntensity = 0.05f;

        // Runtime
        private Material nightSky, daytimeSky;
        private float cycleTime = 0f; // 0..1 normalized (0.0 = Morning / Daylight)
        private Color originalAmbient;
        private float originalAmbientIntensity;

        /// <summary>Normalized daylight factor (0 = deep night, 1 = bright noon).</summary>
        public float CurrentDayFactor { get; private set; } = 0.85f;

        /// <summary>Normalized 8-minute cycle position (0..1).</summary>
        public float CurrentCycleTime => cycleTime;

        private void Awake()
        {
            if (sunLight == null)
                sunLight = GetComponent<Light>();

            daytimeSky = RenderSettings.skybox;
            var shader = Resources.Load<Shader>("NightSky");
            if (shader) nightSky = new Material(shader);
            originalAmbient = RenderSettings.ambientLight;
            originalAmbientIntensity = RenderSettings.ambientIntensity;

            // Immediately initialize in Morning / Daylight state on frame 1
            cycleTime = 0f;
            ApplyLighting(cycleTime);
        }

        private void Start()
        {
            // Ensure first frame of the environment displays morning lighting
            ApplyLighting(cycleTime);

            if (!isRunning)
            {
                StartCycle();
            }
        }

        /// <summary>
        /// Configure from an EnvironmentProfile.
        /// </summary>
        public void Configure(EnvironmentProfile profile)
        {
            if (profile == null) return;

            cycleDuration = profile.dayNightCycleDuration;
            sunriseColor = profile.sunriseColor;
            noonColor = profile.noonColor;
            sunsetColor = profile.sunsetColor;
            nightColor = profile.nightColor;
            maxIntensity = profile.maxSunIntensity;
            minIntensity = profile.minSunIntensity;

            // Start in morning state
            cycleTime = 0f;
            ApplyLighting(cycleTime);
        }

        public void StartCycle()
        {
            isRunning = true;
            cycleTime = 0f; // Starts in morning (Minute 0)
            ApplyLighting(cycleTime);
        }

        public void StopCycle()
        {
            isRunning = false;
            RenderSettings.skybox = daytimeSky;

            // Reset to morning/noon lighting
            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                sunLight.intensity = 1.0f;
                sunLight.color = Color.white;
            }

            RenderSettings.ambientLight = originalAmbient;
            RenderSettings.ambientIntensity = originalAmbientIntensity;
        }

        private void OnDestroy()
        {
            if (nightSky && RenderSettings.skybox == nightSky) RenderSettings.skybox = daytimeSky;
            if (nightSky) Destroy(nightSky);
        }

        private void Update()
        {
            if (!isRunning || sunLight == null) return;

            // Advance cycle (8-minute total duration)
            cycleTime += Time.deltaTime / cycleDuration;
            if (cycleTime >= 1f) cycleTime -= 1f;

            ApplyLighting(cycleTime);
        }

        /// <summary>
        /// Applies lighting across the 8-minute cycle:
        /// - First 4 minutes (t = 0.0 to 0.5): Morning / Daylight progression.
        /// - Next 4 minutes (t = 0.5 to 1.0): Evening / Night progression.
        /// </summary>
        private void ApplyLighting(float t)
        {
            // ── Day / Night Factor (Smooth progression) ──────────────────────
            // First 4 minutes (t: 0.0 → 0.5) = Morning (0.0), Peak Noon (0.25), Afternoon (0.50)
            // Next 4 minutes (t: 0.5 → 1.0) = Sunset (0.55), Night / Midnight (0.75), Pre-dawn (0.95)
            float dayFactor;
            Color sunColor;

            if (t <= 0.50f)
            {
                // DAYLIGHT PHASE (First 4 minutes)
                if (t < 0.25f)
                {
                    // Morning → Noon (t: 0.0 → 0.25)
                    float progress = t / 0.25f;
                    dayFactor = Mathf.Lerp(0.85f, 1.0f, progress);
                    sunColor = Color.Lerp(sunriseColor, noonColor, Mathf.SmoothStep(0f, 1f, progress));
                }
                else
                {
                    // Noon → Late Afternoon (t: 0.25 → 0.50)
                    float progress = (t - 0.25f) / 0.25f;
                    dayFactor = Mathf.Lerp(1.0f, 0.75f, progress);
                    sunColor = Color.Lerp(noonColor, sunsetColor, progress);
                }
            }
            else
            {
                // EVENING / NIGHT PHASE (Next 4 minutes)
                if (t < 0.65f)
                {
                    // Sunset → Dusk (t: 0.50 → 0.65)
                    float progress = (t - 0.50f) / 0.15f;
                    dayFactor = Mathf.SmoothStep(0.75f, 0f, progress);
                    sunColor = Color.Lerp(sunsetColor, nightColor, progress);
                }
                else if (t < 0.85f)
                {
                    // Deep Night (t: 0.65 → 0.85)
                    dayFactor = 0f;
                    sunColor = nightColor;
                }
                else
                {
                    // Night → Early Dawn transition (t: 0.85 → 1.0)
                    float progress = (t - 0.85f) / 0.15f;
                    dayFactor = Mathf.SmoothStep(0f, 0.85f, progress);
                    sunColor = Color.Lerp(nightColor, sunriseColor, progress);
                }
            }

            CurrentDayFactor = dayFactor;
            if (nightSky)
            {
                bool night = t >= .5f;
                nightSky.SetFloat("_Night", Mathf.SmoothStep(0, 1, Mathf.Sin((t - .5f) * 2 * Mathf.PI)));
                RenderSettings.skybox = night ? nightSky : daytimeSky;
            }

            // ── Sun Rotation ─────────────────────────────────────────────────
            // At t = 0.0 (Morning), sun angle is ~35° above horizon in the east
            // Rotates smoothly 360° across the full 8-minute cycle
            float sunAngle = (t * 360f) + 35f;
            sunLight.transform.rotation = Quaternion.AngleAxis(sunAngle, rotationAxis.normalized);

            // ── Sun Intensity ────────────────────────────────────────────────
            sunLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, dayFactor);
            sunLight.color = sunColor;

            // ── Ambient Lighting ─────────────────────────────────────────────
            Color ambientColor = Color.Lerp(nightColor * 0.35f, noonColor * 0.45f, dayFactor);
            RenderSettings.ambientLight = ambientColor;
            RenderSettings.ambientIntensity = Mathf.Lerp(0.35f, 1.0f, dayFactor);
        }
    }
}
