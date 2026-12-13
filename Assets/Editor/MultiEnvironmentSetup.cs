using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using EnvironmentSystem;
using Core;
using MobileControls;
using VRMode;

namespace EditorTools
{
    /// <summary>
    /// One-click editor tool that:
    /// 1. Discovers all GLB files in Assets/
    /// 2. Creates EnvironmentProfile ScriptableObjects for each
    /// 3. Sets up the scene with EnvironmentManager, EnvironmentUI, AppBootstrap
    /// 4. Removes the hardcoded environment prefab instance
    /// 5. Wires all references
    /// </summary>
    [InitializeOnLoad]
    public class MultiEnvironmentSetup : EditorWindow
    {
        private const string AutoRunKey = "MultiEnvSetup_AutoRun_Done_v4";

        static MultiEnvironmentSetup()
        {
            EditorApplication.delayCall += AutoRunOnce;
        }

        private static void AutoRunOnce()
        {
            if (!EditorPrefs.GetBool(AutoRunKey, false))
            {
                EditorPrefs.SetBool(AutoRunKey, true);
                Debug.Log("[Setup] Auto-running MultiEnvironmentSetup on project load...");
                ExecuteSetupStatic(false);
            }
        }

        [MenuItem("Tools/Run Multi-Environment Setup Now")]
        public static void RunFromMenu()
        {
            ExecuteSetupStatic(true);
        }

        [MenuItem("Tools/Setup Multi-Environment Window")]
        public static void ShowWindow()
        {
            GetWindow<MultiEnvironmentSetup>("Multi-Environment Setup");
        }

        private bool removeExistingEnv = true;
        private bool generateProfiles = true;
        private bool setupScene = true;

        private void OnGUI()
        {
            GUILayout.Label("Multi-Environment VR Project Setup", EditorStyles.boldLabel);
            GUILayout.Space(10);

            removeExistingEnv = EditorGUILayout.Toggle("Remove Hardcoded Environment", removeExistingEnv);
            generateProfiles = EditorGUILayout.Toggle("Generate Environment Profiles", generateProfiles);
            setupScene = EditorGUILayout.Toggle("Setup Scene Components", setupScene);

            GUILayout.Space(20);

            if (GUILayout.Button("Run Full Setup", GUILayout.Height(40)))
            {
                ExecuteSetupStatic(true);
            }

            GUILayout.Space(10);
            EditorGUILayout.HelpBox(
                "This tool will:\n" +
                "• Find all .glb files in Assets/\n" +
                "• Create EnvironmentProfile ScriptableObjects\n" +
                "• Add EnvironmentManager, EnvironmentUI, AppBootstrap to the scene\n" +
                "• Wire all component references\n" +
                "• Save the scene",
                MessageType.Info);
        }

        public static void ExecuteSetupStatic(bool showDialog)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Multi-Environment Setup");

            GenerateEnvironmentProfiles();
            SetupSceneComponents();
            RemoveHardcodedEnvironment();

