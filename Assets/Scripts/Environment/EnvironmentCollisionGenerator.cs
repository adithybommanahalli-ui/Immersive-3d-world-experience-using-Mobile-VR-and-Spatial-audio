using System.Collections.Generic;
using UnityEngine;

namespace EnvironmentSystem
{
    /// <summary>
    /// Intelligently analyzes 3D environment hierarchies and generates optimal
    /// non-convex MeshColliders for solid geometry (roads, floors, walls, buildings, terrain)
    /// while strictly skipping performance-draining micro-details (leaves, grass, wires, decals).
    /// </summary>
    public static class EnvironmentCollisionGenerator
    {
        // Keywords for objects that MUST NOT receive MeshColliders (mobile performance preservation)
        private static readonly string[] ExcludedKeywords = new string[]
        {
            "leaf", "leaves", "grass", "foliage", "flower", "bush", "plant",
            "icosphere", "particle", "fire", "water", "river", "decal",
            "wire", "cable", "lamp_glass", "light", "window_glass", "translucent"
        };

        public class CollisionReport
        {
            public int totalRenderers = 0;
            public int collidersGenerated = 0;
            public int meshesSkippedSmall = 0;
            public int meshesSkippedKeywords = 0;
            public bool hasGroundCollision = false;
            public float lowestGroundY = 0f;
        }

        /// <summary>
        /// Recursively applies optimal MeshColliders to solid environment geometry.
        /// </summary>
        public static CollisionReport ApplyEnvironmentColliders(GameObject root, float volumeThreshold = 0.02f)
        {
            var report = new CollisionReport();
            if (root == null) return report;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            report.totalRenderers = renderers.Length;

            float minGroundY = float.MaxValue;

            foreach (var r in renderers)
            {
                if (r == null) continue;

                // Skip if already has collider
                if (r.GetComponent<Collider>() != null)
                {
                    report.collidersGenerated++;
                    continue;
                }

                string nameLower = r.gameObject.name.ToLowerInvariant();

                // 1. Keyword Exclusion Filter
                bool isExcluded = false;
                foreach (string kw in ExcludedKeywords)
                {
                    if (nameLower.Contains(kw))
                    {
                        isExcluded = true;
                        break;
                    }
                }
                if (isExcluded)
                {
                    report.meshesSkippedKeywords++;
                    continue;
                }

                // Retrieve shared mesh from MeshFilter or SkinnedMeshRenderer
                Mesh mesh = null;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    mesh = mf.sharedMesh;
                }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    // For SkinnedMeshRenderer, bake the mesh so collider matches the actual posed/transformed geometry
                    var baked = new Mesh();
                    smr.BakeMesh(baked);
                    baked.name = $"{r.gameObject.name}_baked_col";
#if UNITY_EDITOR
                    string folder = "Assets/Models/GeneratedColliders";
                    if (!System.IO.Directory.Exists(folder))
                        System.IO.Directory.CreateDirectory(folder);
                    string assetPath = $"{folder}/{root.name}_{r.gameObject.name}_col.asset";
                    UnityEditor.AssetDatabase.CreateAsset(baked, assetPath);
                    mesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
#else
                    mesh = baked;
#endif
                }

                if (mesh == null) continue;

                // 2. Physical Scale & Surface Area Filter
                Bounds b = r.bounds;
                float volume = b.size.x * b.size.y * b.size.z;
                float horizontalFootprint = b.size.x * b.size.z;

                // Keep thin horizontal ground/roads (e.g. road thickness 0.02m but area 10m²)
                bool isWalkableSurface = horizontalFootprint > 1.0f && b.size.y < 0.5f;

                if (volume < volumeThreshold && !isWalkableSurface)
                {
                    report.meshesSkippedSmall++;
                    continue;
                }

                // Check if raw mesh has huge triangles > 490 units which corrupt PhysX BVH and cause engine errors
                if (HasHugeTriangles(mesh))
                {
                    // Use BoxCollider to cleanly support collision without triggering PhysX 500-unit triangle errors
                    var box = r.gameObject.AddComponent<BoxCollider>();
                    box.center = mesh.bounds.center;
                    box.size = mesh.bounds.size;
                    report.collidersGenerated++;
                    minGroundY = Mathf.Min(minGroundY, b.min.y);
                    continue;
                }

