using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatycznie tworzy i aktualizuje prefab WallNote.prefab w Assets/Prefabs/MazePlaceholders/,
/// z bialym materialem URP i czarnymi liniami tekstu.
/// </summary>
[InitializeOnLoad]
public static class WallNotePrefabCreator
{
    public const string PrefabPath = "Assets/Prefabs/MazePlaceholders/WallNote.prefab";

    static WallNotePrefabCreator()
    {
        EditorApplication.delayCall += EnsurePrefabExistsOnLoad;
    }

    private static void EnsurePrefabExistsOnLoad()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        if (!File.Exists(PrefabPath))
        {
            CreateWallNotePrefab();
            return;
        }

        // Jesli istniejacy prefab uzywa starego shadera Standard (fioletowy w URP), odswiez go automatycznie
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            MeshRenderer mr = existing.GetComponent<MeshRenderer>();
            if (mr == null || mr.sharedMaterial == null || mr.sharedMaterial.shader == null || mr.sharedMaterial.shader.name == "Standard")
            {
                CreateWallNotePrefab();
            }
        }
    }

    [MenuItem("Tools/Maze/Create WallNote Prefab")]
    public static void CreateWallNotePrefab()
    {
        string dir = Path.GetDirectoryName(PrefabPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        GameObject root = new GameObject("WallNote");
        WallNote note = root.AddComponent<WallNote>();
        note.noteTitle = "Wall Note";
        note.noteContent = "Write your custom note text here in the Inspector.";
        note.interactPrompt = "Press E to take note";
        note.EnsureColliderAndVisual();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[WallNotePrefabCreator] Utworzono/zaktualizowano prefab: {PrefabPath}");
    }
}
