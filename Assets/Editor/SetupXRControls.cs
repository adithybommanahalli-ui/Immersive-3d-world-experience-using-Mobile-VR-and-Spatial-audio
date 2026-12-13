using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using MobileControls;
using VRMode;
using Core;

public static class SetupXRControls
{
    [MenuItem("Tools/Setup Mobile Controls and VR Mode")]
    public static void Setup()
    {
        // 1. Locate Player
        var player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogError("SetupXRControls: Player GameObject not found!");
            return;
        }

        // Add / Configure CharacterController on Player
        var cc = player.GetComponent<CharacterController>();
        if (cc == null) cc = player.AddComponent<CharacterController>();
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.radius = 0.35f;
        cc.height = 1.8f;
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 45f;
        cc.skinWidth = 0.08f;

        // Add PlayerExplorationController
        var explorationController = player.GetComponent<PlayerExplorationController>();
        if (explorationController == null) explorationController = player.AddComponent<PlayerExplorationController>();
        explorationController.SetSpeed(4.5f);

        // Disable legacy direct tracking on MobileVR6DoF so it doesn't fight XRModeManager
        var mobVR = player.GetComponent<MobileVR6DoF>();
        if (mobVR != null) mobVR.directTrackingActive = false;

        // 2. Locate VR_Camera (Normal Mode Camera)
        var normalCamObj = GameObject.Find("VR_Camera");
        if (normalCamObj == null)
        {
            Debug.LogError("SetupXRControls: VR_Camera not found!");
            return;
        }
        var normalCam = normalCamObj.GetComponent<Camera>();
        normalCam.enabled = true;
        normalCam.rect = new Rect(0f, 0f, 1f, 1f);

        // Ensure normalCam has AudioListener
        var normalAl = normalCamObj.GetComponent<AudioListener>();
        if (normalAl == null) normalAl = normalCamObj.AddComponent<AudioListener>();
        normalAl.enabled = true;

        // Disable AudioListener on Main Camera to avoid duplicate listener warnings
        var mainCamObj = GameObject.Find("Main Camera");
        if (mainCamObj != null)
        {
            var mainAl = mainCamObj.GetComponent<AudioListener>();
            if (mainAl != null) mainAl.enabled = false;
        }

        // Disable direct locomotion on XR Origin so it doesn't fight player CharacterController
        var xrOriginObj = GameObject.Find("XR Origin");
        if (xrOriginObj != null)
        {
            var arLoco = xrOriginObj.GetComponent<ARVirtualLocomotion>();
            if (arLoco != null) arLoco.isLocomotionEnabled = false;
        }

        // 3. Create or find VR_Head under Player
        Transform vrHead = player.transform.Find("VR_Head");
        if (vrHead == null)
        {
            var headObj = new GameObject("VR_Head");
            vrHead = headObj.transform;
            vrHead.SetParent(player.transform, false);
        }
        vrHead.localPosition = Vector3.zero;
        vrHead.localRotation = Quaternion.identity;

        // 4. Create or configure LeftEyeCamera under VR_Head
        Transform leftEyeT = vrHead.Find("LeftEyeCamera");
        if (leftEyeT == null)
        {
            var leftEyeObj = new GameObject("LeftEyeCamera");
            leftEyeT = leftEyeObj.transform;
            leftEyeT.SetParent(vrHead, false);
        }
        var leftCam = leftEyeT.GetComponent<Camera>();
        if (leftCam == null) leftCam = leftEyeT.gameObject.AddComponent<Camera>();
        leftCam.CopyFrom(normalCam);
        leftCam.depth = normalCam.depth + 1;
        leftCam.rect = new Rect(0f, 0f, 0.5f, 1f);
        leftCam.fieldOfView = 80f;
        leftCam.enabled = false;
        leftEyeT.localPosition = new Vector3(-0.032f, 0f, 0f);
        leftEyeT.localRotation = Quaternion.identity;

        var leftAl = leftEyeT.GetComponent<AudioListener>();
        if (leftAl == null) leftAl = leftEyeT.gameObject.AddComponent<AudioListener>();
        leftAl.enabled = false;

