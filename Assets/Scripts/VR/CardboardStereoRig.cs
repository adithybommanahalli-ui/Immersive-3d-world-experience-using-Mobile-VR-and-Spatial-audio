using UnityEngine;

namespace VRMode
{
    /// <summary>
    /// Google Cardboard compatible stereoscopic camera rig for mobile VR.
    /// Manages independent Left Eye and Right Eye cameras with physical IPD separation,
    /// split-screen viewport layout, and optional polynomial barrel distortion correction.
    ///
    /// DISTORTION PATH: Creates a compositor camera that uses Camera.onPostRender +
    /// Graphics.Blit to composite both eye RenderTextures through the distortion shader.
    /// This avoids URP's RawImage / OnRenderImage incompatibilities.
    ///
    /// NO-DISTORTION PATH: Direct split-screen viewport rendering via camera.rect.
    /// </summary>
    public class CardboardStereoRig : MonoBehaviour
    {
        [Header("Cameras")]
        [Tooltip("Camera rendering the left eye view.")]
        [SerializeField] private Camera leftEyeCamera;

        [Tooltip("Camera rendering the right eye view.")]
        [SerializeField] private Camera rightEyeCamera;

        [Header("Stereoscopic Settings")]
        [Tooltip("Interpupillary distance in meters (nominal 0.064m = 64mm).")]
        [Range(0.04f, 0.08f)]
        [SerializeField] private float ipd = 0.064f;

        [Tooltip("Field of view for Cardboard lenses.")]
        [Range(60f, 100f)]
        [SerializeField] private float fieldOfView = 80f;

        [Header("Cardboard Lens Distortion")]
        [Tooltip("Enable Cardboard polynomial barrel distortion shader.")]
        [SerializeField] private bool enableLensDistortion = false;

        [Tooltip("Material using the Cardboard/CardboardDistortion shader.")]
        [SerializeField] private Material distortionMaterial;

        // Runtime state
        private RenderTexture leftRT;
        private RenderTexture rightRT;
        private bool isStereoActive = false;

        // Compositor GameObject + camera for distortion path
        private GameObject compositorGO;
        private Camera compositorCamera;

        public bool IsStereoActive => isStereoActive;
        public float IPD => ipd;

        private void Awake()
        {
            SetupCameras();
        }

