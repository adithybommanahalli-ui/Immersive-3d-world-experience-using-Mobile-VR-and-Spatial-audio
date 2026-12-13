using System.Collections.Generic;
using UnityEngine;

namespace EnvironmentSystem
{
    /// <summary>
    /// Animates vegetation (trees, leaves, foliage, grass) with natural breeze swaying.
    /// Operates via material UV flutter and non-destructive vertex oscillation.
    /// Strictly complies with the restriction: DOES NOT modify any Transform components.
    /// </summary>
    public class WindAnimator : MonoBehaviour
    {
        [System.Serializable]
        public class VegetationItem
        {
            public Renderer renderer;
            public Material material;
            public Vector2 baseST;
            public float phaseOffset;
            public float swayFrequency;
            public float swayMagnitude;
            public MeshFilter meshFilter;
            public Vector3[] originalVertices;
            public Mesh dynamicMesh;
        }

        [Header("Wind Settings")]
        [SerializeField] private float baseWindSpeed = 1.4f;
        [SerializeField] private float windStrength = 0.015f;

        private readonly List<VegetationItem> activeVegetation = new List<VegetationItem>();
        private static readonly int BaseColorST_ID = Shader.PropertyToID("baseColorTexture_ST");

        private void Start()
        {
            FindVegetation();
        }

        public void Initialize(string[] keywords = null)
        {
            FindVegetation();
        }

        private void FindVegetation()
        {
            activeVegetation.Clear();
            var allRenderers = GetComponentsInChildren<Renderer>(true);

            foreach (var r in allRenderers)
            {
                if (r == null) continue;

                foreach (var mat in r.materials)
                {
                    if (mat == null) continue;

                    string matName = mat.name.ToLower();
                    string objName = r.gameObject.name.ToLower();

                    bool isVeg = matName.Contains("tree") || matName.Contains("leaf") ||
                                 matName.Contains("plant") || matName.Contains("bush") ||
                                 matName.Contains("grass") || matName.Contains("foliage") ||
                                 objName.Contains("tree") || objName.Contains("plant");

                    // Filter out city buildings, asphalt, vehicles
                    if (matName.Contains("glass") || matName.Contains("wall") || matName.Contains("road") || matName.Contains("mainmehsmat"))
                        isVeg = false;

                    if (isVeg)
                    {
                        // Unique phase offset per object based on world position to avoid mechanical synchrony
                        float phase = (r.transform.position.x * 3.7f + r.transform.position.z * 5.3f) % 100f;
                        float freq = baseWindSpeed * (0.85f + ((phase % 30f) / 100f));

                        Vector4 currentST = Vector4.one;
                        if (mat.HasProperty(BaseColorST_ID))
                            currentST = mat.GetVector(BaseColorST_ID);
                        else if (mat.HasProperty("_BaseMap_ST"))
                            currentST = mat.GetVector("_BaseMap_ST");

                        var item = new VegetationItem
                        {
                            renderer = r,
                            material = mat,
                            baseST = new Vector2(currentST.x, currentST.y),
                            phaseOffset = phase,
                            swayFrequency = freq,
                            swayMagnitude = windStrength
                        };

                        // For moderate-sized meshes, prepare runtime vertex sway without touching transforms
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount < 4000)
                        {
                            item.meshFilter = mf;
                            item.originalVertices = mf.sharedMesh.vertices;
                            item.dynamicMesh = Instantiate(mf.sharedMesh);
                            item.dynamicMesh.name = $"{mf.sharedMesh.name}_WindSway";
                            mf.mesh = item.dynamicMesh;
                        }

                        activeVegetation.Add(item);
                        Debug.Log($"[WindAnimator] Initialized vegetation breeze on {r.gameObject.name} (Material: {mat.name})");
                        break;
                    }
                }
            }
        }

        private void Update()
        {
            if (activeVegetation.Count == 0) return;

            float time = Time.time;

            foreach (var veg in activeVegetation)
            {
                if (veg.material == null) continue;

                // 1. Natural breeze UV leaf flutter
                float gust = Mathf.Sin(time * 0.3f + veg.phaseOffset * 0.2f) * 0.5f + 0.5f;
                float localTime = (time * veg.swayFrequency) + veg.phaseOffset;
                float swayX = Mathf.Sin(localTime) * (veg.swayMagnitude * (1.0f + gust * 0.5f));
                float swayY = Mathf.Cos(localTime * 0.8f) * (veg.swayMagnitude * 0.6f);

                if (veg.material.HasProperty(BaseColorST_ID))
                {
                    veg.material.SetVector(BaseColorST_ID, new Vector4(veg.baseST.x, veg.baseST.y, swayX, swayY));
                }
                else if (veg.material.HasProperty("_BaseMap_ST"))
                {
                    veg.material.SetVector("_BaseMap_ST", new Vector4(veg.baseST.x, veg.baseST.y, swayX, swayY));
                }

                // 2. Gentle canopy vertex sway (if dynamic mesh initialized, without touching transforms)
                if (veg.dynamicMesh != null && veg.originalVertices != null)
                {
                    Vector3[] verts = veg.dynamicMesh.vertices;
                    float swayAmount = Mathf.Sin(localTime) * 0.08f * (1.0f + gust * 0.5f);

                    for (int i = 0; i < verts.Length; i += 3) // Every 3rd vertex for mobile efficiency
                    {
                        // Upper vertices sway more than roots
                        float heightWeight = Mathf.Clamp01(veg.originalVertices[i].y * 0.2f);
                        verts[i].x = veg.originalVertices[i].x + (swayAmount * heightWeight);
                    }

                    veg.dynamicMesh.vertices = verts;
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var veg in activeVegetation)
            {
                if (veg.dynamicMesh != null)
                {
                    Destroy(veg.dynamicMesh);
                }
            }
            activeVegetation.Clear();
        }
    }
}