        // 5. Create or configure RightEyeCamera under VR_Head
        Transform rightEyeT = vrHead.Find("RightEyeCamera");
        if (rightEyeT == null)
        {
            var rightEyeObj = new GameObject("RightEyeCamera");
            rightEyeT = rightEyeObj.transform;
            rightEyeT.SetParent(vrHead, false);
        }
        var rightCam = rightEyeT.GetComponent<Camera>();
        if (rightCam == null) rightCam = rightEyeT.gameObject.AddComponent<Camera>();
        rightCam.CopyFrom(normalCam);
        rightCam.depth = normalCam.depth + 1;
        rightCam.rect = new Rect(0.5f, 0f, 0.5f, 1f);
        rightCam.fieldOfView = 80f;
        rightCam.enabled = false;
        rightEyeT.localPosition = new Vector3(0.032f, 0f, 0f);
        rightEyeT.localRotation = Quaternion.identity;

        var rightAl = rightEyeT.GetComponent<AudioListener>();
        if (rightAl != null) Object.DestroyImmediate(rightAl);

        // 6. CardboardStereoRig on VR_Head
        var stereoRig = vrHead.GetComponent<CardboardStereoRig>();
        if (stereoRig == null) stereoRig = vrHead.gameObject.AddComponent<CardboardStereoRig>();

        var distortionMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CardboardDistortion.mat");

        // 7. ARCore6DoFTracker on VR_Head
        var tracker = vrHead.GetComponent<ARCore6DoFTracker>();
        if (tracker == null) tracker = vrHead.gameObject.AddComponent<ARCore6DoFTracker>();

        // Set tracker serialized fields via SerializedObject
        var trackerSO = new SerializedObject(tracker);
        if (mainCamObj != null)
            trackerSO.FindProperty("trackingCamera").objectReferenceValue = mainCamObj.transform;
        trackerSO.FindProperty("vrHeadTransform").objectReferenceValue = vrHead;
        trackerSO.FindProperty("horizontalMultiplier").floatValue = 1.0f;
        trackerSO.FindProperty("verticalMultiplier").floatValue = 1.0f;
        trackerSO.FindProperty("applyVertical").boolValue = true;
        trackerSO.ApplyModifiedProperties();

