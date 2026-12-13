using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.InputSystem.XR;
using VRMode;

namespace EditorTools
{
    /// <summary>
    /// Editor utility to configure and validate the 6DoF tracking pipeline across
    /// the active scene, ARSessionRig prefab, and all 7 main environment scenes.
    /// </summary>
    public static class Apply6DoFTrackingFix
    {
        private static readonly string[] MainEnvironmentScenes =
        {
            "Assets/Scenes/Scene_ModernCity.unity",
            "Assets/Scenes/Scene_ModularCity.unity",
            "Assets/Scenes/Scene_MedievalFortress.unity",
            "Assets/Scenes/Scene_MomoyamaCastle.unity",
            "Assets/Scenes/Scene_NewYorkHighway.unity",
            "Assets/Scenes/Scene_RacingTrack.unity",
            "Assets/Scenes/Scene_RomeRiverside.unity"
        };

        [MenuItem("Tools/Apply 6DoF Tracking Fix (Active Scene)")]
        public static void ExecuteFix()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded) return;

            ApplyFixToOpenScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[6DoF Fix] Scene '{scene.name}' successfully configured and saved!");
        }

        [MenuItem("Tools/Apply 6DoF Fix To All Main Scenes")]
        public static void FixAllMainScenes()
        {
            string previousScenePath = EditorSceneManager.GetActiveScene().path;

            FixARSessionRigPrefab();
            FixPlayerRigPrefab();

            foreach (string scenePath in MainEnvironmentScenes)
            {
                if (!System.IO.File.Exists(scenePath))
                {
                    Debug.LogWarning($"[6DoF Fix] Skipping missing scene: {scenePath}");
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                ApplyFixToOpenScene(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[6DoF Fix] Updated and saved: {scenePath}");
            }

            MasterSceneGenerator.ConfigureBuildSettings();

            if (!string.IsNullOrEmpty(previousScenePath) && System.IO.File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[6DoF Fix] Completed 6DoF pipeline update across all 7 main scenes and build settings!");
        }

        private static void FixARSessionRigPrefab()
        {
            const string prefabPath = "Assets/Prefabs/ARSessionRig.prefab";
            var prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot == null) return;

            try
            {
                var inputMgr = prefabRoot.GetComponent<ARInputManager>();
                if (inputMgr != null)
                {
                    inputMgr.enabled = true;
                }
                else
                {
                    prefabRoot.AddComponent<ARInputManager>();
                }

                var session = prefabRoot.GetComponent<ARSession>();
                if (session != null)
                {
                    var so = new SerializedObject(session);
                    var matchProp = so.FindProperty("m_MatchFrameRate");
                    if (matchProp != null) matchProp.boolValue = false;
                    so.ApplyModifiedProperties();
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                Debug.Log("[6DoF Fix] Updated ARSessionRig.prefab (ARInputManager enabled).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void FixPlayerRigPrefab()
        {
            const string prefabPath = "Assets/Prefabs/PlayerRig.prefab";
            var prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot == null) return;

            try
            {
                var tracker = prefabRoot.GetComponentInChildren<ARCore6DoFTracker>(true);
                if (tracker != null)
                {
                    var so = new SerializedObject(tracker);
                    var eyeProp = so.FindProperty("eyeHeight");
                    if (eyeProp != null) eyeProp.floatValue = 1.6f;
                    so.ApplyModifiedProperties();
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                Debug.Log("[6DoF Fix] Updated PlayerRig.prefab (eyeHeight synchronized to 1.6m).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void ApplyFixToOpenScene(UnityEngine.SceneManagement.Scene scene)
        {
            Debug.Log($"[6DoF Fix] Configuring tracking pipeline in '{scene.name}'...");

            // 1. ARSession & ARInputManager (Search inactive objects too!)
            var session = Object.FindAnyObjectByType<ARSession>(FindObjectsInactive.Include);
            if (session != null)
            {
                var soSession = new SerializedObject(session);
                var matchProp = soSession.FindProperty("m_MatchFrameRate");
                if (matchProp != null)
                {
                    matchProp.boolValue = false;
                    soSession.ApplyModifiedProperties();
                }

                var inputMgr = session.GetComponent<ARInputManager>();
                if (inputMgr == null) inputMgr = session.gameObject.AddComponent<ARInputManager>();
                inputMgr.enabled = true;
                EditorUtility.SetDirty(inputMgr);
            }

            // 2. AR Camera (Main Camera inside XR Origin)
            Transform arMainCameraTransform = null;
            var arCamMgr = Object.FindAnyObjectByType<ARCameraManager>(FindObjectsInactive.Include);
            if (arCamMgr != null)
            {
                arMainCameraTransform = arCamMgr.transform;

                var soMgr = new SerializedObject(arCamMgr);
                var autoFocusProp = soMgr.FindProperty("m_AutoFocus");
                if (autoFocusProp != null)
                {
                    autoFocusProp.boolValue = false;
                    soMgr.ApplyModifiedProperties();
                }

                var tpd = arCamMgr.GetComponent<TrackedPoseDriver>();
                if (tpd != null)
                {
                    var soTpd = new SerializedObject(tpd);
                    var ignoreProp = soTpd.FindProperty("m_IgnoreTrackingState");
                    if (ignoreProp != null)
                    {
                        ignoreProp.boolValue = true;
                        soTpd.ApplyModifiedProperties();
                    }
                    tpd.enabled = true;
                    EditorUtility.SetDirty(tpd);
                }
            }

            // 3. Disable conflicting legacy scripts if present
            var arvl = Object.FindAnyObjectByType<ARVirtualLocomotion>(FindObjectsInactive.Include);
            if (arvl != null)
            {
                arvl.isLocomotionEnabled = false;
                arvl.enabled = false;
                EditorUtility.SetDirty(arvl);
            }

            var mvr = Object.FindAnyObjectByType<MobileVR6DoF>(FindObjectsInactive.Include);
            if (mvr != null)
            {
                mvr.directTrackingActive = false;
                mvr.enabled = false;
                EditorUtility.SetDirty(mvr);
            }

            // 4. Configure ARCore6DoFTracker
            var trackers = Object.FindObjectsByType<ARCore6DoFTracker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var player = GameObject.Find("Player");
            GameObject vrHead = trackers.Length > 0 ? trackers[0].gameObject : GameObject.Find("VR_Head");

            if (vrHead != null)
            {
                var tracker = vrHead.GetComponent<ARCore6DoFTracker>();
                if (tracker != null)
                {
                    var soTracker = new SerializedObject(tracker);

                    if (arMainCameraTransform != null)
                    {
                        var camProp = soTracker.FindProperty("trackingCamera");
                        if (camProp != null) camProp.objectReferenceValue = arMainCameraTransform;
                    }

                    var headProp = soTracker.FindProperty("vrHeadTransform");
                    if (headProp != null) headProp.objectReferenceValue = vrHead.transform;

                    if (player != null)
                    {
                        var playerProp = soTracker.FindProperty("playerTransform");
                        if (playerProp != null) playerProp.objectReferenceValue = player.transform;
                    }

                    var eyeProp = soTracker.FindProperty("eyeHeight");
                    if (eyeProp != null) eyeProp.floatValue = 1.6f;

                    var upClamp = soTracker.FindProperty("maxVerticalUp");
                    if (upClamp != null) upClamp.floatValue = 1.0f;

                    var downClamp = soTracker.FindProperty("maxVerticalDown");
                    if (downClamp != null) downClamp.floatValue = 1.4f;

                    soTracker.ApplyModifiedProperties();
                    EditorUtility.SetDirty(tracker);
                }
            }

            // 5. Configure AR6DoFDiagnostic
            var diag = Object.FindAnyObjectByType<AR6DoFDiagnostic>(FindObjectsInactive.Include);
            if (diag != null)
            {
                var soDiag = new SerializedObject(diag);
                if (session != null) soDiag.FindProperty("session").objectReferenceValue = session;
                if (arMainCameraTransform != null) soDiag.FindProperty("arCamera").objectReferenceValue = arMainCameraTransform;
                if (player != null) soDiag.FindProperty("playerTransform").objectReferenceValue = player.transform;
                if (vrHead != null)
                {
                    soDiag.FindProperty("vrHeadTransform").objectReferenceValue = vrHead.transform;
                    soDiag.FindProperty("tracker").objectReferenceValue = vrHead.GetComponent<ARCore6DoFTracker>();
                }
                soDiag.ApplyModifiedProperties();
                EditorUtility.SetDirty(diag);
            }
        }
    }
}
