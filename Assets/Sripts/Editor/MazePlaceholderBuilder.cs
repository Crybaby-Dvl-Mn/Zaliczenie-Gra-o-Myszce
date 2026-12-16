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
    private const string CorridorsFolder = "Assets/Prefabs/MazePlaceholders/Corridors";
    private const string MaterialsFolder = "Assets/Prefabs/MazePlaceholders/Materials";

    private const float RoomSize = 19.0f;
    private const float CorridorLength = 8.0f;
    private const float WallHeight = 7.0f;
    private const float WallThickness = 0.4f;
    private const float DoorWidth = 4.0f;
    private const float DoorHeight = 6.0f;
    private const float SafeRoomDoorHeight = 1.5f;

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
        CreateRoomPrefab("KeyRoom_1", matKey1, matWall, northDoor: false, southDoor: false, eastDoor: true, westDoor: true);
        CreateRoomPrefab("KeyRoom_2", matKey2, matWall, northDoor: false, southDoor: false, eastDoor: false, westDoor: true);
        CreateRoomPrefab("SafeRoom", matSafe, matWall, northDoor: true, southDoor: true, eastDoor: false, westDoor: false, isSafeRoom: true);
        CreateRoomPrefab("PuzzleRoom", matPuzzle, matWall, northDoor: true, southDoor: true, eastDoor: false, westDoor: false);

        // 3. Tworzenie scianki zamykajacej nieaktywne porty (WallClosure)
        CreateWallClosurePrefab("WallClosure", matClosure);

        // 4. Tworzenie 3 cienszych prefabow korytarzy pomiedzy pokojami (szersze niz przeskalowany kot ~2.7m)
        Material matCorridor = GetOrCreateMaterial("Mat_Corridor", new Color(0.65f, 0.65f, 0.7f));
        CreateCorridorPrefab("Corridor_1_Standard", corridorWidth: 3.5f, addPillars: false, matCorridor, matWall);
        CreateCorridorPrefab("Corridor_2_Narrow", corridorWidth: 3.0f, addPillars: false, matCorridor, matWall);
        CreateCorridorPrefab("Corridor_3_Pillars", corridorWidth: 4.0f, addPillars: true, matCorridor, matWall);

        // 5. Tworzenie prowizorycznego prefaba serka-klucza (CheeseKey)
        Material matCheese = GetOrCreateMaterial("Mat_CheeseKey", new Color(1.0f, 0.85f, 0.15f));
        CreateCheeseKeyPrefab("CheeseKey", matCheese);

        // 5b. Tworzenie prefaba pochodni sciennej (WallTorch) i ogniska (Campfire)
        Material matTorchWood = GetOrCreateMaterial("Mat_TorchWood", new Color(0.28f, 0.18f, 0.10f));
        Material matTorchFlame = GetOrCreateMaterial("Mat_TorchFlame", new Color(1.0f, 0.58f, 0.15f));
        Material matStone = GetOrCreateMaterial("Mat_CampfireStone", new Color(0.22f, 0.22f, 0.25f));
        CreateWallTorchPrefab("WallTorch", matTorchWood, matTorchFlame);
        CreateCampfirePrefab("Campfire", matStone, matTorchWood, matTorchFlame);

        // 6. Tworzenie 5 wariantow duzych pokoi 2x2 (4-w-1) z dwoma filarami w srodku
        Material matBigRoom = GetOrCreateMaterial("Mat_Room_Big", new Color(0.78f, 0.80f, 0.85f));
        CreateBigRoomPrefab("BigRoom_1Door", matBigRoom, matWall, new[]
        {
            (new Vector2Int(0, 1), PortDirection.North)
        });
        CreateBigRoomPrefab("BigRoom_2Doors_Opposite", matBigRoom, matWall, new[]
        {
            (new Vector2Int(0, 1), PortDirection.North),
            (new Vector2Int(0, 0), PortDirection.South)
        });
        CreateBigRoomPrefab("BigRoom_2Doors_Corner", matBigRoom, matWall, new[]
        {
            (new Vector2Int(0, 1), PortDirection.North),
            (new Vector2Int(1, 0), PortDirection.East)
        });
        CreateBigRoomPrefab("BigRoom_3Doors", matBigRoom, matWall, new[]
        {
            (new Vector2Int(0, 1), PortDirection.North),
            (new Vector2Int(1, 0), PortDirection.East),
            (new Vector2Int(0, 0), PortDirection.West)
        });
        CreateBigRoomPrefab("BigRoom_4Doors", matBigRoom, matWall, new[]
        {
            (new Vector2Int(0, 1), PortDirection.North),
            (new Vector2Int(1, 0), PortDirection.East),
            (new Vector2Int(0, 0), PortDirection.South),
            (new Vector2Int(0, 0), PortDirection.West)
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[MazePlaceholderBuilder] Wszystkie 10 prefabow pokoi, 3 korytarze i WallClosure zostaly wygenerowane w folderze: " + PrefabsFolder);
    }

    private static void EnsureFoldersExist()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs", "MazePlaceholders");

        if (!AssetDatabase.IsValidFolder(CorridorsFolder))
            AssetDatabase.CreateFolder(PrefabsFolder, "Corridors");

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
        bool northDoor, bool southDoor, bool eastDoor, bool westDoor, bool isSafeRoom = false)
    {
        GameObject root = new GameObject(roomName);

        // Podloga (RoomSize x RoomSize)
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0, -0.1f, 0);
        floor.transform.localScale = new Vector3(RoomSize, 0.2f, RoomSize);
        if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

        float targetDoorHeight = isSafeRoom ? SafeRoomDoorHeight : DoorHeight;

        // Sciany (N, S, E, W)
        BuildWall(root.transform, "Wall_North", new Vector3(0, 0, RoomSize * 0.5f), 0f, northDoor, targetDoorHeight, wallMat);
        BuildWall(root.transform, "Wall_South", new Vector3(0, 0, -RoomSize * 0.5f), 180f, southDoor, targetDoorHeight, wallMat);
        BuildWall(root.transform, "Wall_East", new Vector3(RoomSize * 0.5f, 0, 0), 90f, eastDoor, targetDoorHeight, wallMat);
        BuildWall(root.transform, "Wall_West", new Vector3(-RoomSize * 0.5f, 0, 0), 270f, westDoor, targetDoorHeight, wallMat);

        // SafeRoom otrzymuje wbudowana strefe ForbiddenZone, aby kot nie mogl do niego wejsc
        if (isSafeRoom)
        {
            GameObject zoneObj = new GameObject("SafeRoom_ForbiddenZone");
            zoneObj.transform.SetParent(root.transform, false);
            BoxCollider zoneCol = zoneObj.AddComponent<BoxCollider>();
            zoneCol.isTrigger = true;
            zoneCol.size = new Vector3(RoomSize - 1.5f, WallHeight, RoomSize - 1.5f);
            zoneCol.center = new Vector3(0f, WallHeight * 0.5f, 0f);
            zoneObj.AddComponent<ForbiddenZone>();
        }

        string prefabPath = $"{PrefabsFolder}/{roomName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static void BuildWall(Transform parent, string wallName, Vector3 position, float yRotation, bool hasDoor, float doorHeight, Material wallMat)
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

            // Nadproze nad drzwiami (dla SafeRoom obnizone do 1.5m - przejscie tylko na kucaka)
            float lintelHeight = WallHeight - doorHeight;
            if (lintelHeight > 0.01f)
            {
                GameObject lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lintel.name = "Lintel";
                lintel.transform.SetParent(wallGroup.transform, false);
                lintel.transform.localPosition = new Vector3(0, doorHeight + lintelHeight * 0.5f, 0);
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

    private static void CreateCorridorPrefab(string corridorName, float corridorWidth, bool addPillars, Material floorMat, Material wallMat)
    {
        GameObject root = new GameObject(corridorName);

        // Podloga korytarza (szerokosc = corridorWidth + grubosc scian, dlugosc = CorridorLength)
        float totalWidth = corridorWidth + WallThickness * 2f;
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "CorridorFloor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0, -0.1f, 0);
        floor.transform.localScale = new Vector3(totalWidth, 0.2f, CorridorLength);
        if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

        // Lewa sciana
        GameObject leftWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leftWall.name = "WallLeft";
        leftWall.transform.SetParent(root.transform, false);
        leftWall.transform.localPosition = new Vector3(-(corridorWidth * 0.5f + WallThickness * 0.5f), WallHeight * 0.5f, 0);
        leftWall.transform.localScale = new Vector3(WallThickness, WallHeight, CorridorLength);
        if (wallMat != null) leftWall.GetComponent<MeshRenderer>().sharedMaterial = wallMat;

        // Prawa sciana
        GameObject rightWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rightWall.name = "WallRight";
        rightWall.transform.SetParent(root.transform, false);
        rightWall.transform.localPosition = new Vector3(corridorWidth * 0.5f + WallThickness * 0.5f, WallHeight * 0.5f, 0);
        rightWall.transform.localScale = new Vector3(WallThickness, WallHeight, CorridorLength);
        if (wallMat != null) rightWall.GetComponent<MeshRenderer>().sharedMaterial = wallMat;

        // Kolnierze laczace korytarz z 3-metrowym otworem drzwiowym na obu koncach (jesli korytarz jest wezszy niz 3m)
        float collarWidth = Mathf.Max(0f, (DoorWidth - corridorWidth) * 0.5f);
        if (collarWidth > 0.02f)
        {
            float[] zEnds = new float[] { -CorridorLength * 0.5f, CorridorLength * 0.5f };
            foreach (float zPos in zEnds)
            {
                GameObject colL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                colL.name = "DoorCollar_L";
                colL.transform.SetParent(root.transform, false);
                colL.transform.localPosition = new Vector3(-(corridorWidth * 0.5f + collarWidth * 0.5f), WallHeight * 0.5f, zPos);
                colL.transform.localScale = new Vector3(collarWidth, WallHeight, WallThickness);
                if (wallMat != null) colL.GetComponent<MeshRenderer>().sharedMaterial = wallMat;

                GameObject colR = GameObject.CreatePrimitive(PrimitiveType.Cube);
                colR.name = "DoorCollar_R";
                colR.transform.SetParent(root.transform, false);
                colR.transform.localPosition = new Vector3(corridorWidth * 0.5f + collarWidth * 0.5f, WallHeight * 0.5f, zPos);
                colR.transform.localScale = new Vector3(collarWidth, WallHeight, WallThickness);
                if (wallMat != null) colR.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            }
        }

        // Opcjonalne filary boczne w wariancie 3 (zostawiaja bezpieczne przejscie > 1.8m dla kota)
        if (addPillars)
        {
            float pillarSize = 0.4f;
            float pillarOffset = (corridorWidth * 0.5f) - (pillarSize * 0.5f);
            float[] zPillars = new float[] { -1.2f, 1.2f };

            for (int i = 0; i < zPillars.Length; i++)
            {
                float xSign = (i % 2 == 0) ? -1f : 1f;
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = $"Pillar_{i + 1}";
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.localPosition = new Vector3(xSign * pillarOffset, WallHeight * 0.5f, zPillars[i]);
                pillar.transform.localScale = new Vector3(pillarSize, WallHeight, pillarSize);
                if (wallMat != null) pillar.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            }
        }

        string prefabPath = $"{CorridorsFolder}/{corridorName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static void CreateCheeseKeyPrefab(string prefabName, Material cheeseMat)
    {
        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        root.name = prefabName;
        root.transform.localScale = new Vector3(0.65f, 0.22f, 0.65f);
        if (cheeseMat != null) root.GetComponent<MeshRenderer>().sharedMaterial = cheeseMat;

        // Zastepujemy CapsuleCollider wygodnym SphereColliderem (isTrigger) do latwego celowania
        Collider oldCol = root.GetComponent<Collider>();
        if (oldCol != null) Object.DestroyImmediate(oldCol);

        SphereCollider sc = root.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.9f;

        root.AddComponent<CheeseKey>();

        string prefabPath = $"{PrefabsFolder}/{prefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static void CreateWallTorchPrefab(string prefabName, Material woodMat, Material flameMat)
    {
        GameObject root = new GameObject(prefabName);

        // Uchwyt / trzonek pochylony do przodu (w strone +Z)
        GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        handle.name = "Handle";
        handle.transform.SetParent(root.transform, false);
        handle.transform.localPosition = new Vector3(0f, 0.15f, 0.22f);
        handle.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
        handle.transform.localScale = new Vector3(0.12f, 0.40f, 0.12f);
        if (woodMat != null) handle.GetComponent<MeshRenderer>().sharedMaterial = woodMat;
        Collider hCol = handle.GetComponent<Collider>();
        if (hCol != null) Object.DestroyImmediate(hCol);

        // Plomien na koncu
        GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "Flame";
        flame.transform.SetParent(root.transform, false);
        flame.transform.localPosition = new Vector3(0f, 0.48f, 0.40f);
        flame.transform.localScale = new Vector3(0.24f, 0.34f, 0.24f);
        if (flameMat != null) flame.GetComponent<MeshRenderer>().sharedMaterial = flameMat;
        Collider fCol = flame.GetComponent<Collider>();
        if (fCol != null) Object.DestroyImmediate(fCol);

        // Zrodlo swiatla PointLight
        GameObject lightObj = new GameObject("TorchLight", typeof(Light));
        lightObj.transform.SetParent(root.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.60f, 0.65f);
        Light l = lightObj.GetComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1.0f, 0.58f, 0.18f, 1f);
        l.range = 13f;
        l.intensity = 12f;
        l.shadows = LightShadows.None;

        WallTorch wt = root.AddComponent<WallTorch>();
        wt.torchLight = l;
        wt.flameRenderer = flame.GetComponent<MeshRenderer>();

        string prefabPath = $"{PrefabsFolder}/{prefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static void CreateCampfirePrefab(string prefabName, Material stoneMat, Material woodMat, Material flameMat)
    {
        GameObject root = new GameObject(prefabName);

        // Krag 6 kamieni
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI * 2f / 6f;
            GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            stone.name = $"Stone_{i}";
            stone.transform.SetParent(root.transform, false);
            stone.transform.localPosition = new Vector3(Mathf.Cos(angle) * 0.65f, 0.12f, Mathf.Sin(angle) * 0.65f);
            stone.transform.localScale = new Vector3(0.35f, 0.22f, 0.35f);
            if (stoneMat != null) stone.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;
            Collider c = stone.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }

        // Skrzyzowane polana
        for (int i = 0; i < 2; i++)
        {
            GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            log.name = $"Log_{i}";
            log.transform.SetParent(root.transform, false);
            log.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            log.transform.localRotation = Quaternion.Euler(90f, 45f + i * 90f, 0f);
            log.transform.localScale = new Vector3(0.18f, 0.55f, 0.18f);
            if (woodMat != null) log.GetComponent<MeshRenderer>().sharedMaterial = woodMat;
            Collider c = log.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }

        // Plomien ogniska
        GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "CampfireFlame";
        flame.transform.SetParent(root.transform, false);
        flame.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        flame.transform.localScale = new Vector3(0.45f, 0.70f, 0.45f);
        if (flameMat != null) flame.GetComponent<MeshRenderer>().sharedMaterial = flameMat;
        Collider fCol = flame.GetComponent<Collider>();
        if (fCol != null) Object.DestroyImmediate(fCol);

        // Wygodny collider na podstawie ogniska
        SphereCollider baseCol = root.AddComponent<SphereCollider>();
        baseCol.radius = 0.75f;
        baseCol.center = new Vector3(0f, 0.35f, 0f);

        // Cieple swiatlo oswietlajace caly SafeRoom (19x19m)
        GameObject lightObj = new GameObject("CampfireLight", typeof(Light));
        lightObj.transform.SetParent(root.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        Light l = lightObj.GetComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1.0f, 0.62f, 0.22f, 1f);
        l.range = 22f;
        l.intensity = 48f;
        l.shadows = LightShadows.None;

        WallTorch wt = root.AddComponent<WallTorch>();
        wt.torchLight = l;
        wt.flameRenderer = flame.GetComponent<MeshRenderer>();
        wt.baseIntensity = 48f;
        wt.lightRange = 22f;
        wt.flameColor = new Color(1.0f, 0.62f, 0.22f, 1f);

        string prefabPath = $"{PrefabsFolder}/{prefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static void CreateBigRoomPrefab(string roomName, Material floorMat, Material wallMat, (Vector2Int cell, PortDirection dir)[] doors)
    {
        float gridStep = RoomSize + CorridorLength; // 19 + 8 = 27m
        float bigSize = RoomSize * 2f + CorridorLength; // 46m

        GameObject root = new GameObject(roomName);

        // Podloga 46x46m
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0, -0.1f, 0);
        floor.transform.localScale = new Vector3(bigSize, 0.2f, bigSize);
        if (floorMat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

        // Dwa filary w srodku hali (oslona przed kotem, zostawiaja duzo miejsca)
        float[] pillarX = new float[] { -8.5f, 8.5f };
        float[] pillarZ = new float[] { -8.5f, 8.5f };
        for (int i = 0; i < 2; i++)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.name = $"BigRoom_Pillar_{i + 1}";
            pillar.transform.SetParent(root.transform, false);
            pillar.transform.localPosition = new Vector3(pillarX[i], WallHeight * 0.5f, pillarZ[i]);
            pillar.transform.localScale = new Vector3(2.5f, WallHeight, 2.5f);
            if (wallMat != null) pillar.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
        }

        // Sciany z dokladnie wyliczonymi otworami drzwiowymi na bazie komorek 2x2
        PortDirection[] allDirs = new PortDirection[] { PortDirection.North, PortDirection.South, PortDirection.East, PortDirection.West };
        foreach (PortDirection wallDir in allDirs)
        {
            Vector3 wallPos = wallDir.ToWorldVector() * (bigSize * 0.5f);
            float yRot = wallDir.ToAngle();
            Quaternion invWallRot = Quaternion.Inverse(Quaternion.Euler(0, yRot, 0));

            System.Collections.Generic.List<float> doorLocalXs = new System.Collections.Generic.List<float>();
            foreach (var d in doors)
            {
                if (d.dir != wallDir) continue;
                Vector3 cellRelPos = new Vector3((d.cell.x - 0.5f) * gridStep, 0f, (d.cell.y - 0.5f) * gridStep);
                Vector3 localInWall = invWallRot * cellRelPos;
                doorLocalXs.Add(localInWall.x);
            }
            doorLocalXs.Sort();

            BuildSegmentedWall(root.transform, $"Wall_{wallDir}", wallPos, yRot, bigSize, doorLocalXs, wallMat);
        }

        string prefabPath = $"{PrefabsFolder}/{roomName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    private static void BuildSegmentedWall(Transform parent, string wallName, Vector3 position, float yRotation, float totalLength,
        System.Collections.Generic.List<float> doorCentersX, Material wallMat)
    {
        GameObject wallGroup = new GameObject(wallName);
        wallGroup.transform.SetParent(parent, false);
        wallGroup.transform.localPosition = position;
        wallGroup.transform.localRotation = Quaternion.Euler(0, yRotation, 0);

        float cursor = -totalLength * 0.5f;
        float halfDoor = DoorWidth * 0.5f;

        for (int i = 0; i < doorCentersX.Count; i++)
        {
            float doorCenter = doorCentersX[i];
            float doorStart = doorCenter - halfDoor;
            float doorEnd = doorCenter + halfDoor;

            if (doorStart > cursor + 0.01f)
            {
                float segLen = doorStart - cursor;
                CreateWallSegment(wallGroup.transform, $"Seg_{i}", cursor + segLen * 0.5f, segLen, WallHeight, wallMat);
            }

            // Nadproze nad drzwiami
            float lintelHeight = WallHeight - DoorHeight;
            if (lintelHeight > 0.01f)
            {
                GameObject lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lintel.name = $"Lintel_{i}";
                lintel.transform.SetParent(wallGroup.transform, false);
                lintel.transform.localPosition = new Vector3(doorCenter, DoorHeight + lintelHeight * 0.5f, 0);
                lintel.transform.localScale = new Vector3(DoorWidth, lintelHeight, WallThickness);
                if (wallMat != null) lintel.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            }

            cursor = doorEnd;
        }

        float endPos = totalLength * 0.5f;
        if (endPos > cursor + 0.01f)
        {
            float segLen = endPos - cursor;
            CreateWallSegment(wallGroup.transform, "Seg_End", cursor + segLen * 0.5f, segLen, WallHeight, wallMat);
        }
    }

    private static void CreateWallSegment(Transform parent, string segName, float localX, float width, float height, Material wallMat)
    {
        GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seg.name = segName;
        seg.transform.SetParent(parent, false);
        seg.transform.localPosition = new Vector3(localX, height * 0.5f, 0);
        seg.transform.localScale = new Vector3(width, height, WallThickness);
        if (wallMat != null) seg.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
    }
}
#endif
