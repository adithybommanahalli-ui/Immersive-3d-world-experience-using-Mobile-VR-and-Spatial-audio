using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using AudioSystem;

namespace ARVR.EditorTools
{
    [InitializeOnLoad]
    public static class AudioSetupTool
    {
        private const string ProfilesFolder = "Assets/Resources/AudioProfiles";
        private const string ReportPath = "Logs/AudioValidationReport.txt";

        static AudioSetupTool()
        {
            EditorApplication.delayCall += RunIfNeeded;
        }

        private static void RunIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string checkAsset = $"{ProfilesFolder}/Profile_Scene_RomeRiverside.asset";
            if (!File.Exists(Path.GetFullPath(checkAsset)) || !File.Exists(Path.GetFullPath(ReportPath)))
            {
                RunSetup();
            }
        }

        [MenuItem("Tools/Configure Audio Assets & Generate 7 Audio Profiles")]
        public static void RunSetup()
        {
            EnsureFolders();
            ConfigureAudioImporters();
            GenerateAllProfiles();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateAudioSystem();
            Debug.Log("[AudioSetupTool] Completed audio importer configuration, profile generation, and validation.");
        }

        [MenuItem("Tools/Validate Audio System")]
        public static void ValidateAudioSystem()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== ARVR AUDIO SYSTEM VALIDATION ===");
            sb.AppendLine($"Timestamp: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            var profiles = Resources.LoadAll<EnvironmentAudioProfile>("AudioProfiles");
            sb.AppendLine($"Loaded Profiles Count: {profiles.Length}/7");

            var uniqueBgms = new HashSet<AudioClip>();
            int totalSpatialEntries = 0;
            bool allValid = profiles.Length == 7;

            foreach (var p in profiles)
            {
                if (p == null) { allValid = false; continue; }
                bool bgmOk = p.bgmClip != null && p.bgmClip.length > 1f;
                bool bedOk = p.ambientBedClip != null && p.ambientBedClip.length > 0.5f;
                bool sfxOk = p.spatialSounds != null && p.spatialSounds.Count >= 4;
                if (p.bgmClip != null) uniqueBgms.Add(p.bgmClip);

                int validClips = 0;
                if (p.spatialSounds != null)
                {
                    foreach (var s in p.spatialSounds)
                    {
                        if (s.clip != null && s.maxDistance > s.minDistance && s.minDistance >= 0.5f)
                            validClips++;
                    }
                    totalSpatialEntries += p.spatialSounds.Count;
                    if (validClips != p.spatialSounds.Count) allValid = false;
                }

                if (!bgmOk || !bedOk || !sfxOk) allValid = false;

                sb.AppendLine($"Profile [{p.environmentSceneName}] ('{p.environmentDisplayName}'): " +
                    $"BGM={(p.bgmClip != null ? $"{p.bgmClip.name} ({p.bgmClip.length:F1}s)" : "MISSING")}, " +
                    $"Bed={(p.ambientBedClip != null ? p.ambientBedClip.name : "NONE")}, " +
                    $"SpatialSources={validClips}/{(p.spatialSounds != null ? p.spatialSounds.Count : 0)}");
            }

            sb.AppendLine($"Unique BGM Tracks: {uniqueBgms.Count}/{profiles.Length}");
            if (uniqueBgms.Count != 7) allValid = false;
            sb.AppendLine($"Total Spatial Sound Sources: {totalSpatialEntries}");

            // Check AudioClip importers
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" });
            int validImporters = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (importer == null || clip == null || clip.length <= 0f)
                {
                    allValid = false;
                    sb.AppendLine($"FAILED CLIP: {path}");
                    continue;
                }
                bool isBgm = path.Replace("\\", "/").Contains("/BGM/");
                var def = importer.defaultSampleSettings;
                bool loadOk = isBgm ? (def.loadType == AudioClipLoadType.Streaming) : (def.loadType != AudioClipLoadType.Streaming);
                if (def.compressionFormat == AudioCompressionFormat.Vorbis && loadOk)
                    validImporters++;
                else
                    sb.AppendLine($"WARN IMPORTER: {path} format={def.compressionFormat} loadType={def.loadType}");
            }
            sb.AppendLine($"Valid Vorbis AudioClips: {validImporters}/{guids.Length}");

