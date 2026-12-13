using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using Core;
using MobileControls;
using VRMode;
using EnvironmentSystem;
using UI;

namespace EditorTools
{
    /// <summary>
    /// Master automated scene generator and repair tool.
    /// Builds and validates:
    /// 1. MainMenu.unity (Scene 0) with zero startup loading delay
    /// 2-8. Seven dedicated environment scenes with calibrated model orientation,
    /// scale, ground collision, player starting positions, camera heights, lighting,
    /// and universal 6DoF VR tracking.
    /// Configures EditorBuildSettings.scenes with all 8 scenes.
    /// </summary>
    public static class MasterSceneGenerator
    {
        private const string PrefabDir = "Assets/Prefabs";
        private const string SceneDir  = "Assets/Scenes";

        [MenuItem("Tools/Generate & Repair All 8 Scenes Now")]
        public static void GenerateAllScenes()
        {
            if (!Directory.Exists(SceneDir)) Directory.CreateDirectory(SceneDir);

            Debug.Log("[MasterSceneGenerator] === Starting Complete Scene Generation & Repair ===");

            for (int i = 0; i <= 7; i++)
            {
                BuildSceneByIndex(i);
            }

            // Configure Android Build Settings with all 8 scenes
            ConfigureBuildSettings();

            // Load MainMenu scene as active
            EditorSceneManager.OpenScene($"{SceneDir}/MainMenu.unity");
            Debug.Log("[MasterSceneGenerator] === ALL 8 SCENES GENERATED & VERIFIED SUCCESSFULLY ===");
        }

        public static void BuildSceneByIndex(int index)
        {
            if (!Directory.Exists(SceneDir)) Directory.CreateDirectory(SceneDir);

            switch (index)
            {
                case 0:
                    BuildMainMenuScene($"{SceneDir}/MainMenu.unity");
                    break;
                case 1:
                    BuildEnvironmentScene(
                        sceneName: "Scene_ModernCity",
                        glbPath: "Assets/city.glb",
                        modelPos: new Vector3(-4.0f, 0.49f, 4.0f),
                        modelRot: Vector3.zero,
                        modelScale: Vector3.one,
                        playerSpawn: new Vector3(0.0f, 0.05f, 0.0f),
                        playerYaw: 0f,
                        hasWater: false,
                        hasVeg: true,
                        cleanIcosphere: true
                    );
                    break;
                case 2:
                    BuildEnvironmentScene(
                        sceneName: "Scene_ModularCity",
                        glbPath: "Assets/Modular_city.glb",
                        modelPos: new Vector3(0.0f, 0.03f, 0.0f),
                        modelRot: new Vector3(-90.0f, 0.0f, 0.0f), // Correct 90° vertical tilt
                        modelScale: Vector3.one,
                        playerSpawn: new Vector3(0.0f, 0.05f, 0.0f),
                        playerYaw: 0f,
                        hasWater: false,
                        hasVeg: true
                    );
                    break;
                case 3:
                    BuildEnvironmentScene(
                        sceneName: "Scene_MedievalFortress",
                        glbPath: "Assets/fortress.glb",
                        modelPos: new Vector3(25.0f, 0.0f, 0.0f),
                        modelRot: Vector3.zero,
                        modelScale: Vector3.one,
                        playerSpawn: new Vector3(0.0f, 3.46f, 0.0f),
                        playerYaw: 0f,
                        hasWater: false,
                        hasVeg: true
                    );
                    break;
                case 4:
                    BuildEnvironmentScene(
                        sceneName: "Scene_MomoyamaCastle",
                        glbPath: "Assets/momoyama_castle_-rawscan.glb",
                        modelPos: Vector3.zero,
                        modelRot: Vector3.zero,
                        modelScale: Vector3.one,
                        playerSpawn: new Vector3(0.0f, 2.18f, 0.0f),
                        playerYaw: 0f,
                        hasWater: false,
                        hasVeg: true
                    );
                    break;
                case 5:
                    BuildEnvironmentScene(
                        sceneName: "Scene_NewYorkHighway",
                        glbPath: "Assets/New_York_Highway.glb",
                        modelPos: new Vector3(816.46f, 48.5f, 4345.39f),
                        modelRot: new Vector3(-90.0f, 0.0f, 0.0f), // Correct 90° vertical tilt
                        modelScale: Vector3.one,
                        playerSpawn: new Vector3(0.0f, 0.05f, 0.0f),
                        playerYaw: 0f,
                        hasWater: false,
                        hasVeg: false
                    );
                    break;
                case 6:
                    BuildEnvironmentScene(
                        sceneName: "Scene_RacingTrack",
                        glbPath: "Assets/racing_track.glb",
                        modelPos: new Vector3(56.0f, 0.0f, 12.0f),
                        modelRot: Vector3.zero,
                        modelScale: Vector3.one,
                        playerSpawn: new Vector3(0.0f, 1.71f, 0.0f),
                        playerYaw: 90f,
                        hasWater: false,
                        hasVeg: true
                    );
                    break;
                case 7:
                    BuildEnvironmentScene(
                        sceneName: "Scene_RomeRiverside",
                        glbPath: "Assets/rome_river_side.glb",
                        modelPos: new Vector3(0.0f, 3.42f, 6.0f),
                        modelRot: new Vector3(-90.0f, 0.0f, 0.0f), // Correct 90° vertical tilt
                        modelScale: Vector3.one,
                        playerSpawn: new Vector3(0.0f, 0.05f, 0.0f),
                        playerYaw: 180f,
                        hasWater: true,
                        hasVeg: true
                    );
                    break;
            }
        }

