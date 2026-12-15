using BugOut.World;
using UnityEditor;
using UnityEngine;

namespace BugOut.Editor
{
    /// <summary>
    /// Automatically generates Assets/_BugOut/Prefabs/BugOut_Elevator.prefab
    /// and exposes a BugOut/Create Elevator Prefab menu item.
    /// </summary>
    [InitializeOnLoad]
    public static class BugOutElevatorPrefabCreator
    {
        private const string PrefabPath = "Assets/_BugOut/Prefabs/BugOut_Elevator.prefab";

        static BugOutElevatorPrefabCreator()
        {
            EditorApplication.delayCall += EnsurePrefabExists;
        }

        private static void EnsurePrefabExists()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
            CreateElevatorPrefab();
        }

        [MenuItem("BugOut/Create Elevator Prefab")]
        public static void CreateElevatorPrefab()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_BugOut/Prefabs"))
            {
                AssetDatabase.CreateFolder("Assets/_BugOut", "Prefabs");
            }

            // Create shared materials in Assets/_BugOut/Materials/Elevator_Generated so the prefab has persistent material assets.
            const string matDir = "Assets/_BugOut/Materials/Elevator_Generated";
            if (!AssetDatabase.IsValidFolder(matDir))
            {
                AssetDatabase.CreateFolder("Assets/_BugOut/Materials", "Elevator_Generated");
            }

            var go = new GameObject("BugOut_Elevator");
            var ctrl = go.AddComponent<ElevatorPortalController>();
            ctrl.buildElevatorStructure = true;
            ctrl.BuildCabAndDoors(includeOuterWalls: true);
            ctrl.EnsureStatusLight();

            // Persist generated materials so the prefab doesn't lose them on save
            int matIdx = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mat = r.sharedMaterial;
                if (mat != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mat)))
                {
                    string assetPath = $"{matDir}/M_Elev_{r.gameObject.name}_{matIdx++}.mat";
                    AssetDatabase.CreateAsset(new Material(mat), assetPath);
                    r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BugOut] Created elevator prefab at {PrefabPath}");
        }
    }
}
