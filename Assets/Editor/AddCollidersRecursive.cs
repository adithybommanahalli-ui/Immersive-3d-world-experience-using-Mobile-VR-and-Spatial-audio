using UnityEngine;
using UnityEditor;

public class AddCollidersRecursive : EditorWindow
{
    [MenuItem("Tools/Add Mesh Colliders to Children")]
    static void AddColliders()
    {
        GameObject selectedObject = Selection.activeGameObject;
        if (selectedObject == null)
        {
            Debug.LogWarning("Please select a parent GameObject in the hierarchy first.");
            return;
        }

        MeshFilter[] meshFilters = selectedObject.GetComponentsInChildren<MeshFilter>();
        int count = 0;

        foreach (MeshFilter mf in meshFilters)
        {
            // Check if it already has a collider to avoid duplicates
            if (mf.GetComponent<Collider>() == null)
            {
                MeshCollider collider = mf.gameObject.AddComponent<MeshCollider>();
                // Optional: If your meshes are non-convex and need complex collision, 
                // note that Unity requires Convex to be unchecked for multi-mesh setups unless specified.
                count++;
            }
        }

        Debug.Log($"Successfully added Mesh Colliders to {count} objects under {selectedObject.name}.");
    }
}