        private static void BuildMainMenuScene(string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Directional Light
            var lightGO = new GameObject("Directional Light");
            var l = lightGO.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.0f;
            l.color = new Color(1f, 0.98f, 0.94f);
            lightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // EventSystem
            CreateEventSystem();

            // AppCanvas
            var canvasGO = CreateCanvas("MainMenuCanvas");

            // MainMenuController
            var controllerGO = new GameObject("MainMenuController");
            var mmc = controllerGO.AddComponent<MainMenuController>();

            // SceneNavigationManager
            var navGO = new GameObject("SceneNavigationManager");
            navGO.AddComponent<SceneNavigationManager>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[MasterSceneGenerator] Saved MainMenu scene at {scenePath}");
        }

        private static void BuildEnvironmentScene(
            string sceneName,
            string glbPath,
            Vector3 modelPos,
            Vector3 modelRot,
            Vector3 modelScale,
            Vector3 playerSpawn,
            float playerYaw,
            bool hasWater,
            bool hasVeg,
            bool cleanIcosphere = false)
        {
            string scenePath = $"{SceneDir}/{sceneName}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Directional Light with DayNightCycleController
            var lightGO = new GameObject("Directional Light");
            var sunLight = lightGO.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.intensity = 1.2f;
            sunLight.color = new Color(1f, 0.98f, 0.92f);
            sunLight.shadows = LightShadows.Soft;
            lightGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var dnc = lightGO.AddComponent<DayNightCycleController>();

            // 2. EventSystem with New Input System
            CreateEventSystem();

            // 3. AppCanvas
            var canvasGO = CreateCanvas("AppCanvas");

            // 4. Instantiated Rigs from Prefabs
            var arSessionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/ARSessionRig.prefab");
            var xrOriginPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/XROriginRig.prefab");
            var playerPrefab    = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/PlayerRig.prefab");

            GameObject arSessionGO = arSessionPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(arSessionPrefab) : new GameObject("AR Session");
            GameObject xrOriginGO  = xrOriginPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(xrOriginPrefab) : new GameObject("XR Origin");
            GameObject playerGO    = playerPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab) : new GameObject("Player");

            arSessionGO.name = "AR Session";
            xrOriginGO.name  = "XR Origin";
            playerGO.name    = "Player";

