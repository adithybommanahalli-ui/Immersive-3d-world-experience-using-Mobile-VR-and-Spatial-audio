using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using MobileControls;
using VRMode;
using Core;

namespace EnvironmentSystem
{
    /// <summary>
    /// Master environment lifecycle manager. Handles:
    /// - Discovering available EnvironmentProfiles
    /// - Loading/instantiating selected environments
    /// - Configuring colliders, player spawn, and environment systems
    /// - Cleanup when switching environments
    /// 
    /// CAMERA POLICY: The physical ARCore camera (AR Session + XR Origin) is ONLY
    /// activated when the user enters VR Mode. It is never activated during normal
    /// exploration mode. Call SetCameraActive() from XRModeManager when switching.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class EnvironmentManager : MonoBehaviour
    {
        [Header("Environment Database")]
        [Tooltip("All available environment profiles. Populated by editor tool or manually.")]
        [SerializeField] private List<EnvironmentProfile> environments = new List<EnvironmentProfile>();

        [Header("Scene References")]
        [Tooltip("Transform under which environment models are instantiated.")]
        [SerializeField] private Transform environmentParent;

        [Tooltip("The Player transform with CharacterController.")]
        [SerializeField] private Transform playerTransform;

        [Tooltip("The VR_Camera (normal mode camera).")]
        [SerializeField] private Camera normalCamera;

        [Tooltip("The XRModeManager handling Normal/VR switching.")]
        [SerializeField] private XRModeManager xrModeManager;

        [Tooltip("The PlayerExplorationController for movement.")]
        [SerializeField] private PlayerExplorationController playerController;

        [Tooltip("The directional light used as the sun.")]
        [SerializeField] private Light directionalLight;

        [Header("AR Core & Camera Lifecycle")]
        [Tooltip("The AR Session managing device camera tracking.")]
        [SerializeField] private UnityEngine.XR.ARFoundation.ARSession arSession;

        [Tooltip("The XR Origin GameObject containing the AR Camera.")]
        [SerializeField] private GameObject xrOrigin;

        [Header("Runtime State")]
        [SerializeField] private int currentEnvironmentIndex = -1;

        // Active environment instance
        private GameObject currentEnvironmentInstance;
        private DayNightCycleController dayNightController;
        private bool isLoading = false;

        // Singleton access for XRModeManager to call SetCameraActive
        public static EnvironmentManager Instance { get; private set; }

        // Events
        public event Action OnEnvironmentLoadStarted;
        public event Action<float> OnEnvironmentLoadProgress;
        public event Action<EnvironmentProfile> OnEnvironmentLoaded;
        public event Action OnEnvironmentUnloaded;
        public event Action<string> OnEnvironmentLoadFailed;

        // Public accessors
        public IReadOnlyList<EnvironmentProfile> Environments => environments;
        public int CurrentEnvironmentIndex => currentEnvironmentIndex;
        public EnvironmentProfile CurrentProfile =>
            currentEnvironmentIndex >= 0 && currentEnvironmentIndex < environments.Count
                ? environments[currentEnvironmentIndex]
                : null;
        public bool IsLoading => isLoading;

        private void Awake()
        {
            // Singleton
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            if (environmentParent == null)
            {
                var go = new GameObject("EnvironmentParent");
                environmentParent = go.transform;
            }

            // Find DayNightCycleController or create one
            dayNightController = FindAnyObjectByType<DayNightCycleController>();
            if (dayNightController == null && directionalLight != null)
            {
                dayNightController = directionalLight.gameObject.AddComponent<DayNightCycleController>();
            }
        }

        private void Start()
        {
            if (arSession == null)
                arSession = FindAnyObjectByType<UnityEngine.XR.ARFoundation.ARSession>(FindObjectsInactive.Include);
            if (xrOrigin == null)
            {
                var o = GameObject.Find("XR Origin");
                if (o != null) xrOrigin = o;
            }

            // CRITICAL: Camera is ALWAYS off at startup.
            // It will only be enabled when the user enters VR mode via XRModeManager.
            SetCameraActive(false);
        }

        /// <summary>
        /// Powers the physical ARCore camera on or off.
        /// ONLY called by XRModeManager when entering/exiting VR mode.
        /// Normal exploration never needs the ARCore camera.
        /// </summary>
        public void SetCameraActive(bool active)
        {
            if (arSession != null)
            {
                arSession.enabled = active;
                var inputMgr = arSession.GetComponent<UnityEngine.XR.ARFoundation.ARInputManager>();
                if (inputMgr != null)
                {
                    inputMgr.enabled = active;
                }
                arSession.gameObject.SetActive(active);
            }
            if (xrOrigin != null)
            {
                xrOrigin.SetActive(active);
            }
            // Ensure Player is ALWAYS active regardless of AR camera state
            if (playerTransform != null && !playerTransform.gameObject.activeSelf)
            {
                playerTransform.gameObject.SetActive(true);
            }
            Debug.Log($"[EnvironmentManager] ARCore camera active = {active}");
        }

        /// <summary>
        /// Load an environment by index. Unloads the current environment first.
        /// </summary>
        public void LoadEnvironment(int index)
        {
            if (isLoading) return;
            if (index < 0 || index >= environments.Count)
            {
                OnEnvironmentLoadFailed?.Invoke($"Invalid environment index: {index}");
                return;
            }

            StartCoroutine(LoadEnvironmentCoroutine(index));
        }

        /// <summary>
        /// Unload the current environment and return to menu state.
        /// Turns camera OFF since user is back on the menu.
        /// </summary>
        public void UnloadCurrentEnvironment()
        {
            if (isLoading) return;

            // Switch to normal mode if in VR (which will turn camera off via XRModeManager)
            if (xrModeManager != null && xrModeManager.CurrentMode == XRModeManager.AppMode.VR)
            {
                xrModeManager.EnterNormalMode();
            }

            // Stop day/night cycle
            if (dayNightController != null)
            {
                dayNightController.StopCycle();
            }

            // Destroy environment instance
            if (currentEnvironmentInstance != null)
            {
                Destroy(currentEnvironmentInstance);
                currentEnvironmentInstance = null;
            }

            currentEnvironmentIndex = -1;

            // Ensure camera is OFF when returning to menu
            SetCameraActive(false);

            // Clean up memory
            StartCoroutine(CleanupMemory());

            OnEnvironmentUnloaded?.Invoke();
        }

        private IEnumerator LoadEnvironmentCoroutine(int index)
        {
            isLoading = true;
            OnEnvironmentLoadStarted?.Invoke();

            // NOTE: Camera is NOT activated here. It stays off during exploration.
            // Camera only turns on when user enters VR mode via XRModeManager.EnterVRMode().

            EnvironmentProfile profile = environments[index];

            // Step 1: Validate prefab
            if (profile.prefab == null)
            {
                isLoading = false;
                OnEnvironmentLoadFailed?.Invoke($"Environment '{profile.displayName}' has no prefab assigned.");
                yield break;
            }

            OnEnvironmentLoadProgress?.Invoke(0.1f);
            yield return null;

            // Step 2: Unload current environment
            if (currentEnvironmentInstance != null)
            {
                Destroy(currentEnvironmentInstance);
                currentEnvironmentInstance = null;
                yield return null;
            }

            OnEnvironmentLoadProgress?.Invoke(0.2f);

            // Step 3: Clean up memory from previous environment
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();

            OnEnvironmentLoadProgress?.Invoke(0.3f);
            yield return null;

            // Step 4: Instantiate the environment
            try
            {
                currentEnvironmentInstance = Instantiate(profile.prefab, environmentParent);
                currentEnvironmentInstance.name = $"Environment_{profile.displayName}";
            }
            catch (Exception e)
            {
                isLoading = false;
                OnEnvironmentLoadFailed?.Invoke($"Failed to instantiate '{profile.displayName}': {e.Message}");
                yield break;
            }

            OnEnvironmentLoadProgress?.Invoke(0.5f);
            yield return null;

            // Step 5: Apply transform configuration
            ApplyEnvironmentTransform(profile);

            OnEnvironmentLoadProgress?.Invoke(0.6f);
            yield return null;

            // Step 6: Generate colliders — MUST complete before spawning player
            if (profile.autoGenerateColliders)
            {
                yield return StartCoroutine(GenerateColliders(profile));
            }

            // Step 6b: Wait TWO extra frames to ensure physics engine processes all new colliders
            yield return null;
            yield return null;

            OnEnvironmentLoadProgress?.Invoke(0.75f);

            // Step 7: Position the player AFTER all colliders are ready
            yield return StartCoroutine(SpawnPlayerCoroutine(profile));

            OnEnvironmentLoadProgress?.Invoke(0.85f);
            yield return null;

            // Step 8: Configure camera
            ConfigureCamera(profile);

            // Step 9: Set up day/night cycle
            if (dayNightController != null)
            {
                dayNightController.Configure(profile);
                dayNightController.StartCycle();
            }

            OnEnvironmentLoadProgress?.Invoke(0.95f);
            yield return null;

            // Step 10: Apply water and wind animations
            ApplyEnvironmentAnimations(profile);

            // Step 11: Mark as loaded
            currentEnvironmentIndex = index;
            isLoading = false;

            OnEnvironmentLoadProgress?.Invoke(1f);
            OnEnvironmentLoaded?.Invoke(profile);

            Debug.Log($"[EnvironmentManager] Loaded '{profile.displayName}' successfully.");
        }

        private void ApplyEnvironmentTransform(EnvironmentProfile profile)
        {
            if (currentEnvironmentInstance == null) return;

            Transform t = currentEnvironmentInstance.transform;
            t.localPosition = profile.environmentOffset;
            t.localRotation = Quaternion.Euler(0f, profile.environmentYRotation, 0f);
            t.localScale = Vector3.one * profile.environmentScale;

            // Make all children static for batching
            SetStaticRecursive(currentEnvironmentInstance);
        }

        private void SetStaticRecursive(GameObject go)
        {
            go.isStatic = true;
            for (int i = 0; i < go.transform.childCount; i++)
            {
                SetStaticRecursive(go.transform.GetChild(i).gameObject);
            }
        }

        /// <summary>
        /// Generates MeshColliders on all significant geometry in the environment.
        /// Also supports SkinnedMeshRenderer by generating colliders or baked meshes.
        /// Processes in batches to avoid hitching. Volume threshold uses world-space
        /// renderer bounds to correctly handle models where local pivot is at origin.
        /// </summary>
        private IEnumerator GenerateColliders(EnvironmentProfile profile)
        {
            if (currentEnvironmentInstance == null) yield break;

            // Find all Renderers (MeshRenderer and SkinnedMeshRenderer)
            Renderer[] renderers = currentEnvironmentInstance.GetComponentsInChildren<Renderer>(true);
            int processed = 0;
            int batchSize = 40; // Process colliders in larger batches for faster loading

            foreach (Renderer rend in renderers)
            {
                if (rend == null) continue;

                // Skip if already has any collider
                if (rend.GetComponent<Collider>() != null) continue;

                // Skip excluded objects by keyword
                string objName = rend.gameObject.name.ToLowerInvariant();
                bool excluded = false;
                foreach (string keyword in profile.colliderExcludeKeywords)
                {
                    if (!string.IsNullOrEmpty(keyword) && objName.Contains(keyword.ToLowerInvariant()))
                    {
                        excluded = true;
                        break;
                    }
                }
                if (excluded) continue;

                Mesh meshToCollide = null;
                MeshFilter mf = rend.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    meshToCollide = mf.sharedMesh;
                }
                else if (rend is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    meshToCollide = smr.sharedMesh;
                }

                if (meshToCollide == null) continue;

                // Use WORLD-SPACE renderer bounds so GLB models with pivot at origin
                // are correctly evaluated
                Bounds wb = rend.bounds;
                float volume = wb.size.x * wb.size.y * wb.size.z;

                // Skip trivial geometry (< ~1 cm³ in world space)
                if (volume < 0.0001f) continue;

                // Add non-convex mesh collider for static geometry
                MeshCollider mc = rend.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = meshToCollide;
                mc.convex = false;

                processed++;

                // Yield every batch to prevent frame spikes
                if (processed % batchSize == 0)
                {
                    yield return null;
                }
            }

            Debug.Log($"[EnvironmentManager] Added {processed} mesh colliders to '{profile.displayName}'.");
        }

