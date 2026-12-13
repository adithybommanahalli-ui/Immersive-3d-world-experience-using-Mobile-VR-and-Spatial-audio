using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Converts ARCore 6DoF phone translation into virtual-world movement by
/// offsetting the XR Origin. The TrackedPoseDriver keeps driving the camera
/// pose (rotation + position) untouched.
///
/// world camera = spawn + R * (s * (p - p0))
///   p  = camera position in XR Origin local space (ARCore pose)
///   p0 = baseline captured when tracking starts
///   s  = per-axis movement multiplier
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)] // after TrackedPoseDriver's Update
public class ARVirtualLocomotion : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The XR Origin root transform (this object).")]
    [SerializeField] Transform xrOrigin;
    [Tooltip("Main Camera (the one with the Tracked Pose Driver).")]
    [SerializeField] Transform arCamera;

    [Header("Movement")]
    [Tooltip("Virtual units moved per real metre, horizontally (X/Z). 1 = real scale.")]
    [Min(0.01f)] public float horizontalMultiplier = 1f;
    [Tooltip("Virtual units moved per real metre, vertically (Y).")]
    [Min(0.01f)] public float verticalMultiplier = 1f;
    [Tooltip("Disable to ignore physical up/down movement.")]
    public bool applyVertical = true;

    [Header("Spawn")]
    [Tooltip("Height added above XR Origin's starting position. Use 0 if the origin is already at eye height.")]
    public float startEyeHeight = 1.6f;

    [Header("Control")]
    [Tooltip("Enable to offset the XR Origin transform directly. Disable when XRModeManager drives player position.")]
    public bool isLocomotionEnabled = false;

    Vector3 _spawnPos;
    Vector3 _baseline;
    Vector3 _lastVirtual;
    bool _hasBaseline;
    bool _wasTracking;
    bool _started;

    void Reset()
    {
        xrOrigin = transform;
        var cam = Camera.main;
        if (cam) arCamera = cam.transform;
    }

    void Awake()
    {
        if (!xrOrigin) xrOrigin = transform;
        if (!arCamera && Camera.main) arCamera = Camera.main.transform;
        _spawnPos = xrOrigin.position + Vector3.up * startEyeHeight;
    }

    void Start()
    {
        // Registered in Start so we run AFTER the TrackedPoseDriver's
        // onBeforeRender callback (it registers in OnEnable).
        Application.onBeforeRender += Apply;
        _started = true;
    }

    void OnEnable()
    {
        if (_started) Application.onBeforeRender += Apply;
    }

    void OnDisable()
    {
        Application.onBeforeRender -= Apply;
    }

    void LateUpdate() => Apply();

    /// <summary>Re-zero: current physical position becomes the spawn point.</summary>
    public void Recenter()
    {
        if (!arCamera) return;
        _baseline = xrOrigin.InverseTransformPoint(arCamera.position);
        _lastVirtual = Vector3.zero;
        _hasBaseline = true;
    }

    void Apply()
    {
        if (!isLocomotionEnabled || !xrOrigin || !arCamera) return;

        if (ARSession.state != ARSessionState.SessionTracking)
        {
            _wasTracking = false; // hold position while tracking is lost
            return;
        }

        // Camera pose in XR Origin space. Invariant to XR Origin's own movement.
        Vector3 p = xrOrigin.InverseTransformPoint(arCamera.position);

        Vector3 s = new Vector3(
            Mathf.Max(horizontalMultiplier, 0.0001f),
            applyVertical ? Mathf.Max(verticalMultiplier, 0.0001f) : 0.0001f,
            Mathf.Max(horizontalMultiplier, 0.0001f));

        if (!_hasBaseline)
        {
            _baseline = p;
            _lastVirtual = Vector3.zero;
            _hasBaseline = true;
        }
        else if (!_wasTracking)
        {
            // Tracking resumed (ARCore may have rebased its origin):
            // choose a new baseline so the virtual position stays continuous.
            _baseline = p - new Vector3(
                _lastVirtual.x / s.x, _lastVirtual.y / s.y, _lastVirtual.z / s.z);
        }
        _wasTracking = true;

        Vector3 virt = Vector3.Scale(s, p - _baseline);
        if (!applyVertical) virt.y = 0f;
        _lastVirtual = virt;

        // camera_world = origin + R*p  =>  origin = spawn + R*(virt - p)
        xrOrigin.position = _spawnPos + xrOrigin.rotation * (virt - p);
    }
}
