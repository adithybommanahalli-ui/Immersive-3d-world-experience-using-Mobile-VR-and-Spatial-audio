using System;
using System.IO;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using VRMode;

public class AR6DoFDiagnostic : MonoBehaviour
{
    public ARSession session;
    public Transform arCamera, playerTransform, vrHeadTransform;
    public ARCore6DoFTracker tracker;
    public bool showHUD;
    private StreamWriter log;
    private Camera eye;
    private float nextRefresh;
    private string display;
    private int pendingRows;
    private readonly FrameTiming[] timings = new FrameTiming[1];
    private ARCameraManager cameraManager;
    private long cameraStamp, cameraInterval;
    private void OnCameraFrame(ARCameraFrameEventArgs args)
    {
        if (!args.timestampNs.HasValue) return;
        long stamp = args.timestampNs.Value;
        cameraInterval = cameraStamp > 0 && stamp > cameraStamp ? stamp - cameraStamp : 0;
        cameraStamp = stamp;
    }
    private void Awake()
    {
        showHUD = false;
        if (vrHeadTransform) eye = vrHeadTransform.GetComponentInChildren<Camera>(true);
    }
    private void OnDisable() { StopRecording(); }
    private void StopRecording()
    {
        if (cameraManager) cameraManager.frameReceived -= OnCameraFrame;
        log?.Dispose();
        log = null;
        showHUD = false;
    }
    private void Toggle()
    {
        if (showHUD) { StopRecording(); return; }
        try
        {
            var name = $"tracking-{gameObject.scene.name}-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.csv";
            log = new StreamWriter(Path.Combine(Application.persistentDataPath, name));
            log.WriteLine("frame,realtime_s,input_s,state,reason,lock,raw_pos,raw_quat,ref_pos,ref_quat,virtual_ref_pos,virtual_ref_quat,head_pos,head_quat,eye_pos,eye_quat,frame_ms,input_interval_ms,input_age_ms,tracking_ms,losses,jumps,camera_frame_ns,camera_interval_ns,cpu_main_ms,gpu_ms,allocated_bytes");
            cameraStamp = cameraInterval = 0;
            cameraManager = arCamera ? arCamera.GetComponent<ARCameraManager>() : null;
            if (cameraManager) cameraManager.frameReceived += OnCameraFrame;
            showHUD = true;
        }
        catch (IOException e) { Debug.LogWarning(e.Message); StopRecording(); }
    }
    private void Update()
    {
        if (!showHUD || !tracker || !vrHeadTransform) return;
        var t = tracker;
        var target = eye ? eye.transform : vrHeadTransform;
        var head = vrHeadTransform;
        double now = Time.realtimeSinceStartupAsDouble;
        float frameMs = Time.unscaledDeltaTime * 1000;
        try
        {
            FrameTimingManager.CaptureFrameTimings();
            bool hasTiming = FrameTimingManager.GetLatestTimings(1, timings) > 0;
            double main = hasTiming ? timings[0].cpuMainThreadFrameTime : double.NaN;
            double gpu = hasTiming ? timings[0].gpuFrameTime : double.NaN;
            log.WriteLine(FormattableString.Invariant($"{Time.frameCount},{now:F6},{t.SampleTime:F6},{ARSession.state},{ARSession.notTrackingReason},{t.Has6DoFLock},{V(t.Raw.position)},{Q(t.Raw.rotation)},{V(t.Reference.position)},{Q(t.Reference.rotation)},{V(t.VirtualReference.position)},{Q(t.VirtualReference.rotation)},{V(head.position)},{Q(head.rotation)},{V(target.position)},{Q(target.rotation)},{frameMs:F3},{t.IntervalMs:F3},{t.InputAgeMs:F3},{t.ProcessingMs:F3},{t.Interruptions},{t.Jumps},{cameraStamp},{cameraInterval},{main:F3},{gpu:F3},{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}"));
            if (++pendingRows >= 60) { log.Flush(); pendingRows = 0; }
        }
        catch (IOException e) { Debug.LogWarning(e.Message); StopRecording(); return; }
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .2f;
        display = $"AR {ARSession.state} / {ARSession.notTrackingReason}    6DoF {t.Has6DoFLock}\nRaw {t.Raw.position:F3}   {t.Raw.rotation.eulerAngles:F1}\nReference {t.Reference.position:F3}   {t.Reference.rotation.eulerAngles:F1}\nHead {head.position:F3}   eye {target.position:F3}   {target.eulerAngles:F1}\nRelative metres {Quaternion.Inverse(t.Reference.rotation)*(t.Raw.position-t.Reference.position):F3}   angles {(Quaternion.Inverse(t.Reference.rotation)*t.Raw.rotation).eulerAngles:F1}\nFrame {frameMs:F1} ms   input interval {t.IntervalMs:F1} ms   age {t.InputAgeMs:F1} ms\nMapping {t.ProcessingMs:F3} ms   interruptions {t.Interruptions}   jumps {t.Jumps}";
    }
    private static string V(Vector3 v) => FormattableString.Invariant($"{v.x:R} {v.y:R} {v.z:R}");
    private static string Q(Quaternion q) => FormattableString.Invariant($"{q.x:R} {q.y:R} {q.z:R} {q.w:R}");
    private void OnGUI()
    {
        if (GUI.Button(new Rect(10, 10, 160, 44), showHUD ? "Stop tracking log" : "Tracking diagnostics")) Toggle();
        if (showHUD) GUI.Box(new Rect(10, 60, 620, 180), display ?? "Waiting for sample");
    }
}