        /// <summary>
        /// Spawns the player on a valid ground surface using multi-direction raycasting.
        /// Tries multiple candidate positions to robustly find ground geometry.
        /// </summary>
        private IEnumerator SpawnPlayerCoroutine(EnvironmentProfile profile)
        {
            if (playerTransform == null) yield break;

            CharacterController cc = playerTransform.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            // Reset player vertical velocity before spawning
            if (playerController != null)
            {
                playerController.ResetVerticalVelocity();
            }

            Vector3 finalSpawnPos = FindGroundSpawnPosition(profile);

            playerTransform.position = finalSpawnPos;
            playerTransform.rotation = Quaternion.Euler(0f, profile.spawnYRotation, 0f);

            // Wait two frames before re-enabling CharacterController so physics is settled
            yield return null;
            yield return null;

            if (cc != null) cc.enabled = true;

            Debug.Log($"[EnvironmentManager] Spawned player at {finalSpawnPos} for '{profile.displayName}'.");
        }

        /// <summary>
        /// Find a solid ground spawn position using raycasts from multiple heights.
        /// Returns best position with player standing on the surface.
        /// </summary>
        private Vector3 FindGroundSpawnPosition(EnvironmentProfile profile)
        {
            // Candidate horizontal positions to try (center + offset positions)
            Vector3 baseXZ = new Vector3(profile.spawnPosition.x, 0f, profile.spawnPosition.z);
            Vector3[] horizontalCandidates = new Vector3[]
            {
                baseXZ,
                baseXZ + new Vector3(2f, 0f, 0f),
                baseXZ + new Vector3(-2f, 0f, 0f),
                baseXZ + new Vector3(0f, 0f, 2f),
                baseXZ + new Vector3(0f, 0f, -2f),
                baseXZ + new Vector3(5f, 0f, 0f),
                baseXZ + new Vector3(-5f, 0f, 0f),
                baseXZ + new Vector3(0f, 0f, 5f),
                baseXZ + new Vector3(0f, 0f, -5f),
            };

            // Try raycasting from multiple heights covering elevated, normal, and subterranean models
            float[] startHeights = new float[] { 600f, 400f, 300f, 150f, 50f, 20f, 5f, 0f, -5f, -20f, -100f };

            foreach (Vector3 xz in horizontalCandidates)
            {
                foreach (float startY in startHeights)
                {
                    Vector3 rayOrigin = new Vector3(xz.x, startY, xz.z);
                    // Cast a long ray downward
                    if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 800f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        // Found ground surface! Stand slightly above the hit point
                        Vector3 spawnPos = hit.point + Vector3.up * 0.15f;
                        return spawnPos;
                    }
                }
            }

