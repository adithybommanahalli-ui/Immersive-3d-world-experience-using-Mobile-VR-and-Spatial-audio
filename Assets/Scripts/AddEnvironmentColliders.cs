using UnityEngine;

public class AddEnvironmentColliders : MonoBehaviour
{
    [ContextMenu("Add Mesh Colliders To All Meshes")]
    void AddColliders()
    {
        MeshFilter[] meshes = GetComponentsInChildren<MeshFilter>(true);

        int added = 0;

        foreach (MeshFilter mf in meshes)
        {
            if (mf.sharedMesh == null)
                continue;

            MeshCollider collider = mf.GetComponent<MeshCollider>();

            if (collider == null)
                collider = mf.gameObject.AddComponent<MeshCollider>();

            collider.sharedMesh = mf.sharedMesh;
            collider.convex = false;

            added++;
        }

        Debug.Log("Added/updated Mesh Colliders on " + added + " mesh objects.");
    }
}