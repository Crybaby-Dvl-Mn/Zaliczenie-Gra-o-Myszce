#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Narzedzie edytora generujace 10 modularnych prefabow-placeholderow pokoi
/// na siatce 15x15m oraz prefab scianki zamykajacej (WallClosure).
/// </summary>
public static class MazePlaceholderBuilder
{
    private const string PrefabsFolder = "Assets/Prefabs/MazePlaceholders";
    private const string MaterialsFolder = "Assets/Prefabs/MazePlaceholders/Materials";

    private const float RoomSize = 15.0f;
    private const float WallHeight = 4.0f;
    private const float WallThickness = 0.4f;
    private const float DoorWidth = 3.0f;
    private const float DoorHeight = 3.0f;

    [InitializeOnLoadMethod]
    private static void AutoGenerateIfMissing()
    {
        EditorApplication.delayCall += () =>
        {
            if (!AssetDatabase.IsValidFolder(PrefabsFolder) || !File.Exists($"{PrefabsFolder}/Room_1Door.prefab"))
            {
                GenerateAllPlaceholders();
            }
        };
    }

    [MenuItem("Tools/Maze Generator/1. Generuj Prefaby Placeholderow", false, 10)]
    public static void GenerateAllPlaceholders()
    {
        EnsureFoldersExist();

        // 1. Tworzenie materialow diagnostycznych
        Material matDefault = GetOrCreateMaterial("Mat_Room_Normal", new Color(0.85f, 0.85f, 0.85f));
        Material matDeadEnd = GetOrCreateMaterial("Mat_Room_DeadEnd", new Color(0.9f, 0.4f, 0.4f));
        Material matKey1 = GetOrCreateMaterial("Mat_Room_Key1", new Color(0.3f, 0.85f, 0.3f));
        Material matKey2 = GetOrCreateMaterial("Mat_Room_Key2", new Color(0.95f, 0.85f, 0.2f));
        Material matSafe = GetOrCreateMaterial("Mat_Room_Safe", new Color(0.3f, 0.6f, 0.95f));
        Material matPuzzle = GetOrCreateMaterial("Mat_Room_Puzzle", new Color(0.75f, 0.35f, 0.95f));
        Material matWall = GetOrCreateMaterial("Mat_Room_Wall", new Color(0.35f, 0.35f, 0.38f));
        Material matClosure = GetOrCreateMaterial("Mat_Wall_Closure", new Color(0.2f, 0.2f, 0.22f));

        // 2. Tworzenie 10 prefabow pokoi
        CreateRoomPrefab("Room_1Door", matDefault, matWall, northDoor: true, southDoor: false, eastDoor: false, westDoor: false);
        CreateRoomPrefab("Room_2Doors_Opposite", matDefault, matWall, northDoor: true, southDoor: true, eastDoor: false, westDoor: false);
        CreateRoomPrefab("Room_2Doors_Corner", matDefault, matWall, northDoor: true, southDoor: false, eastDoor: true, westDoor: false);
        CreateRoomPrefab("Room_3Doors", matDefault, matWall, northDoor: true, southDoor: false, eastDoor: true, westDoor: true);
        CreateRoomPrefab("Room_4Doors", matDefault, matWall, northDoor: true, southDoor: true, eastDoor: true, westDoor: true);
        CreateRoomPrefab("Room_DeadEnd", matDeadEnd, matWall, northDoor: true, southDoor: false, eastDoor: false, westDoor: false);
        CreateRoomPrefab("KeyRoom_1", matKey1, matWall, northDoor: false, southDoor: false, eastDoor: true, westDoor: false);
        CreateRoomPrefab("KeyRoom_2", matKey2, matWall, northDoor: false, southDoor: false, eastDoor: false, westDoor: true);
        CreateRoomPrefab("SafeRoom", matSafe, matWall, northDoor: true, southDoor: true, eastDoor: false, westDoor: false);
        CreateRoomPrefab("PuzzleRoom", matPuzzle, matWall, northDoor: true, southDoor: true, eastDoor: false, westDoor: false);

        // 3. Tworzenie scianki zamykajacej nieaktywne porty (WallClosure)
        CreateWallClosurePrefab("WallClosure", matClosure);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[MazePlaceholderBuilder] Wszystkie 10 prefabow placeholderow i WallClosure zostaly wygenerowane w folderze: " + PrefabsFolder);
    }