                // Add non-convex MeshCollider for static environment geometry
                var mc = r.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = false;

                report.collidersGenerated++;
                minGroundY = Mathf.Min(minGroundY, b.min.y);
            }

            report.hasGroundCollision = report.collidersGenerated > 0;
            report.lowestGroundY = minGroundY < float.MaxValue ? minGroundY : 0f;

            // 3. Add Safety Catch Floor beneath the lowest point of the entire model
            AddSafetyFallCatch(root, report.lowestGroundY - 8f);

            Physics.SyncTransforms();

            Debug.Log($"[CollisionGenerator] {root.name}: Generated {report.collidersGenerated}/{report.totalRenderers} colliders. Skipped {report.meshesSkippedSmall} micro-props, {report.meshesSkippedKeywords} vegetation/decals.");
            return report;
        }

        private static void AddSafetyFallCatch(GameObject root, float catchY)
        {
            var catchGO = new GameObject("SafetyCatchPlane");
            catchGO.transform.SetParent(root.transform, false);
            catchGO.transform.position = new Vector3(0f, catchY, 0f);

            var box = catchGO.AddComponent<BoxCollider>();
            box.size = new Vector3(6000f, 1f, 6000f); // Wide catch basin prevents any void fall
        }

        /// <summary>
        /// Validates that an environment has adequate collision coverage and a solid ground at spawn.
        /// </summary>
        public static bool ValidateEnvironment(GameObject root, Vector3 spawnPoint, out string message)
        {
            if (root == null)
            {
                message = "Root GameObject is null.";
                return false;
            }

            int colliders = root.GetComponentsInChildren<Collider>(true).Length;
            if (colliders == 0)
            {
                message = $"No colliders found on '{root.name}'.";
                return false;
            }

            Physics.SyncTransforms();

            // Raycast down from above spawn point to verify solid ground
            Vector3 testOrigin = spawnPoint + Vector3.up * 5.0f;
            RaycastHit[] hits = Physics.RaycastAll(testOrigin, Vector3.down, 30f);
            RaycastHit? bestHit = null;
            float closestDist = float.MaxValue;

            foreach (var h in hits)
            {
                if (h.collider != null && h.collider.transform.IsChildOf(root.transform) && !h.collider.name.Contains("SafetyCatch"))
                {
                    float d = Mathf.Abs(h.point.y - spawnPoint.y);
                    if (d < closestDist)
                    {
                        closestDist = d;
                        bestHit = h;
                    }
                }
            }

            if (bestHit.HasValue)
            {
                var hit = bestHit.Value;
                message = $"VALID: Hit ground '{hit.collider.name}' at Y={hit.point.y:F2} (distance from spawn: {Mathf.Abs(hit.point.y - spawnPoint.y):F2}m). Total colliders: {colliders}.";
                return true;
            }
            else
            {
                message = $"WARNING: No solid ground detected beneath spawn {spawnPoint}. Total colliders: {colliders}.";
                return false;
            }
        }

        /// <summary>
        /// Detects if an imported mesh asset has any triangle edge exceeding 490 units,
        /// which triggers PhysX BVH engine cooking errors and simulation instability.
        /// </summary>
        public static bool HasHugeTriangles(Mesh mesh)
        {
            if (mesh == null) return false;
            Vector3 b = mesh.bounds.size;
            if (b.x < 490f && b.y < 490f && b.z < 490f) return false;

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            int triCount = triangles.Length;

            for (int i = 0; i < triCount; i += 3)
            {
                Vector3 v0 = vertices[triangles[i]];
                Vector3 v1 = vertices[triangles[i + 1]];
                Vector3 v2 = vertices[triangles[i + 2]];

                if ((v0 - v1).sqrMagnitude > (490f * 490f) ||
                    (v1 - v2).sqrMagnitude > (490f * 490f) ||
                    (v2 - v0).sqrMagnitude > (490f * 490f))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
