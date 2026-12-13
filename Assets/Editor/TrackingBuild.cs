using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
public static class TrackingBuild
{
    [MenuItem("Tools/Build Tracking Test APK")]
    public static void BuildAndroid()
    {
        var options = new BuildPlayerOptions {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = "Builds/ARVR-Tracking-Test.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new Exception("Android build failed: " + report.summary.result);
    }
}