            // Fallback: use profile spawn position directly
            Vector3 fallback = profile.spawnPosition;
            Debug.LogWarning($"[EnvironmentManager] No ground found by raycast for '{profile.displayName}'. Using fallback spawn at {fallback}.");
            return fallback;
        }

        private void ConfigureCamera(EnvironmentProfile profile)
        {
            if (normalCamera != null)
            {
                normalCamera.farClipPlane = profile.farClipPlane;
                normalCamera.enabled = true;
            }

            QualitySettings.shadowDistance = profile.shadowDistance;
        }

        private void ApplyEnvironmentAnimations(EnvironmentProfile profile)
        {
            if (currentEnvironmentInstance == null) return;

            // Apply water animation
            if (profile.hasWater)
            {
                WaterAnimator waterAnimator = currentEnvironmentInstance.GetComponent<WaterAnimator>();
                if (waterAnimator == null)
                    waterAnimator = currentEnvironmentInstance.AddComponent<WaterAnimator>();
                waterAnimator.Initialize(profile.waterKeywords);
            }

            // Apply wind animation
            if (profile.hasVegetation)
            {
                WindAnimator windAnimator = currentEnvironmentInstance.GetComponent<WindAnimator>();
                if (windAnimator == null)
                    windAnimator = currentEnvironmentInstance.AddComponent<WindAnimator>();
                windAnimator.Initialize(profile.vegetationKeywords);
            }
        }

        private IEnumerator CleanupMemory()
        {
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor-only: Populate the environments list from discovered profiles.
        /// </summary>
        [ContextMenu("Refresh Environment List")]
        public void RefreshEnvironmentList()
        {
            environments.Clear();
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:EnvironmentProfile");
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<EnvironmentProfile>(path);
                if (profile != null)
                    environments.Add(profile);
            }
            Debug.Log($"[EnvironmentManager] Found {environments.Count} environment profiles.");
        }
#endif
    }
}