        private void OnDestroy()
        {
            DestroyCompositor();
            ReleaseRenderTextures();
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Public API
        // ─────────────────────────────────────────────────────────────────────────

        public void SetupCameras()
        {
            if (leftEyeCamera == null || rightEyeCamera == null) return;

            // Physical stereo baseline / IPD offset
            leftEyeCamera.transform.localPosition  = new Vector3(-ipd * 0.5f, 0f, 0f);
            leftEyeCamera.transform.localRotation  = Quaternion.identity;

            rightEyeCamera.transform.localPosition = new Vector3(ipd * 0.5f, 0f, 0f);
            rightEyeCamera.transform.localRotation = Quaternion.identity;

            leftEyeCamera.fieldOfView  = fieldOfView;
            rightEyeCamera.fieldOfView = fieldOfView;

            // Exactly one AudioListener on the stereo rig
            EnsureOneAudioListener(leftEyeCamera, rightEyeCamera);
        }

        public void ActivateStereo(bool active)
        {
            isStereoActive = active;

            if (leftEyeCamera == null || rightEyeCamera == null) return;

            var leftListener = leftEyeCamera.GetComponent<AudioListener>();

            if (active)
            {
                SetupCameras();

                if (enableLensDistortion && distortionMaterial != null)
                {
                    ActivateDistortionPath();
                }
                else
                {
                    ActivateSplitScreenPath();
                }

                leftEyeCamera.enabled  = true;
                rightEyeCamera.enabled = true;
                if (leftListener != null) leftListener.enabled = true;
            }
            else
            {
                DestroyCompositor();
                ReleaseRenderTextures();

                // Restore cameras to full-screen (disabled while in normal mode)
                leftEyeCamera.rect  = new Rect(0f, 0f, 1f, 1f);
                rightEyeCamera.rect = new Rect(0f, 0f, 1f, 1f);
                leftEyeCamera.enabled  = false;
                rightEyeCamera.enabled = false;
                if (leftListener != null) leftListener.enabled = false;
            }
        }

        public void SetIPD(float newIpd)
        {
            ipd = Mathf.Clamp(newIpd, 0.04f, 0.08f);
            SetupCameras();
        }

        // ─────────────────────────────────────────────────────────────────────────
        // Private helpers
        // ─────────────────────────────────────────────────────────────────────────

        private void ActivateSplitScreenPath()
        {
            // No RenderTextures needed — cameras write directly to half-screen viewports
            ReleaseRenderTextures();
            DestroyCompositor();

            leftEyeCamera.targetTexture  = null;
            leftEyeCamera.rect           = new Rect(0.0f, 0.0f, 0.5f, 1.0f);

            rightEyeCamera.targetTexture = null;
            rightEyeCamera.rect          = new Rect(0.5f, 0.0f, 0.5f, 1.0f);
        }

        private void ActivateDistortionPath()
        {
            // Eye RenderTextures: half screen-width each at full height
            int eyeWidth  = Mathf.Max(Screen.width / 2, 480);
            int eyeHeight = Mathf.Max(Screen.height,    480);

            CreateEyeRenderTextures(eyeWidth, eyeHeight);

            leftEyeCamera.targetTexture  = leftRT;
            leftEyeCamera.rect           = new Rect(0f, 0f, 1f, 1f);

            rightEyeCamera.targetTexture = rightRT;
            rightEyeCamera.rect          = new Rect(0f, 0f, 1f, 1f);

            // Push textures into the distortion material
            distortionMaterial.SetTexture("_LeftTex",  leftRT);
            distortionMaterial.SetTexture("_RightTex", rightRT);

            // Create a compositor camera that runs AFTER the two eye cameras and
            // blits the composited result to the screen via Graphics.Blit.
            CreateCompositorCamera();
        }

        /// <summary>
        /// Creates a lightweight camera whose sole job is to composite the two eye
        /// RenderTextures onto the screen through the distortion material.
        /// It renders last (depth 2) and uses Camera.onPostRender for the blit.
        /// </summary>
        private void CreateCompositorCamera()
        {
            DestroyCompositor();

            compositorGO = new GameObject("StereoCompositor");
            compositorGO.transform.SetParent(transform, false);

            compositorCamera = compositorGO.AddComponent<Camera>();
            compositorCamera.clearFlags       = CameraClearFlags.Nothing;
            compositorCamera.cullingMask      = 0;          // render nothing from the scene
            compositorCamera.depth            = 2;          // after L (0) and R (1) eye cameras
            compositorCamera.allowHDR         = false;
            compositorCamera.allowMSAA        = false;
            compositorCamera.targetTexture    = null;       // outputs to screen

            // Subscribe to post-render callback — fires every frame after this camera renders
            Camera.onPostRender += OnCompositorPostRender;
        }

        private void DestroyCompositor()
        {
            if (compositorCamera != null)
            {
                Camera.onPostRender -= OnCompositorPostRender;
                compositorCamera = null;
            }

            if (compositorGO != null)
            {
                if (Application.isPlaying)
                    Destroy(compositorGO);
                else
                    DestroyImmediate(compositorGO);
                compositorGO = null;
            }
        }

        private void OnCompositorPostRender(Camera cam)
        {
            if (cam != compositorCamera) return;
            if (distortionMaterial == null || leftRT == null || rightRT == null) return;

            // Composite both eye RTs through the distortion shader onto the screen
            // Graphics.Blit renders a full-screen quad using the given material.
            Graphics.Blit(leftRT, null as RenderTexture, distortionMaterial);
        }

        private void CreateEyeRenderTextures(int width, int height)
        {
            ReleaseRenderTextures();

            leftRT = new RenderTexture(width, height, 24, RenderTextureFormat.Default);
            leftRT.antiAliasing = 2;
            leftRT.Create();

            rightRT = new RenderTexture(width, height, 24, RenderTextureFormat.Default);
            rightRT.antiAliasing = 2;
            rightRT.Create();
        }

        private void ReleaseRenderTextures()
        {
            if (leftEyeCamera  != null) leftEyeCamera.targetTexture  = null;
            if (rightEyeCamera != null) rightEyeCamera.targetTexture = null;

            SafeDestroy(leftRT);  leftRT  = null;
            SafeDestroy(rightRT); rightRT = null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private static void EnsureOneAudioListener(Camera primary, Camera secondary)
        {
            var pl = primary.GetComponent<AudioListener>();
            if (pl == null) pl = primary.gameObject.AddComponent<AudioListener>();
            pl.enabled = false;

            var sl = secondary.GetComponent<AudioListener>();
            if (sl != null) sl.enabled = false;
        }
    }
}