            // Verify VR spatial blend differentiation and day/night weighting across profiles
            int vrReadyCount = 0;
            int dayNightReadyCount = 0;
            foreach (var p in profiles)
            {
                if (p == null || p.spatialSounds == null) continue;
                bool hasVr3D = false;
                bool hasDayNightDelta = Mathf.Abs(p.ambientBedDayVolume - p.ambientBedNightVolume) > 0.001f;
                foreach (var s in p.spatialSounds)
                {
                    if (s.vrSpatialBlend >= 0.9f && s.normalSpatialBlend >= 0.9f && s.maxDistance > s.minDistance)
                        hasVr3D = true;
                    if (Mathf.Abs(s.dayWeight - s.nightWeight) > 0.05f)
                        hasDayNightDelta = true;
                }
                if (hasVr3D) vrReadyCount++;
                if (hasDayNightDelta) dayNightReadyCount++;
            }
            sb.AppendLine($"VR 3D Spatial Profiles: {vrReadyCount}/7");
            sb.AppendLine($"Day/Night Dynamic Profiles: {dayNightReadyCount}/7");
            if (vrReadyCount != 7 || dayNightReadyCount != 7) allValid = false;

            // Non-destructive PlayerPrefs persistence round-trip check
            float prevMaster = PlayerPrefs.GetFloat("Audio_MasterVolume", 0.85f);
            PlayerPrefs.SetFloat("Audio_MasterVolume", 0.42f);
            PlayerPrefs.Save();
            bool prefsOk = Mathf.Approximately(PlayerPrefs.GetFloat("Audio_MasterVolume", -1f), 0.42f);
            PlayerPrefs.SetFloat("Audio_MasterVolume", prevMaster);
            PlayerPrefs.Save();
            sb.AppendLine($"PlayerPrefs Persistence Check: {(prefsOk ? "PASS" : "FAIL")}");
            if (!prefsOk) allValid = false;

