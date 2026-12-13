using UnityEngine;
using UnityEngine.Profiling;

namespace Core
{
    /// <summary>
    /// Lightweight runtime performance monitor.
    /// Displays FPS, memory usage, and environment stats via OnGUI.
    /// Toggleable with a small button.
    /// </summary>
    public class PerformanceMonitor : MonoBehaviour
    {
        [SerializeField] private bool showHUD = false;

        private float deltaTime = 0f;
        private float fps = 0f;
        private float fpsUpdateTimer = 0f;
        private int frameCount = 0;

        private void Update()
        {
            deltaTime += (Time.unscaledDeltaTime - deltaTime) * 0.1f;
            frameCount++;
            fpsUpdateTimer += Time.unscaledDeltaTime;

            if (fpsUpdateTimer >= 0.5f)
            {
                fps = frameCount / fpsUpdateTimer;
                frameCount = 0;
                fpsUpdateTimer = 0f;
            }
        }

        private void OnGUI()
        {
            float btnW = 80, btnH = 30;
            float x = Screen.width - btnW - 10;

            if (GUI.Button(new Rect(x, 10, btnW, btnH), showHUD ? "PERF ✕" : "PERF"))
            {
                showHUD = !showHUD;
            }

            if (!showHUD) return;

            long totalMem = Profiler.GetTotalAllocatedMemoryLong();
            long reservedMem = Profiler.GetTotalReservedMemoryLong();
            long usedTexMem = Profiler.GetAllocatedMemoryForGraphicsDriver();

            string fpsColor = fps >= 55 ? "green" : fps >= 30 ? "yellow" : "red";

            GUIStyle style = new GUIStyle(GUI.skin.box);
            style.fontSize = 16;
            style.normal.textColor = Color.white;
            style.alignment = TextAnchor.UpperLeft;

            string text =
                $"FPS: {fps:F0} ({deltaTime * 1000f:F1} ms)\n" +
                $"Allocated: {totalMem / (1024f * 1024f):F0} MB\n" +
                $"Reserved: {reservedMem / (1024f * 1024f):F0} MB\n" +
                $"Graphics: {usedTexMem / (1024f * 1024f):F0} MB\n" +
                $"Screen: {Screen.width}x{Screen.height}\n" +
                $"Quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]}";

            GUI.Box(new Rect(x - 200, 45, 290, 130), text, style);
        }
    }
}