            // Save scene
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log("[Setup] ✅ Multi-Environment setup complete! Scene saved.");
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Setup Complete",
                    "Multi-environment project setup is complete.\n\n" +
                    "• Environment profiles created in Assets/ScriptableObjects/Environments/\n" +
                    "• Scene components added and wired\n" +
                    "• Ready for testing in Play Mode or Android Build",
                    "OK");
            }
        }

        // ──────────────────────────────────────────────────────────────────
        // Profile Generation
        // ──────────────────────────────────────────────────────────────────

        public static void GenerateEnvironmentProfiles()
        {
            string profileDir = "Assets/ScriptableObjects/Environments";
            if (!AssetDatabase.IsValidFolder("Assets/ScriptableObjects"))
                AssetDatabase.CreateFolder("Assets", "ScriptableObjects");
            if (!AssetDatabase.IsValidFolder(profileDir))
                AssetDatabase.CreateFolder("Assets/ScriptableObjects", "Environments");

            // Look on disk for all .glb and .gltf files
            var glbFiles = Directory.GetFiles("Assets", "*.glb", SearchOption.AllDirectories);
            var gltfFiles = Directory.GetFiles("Assets", "*.gltf", SearchOption.AllDirectories);

            var allFiles = new List<string>(glbFiles);
            allFiles.AddRange(gltfFiles);

            int profileCount = 0;

            foreach (string filePath in allFiles)
            {
                string path = filePath.Replace("\\", "/");
                string fileName = Path.GetFileNameWithoutExtension(path);
                string profilePath = $"{profileDir}/{fileName}_Profile.asset";

                // Load existing profile or create a new one
                EnvironmentProfile profile = AssetDatabase.LoadAssetAtPath<EnvironmentProfile>(profilePath);
                bool isNew = (profile == null);
                if (isNew)
                {
                    profile = ScriptableObject.CreateInstance<EnvironmentProfile>();
                }

                // Load the GLB as a prefab
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

                profile.displayName = BeautifyName(fileName);
                profile.description = $"Explore the {profile.displayName} environment in 3D.";
                profile.glbFileName = Path.GetFileName(path);
                profile.prefab = prefab;

                // Calculate bounds if prefab is available
                if (prefab != null)
                {
                    ConfigureProfileFromPrefab(profile, prefab, fileName);
                }

                if (isNew)
                {
                    AssetDatabase.CreateAsset(profile, profilePath);
                }
                else
                {
                    EditorUtility.SetDirty(profile);
                }

                profileCount++;
                Debug.Log($"[Setup] Configured profile: {profile.displayName} → {profilePath}");
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Setup] Generated/Updated {profileCount} environment profiles.");
        }

        private static void ConfigureProfileFromPrefab(EnvironmentProfile profile, GameObject prefab, string fileName)
        {
            // Calculate combined bounds from Renderers
            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds combinedBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combinedBounds.Encapsulate(renderers[i].bounds);
            }

            float maxDimension = Mathf.Max(combinedBounds.size.x, combinedBounds.size.y, combinedBounds.size.z);
            float minY = combinedBounds.min.y;

            // Detect water and vegetation from mesh/material names
            bool hasWater = false, hasVeg = false;
            string[] waterKw = { "water", "river", "lake", "pond", "fountain", "stream", "sea", "ocean" };
            string[] vegKw = { "tree", "leaf", "grass", "plant", "bush", "shrub", "hedge", "foli", "wood" };

            foreach (Renderer r in renderers)
            {
                string rName = r.gameObject.name.ToLowerInvariant();
                foreach (string kw in waterKw)
                    if (rName.Contains(kw)) { hasWater = true; break; }
                foreach (string kw in vegKw)
                    if (rName.Contains(kw)) { hasVeg = true; break; }

                foreach (Material mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    string mName = mat.name.ToLowerInvariant();
                    foreach (string kw in waterKw)
                        if (mName.Contains(kw)) { hasWater = true; break; }
                    foreach (string kw in vegKw)
                        if (mName.Contains(kw)) { hasVeg = true; break; }
                }
            }

            profile.hasWater = hasWater;
            profile.hasVegetation = hasVeg;

            // Determine scale: if the model is realistic scale (tens to hundreds of meters), keep 1
            if (maxDimension < 1f)
            {
                profile.environmentScale = 50f / maxDimension;
                profile.description += " (Scaled for exploration)";
            }
            else if (maxDimension > 8000f)
            {
                profile.environmentScale = 500f / maxDimension;
                profile.description += " (Scaled for exploration)";
            }
            else
            {
                profile.environmentScale = 1f;
            }

            // Ground level
            profile.groundLevel = minY;

            // Spawn position: center of the model at ground level + eye height
            Vector3 center = combinedBounds.center;
            profile.spawnPosition = new Vector3(
                center.x * profile.environmentScale,
                (minY + profile.eyeHeight) * profile.environmentScale,
                center.z * profile.environmentScale
            );

            // Far clip based on environment size
            profile.farClipPlane = Mathf.Clamp(maxDimension * profile.environmentScale * 1.5f, 200f, 1500f);
            profile.shadowDistance = Mathf.Clamp(maxDimension * profile.environmentScale * 0.2f, 30f, 100f);

            // Per-environment specific overrides based on known model names
            ApplyKnownModelOverrides(profile, fileName, combinedBounds);
        }

        private static void ApplyKnownModelOverrides(EnvironmentProfile profile, string fileName, Bounds bounds)
        {
            string lower = fileName.ToLowerInvariant();

            if (lower == "city")
            {
                profile.displayName = "Modern City";
                profile.description = "A dense metropolis with skyscrapers, paved streets, and urban architecture.";
                profile.hasWater = false;
                profile.hasVegetation = true;
                // Street level spawn from existing tested scene
                profile.spawnPosition = new Vector3(0f, 1.6f, 0f);
                profile.spawnYRotation = 0f;
                profile.farClipPlane = 350f;
            }
            else if (lower.Contains("modular"))
            {
                profile.displayName = "Modular City";
                profile.description = "A modular city block with detailed buildings, walkways, and street fixtures.";
                profile.hasWater = false;
                profile.hasVegetation = true;
                profile.spawnPosition = new Vector3(0f, 1.6f, 0f);
                profile.spawnYRotation = 0f;
                profile.farClipPlane = 400f;
            }
            else if (lower.Contains("fortress"))
            {
                profile.displayName = "Medieval Fortress";
                profile.description = "An ancient stone fortress with ramparts, watchtowers, and courtyard paths.";
                profile.hasWater = false;
                profile.hasVegetation = true;
                profile.spawnPosition = new Vector3(bounds.center.x, bounds.min.y + 1.6f, bounds.center.z);
                profile.farClipPlane = 450f;
            }
            else if (lower.Contains("momoyama") || lower.Contains("castle"))
            {
                profile.displayName = "Momoyama Castle";
                profile.description = "Historic Japanese castle photogrammetry scan with stone base and traditional roofing.";
                profile.hasWater = false;
                profile.hasVegetation = true;
                profile.spawnPosition = new Vector3(bounds.center.x, bounds.min.y + 1.6f, bounds.center.z);
                profile.farClipPlane = 500f;
            }
            else if (lower.Contains("new_york") || lower.Contains("highway"))
            {
                profile.displayName = "New York Highway";
                profile.description = "An elevated multi-lane highway corridor surrounded by urban skyline vistas.";
                profile.hasWater = false;
                profile.hasVegetation = false;
                profile.spawnPosition = new Vector3(bounds.center.x, bounds.min.y + 1.6f, bounds.center.z);
                profile.farClipPlane = 600f;
            }
            else if (lower.Contains("racing") || lower.Contains("track"))
            {
                profile.displayName = "Racing Track";
                profile.description = "High-speed asphalt race circuit with curves, barriers, and trackside scenery.";
                profile.hasWater = false;
                profile.hasVegetation = true;
                profile.spawnPosition = new Vector3(bounds.center.x, bounds.min.y + 1.6f, bounds.center.z);
                profile.farClipPlane = 600f;
            }
            else if (lower.Contains("rome"))
            {
                profile.displayName = "Rome Riverside";
                profile.description = "Historic Roman riverside vista featuring ancient waterways and embankment promenades.";
                profile.hasWater = true;
                profile.hasVegetation = true;
                profile.environmentScale = 50f; // Scale up the tiny 1.28m scan to explorable 64m size!
                profile.spawnPosition = new Vector3(bounds.center.x * 50f, (bounds.min.y + 1.6f) * 50f, bounds.center.z * 50f);
                profile.farClipPlane = 500f;
            }
        }

        private static string BeautifyName(string fileName)
        {
            string name = fileName.Replace("_", " ").Replace("-", " ");
            string[] words = name.Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                if (words[i].Length > 0)
                {
                    if (words[i].ToLower() == "rawscan")
                    {
                        words[i] = "(Scan)";
                        continue;
                    }
                    words[i] = char.ToUpper(words[i][0]) + words[i].Substring(1).ToLower();
                }
            }
            return string.Join(" ", words).Trim();
        }

        // ──────────────────────────────────────────────────────────────────
        // Scene Setup
        // ──────────────────────────────────────────────────────────────────

        private static GameObject FindGameObjectEverywhere(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) return go;
            var all = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var g in all)
            {
                if (g.name == name && !EditorUtility.IsPersistent(g))
                    return g;
            }
            return null;
        }

        public static void SetupSceneComponents()
        {
            var player = FindGameObjectEverywhere("Player");
            var vrHead = FindGameObjectEverywhere("VR_Head");
            var mainCamera = FindGameObjectEverywhere("Main Camera");
            var xrOrigin = FindGameObjectEverywhere("XR Origin");
            var arSession = FindGameObjectEverywhere("AR Session");
            var directionalLight = FindGameObjectEverywhere("Directional Light");
            var existingCanvas = FindGameObjectEverywhere("AppCanvas");
            var eventSystem = FindGameObjectEverywhere("EventSystem");

            // Ensure Player is independent root object
            if (player != null && player.transform.parent != null)
            {
                player.transform.SetParent(null, true);
            }

            var xrModeManager = Object.FindAnyObjectByType<XRModeManager>(FindObjectsInactive.Include);
            var playerController = player?.GetComponent<PlayerExplorationController>();
            var vrCameraObj = FindGameObjectEverywhere("VR_Camera");
            Camera normalCamera = vrCameraObj?.GetComponent<Camera>();

            // ── 1. Create EnvironmentParent ────────────────────────────────
            var envParent = GameObject.Find("EnvironmentParent");
            if (envParent == null)
            {
                envParent = new GameObject("EnvironmentParent");
                Undo.RegisterCreatedObjectUndo(envParent, "Create EnvironmentParent");
            }

            // ── 2. Create/Find EnvironmentManager ─────────────────────────
            var envManagerObj = GameObject.Find("EnvironmentManager");
            EnvironmentManager envManager;
            if (envManagerObj == null)
            {
                envManagerObj = new GameObject("EnvironmentManager");
                Undo.RegisterCreatedObjectUndo(envManagerObj, "Create EnvironmentManager");
                envManager = envManagerObj.AddComponent<EnvironmentManager>();
            }
            else
            {
                envManager = envManagerObj.GetComponent<EnvironmentManager>();
                if (envManager == null) envManager = envManagerObj.AddComponent<EnvironmentManager>();
            }

            var soEnvMgr = new SerializedObject(envManager);
            soEnvMgr.FindProperty("environmentParent").objectReferenceValue = envParent.transform;
            soEnvMgr.FindProperty("playerTransform").objectReferenceValue = player?.transform;
            soEnvMgr.FindProperty("normalCamera").objectReferenceValue = normalCamera;
            soEnvMgr.FindProperty("xrModeManager").objectReferenceValue = xrModeManager;
            soEnvMgr.FindProperty("playerController").objectReferenceValue = playerController;
            if (directionalLight != null)
                soEnvMgr.FindProperty("directionalLight").objectReferenceValue = directionalLight.GetComponent<Light>();
            if (arSession != null)
            {
                var arSessionComp = arSession.GetComponent<UnityEngine.XR.ARFoundation.ARSession>();
                soEnvMgr.FindProperty("arSession").objectReferenceValue = arSessionComp;
                // Keep AR Session initially disabled so camera hardware is off and no permission popup on startup!
                arSession.SetActive(false);
            }
            if (xrOrigin != null)
            {
                soEnvMgr.FindProperty("xrOrigin").objectReferenceValue = xrOrigin;
                xrOrigin.SetActive(false);
            }

            // Populate environments list from profiles
            string[] profileGuids = AssetDatabase.FindAssets("t:EnvironmentProfile", new[] { "Assets/ScriptableObjects/Environments" });
            var envListProp = soEnvMgr.FindProperty("environments");
            envListProp.ClearArray();
            for (int i = 0; i < profileGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(profileGuids[i]);
                var profile = AssetDatabase.LoadAssetAtPath<EnvironmentProfile>(path);
                envListProp.InsertArrayElementAtIndex(i);
                envListProp.GetArrayElementAtIndex(i).objectReferenceValue = profile;
            }

            soEnvMgr.ApplyModifiedProperties();
            EditorUtility.SetDirty(envManager);

            // ── 3. Create/Find EnvironmentUI ──────────────────────────────
            EnvironmentUI envUI = envManagerObj.GetComponent<EnvironmentUI>();
            if (envUI == null)
            {
                envUI = envManagerObj.AddComponent<EnvironmentUI>();
            }

            var normalUIPanel = FindGameObjectEverywhere("NormalUIPanel");
            var vrUIPanel = FindGameObjectEverywhere("VRUIPanel");

            var soEnvUI = new SerializedObject(envUI);
            soEnvUI.FindProperty("environmentManager").objectReferenceValue = envManager;
            soEnvUI.FindProperty("mainCanvas").objectReferenceValue = existingCanvas?.GetComponent<Canvas>();
            soEnvUI.FindProperty("normalUIPanel").objectReferenceValue = normalUIPanel;
            soEnvUI.FindProperty("vrUIPanel").objectReferenceValue = vrUIPanel;
            soEnvUI.ApplyModifiedProperties();
            EditorUtility.SetDirty(envUI);

            // ── 4. Create/Find AppBootstrap ───────────────────────────────
            AppBootstrap bootstrap = envManagerObj.GetComponent<AppBootstrap>();
            if (bootstrap == null)
            {
                bootstrap = envManagerObj.AddComponent<AppBootstrap>();
            }

            var soBootstrap = new SerializedObject(bootstrap);
            soBootstrap.FindProperty("environmentManager").objectReferenceValue = envManager;
            soBootstrap.FindProperty("environmentUI").objectReferenceValue = envUI;
            soBootstrap.FindProperty("xrModeManager").objectReferenceValue = xrModeManager;
            soBootstrap.ApplyModifiedProperties();
            EditorUtility.SetDirty(bootstrap);

            // ── 5. Add PerformanceMonitor ─────────────────────────────────
            if (envManagerObj.GetComponent<PerformanceMonitor>() == null)
            {
                envManagerObj.AddComponent<PerformanceMonitor>();
            }

            // ── 6. Add DayNightCycleController to Directional Light ──────
            if (directionalLight != null)
            {
                var dnc = directionalLight.GetComponent<DayNightCycleController>();
                if (dnc == null)
                {
                    dnc = directionalLight.AddComponent<DayNightCycleController>();
                }
                var soDnc = new SerializedObject(dnc);
                soDnc.FindProperty("sunLight").objectReferenceValue = directionalLight.GetComponent<Light>();
                soDnc.ApplyModifiedProperties();
                EditorUtility.SetDirty(dnc);
            }

            // ── 7. Configure VR Head Gesture Exit (3s Look Up + 3s Countdown) ──
            if (vrHead != null)
            {
                var gestureExit = vrHead.GetComponent<VRHeadGestureExit>();
                if (gestureExit == null)
                {
                    gestureExit = vrHead.AddComponent<VRHeadGestureExit>();
                }
                var soGesture = new SerializedObject(gestureExit);
                soGesture.FindProperty("vrHead").objectReferenceValue = vrHead.transform;
                soGesture.FindProperty("xrModeManager").objectReferenceValue = xrModeManager;
                soGesture.ApplyModifiedProperties();
                EditorUtility.SetDirty(gestureExit);
            }

            // ── 8. Add ControlSchemeManager ─────────────────────────────────
            ControlSchemeManager schemeManager = envManagerObj.GetComponent<ControlSchemeManager>();
            if (schemeManager == null)
            {
                schemeManager = envManagerObj.AddComponent<ControlSchemeManager>();
            }
            EditorUtility.SetDirty(schemeManager);

            // ── 9. Add ExplorationHUDBuilder ────────────────────────────────
            ExplorationHUDBuilder hudBuilder = envManagerObj.GetComponent<ExplorationHUDBuilder>();
            if (hudBuilder == null)
            {
                hudBuilder = envManagerObj.AddComponent<ExplorationHUDBuilder>();
            }
            EditorUtility.SetDirty(hudBuilder);

            Debug.Log("[Setup] Scene components created and wired.");
        }

        public static void RemoveHardcodedEnvironment()
        {
            var envColored = GameObject.Find("Environment_Colored");
            if (envColored != null)
            {
                Undo.DestroyObjectImmediate(envColored);
                Debug.Log("[Setup] Removed hardcoded Environment_Colored from scene.");
            }

            var plane = GameObject.Find("Plane");
            if (plane != null)
            {
                Undo.DestroyObjectImmediate(plane);
                Debug.Log("[Setup] Removed test Plane from scene.");
            }

            var cube = GameObject.Find("Cube.003");
            if (cube != null)
            {
                Undo.DestroyObjectImmediate(cube);
                Debug.Log("[Setup] Removed test Cube.003 from scene.");
            }
        }
    }
}