            sb.AppendLine($"STATUS: {(allValid ? "PASS" : "CHECK_WARNINGS")}");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ReportPath)));
            File.WriteAllText(Path.GetFullPath(ReportPath), sb.ToString());
            Debug.Log(sb.ToString());
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(ProfilesFolder))
                AssetDatabase.CreateFolder("Assets/Resources", "AudioProfiles");
        }

        private static void ConfigureAudioImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" });
            int configured = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                bool isBgm = path.Replace("\\", "/").Contains("/BGM/");
                string fileName = Path.GetFileName(path);

                bool keepStereoBed = isBgm
                    || fileName == "SFX_Wind_Breeze.wav"
                    || fileName == "SFX_Waves_Shore.mp3"
                    || fileName == "SFX_City_Hum.wav";

                long fileSize = 0;
                string fullPath = Path.GetFullPath(path);
                if (File.Exists(fullPath))
                    fileSize = new FileInfo(fullPath).Length;

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;

                if (isBgm)
                {
                    settings.loadType = AudioClipLoadType.Streaming;
                    settings.quality = 0.6f;
                    importer.loadInBackground = true;
                    importer.forceToMono = false;
                }
                else
                {
                    // Short clips (< 200 KB) decompress on load; longer loops use CompressedInMemory
                    settings.loadType = (fileSize > 0 && fileSize < 200 * 1024)
                        ? AudioClipLoadType.DecompressOnLoad
                        : AudioClipLoadType.CompressedInMemory;
                    settings.quality = 0.7f;
                    importer.loadInBackground = false;
                    importer.forceToMono = !keepStereoBed;
                }

                importer.defaultSampleSettings = settings;

                // Mirror mobile-friendly compression on Android override if enabled
                importer.SetOverrideSampleSettings("Android", settings);
                importer.SaveAndReimport();
                configured++;
            }

            Debug.Log($"[AudioSetupTool] Configured AudioImporter settings on {configured} audio clips.");
        }

        private static AudioClip LoadBgm(string fileName)
        {
            string path = $"Assets/Audio/BGM/{fileName}";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[AudioSetupTool] Missing BGM clip at {path}");
            return clip;
        }

        private static AudioClip LoadSfx(string fileName)
        {
            string path = $"Assets/Audio/SFX/{fileName}";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning($"[AudioSetupTool] Missing SFX clip at {path}");
            return clip;
        }

        private static SpatialSoundEntry MakeEntry(
            string label,
            AudioClip clip,
            AudioCategory category,
            Vector3 worldPos,
            float baseVol,
            float minDist,
            float maxDist,
            float vrBlend = 1.0f,
            float normalBlend = 1f,
            float spread = 45f,
            bool loop = true,
            float dayWeight = 1.0f,
            float nightWeight = 1.0f,
            float minInt = 15f,
            float maxInt = 30f)
        {
            return new SpatialSoundEntry
            {
                label = label,
                clip = clip,
                category = category,
                worldPosition = worldPos,
                baseVolume = baseVol,
                minDistance = minDist,
                maxDistance = maxDist,
                vrSpatialBlend = vrBlend,
                normalSpatialBlend = normalBlend,
                spreadAngle = spread,
                loop = loop,
                minIntervalSeconds = minInt,
                maxIntervalSeconds = maxInt,
                dayWeight = dayWeight,
                nightWeight = nightWeight
            };
        }

        private static void SaveProfile(
            string sceneName,
            string displayName,
            AudioClip bgm,
            float bgmVol,
            AudioClip bed,
            float bedDayVol,
            float bedNightVol,
            List<SpatialSoundEntry> entries)
        {
            string assetPath = $"{ProfilesFolder}/Profile_{sceneName}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<EnvironmentAudioProfile>(assetPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<EnvironmentAudioProfile>();
                AssetDatabase.CreateAsset(profile, assetPath);
            }

            profile.environmentSceneName = sceneName;
            profile.environmentDisplayName = displayName;
            profile.bgmClip = bgm;
            profile.bgmBaseVolume = bgmVol;
            profile.bgmFadeInSeconds = 2.0f;
            profile.bgmFadeOutSeconds = 1.5f;
            profile.ambientBedClip = bed;
            profile.ambientBedDayVolume = bedDayVol;
            profile.ambientBedNightVolume = bedNightVol;
            profile.spatialSounds = entries;

            EditorUtility.SetDirty(profile);
        }

        private static void GenerateAllProfiles()
        {
            var clipCityHum = LoadSfx("SFX_City_Hum.wav");
            var clipTraffic = LoadSfx("SFX_Traffic_Road.ogg");
            var clipWind = LoadSfx("SFX_Wind_Breeze.wav");
            var clipHeli = LoadSfx("SFX_Helicopter_Hover.mp3");
            var clipCrowd = LoadSfx("SFX_Crowd_Ambience.ogg");
            var clipFire = LoadSfx("SFX_Fire_Crackling.ogg");
            var clipCrickets = LoadSfx("SFX_Crickets_Night.mp3");
            var clipBirdsDay = LoadSfx("SFX_Birds_Day.ogg");
            var clipParkBirds = LoadSfx("SFX_Park_Birds.wav");
            var clipChime = LoadSfx("SFX_Temple_Chime.wav");
            var clipWaves = LoadSfx("SFX_Waves_Shore.mp3");
            var clipRiver = LoadSfx("SFX_River_Flow.wav");
            var clipFountain = LoadSfx("SFX_Fountain_Water.wav");
            var clipRaceCar = LoadSfx("SFX_RaceCar_Engine.wav");

            // 1. Scene_ModernCity
            SaveProfile(
                "Scene_ModernCity",
                "Modern City",
                LoadBgm("BGM_ModernCity.mp3"),
                0.32f,
                clipCityHum,
                0.14f,
                0.08f,
                new List<SpatialSoundEntry>
                {
                    MakeEntry("Helicopter_Hover", clipHeli, AudioCategory.Mechanical,
                        new Vector3(-10.2f, 52.6f, 25.2f), 0.42f, 12f, 110f, 1f, 1f, 40f, true, 1.0f, 0.45f),
                    MakeEntry("Traffic_Intersection_East", clipTraffic, AudioCategory.UrbanTraffic,
                        new Vector3(41.4f, -1.5f, 6.8f), 0.45f, 8f, 85f, 1f, 1f, 55f, true, 1.0f, 0.45f),
                    MakeEntry("Traffic_Intersection_SouthEast", clipTraffic, AudioCategory.UrbanTraffic,
                        new Vector3(40.3f, -1.3f, -57.4f), 0.42f, 8f, 85f, 1f, 1f, 55f, true, 1.0f, 0.40f),
                    MakeEntry("Skyscraper_Canyon_Wind", clipWind, AudioCategory.Wind,
                        new Vector3(14.3f, 22.0f, 7.0f), 0.28f, 10f, 90f, 1f, 1f, 75f, true, 0.7f, 1.0f)
                });

            // 2. Scene_ModularCity
            SaveProfile(
                "Scene_ModularCity",
                "Modular City",
                LoadBgm("BGM_ModularCity.ogg"),
                0.32f,
                clipCityHum,
                0.12f,
                0.07f,
                new List<SpatialSoundEntry>
                {
                    MakeEntry("StreetLights_Traffic_South", clipTraffic, AudioCategory.UrbanTraffic,
                        new Vector3(-22.8f, -1.1f, -27.9f), 0.40f, 8f, 75f, 1f, 1f, 50f, true, 1.0f, 0.35f),
                    MakeEntry("StreetLights_Hum_West", clipCityHum, AudioCategory.UrbanTraffic,
                        new Vector3(-34.8f, -0.4f, -9.5f), 0.36f, 8f, 70f, 1f, 1f, 60f, true, 0.9f, 0.6f),
                    MakeEntry("Plaza_Wind_Draft", clipWind, AudioCategory.Wind,
                        new Vector3(-27.1f, 3.0f, -7.4f), 0.28f, 8f, 75f, 1f, 1f, 75f, true, 0.7f, 1.0f),
                    MakeEntry("Pedestrian_Block_Ambience", clipCrowd, AudioCategory.Crowd,
                        new Vector3(-6.0f, 1.0f, -5.7f), 0.26f, 6f, 55f, 1f, 1f, 45f, true, 0.95f, 0.15f)
                });

            // 3. Scene_MedievalFortress
            SaveProfile(
                "Scene_MedievalFortress",
                "Medieval Fortress",
                LoadBgm("BGM_MedievalFortress.mp3"),
                0.34f,
                clipWind,
                0.14f,
                0.18f,
                new List<SpatialSoundEntry>
                {
                    MakeEntry("Courtyard_Torches_Fire", clipFire, AudioCategory.Fire,
                        new Vector3(-23.0f, -2.5f, 15.6f), 0.65f, 4f, 48f, 1f, 1f, 35f, true, 0.75f, 1.2f),
                    MakeEntry("Timber_Hearth_Crackling", clipFire, AudioCategory.Fire,
                        new Vector3(-20.3f, 0.8f, 15.7f), 0.50f, 3.5f, 42f, 1f, 1f, 35f, true, 0.7f, 1.15f),
                    MakeEntry("Outer_Ramparts_Wind", clipWind, AudioCategory.Wind,
                        new Vector3(27.0f, 2.5f, 5.6f), 0.42f, 8f, 80f, 1f, 1f, 80f, true, 0.8f, 1.05f),
                    MakeEntry("Fortress_Keep_Crickets_Night", clipCrickets, AudioCategory.NatureNight,
                        new Vector3(-23.4f, 1.0f, 13.8f), 0.36f, 8f, 70f, 1f, 1f, 65f, true, 0.0f, 1.0f)
                });

            // 4. Scene_MomoyamaCastle
            SaveProfile(
                "Scene_MomoyamaCastle",
                "Momoyama Castle",
                LoadBgm("BGM_MomoyamaCastle.wav"),
                0.35f,
                clipWind,
                0.12f,
                0.14f,
                new List<SpatialSoundEntry>
                {
                    MakeEntry("Castle_Courtyard_Chime", clipChime, AudioCategory.CulturalChime,
                        new Vector3(0.0f, 3.0f, 12.0f), 0.48f, 6f, 80f, 1f, 1f, 40f, false, 1.0f, 0.65f, 18f, 34f),
                    MakeEntry("Forested_Hill_Birds_West", clipBirdsDay, AudioCategory.NatureDay,
                        new Vector3(-25.0f, 4.0f, 18.0f), 0.45f, 8f, 95f, 1f, 1f, 55f, true, 1.1f, 0.0f),
                    MakeEntry("Garden_Birds_East", clipParkBirds, AudioCategory.NatureDay,
                        new Vector3(25.0f, 4.0f, -15.0f), 0.42f, 8f, 90f, 1f, 1f, 55f, true, 1.0f, 0.0f),
                    MakeEntry("Hillside_Foliage_Wind", clipWind, AudioCategory.Wind,
                        new Vector3(-15.0f, 8.0f, 35.0f), 0.36f, 10f, 110f, 1f, 1f, 85f, true, 0.85f, 1.0f),
                    MakeEntry("Garden_Crickets_Night", clipCrickets, AudioCategory.NatureNight,
                        new Vector3(-20.0f, 2.0f, 12.0f), 0.45f, 8f, 85f, 1f, 1f, 65f, true, 0.0f, 1.1f)
                });

            // 5. Scene_NewYorkHighway
            SaveProfile(
                "Scene_NewYorkHighway",
                "New York Highway",
                LoadBgm("BGM_NewYorkHighway.ogg"),
                0.30f,
                clipCityHum,
                0.14f,
                0.09f,
                new List<SpatialSoundEntry>
                {
                    MakeEntry("Highway_Traffic_Main", clipTraffic, AudioCategory.UrbanTraffic,
                        new Vector3(-177.4f, 17.9f, 63.8f), 0.55f, 40f, 450f, 1f, 1f, 60f, true, 1.05f, 0.50f),
                    MakeEntry("NYC_Road_Traffic_North", clipTraffic, AudioCategory.UrbanTraffic,
                        new Vector3(-36.2f, 29.0f, 221.1f), 0.45f, 40f, 420f, 1f, 1f, 60f, true, 1.0f, 0.45f),
                    MakeEntry("Harbor_Shore_Waves", clipWaves, AudioCategory.Water,
                        new Vector3(-220.0f, -15.0f, -33.7f), 0.48f, 50f, 520f, 1f, 1f, 80f, true, 0.85f, 1.10f),
                    MakeEntry("Embankment_Trees_Birds", clipParkBirds, AudioCategory.NatureDay,
                        new Vector3(153.8f, 9.5f, 50.2f), 0.36f, 30f, 260f, 1f, 1f, 55f, true, 1.0f, 0.0f),
                    MakeEntry("Bridge_Wind_Gusts", clipWind, AudioCategory.Wind,
                        new Vector3(724.4f, 24.2f, 77.6f), 0.38f, 80f, 850f, 1f, 1f, 90f, true, 0.8f, 1.0f)
                });

            // 6. Scene_RacingTrack
            SaveProfile(
                "Scene_RacingTrack",
                "Racing Track",
                LoadBgm("BGM_RacingTrack.ogg"),
                0.30f,
                clipWind,
                0.12f,
                0.14f,
                new List<SpatialSoundEntry>
                {
                    MakeEntry("Porsche_StartGrid_Engine", clipRaceCar, AudioCategory.Mechanical,
                        new Vector3(60.1f, 0.5f, 2.5f), 0.52f, 12f, 160f, 1f, 1f, 40f, true, 1.05f, 0.35f),
                    MakeEntry("Track_Turn_Car_North", clipRaceCar, AudioCategory.Mechanical,
                        new Vector3(-18.5f, 8.0f, 170.0f), 0.48f, 18f, 240f, 1f, 1f, 45f, true, 1.0f, 0.30f),
                    MakeEntry("Grandstand_Crowd_Cheers", clipCrowd, AudioCategory.Crowd,
                        new Vector3(42.7f, 7.3f, -11.1f), 0.42f, 12f, 130f, 1f, 1f, 65f, true, 1.0f, 0.20f),
                    MakeEntry("Woods_Hillside_Birds", clipBirdsDay, AudioCategory.NatureDay,
                        new Vector3(70.0f, 3.0f, 29.6f), 0.38f, 15f, 140f, 1f, 1f, 60f, true, 1.0f, 0.0f),
                    MakeEntry("Lakeside_Water_Edge", clipWaves, AudioCategory.Water,
                        new Vector3(-222.2f, -0.5f, 90.1f), 0.45f, 30f, 300f, 1f, 1f, 80f, true, 0.75f, 1.05f),
                    MakeEntry("Woods_Night_Crickets", clipCrickets, AudioCategory.NatureNight,
                        new Vector3(70.0f, 1.5f, 29.6f), 0.40f, 15f, 140f, 1f, 1f, 65f, true, 0.0f, 1.1f)
                });

            // 7. Scene_RomeRiverside
            SaveProfile(
                "Scene_RomeRiverside",
                "Rome Riverside",
                LoadBgm("BGM_RomeRiverside.ogg"),
                0.34f,
                clipWind,
                0.11f,
                0.14f,
                new List<SpatialSoundEntry>
                {
                    MakeEntry("Central_Plaza_Fountain", clipFountain, AudioCategory.Water,
                        new Vector3(-16.0f, 18.0f, -67.3f), 0.62f, 8f, 125f, 1f, 1f, 45f, true, 1.0f, 0.85f),
                    MakeEntry("Tiber_River_Flow_North", clipRiver, AudioCategory.Water,
                        new Vector3(-45.0f, 15.0f, -60.0f), 0.56f, 14f, 130f, 1f, 1f, 75f, true, 0.90f, 1.05f),
                    MakeEntry("Tiber_River_Flow_South", clipRiver, AudioCategory.Water,
                        new Vector3(-45.0f, 15.0f, -100.0f), 0.52f, 14f, 145f, 1f, 1f, 75f, true, 0.90f, 1.05f),
                    MakeEntry("Roman_Brazier_Fire", clipFire, AudioCategory.Fire,
                        new Vector3(-1.5f, 19.3f, -114.3f), 0.60f, 5f, 135f, 1f, 1f, 35f, true, 0.65f, 1.25f),
                    MakeEntry("Riverside_Trees_Birds", clipParkBirds, AudioCategory.NatureDay,
                        new Vector3(-19.9f, 20.0f, -70.9f), 0.42f, 10f, 125f, 1f, 1f, 55f, true, 1.05f, 0.0f),
                    MakeEntry("Riverside_Night_Crickets", clipCrickets, AudioCategory.NatureNight,
                        new Vector3(-24.0f, 18.5f, -75.0f), 0.42f, 10f, 125f, 1f, 1f, 65f, true, 0.0f, 1.15f)
                });
        }
    }
}