    private static void EnsureFoldersExist()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs", "MazePlaceholders");

        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            AssetDatabase.CreateFolder(PrefabsFolder, "Materials");
    }

    private static Material GetOrCreateMaterial(string materialName, Color color)
    {
        string path = $"{MaterialsFolder}/{materialName}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.color = color;
            EditorUtility.SetDirty(existing);
            return existing;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader)
        {
            color = color,
            name = materialName
        };

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void CreateRoomPrefab(string roomName, Material floorMat, Material wallMat,
        bool northDoor, bool southDoor, bool eastDoor, bool westDoor)
    {
        GameObject root = new GameObject(roomName);

        // Podloga (15x15m)
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0, -0.1f, 0);
        floor.transform.localScale = new Vector3(RoomSize, 0.2f, RoomSize);
        if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

        // Sciany (N, S, E, W)
        BuildWall(root.transform, "Wall_North", new Vector3(0, 0, RoomSize * 0.5f), 0f, northDoor, wallMat);
        BuildWall(root.transform, "Wall_South", new Vector3(0, 0, -RoomSize * 0.5f), 180f, southDoor, wallMat);
        BuildWall(root.transform, "Wall_East", new Vector3(RoomSize * 0.5f, 0, 0), 90f, eastDoor, wallMat);
        BuildWall(root.transform, "Wall_West", new Vector3(-RoomSize * 0.5f, 0, 0), 270f, westDoor, wallMat);

        string prefabPath = $"{PrefabsFolder}/{roomName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static void BuildWall(Transform parent, string wallName, Vector3 position, float yRotation, bool hasDoor, Material wallMat)
    {
        GameObject wallGroup = new GameObject(wallName);
        wallGroup.transform.SetParent(parent, false);
        wallGroup.transform.localPosition = position;
        wallGroup.transform.localRotation = Quaternion.Euler(0, yRotation, 0);

        if (!hasDoor)
        {
            // Pelna sciana
            GameObject solid = GameObject.CreatePrimitive(PrimitiveType.Cube);
            solid.name = "SolidWall";
            solid.transform.SetParent(wallGroup.transform, false);
            solid.transform.localPosition = new Vector3(0, WallHeight * 0.5f, 0);
            solid.transform.localScale = new Vector3(RoomSize, WallHeight, WallThickness);
            if (wallMat != null) solid.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
        }
        else
        {
            // Sciana z otworem na drzwi na srodku (3m szerokosci, 3m wysokosci)
            float segmentWidth = (RoomSize - DoorWidth) * 0.5f; // (15 - 3) / 2 = 6m

            // Lewy segment sciany
            GameObject left = GameObject.CreatePrimitive(PrimitiveType.Cube);
            left.name = "WallLeft";
            left.transform.SetParent(wallGroup.transform, false);
            left.transform.localPosition = new Vector3(-(DoorWidth * 0.5f + segmentWidth * 0.5f), WallHeight * 0.5f, 0);
            left.transform.localScale = new Vector3(segmentWidth, WallHeight, WallThickness);
            if (wallMat != null) left.GetComponent<MeshRenderer>().sharedMaterial = wallMat;

            // Prawy segment sciany
            GameObject right = GameObject.CreatePrimitive(PrimitiveType.Cube);
            right.name = "WallRight";
            right.transform.SetParent(wallGroup.transform, false);
            right.transform.localPosition = new Vector3(DoorWidth * 0.5f + segmentWidth * 0.5f, WallHeight * 0.5f, 0);
            right.transform.localScale = new Vector3(segmentWidth, WallHeight, WallThickness);
            if (wallMat != null) right.GetComponent<MeshRenderer>().sharedMaterial = wallMat;

            // Nadproze nad drzwiami
            float lintelHeight = WallHeight - DoorHeight; // 4 - 3 = 1m
            if (lintelHeight > 0.01f)
            {
                GameObject lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lintel.name = "Lintel";
                lintel.transform.SetParent(wallGroup.transform, false);
                lintel.transform.localPosition = new Vector3(0, DoorHeight + lintelHeight * 0.5f, 0);
                lintel.transform.localScale = new Vector3(DoorWidth, lintelHeight, WallThickness);
                if (wallMat != null) lintel.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            }
        }
    }

    private static void CreateWallClosurePrefab(string prefabName, Material closureMat)
    {
        GameObject root = new GameObject(prefabName);

        // Scianka zaslepiajaca otwarty port o wymiarach otworu drzwiowego (3m szer. x 4m wys. x 0.45m grub.)
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "ClosureMesh";
        wall.transform.SetParent(root.transform, false);
        wall.transform.localPosition = new Vector3(0, WallHeight * 0.5f, 0);
        wall.transform.localScale = new Vector3(DoorWidth + 0.1f, WallHeight, WallThickness * 1.2f);
        if (closureMat != null) wall.GetComponent<MeshRenderer>().sharedMaterial = closureMat;

        string prefabPath = $"{PrefabsFolder}/{prefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }
}
#endif
