using UnityEngine;

namespace EnvironmentSystem
{
    /// <summary>
    /// Per-environment configuration. One profile per GLB model.
    /// Created automatically by the editor setup tool or manually.
    /// </summary>
    [CreateAssetMenu(fileName = "NewEnvironmentProfile", menuName = "ARVR/Environment Profile")]
    public class EnvironmentProfile : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Display name shown in the environment selection menu.")]
        public string displayName = "Untitled Environment";

        [TextArea(2, 4)]
        [Tooltip("Short description of the environment.")]
        public string description = "";

        [Tooltip("Preview thumbnail for the menu card. Can be null.")]
        public Texture2D thumbnail;

        [Header("Asset Reference")]
        [Tooltip("The imported GLB root GameObject (drag the .glb file here).")]
        public GameObject prefab;

        [Tooltip("Filename of the GLB (used for identification).")]
        public string glbFileName;

        [Header("Transform")]
        [Tooltip("Scale multiplier applied to the environment root.")]
        public float environmentScale = 1f;

        [Tooltip("Position offset applied to the environment root.")]
        public Vector3 environmentOffset = Vector3.zero;

        [Tooltip("Y-axis rotation applied to the environment root (degrees).")]
        public float environmentYRotation = 0f;

        [Header("Player Spawn")]
        [Tooltip("World position where the player spawns.")]
        public Vector3 spawnPosition = new Vector3(0f, 1f, 0f);

        [Tooltip("Y-axis rotation for the player's initial facing direction (degrees).")]
        public float spawnYRotation = 0f;

        [Tooltip("Standing eye height above ground (meters).")]
        public float eyeHeight = 1.6f;

        [Header("Ground Detection")]
        [Tooltip("Y level of the ground plane in the environment's local space.")]
        public float groundLevel = 0f;

        [Header("Features")]
        [Tooltip("Does this environment contain water surfaces?")]
        public bool hasWater = false;

        [Tooltip("Substring patterns to identify water mesh objects (e.g., 'water', 'river', 'lake').")]
        public string[] waterKeywords = new string[] { "water", "river", "lake", "pond", "fountain", "stream" };

        [Tooltip("Does this environment contain vegetation that can sway?")]
        public bool hasVegetation = false;

        [Tooltip("Substring patterns to identify vegetation objects (e.g., 'tree', 'leaf', 'grass').")]
        public string[] vegetationKeywords = new string[] { "tree", "leaf", "grass", "plant", "bush", "shrub", "hedge" };

        [Header("Day/Night Cycle")]
        [Tooltip("Duration of a full day/night cycle in seconds.")]
        public float dayNightCycleDuration = 480f; // Four minutes per half-cycle

        [Tooltip("Sun colour at sunrise.")]
        public Color sunriseColor = new Color(1f, 0.65f, 0.35f);

        [Tooltip("Sun colour at noon.")]
        public Color noonColor = new Color(1f, 0.96f, 0.9f);

        [Tooltip("Sun colour at sunset.")]
        public Color sunsetColor = new Color(1f, 0.45f, 0.2f);

        [Tooltip("Ambient colour at night.")]
        public Color nightColor = new Color(0.08f, 0.08f, 0.15f);

        [Tooltip("Maximum sun intensity at noon.")]
        public float maxSunIntensity = 1.5f;

        [Tooltip("Minimum sun intensity at night.")]
        public float minSunIntensity = 0.05f;

        [Header("Colliders")]
        [Tooltip("Automatically add mesh colliders to environment geometry.")]
        public bool autoGenerateColliders = true;

        [Tooltip("Skip adding colliders to objects containing these substrings.")]
        public string[] colliderExcludeKeywords = new string[] { "particle", "decal", "light", "probe", "volume" };

        [Header("Performance")]
        [Tooltip("Maximum camera far clip plane for this environment.")]
        public float farClipPlane = 300f;

        [Tooltip("Shadow distance for this environment.")]
        public float shadowDistance = 50f;
    }
}
