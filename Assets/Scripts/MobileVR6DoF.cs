using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Legacy 6DoF component preserved for backward compatibility.
/// Coordinates with ARCore tracking and VR viewpoint.
/// In the updated architecture, 6DoF tracking is managed seamlessly by ARCore6DoFTracker and XRModeManager.
/// </summary>
public class MobileVR6DoF : MonoBehaviour
{
    [Header("ARCore tracking camera")]
    public Transform trackingCamera;

    [Header("Virtual VR camera")]
    public Transform vrCamera;

    [Header("Mode Control")]
    [Tooltip("Set to true only when legacy direct tracking is active without XRModeManager.")]
    public bool directTrackingActive = false;

    private Vector3 startTrackingPosition;
    private Quaternion startTrackingRotation = Quaternion.identity;
    private bool hasBaseline = false;

    void Start()
    {
        if (trackingCamera == null || vrCamera == null)
        {
            return;
        }
    }

    void LateUpdate()
    {
        if (!directTrackingActive || trackingCamera == null || vrCamera == null)
            return;

        if (ARSession.state != ARSessionState.SessionTracking)
            return;

        if (!hasBaseline)
        {
            startTrackingPosition = trackingCamera.localPosition;
            startTrackingRotation = trackingCamera.localRotation;
            hasBaseline = true;
            return;
        }

        // Physical phone translation relative to starting position
        Vector3 positionDelta = trackingCamera.localPosition - startTrackingPosition;

        // Physical phone rotation relative to starting rotation
        Quaternion rotationDelta = Quaternion.Inverse(startTrackingRotation) * trackingCamera.localRotation;

        // Apply 6DoF delta relative to current baseline
        transform.localRotation = rotationDelta;

        // Keep the virtual camera at the player's origin
        vrCamera.localPosition = Vector3.zero;
        vrCamera.localRotation = Quaternion.identity;
    }
}