        // 8. EventSystem
        var eventSystem = Object.FindFirstObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            var esObj = new GameObject("EventSystem");
            eventSystem = esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
        }
        else if (eventSystem.GetComponent<InputSystemUIInputModule>() == null &&
                 eventSystem.GetComponent<StandaloneInputModule>() == null)
        {
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        // 9. Canvas Setup
        var canvasObj = GameObject.Find("AppCanvas");
        if (canvasObj == null)
        {
            canvasObj = new GameObject("AppCanvas");
        }
        var canvas = canvasObj.GetComponent<Canvas>();
        if (canvas == null) canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasObj.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var raycaster = canvasObj.GetComponent<GraphicRaycaster>();
        if (raycaster == null) raycaster = canvasObj.AddComponent<GraphicRaycaster>();

        // Built-in sprites
        var knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        var uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        // Font
        var defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (defaultFont == null) defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        // 10. Normal UI Panel
        Transform normalPanelT = canvasObj.transform.Find("NormalUIPanel");
        if (normalPanelT == null)
        {
            var normalPanelObj = new GameObject("NormalUIPanel", typeof(RectTransform));
            normalPanelT = normalPanelObj.transform;
            normalPanelT.SetParent(canvasObj.transform, false);
        }
        var normalPanelRect = normalPanelT.GetComponent<RectTransform>();
        normalPanelRect.anchorMin = Vector2.zero;
        normalPanelRect.anchorMax = Vector2.one;
        normalPanelRect.offsetMin = Vector2.zero;
        normalPanelRect.offsetMax = Vector2.zero;

        // 10A. Touch Look Zone (placed behind joystick & buttons in hierarchy)
        Transform lookZoneT = normalPanelT.Find("TouchLookZone");
        if (lookZoneT == null)
        {
            var lookZoneObj = new GameObject("TouchLookZone", typeof(RectTransform), typeof(Image));
            lookZoneT = lookZoneObj.transform;
            lookZoneT.SetParent(normalPanelT, false);
        }
        var lookZoneRect = lookZoneT.GetComponent<RectTransform>();
        lookZoneRect.anchorMin = Vector2.zero;
        lookZoneRect.anchorMax = Vector2.one;
        lookZoneRect.offsetMin = Vector2.zero;
        lookZoneRect.offsetMax = Vector2.zero;

        var lookZoneImg = lookZoneT.GetComponent<Image>();
        lookZoneImg.color = new Color(0f, 0f, 0f, 0f); // fully transparent
        lookZoneImg.raycastTarget = true;

        var touchLook = lookZoneT.GetComponent<TouchLookController>();
        if (touchLook == null) touchLook = lookZoneT.gameObject.AddComponent<TouchLookController>();
        var touchLookSO = new SerializedObject(touchLook);
        touchLookSO.FindProperty("playerBody").objectReferenceValue = player.transform;
        touchLookSO.FindProperty("cameraTransform").objectReferenceValue = normalCamObj.transform;
        touchLookSO.FindProperty("sensitivity").floatValue = 0.12f;
        touchLookSO.FindProperty("minPitch").floatValue = -80f;
        touchLookSO.FindProperty("maxPitch").floatValue = 80f;
        touchLookSO.ApplyModifiedProperties();

        // 10B. Virtual Joystick (rendered in front of touch look zone)
        Transform joystickT = normalPanelT.Find("VirtualJoystick");
        if (joystickT == null)
        {
            var joystickObj = new GameObject("VirtualJoystick", typeof(RectTransform), typeof(Image));
            joystickT = joystickObj.transform;
            joystickT.SetParent(normalPanelT, false);
        }
        var joystickRect = joystickT.GetComponent<RectTransform>();
        joystickRect.anchorMin = Vector2.zero;
        joystickRect.anchorMax = Vector2.zero;
        joystickRect.pivot = new Vector2(0.5f, 0.5f);
        joystickRect.anchoredPosition = new Vector2(180f, 180f);
        joystickRect.sizeDelta = new Vector2(200f, 200f);

        var joystickBgImg = joystickT.GetComponent<Image>();
        joystickBgImg.sprite = knobSprite;
        joystickBgImg.color = new Color(0.12f, 0.16f, 0.22f, 0.65f);
        joystickBgImg.raycastTarget = true;

        // Joystick Handle
        Transform handleT = joystickT.Find("Handle");
        if (handleT == null)
        {
            var handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleT = handleObj.transform;
            handleT.SetParent(joystickT, false);
        }
        var handleRect = handleT.GetComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0.5f, 0.5f);
        handleRect.anchorMax = new Vector2(0.5f, 0.5f);
        handleRect.pivot = new Vector2(0.5f, 0.5f);
        handleRect.anchoredPosition = Vector2.zero;
        handleRect.sizeDelta = new Vector2(80f, 80f);

        var handleImg = handleT.GetComponent<Image>();
        handleImg.sprite = knobSprite;
        handleImg.color = new Color(0.2f, 0.75f, 1f, 0.9f);
        handleImg.raycastTarget = false;

        var joystickScript = joystickT.GetComponent<VirtualJoystick>();
        if (joystickScript == null) joystickScript = joystickT.gameObject.AddComponent<VirtualJoystick>();
        var joySO = new SerializedObject(joystickScript);
        joySO.FindProperty("containerRect").objectReferenceValue = joystickRect;
        joySO.FindProperty("handleRect").objectReferenceValue = handleRect;
        joySO.FindProperty("handleRange").floatValue = 75f;
        joySO.ApplyModifiedProperties();

        // Wire joystick to PlayerExplorationController
        var explSO = new SerializedObject(explorationController);
        explSO.FindProperty("joystick").objectReferenceValue = joystickScript;
        explSO.FindProperty("controller").objectReferenceValue = cc;
        explSO.FindProperty("moveSpeed").floatValue = 4.5f;
        explSO.ApplyModifiedProperties();

        // 10C. VR Mode Button
        Transform vrBtnT = normalPanelT.Find("VRButton");
        if (vrBtnT == null)
        {
            var vrBtnObj = new GameObject("VRButton", typeof(RectTransform), typeof(Image), typeof(Button));
            vrBtnT = vrBtnObj.transform;
            vrBtnT.SetParent(normalPanelT, false);
        }
        var vrBtnRect = vrBtnT.GetComponent<RectTransform>();
        vrBtnRect.anchorMin = new Vector2(1f, 1f);
        vrBtnRect.anchorMax = new Vector2(1f, 1f);
        vrBtnRect.pivot = new Vector2(1f, 1f);
        vrBtnRect.anchoredPosition = new Vector2(-50f, -50f);
        vrBtnRect.sizeDelta = new Vector2(190f, 75f);

        var vrBtnImg = vrBtnT.GetComponent<Image>();
        vrBtnImg.sprite = uiSprite;
        vrBtnImg.type = Image.Type.Sliced;
        vrBtnImg.color = new Color(0.08f, 0.48f, 0.95f, 0.95f);
        vrBtnImg.raycastTarget = true;

        var vrBtn = vrBtnT.GetComponent<Button>();

        Transform vrBtnTextT = vrBtnT.Find("Text");
        if (vrBtnTextT == null)
        {
            var vrBtnTextObj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            vrBtnTextT = vrBtnTextObj.transform;
            vrBtnTextT.SetParent(vrBtnT, false);
        }
        var vrBtnTextRect = vrBtnTextT.GetComponent<RectTransform>();
        vrBtnTextRect.anchorMin = Vector2.zero;
        vrBtnTextRect.anchorMax = Vector2.one;
        vrBtnTextRect.offsetMin = Vector2.zero;
        vrBtnTextRect.offsetMax = Vector2.zero;

        var vrBtnText = vrBtnTextT.GetComponent<Text>();
        vrBtnText.text = "VR MODE";
        vrBtnText.font = defaultFont;
        vrBtnText.fontSize = 24;
        vrBtnText.fontStyle = FontStyle.Bold;
        vrBtnText.alignment = TextAnchor.MiddleCenter;
        vrBtnText.color = Color.white;

        // 11. VR UI Panel (initially hidden)
        Transform vrPanelT = canvasObj.transform.Find("VRUIPanel");
        if (vrPanelT == null)
        {
            var vrPanelObj = new GameObject("VRUIPanel", typeof(RectTransform));
            vrPanelT = vrPanelObj.transform;
            vrPanelT.SetParent(canvasObj.transform, false);
        }
        var vrPanelRect = vrPanelT.GetComponent<RectTransform>();
        vrPanelRect.anchorMin = Vector2.zero;
        vrPanelRect.anchorMax = Vector2.one;
        vrPanelRect.offsetMin = Vector2.zero;
        vrPanelRect.offsetMax = Vector2.zero;

        // 11A. Distortion Overlay RawImage
        Transform overlayT = vrPanelT.Find("DistortionOverlay");
        if (overlayT == null)
        {
            var overlayObj = new GameObject("DistortionOverlay", typeof(RectTransform), typeof(RawImage));
            overlayT = overlayObj.transform;
            overlayT.SetParent(vrPanelT, false);
        }
        var overlayRect = overlayT.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        var overlayImg = overlayT.GetComponent<RawImage>();
        overlayImg.material = distortionMat;
        overlayImg.raycastTarget = false;
        overlayImg.color = Color.white;

        // 11B. Exit VR Button
        Transform exitBtnT = vrPanelT.Find("ExitVRButton");
        if (exitBtnT == null)
        {
            var exitBtnObj = new GameObject("ExitVRButton", typeof(RectTransform), typeof(Image), typeof(Button));
            exitBtnT = exitBtnObj.transform;
            exitBtnT.SetParent(vrPanelT, false);
        }
        var exitBtnRect = exitBtnT.GetComponent<RectTransform>();
        exitBtnRect.anchorMin = new Vector2(0f, 1f);
        exitBtnRect.anchorMax = new Vector2(0f, 1f);
        exitBtnRect.pivot = new Vector2(0f, 1f);
        exitBtnRect.anchoredPosition = new Vector2(50f, -50f);
        exitBtnRect.sizeDelta = new Vector2(150f, 65f);

        var exitBtnImg = exitBtnT.GetComponent<Image>();
        exitBtnImg.sprite = uiSprite;
        exitBtnImg.type = Image.Type.Sliced;
        exitBtnImg.color = new Color(0.2f, 0.22f, 0.28f, 0.85f);
        exitBtnImg.raycastTarget = true;

        var exitBtn = exitBtnT.GetComponent<Button>();

        Transform exitBtnTextT = exitBtnT.Find("Text");
        if (exitBtnTextT == null)
        {
            var exitBtnTextObj = new GameObject("Text", typeof(RectTransform), typeof(Text));
            exitBtnTextT = exitBtnTextObj.transform;
            exitBtnTextT.SetParent(exitBtnT, false);
        }
        var exitBtnTextRect = exitBtnTextT.GetComponent<RectTransform>();
        exitBtnTextRect.anchorMin = Vector2.zero;
        exitBtnTextRect.anchorMax = Vector2.one;
        exitBtnTextRect.offsetMin = Vector2.zero;
        exitBtnTextRect.offsetMax = Vector2.zero;

        var exitBtnText = exitBtnTextT.GetComponent<Text>();
        exitBtnText.text = "✕ EXIT VR";
        exitBtnText.font = defaultFont;
        exitBtnText.fontSize = 22;
        exitBtnText.fontStyle = FontStyle.Bold;
        exitBtnText.alignment = TextAnchor.MiddleCenter;
        exitBtnText.color = Color.white;

        // 12. Wire CardboardStereoRig SerializedObject
        var stereoSO = new SerializedObject(stereoRig);
        stereoSO.FindProperty("leftEyeCamera").objectReferenceValue = leftCam;
        stereoSO.FindProperty("rightEyeCamera").objectReferenceValue = rightCam;
        stereoSO.FindProperty("ipd").floatValue = 0.064f;
        stereoSO.FindProperty("fieldOfView").floatValue = 80f;
        stereoSO.FindProperty("enableLensDistortion").boolValue = true;
        stereoSO.FindProperty("distortionMaterial").objectReferenceValue = distortionMat;
        stereoSO.FindProperty("distortionOverlay").objectReferenceValue = overlayImg;
        stereoSO.ApplyModifiedProperties();

        // Initially VR Panel is inactive
        vrPanelT.gameObject.SetActive(false);
        normalPanelT.gameObject.SetActive(true);

        // 13. XRModeManager Setup
        var modeManagerObj = GameObject.Find("XRModeManager");
        if (modeManagerObj == null)
        {
            modeManagerObj = new GameObject("XRModeManager");
        }
        var modeManager = modeManagerObj.GetComponent<XRModeManager>();
        if (modeManager == null) modeManager = modeManagerObj.AddComponent<XRModeManager>();

        var mmSO = new SerializedObject(modeManager);
        mmSO.FindProperty("playerTransform").objectReferenceValue = player.transform;
        mmSO.FindProperty("playerMovement").objectReferenceValue = explorationController;
        mmSO.FindProperty("touchLook").objectReferenceValue = touchLook;
        mmSO.FindProperty("normalCamera").objectReferenceValue = normalCam;
        mmSO.FindProperty("stereoRig").objectReferenceValue = stereoRig;
        mmSO.FindProperty("sixDofTracker").objectReferenceValue = tracker;
        mmSO.FindProperty("vrHeadTransform").objectReferenceValue = vrHead;
        mmSO.FindProperty("eyeHeight").floatValue = 1.6f;
        mmSO.FindProperty("normalUIPanel").objectReferenceValue = normalPanelT.gameObject;
        mmSO.FindProperty("vrUIPanel").objectReferenceValue = vrPanelT.gameObject;
        mmSO.FindProperty("vrButton").objectReferenceValue = vrBtn;
        mmSO.FindProperty("exitVRButton").objectReferenceValue = exitBtn;
        mmSO.ApplyModifiedProperties();

        // 14. Mark Scene Dirty and Save
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        Debug.Log("SetupXRControls: Setup successfully completed and scene saved!");
    }
}
