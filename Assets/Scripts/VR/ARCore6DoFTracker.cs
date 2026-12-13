using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace VRMode
{
    public class ARCore6DoFTracker : MonoBehaviour
    {
        [SerializeField] private Transform trackingCamera, vrHeadTransform, playerTransform;
        [SerializeField] private float eyeHeight = 1.6f, horizontalMultiplier = 1f, verticalMultiplier = 1f;
        [SerializeField] private bool applyVertical = true;

        public bool IsTrackingActive { get; private set; }
        public bool Has6DoFLock { get; private set; }
        public Pose Raw { get; private set; }
        public Pose Reference { get; private set; }
        public Pose VirtualReference { get; private set; }
        public double SampleTime { get; private set; }
        public double IntervalMs { get; private set; }
        public double InputAgeMs { get; private set; }
        public double ProcessingMs { get; private set; }
        public int Interruptions { get; private set; }
        public int Jumps { get; private set; }
        private int sourceId, lastFrame = -1;
        private bool hadLock, sensorReady, positionalMode;
        private Quaternion sensorReference, sensorAnchor;
        private double acceptAfter;

        public void SetEyeHeight(float height) => eyeHeight = height;
        public void InitializeTracking(Vector3 position, Quaternion rotation, bool usePosition = true)
        {
            if (!vrHeadTransform) return;
            StopTracking();
            positionalMode = usePosition;
            vrHeadTransform.SetPositionAndRotation(position, rotation);
            Interruptions = Jumps = 0;
            hadLock = sensorReady = false;
            SampleTime = 0;
            lastFrame = -1;
            acceptAfter = Time.realtimeSinceStartupAsDouble;
            IsTrackingActive = true;
            Application.onBeforeRender += ApplyLatest;
            ARSession.stateChanged += StateChanged;
        }

        private void StateChanged(ARSessionStateChangedEventArgs state)
        {
            if (state.state != ARSessionState.SessionTracking) Recenter();
        }
        private void OnApplicationPause(bool paused) { if (paused) Recenter(); }
        private void OnDisable() => StopTracking();
        public void StopTracking()
        {
            Application.onBeforeRender -= ApplyLatest;
            ARSession.stateChanged -= StateChanged;
            IsTrackingActive = Has6DoFLock = false;
        }
        public void Recenter()
        {
            if (Has6DoFLock) Interruptions++;
            Has6DoFLock = false;
            acceptAfter = Time.realtimeSinceStartupAsDouble;
        }

        [BeforeRenderOrder(200)]
        private void ApplyLatest()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            double now = Time.realtimeSinceStartupAsDouble;
            var device = positionalMode ? InputSystem.GetDevice<HandheldARInputDevice>() : null;
            var flags = device?.TryGetChildControl<IntegerControl>("trackingState");
            var tracked = device?.TryGetChildControl<ButtonControl>("isTracked");
            const int required = (int)(InputTrackingState.Position | InputTrackingState.Rotation);
            if (ARSession.state != ARSessionState.SessionTracking || device == null || !device.enabled ||
                (tracked != null && !tracked.isPressed) || (flags != null && (flags.ReadValue() & required) != required) ||
                now - device.lastUpdateTime > 0.35 || device.lastUpdateTime <= acceptAfter)
            {
                if (Has6DoFLock) Recenter();
                // Preserve orientation-only viewing on devices without positional tracking.
                // Once AR has locked, hold both axes during an interruption.
                var sensor = AttitudeSensor.current;
                if (!hadLock && sensor != null && sensor.enabled && sensor.lastUpdateTime > acceptAfter)
                {
                    var q = sensor.attitude.ReadValue();
                    if (Quaternion.Dot(q,q) > .9f && Quaternion.Dot(q,q) < 1.1f)
                    {
                        var attitude = new Quaternion(q.x,q.y,-q.z,-q.w).normalized;
                        if (!sensorReady) { sensorReference = attitude; sensorAnchor = vrHeadTransform.rotation; sensorReady = true; }
                        vrHeadTransform.rotation = sensorAnchor * Quaternion.Inverse(sensorReference) * attitude;
                    }
                }
                return;
            }
            double stamp = device.lastUpdateTime;
            if (sourceId == device.deviceId && stamp == SampleTime) return;
            var position = device.devicePosition.ReadValue();
            var rotation = device.deviceRotation.ReadValue();
            float length = Quaternion.Dot(rotation, rotation);
            if (!float.IsFinite(position.sqrMagnitude) || !(length > .9f && length < 1.1f))
            {
                Recenter();
                return;
            }
            var pose = new Pose(position, rotation.normalized);
            double dt = stamp - SampleTime;
            bool continuous = Has6DoFLock && sourceId == device.deviceId && dt > 0 && dt < .35;
            // A metre-scale step between adjacent samples is unlikely in handheld use.
            bool jump = continuous && ((pose.position - Raw.position).magnitude > .6f + 6f * dt ||
                                      Quaternion.Angle(pose.rotation, Raw.rotation) > 50f + 720f * dt);
            if (!continuous || jump)
            {
                if (jump) Jumps++;
                else if (Has6DoFLock) Interruptions++;
                Reference = pose;
                VirtualReference = new Pose(vrHeadTransform.position, vrHeadTransform.rotation);
            }
            IntervalMs = continuous ? dt * 1000 : 0;
            Raw = pose;
            sourceId = device.deviceId;
            SampleTime = stamp;
            InputAgeMs = (now - stamp) * 1000;
            var inverse = Quaternion.Inverse(Reference.rotation);
            var relative = inverse * (pose.position - Reference.position);
            var scaled = Vector3.Scale(relative, new Vector3(horizontalMultiplier, applyVertical ? verticalMultiplier : 0, horizontalMultiplier));
            vrHeadTransform.SetPositionAndRotation(VirtualReference.position + VirtualReference.rotation * scaled,
                VirtualReference.rotation * inverse * pose.rotation);
            hadLock = Has6DoFLock = true;
            ProcessingMs = (Time.realtimeSinceStartupAsDouble - now) * 1000;
        }
    }
}
