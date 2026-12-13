using UnityEngine;

namespace Core
{
    /// <summary>
    /// Applies mobile-optimised runtime settings at startup.
    /// Runs before all other scripts (ExecutionOrder -100).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class AppStartup : MonoBehaviour
    {
        [Header("Target Frame Rate")]
        [Tooltip("Target frame rate for Android. 60 is recommended for the Realme P1 Pro 5G.")]
        [SerializeField] private int targetFrameRate = 60;

        [Header("Cameras")]
        [Tooltip("Normal exploration camera (VR_Camera). Will have its far clip optimised.")]
        [SerializeField] private Camera normalCamera;

        [Tooltip("Left eye stereo camera.")]
        [SerializeField] private Camera leftEyeCamera;

        [Tooltip("Right eye stereo camera.")]
        [SerializeField] private Camera rightEyeCamera;

        [SerializeField] private float cameraFarClip = 200f;

        private void Awake()
        {
            // ── Frame rate ─────────────────────────────────────────────────────
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount  = 0; // vSync is managed by Android display

            // ── Screen orientation ─────────────────────────────────────────────
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // ── Camera far clip optimisation ───────────────────────────────────
            SetCameraFarClip(normalCamera,   cameraFarClip);
            SetCameraFarClip(leftEyeCamera,  cameraFarClip);
            SetCameraFarClip(rightEyeCamera, cameraFarClip);

            // ── Physics optimisation ───────────────────────────────────────────
            // City environment is static — no need to auto-sync transform changes
            Physics.autoSyncTransforms = false;

            // Increase fixed timestep slightly to reduce physics overhead
            // (CharacterController uses Update, not FixedUpdate, so this is safe)
            Time.fixedDeltaTime = 0.025f; // 40Hz physics (default is 50Hz / 0.02)
        }

        private static void SetCameraFarClip(Camera cam, float far)
        {
            if (cam != null)
            {
                cam.farClipPlane = far;
                cam.layerCullSpherical = true;
            }
        }
    }
}
