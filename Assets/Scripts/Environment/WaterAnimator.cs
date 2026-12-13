using System.Collections.Generic;
using UnityEngine;

namespace EnvironmentSystem
{
    /// <summary>
    /// Animates water surfaces with realistic directional flow and subtle surface ripples.
    /// Operates non-destructively on texture ST offsets without replacing GLB materials or shaders.
    /// Preserves original photorealistic textures.
    /// </summary>
    public class WaterAnimator : MonoBehaviour
    {
        [System.Serializable]
        public class WaterSurface
        {
            public Renderer renderer;
            public Material material;
            public Vector2 baseST;
            public Vector2 flowSpeed;
            public bool isRiver;
        }

        [Header("Animation Speeds")]
        [SerializeField] private float riverFlowSpeed = 0.06f;
        [SerializeField] private float lakeRippleSpeed = 0.02f;

        private readonly List<WaterSurface> activeSurfaces = new List<WaterSurface>();
        private static readonly int BaseColorST_ID = Shader.PropertyToID("baseColorTexture_ST");
        private static readonly int NormalST_ID = Shader.PropertyToID("normalTexture_ST");

        private void Start()
        {
            FindWaterSurfaces();
        }

        /// <summary>
        /// Explicitly identifies legitimate water surfaces by material name,
        /// avoiding false-positive matches on terrain or city architecture.
        /// </summary>
        public void Initialize(string[] keywords = null)
        {
            FindWaterSurfaces();
        }

        private void FindWaterSurfaces()
        {
            activeSurfaces.Clear();
            var allRenderers = GetComponentsInChildren<Renderer>(true);

            foreach (var r in allRenderers)
            {
                if (r == null) continue;

                foreach (var mat in r.materials) // Use instanced material at runtime to allow per-surface UV animation
                {
                    if (mat == null) continue;

                    string matName = mat.name.ToLower();
                    bool isWater = matName.Contains("water") || matName.Contains("lake") ||
                                   matName.Contains("river") || matName.Contains("ocean");

                    // Explicitly ignore scanned photogrammetry cities and general geometry
                    if (matName.Contains("mainmehsmat") || matName.Contains("seat") || matName.Contains("alcantara"))
                        isWater = false;

                    if (isWater)
                    {
                        bool isRiver = matName.Contains("river") || matName.Contains("water");
                        Vector2 flow = isRiver ? new Vector2(riverFlowSpeed * 0.3f, riverFlowSpeed) : new Vector2(lakeRippleSpeed, lakeRippleSpeed * 0.5f);

                        Vector4 currentST = Vector4.one;
                        if (mat.HasProperty(BaseColorST_ID))
                            currentST = mat.GetVector(BaseColorST_ID);
                        else if (mat.HasProperty("_BaseMap_ST"))
                            currentST = mat.GetVector("_BaseMap_ST");

                        activeSurfaces.Add(new WaterSurface
                        {
                            renderer = r,
                            material = mat,
                            baseST = new Vector2(currentST.x, currentST.y),
                            flowSpeed = flow,
                            isRiver = isRiver
                        });

                        Debug.Log($"[WaterAnimator] Initialized water flow on {r.gameObject.name} (Material: {mat.name})");
                    }
                }
            }
        }

        private void Update()
        {
            if (activeSurfaces.Count == 0) return;

            float time = Time.time;

            foreach (var ws in activeSurfaces)
            {
                if (ws.material == null) continue;

                Vector2 offset;
                if (ws.isRiver)
                {
                    // Directional river flow
                    offset.x = (time * ws.flowSpeed.x) % 1.0f;
                    offset.y = (time * ws.flowSpeed.y) % 1.0f;
                }
                else
                {
                    // Gentle lake/pond surface ripple
                    offset.x = Mathf.Sin(time * ws.flowSpeed.x) * 0.04f + (time * 0.005f);
                    offset.y = Mathf.Cos(time * ws.flowSpeed.y) * 0.04f + (time * 0.005f);
                }

                // Apply to GLTF shader graph texture ST properties
                if (ws.material.HasProperty(BaseColorST_ID))
                {
                    ws.material.SetVector(BaseColorST_ID, new Vector4(ws.baseST.x, ws.baseST.y, offset.x, offset.y));
                }
                if (ws.material.HasProperty(NormalST_ID))
                {
                    ws.material.SetVector(NormalST_ID, new Vector4(ws.baseST.x, ws.baseST.y, offset.x * 1.5f, offset.y * 1.5f));
                }
                if (ws.material.HasProperty("_BaseMap_ST"))
                {
                    ws.material.SetVector("_BaseMap_ST", new Vector4(ws.baseST.x, ws.baseST.y, offset.x, offset.y));
                }

                // Standard fallback
                ws.material.mainTextureOffset = offset;
            }
        }

        private void OnDestroy()
        {
            activeSurfaces.Clear();
        }
    }
}
