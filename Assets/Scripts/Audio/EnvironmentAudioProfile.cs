using System;
using System.Collections.Generic;
using UnityEngine;

namespace AudioSystem
{
    public enum AudioCategory
    {
        NatureDay,
        NatureNight,
        Water,
        Wind,
        UrbanTraffic,
        Mechanical,
        Fire,
        Crowd,
        CulturalChime
    }

    [Serializable]
    public class SpatialSoundEntry
    {
        [Tooltip("Human-readable label for this environmental sound emitter.")]
        public string label = "Sound Source";

        [Tooltip("AudioClip assigned to this emitter.")]
        public AudioClip clip;

        [Tooltip("Semantic category used for telemetry and behavior.")]
        public AudioCategory category = AudioCategory.Wind;

        [Tooltip("Exact world-space position in the scene (derived from inspected geometry).")]
        public Vector3 worldPosition = Vector3.zero;

        [Range(0f, 1f)]
        [Tooltip("Base volume relative to SFX master.")]
        public float baseVolume = 0.45f;

        [Min(0.5f)]
        [Tooltip("Distance inside which volume stays at full level.")]
        public float minDistance = 6f;

        [Min(2f)]
        [Tooltip("Maximum audible attenuation distance.")]
        public float maxDistance = 70f;

        [Range(0f, 1f)]
        [Tooltip("3D spatial blend used in VR Mode (1 = full 3D directional).")]
        public float vrSpatialBlend = 1.0f;

        [Range(0f, 1f)]
        [Tooltip("Spatial blend used in Normal Mode (1 enables full 3D positioning).")]
        public float normalSpatialBlend = 1f;

        [Range(0f, 180f)]
        [Tooltip("Speaker spread angle in degrees for smooth headphone transition.")]
        public float spreadAngle = 45f;

        [Tooltip("Loop continuously or trigger periodically as a spatial one-shot.")]
        public bool loop = true;

        [Min(1f)]
        public float minIntervalSeconds = 15f;

        [Min(2f)]
        public float maxIntervalSeconds = 30f;

        [Range(0f, 1.5f)]
        [Tooltip("Multiplier during full daylight (dayFactor = 1).")]
        public float dayWeight = 1f;

        [Range(0f, 1.5f)]
        [Tooltip("Multiplier during deep night (dayFactor = 0).")]
        public float nightWeight = 1f;
    }

    /// <summary>
    /// Per-environment audio configuration specifying dedicated BGM, optional ambient bed,
    /// and spatially positioned environmental SFX emitters with Day/Night weighting.
    /// </summary>
    [CreateAssetMenu(fileName = "EnvAudioProfile", menuName = "ARVR/Environment Audio Profile")]
    public class EnvironmentAudioProfile : ScriptableObject
    {
        [Header("Scene Identification")]
        public string environmentSceneName;
        public string environmentDisplayName;

        [Header("Background Music (BGM)")]
        public AudioClip bgmClip;

        [Range(0f, 1f)]
        public float bgmBaseVolume = 0.35f;

        [Min(0.1f)]
        public float bgmFadeInSeconds = 2.0f;

        [Min(0.1f)]
        public float bgmFadeOutSeconds = 1.5f;

        [Header("Ambient Bed (Wide Subtle Atmosphere)")]
        public AudioClip ambientBedClip;

        [Range(0f, 1f)]
        public float ambientBedDayVolume = 0.12f;

        [Range(0f, 1f)]
        public float ambientBedNightVolume = 0.08f;

        [Header("Spatial Environmental Sound Sources")]
        public List<SpatialSoundEntry> spatialSounds = new List<SpatialSoundEntry>();
    }
}