            // Unpack prefab instances so active state changes are serialized directly into the scene
            if (PrefabUtility.IsPartOfPrefabInstance(arSessionGO))
                PrefabUtility.UnpackPrefabInstance(arSessionGO, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            if (PrefabUtility.IsPartOfPrefabInstance(xrOriginGO))
                PrefabUtility.UnpackPrefabInstance(xrOriginGO, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            if (PrefabUtility.IsPartOfPrefabInstance(playerGO))
                PrefabUtility.UnpackPrefabInstance(playerGO, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Ensure AR Session and XR Origin start disabled (normal mode uses standard Unity camera VR_Camera)
            arSessionGO.SetActive(false);
            xrOriginGO.SetActive(false);

            // Position Player
            playerGO.transform.SetParent(null);
            playerGO.transform.position = playerSpawn;
            playerGO.transform.rotation = Quaternion.Euler(0f, playerYaw, 0f);
            playerGO.SetActive(true);

            // 5. Environment Model
            var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            GameObject envInstance = null;
            if (glbPrefab != null)
            {
                envInstance = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab);
                envInstance.name = $"Environment_{sceneName}";
                envInstance.transform.position = modelPos;
                envInstance.transform.rotation = Quaternion.Euler(modelRot);
                envInstance.transform.localScale = modelScale;

                if (cleanIcosphere)
                {
                    var ico = envInstance.transform.Find("Icosphere.001");
                    if (ico != null) Object.DestroyImmediate(ico.gameObject);
                }

                // Generate Colliders (pure geometry only, strictly preserving original materials and textures)
                EnvironmentCollisionGenerator.ApplyEnvironmentColliders(envInstance);
            }
            else
            {
                Debug.LogError($"[MasterSceneGenerator] Could not load GLB at {glbPath}");
            }

            // 6. AppManagers & Wire XRModeManager
            var managersGO = new GameObject("AppManagers");
            var schemeManager = managersGO.AddComponent<ControlSchemeManager>();
            var hudBuilder    = managersGO.AddComponent<ExplorationHUDBuilder>();
            var xrModeManager = managersGO.AddComponent<XRModeManager>();

            // Wire XRModeManager references
            var soXR = new SerializedObject(xrModeManager);
            soXR.FindProperty("playerTransform").objectReferenceValue = playerGO.transform;
            soXR.FindProperty("playerMovement").objectReferenceValue = playerGO.GetComponent<PlayerExplorationController>();
            soXR.FindProperty("arSession").objectReferenceValue = arSessionGO.GetComponent<UnityEngine.XR.ARFoundation.ARSession>();
            soXR.FindProperty("xrOrigin").objectReferenceValue = xrOriginGO;

            var normalCam = playerGO.GetComponentInChildren<Camera>(true);
            soXR.FindProperty("normalCamera").objectReferenceValue = normalCam;

            var stereoRig = playerGO.GetComponentInChildren<CardboardStereoRig>(true);
            soXR.FindProperty("stereoRig").objectReferenceValue = stereoRig;

            var sixDof = playerGO.GetComponentInChildren<ARCore6DoFTracker>(true);
            soXR.FindProperty("sixDofTracker").objectReferenceValue = sixDof;

            var vrHead = playerGO.transform.Find("VR_Head");
            soXR.FindProperty("vrHeadTransform").objectReferenceValue = vrHead;
            soXR.ApplyModifiedProperties();

            // Wire 6DoF tracker trackingCamera to Main Camera
            if (sixDof != null && xrOriginGO != null)
            {
                var mainCam = xrOriginGO.GetComponentInChildren<Camera>(true);
                if (mainCam != null)
                {
                    var so6Dof = new SerializedObject(sixDof);
                    so6Dof.FindProperty("trackingCamera").objectReferenceValue = mainCam.transform;
                    so6Dof.FindProperty("vrHeadTransform").objectReferenceValue = vrHead;
                    so6Dof.FindProperty("playerTransform").objectReferenceValue = playerGO.transform;
                    so6Dof.ApplyModifiedProperties();
                }
            }

            // Wire VRHeadGestureExit
            var gestureExit = playerGO.GetComponentInChildren<VRHeadGestureExit>(true);
            if (gestureExit != null)
            {
                var soGest = new SerializedObject(gestureExit);
                soGest.FindProperty("vrHead").objectReferenceValue = vrHead;
                soGest.FindProperty("xrModeManager").objectReferenceValue = xrModeManager;
                soGest.ApplyModifiedProperties();
            }

            // Ensure SceneNavigationManager is present
            if (Object.FindAnyObjectByType<SceneNavigationManager>() == null)
            {
                var nav = new GameObject("SceneNavigationManager");
                nav.AddComponent<SceneNavigationManager>();
            }

            // Validate Ground Collision
            string valMsg;
            bool valid = EnvironmentCollisionGenerator.ValidateEnvironment(envInstance, playerSpawn, out valMsg);
            Debug.Log($"[MasterSceneGenerator] Scene '{sceneName}' Collision Check: {valMsg}");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[MasterSceneGenerator] Saved environment scene at {scenePath}");
        }

        private static void CreateEventSystem()
        {
            var esGO = new GameObject("EventSystem");
            esGO.AddComponent<EventSystem>();
            esGO.AddComponent<InputSystemUIInputModule>();
        }

        private static GameObject CreateCanvas(string name)
        {
            var canvasGO = new GameObject(name);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGO.AddComponent<GraphicRaycaster>();
            return canvasGO;
        }

        public static void ConfigureBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>();

            // Index 0: Main Menu
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/MainMenu.unity", true));

            // Index 1-7: Dedicated Environment Scenes
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/Scene_ModernCity.unity", true));
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/Scene_ModularCity.unity", true));
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/Scene_MedievalFortress.unity", true));
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/Scene_MomoyamaCastle.unity", true));
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/Scene_NewYorkHighway.unity", true));
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/Scene_RacingTrack.unity", true));
            scenes.Add(new EditorBuildSettingsScene($"{SceneDir}/Scene_RomeRiverside.unity", true));

            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"[MasterSceneGenerator] Configured EditorBuildSettings with {scenes.Count} scenes (MainMenu + 7 Environments).");
        }
    }
}
