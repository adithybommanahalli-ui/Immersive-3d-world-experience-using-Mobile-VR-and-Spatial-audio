using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;

namespace EditorTools
{
    /// <summary>
    /// Tools to optimize Android APK build size:
    /// - Enables LZ4HC package compression
    /// - Configures ASTC texture compression
    /// - Strips unused engine code and enables IL2CPP optimizations
    /// </summary>
    public static class AndroidBuildOptimizer
    {
        [MenuItem("Tools/1. Optimize Android Build Settings (Reduce Size)")]
        public static void OptimizeBuildSettings()
        {
            Debug.Log("[BuildOptimizer] Applying high-efficiency Android build optimizations...");

            // 1. Enable LZ4HC / package compression
            EditorUserBuildSettings.compressFilesInPackage = true;
            EditorUserBuildSettings.buildAppBundle = false; // Set to true if building for Google Play (.aab)

            // 2. Set Android Texture Compression to ASTC (industry standard for modern mobile XR)
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            // 3. Set IL2CPP code generation to Optimize Size
            UnityEditor.Build.NamedBuildTarget androidTarget = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetIl2CppCompilerConfiguration(androidTarget, Il2CppCompilerConfiguration.Master);
            PlayerSettings.SetIl2CppCodeGeneration(androidTarget, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);

            // 4. Managed stripping level to Medium (removes unused C# runtime methods)
            PlayerSettings.SetManagedStrippingLevel(androidTarget, ManagedStrippingLevel.Medium);

            // 5. Global Texture Mipmap Limit (prevents 4K/8K uncompressed textures from exploding APK data)
            QualitySettings.globalTextureMipmapLimit = 1;

            AssetDatabase.SaveAssets();

            Debug.Log("[BuildOptimizer] ✅ Optimizations applied successfully!\n" +
                      "• Package Compression: LZ4HC Enabled\n" +
                      "• Texture Format: ASTC (Modern Mobile Compression)\n" +
                      "• IL2CPP: Optimize Size (Master)\n" +
                      "• Texture Mipmap Limit: 1 (halves raw 4K texture bulk)\n" +
                      "• Managed Stripping: Medium");

            EditorUtility.DisplayDialog("Build Settings Optimized",
                "Android build settings have been optimized for size:\n\n" +
                "1. Texture Subtarget: ASTC (Hardware Compressed)\n" +
                "2. Package Compression: LZ4HC Enabled\n" +
                "3. IL2CPP: Size-Optimized Code Generation\n" +
                "4. Mipmap Limiting: Enabled\n\n" +
                "You can now run 'Tools/2. Build Size-Optimized APK' or build via File -> Build Settings.",
                "OK");
        }

        [MenuItem("Tools/2. Build Size-Optimized APK")]
        public static void BuildOptimizedAPK()
        {
            OptimizeBuildSettings();

            string buildDir = "Builds";
            if (!Directory.Exists(buildDir))
            {
                Directory.CreateDirectory(buildDir);
            }

            string apkPath = Path.Combine(buildDir, "ARVR_Explorer_Optimized.apk");

            string[] scenes = { "Assets/city_arvr.unity" };

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.CompressWithLz4HC
            };

            Debug.Log($"[BuildOptimizer] Starting optimized build to {apkPath}...");
            var report = BuildPipeline.BuildPlayer(options);

            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                FileInfo fi = new FileInfo(apkPath);
                float sizeMB = fi.Length / (1024f * 1024f);
                Debug.Log($"[BuildOptimizer] 🎉 Build Succeeded! APK Size: {sizeMB:F1} MB (saved to {apkPath})");
                EditorUtility.DisplayDialog("Build Complete",
                    $"Optimized APK created successfully!\n\nLocation: {apkPath}\nFinal Size: {sizeMB:F1} MB",
                    "OK");
            }
            else
            {
                Debug.LogError($"[BuildOptimizer] ❌ Build failed with result: {report.summary.result}");
            }
        }
    }
}
