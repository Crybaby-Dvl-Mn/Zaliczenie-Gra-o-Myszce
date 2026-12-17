#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Narzedzie edytora automatyzujace konfiguracje calego systemu labiryntu:
/// 1. Tworzy assety RoomTemplate dla wszystkich 10 prefabow placeholderow.
/// 2. Konfiguruje asset MazeGeneratorConfig z wlasciwymi regulami i portami.
/// 3. Dodaje obiekt MazeGenerator do sceny i podlacza konfiguracje.
/// </summary>
public static class MazeSetupHelper
{
    private const string PrefabsFolder = "Assets/Prefabs/MazePlaceholders";
    private const string TemplatesFolder = "Assets/Prefabs/MazePlaceholders/Templates";
    private const string ConfigPath = "Assets/Settings/MazeConfig.asset";

    [InitializeOnLoadMethod]
    private static void AutoSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // Jesli asset konfiguracji jeszcze nie istnieje, skonfiguruj wszystko
            if (AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>(ConfigPath) == null)
            {
                SetupAll();
            }

            // Jesli scena testowa jeszcze nie istnieje, utworz ja automatycznie
            if (!System.IO.File.Exists("Assets/Scenes/MazeTestScene.unity"))
            {
                CreateMazeTestScene();
            }
        };
    }

    [MenuItem("Tools/Maze Generator/5. Stworz Scene Testowa (MazeTestScene)", false, 50)]
    public static void CreateMazeTestScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[MazeSetupHelper] Wylacz tryb Play Mode w Unity przed tworzeniem sceny!");
            return;
        }

        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);

        // 1. Directional Light
        GameObject lightObj = new GameObject("Directional Light");
        Light light = lightObj.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.0f;
        lightObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 2. Camera (podglad z gory z widokiem na caly labirynt)
        GameObject camObj = new GameObject("Main Camera");
        Camera cam = camObj.AddComponent<Camera>();
        camObj.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        camObj.tag = "MainCamera";
        camObj.transform.position = new Vector3(30f, 70f, -10f);
        camObj.transform.rotation = Quaternion.Euler(65f, 0f, 0f);
        cam.farClipPlane = 500f;
        camObj.AddComponent<AudioListener>();

        // 3. Generator labiryntu
        MazeGeneratorConfig config = AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>(ConfigPath);
        if (config == null)
        {
            SetupAll();
            config = AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>(ConfigPath);
        }

        GameObject genObj = new GameObject("MazeGenerator");
        MazeGenerator generator = genObj.AddComponent<MazeGenerator>();
        generator.config = config;

        // Wygeneruj labirynt na scenie
        generator.GenerateMaze();

        string scenePath = "Assets/Scenes/MazeTestScene.unity";
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[MazeSetupHelper] Scena testowa utworzona i zapisana w: " + scenePath);
    }

    [MenuItem("Tools/Maze Generator/2. Skonfiguruj System i Sciezki", false, 20)]
    public static void SetupAll()
    {
        // 1. Upewnij sie, ze prefaby istnieja
        MazePlaceholderBuilder.GenerateAllPlaceholders();

        // 2. Folder na szablony
        if (!AssetDatabase.IsValidFolder(TemplatesFolder))
        {
            AssetDatabase.CreateFolder(PrefabsFolder, "Templates");
        }

        // 3. Utworzenie ScriptableObjectow RoomTemplate
        RoomTemplate t1Door = GetOrCreateTemplate("T_Room_1Door", "Room_1Door", RoomTag.Normal,
            new List<PortDirection> { PortDirection.North },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate t2Opposite = GetOrCreateTemplate("T_Room_2Doors_Opposite", "Room_2Doors_Opposite", RoomTag.Normal,
            new List<PortDirection> { PortDirection.North, PortDirection.South },
            new List<int> { 0, 90 });

        RoomTemplate t2Corner = GetOrCreateTemplate("T_Room_2Doors_Corner", "Room_2Doors_Corner", RoomTag.Normal,
            new List<PortDirection> { PortDirection.North, PortDirection.East },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate t3Doors = GetOrCreateTemplate("T_Room_3Doors", "Room_3Doors", RoomTag.Normal,
            new List<PortDirection> { PortDirection.North, PortDirection.East, PortDirection.West },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate t4Doors = GetOrCreateTemplate("T_Room_4Doors", "Room_4Doors", RoomTag.Normal,
            new List<PortDirection> { PortDirection.North, PortDirection.East, PortDirection.South, PortDirection.West },
            new List<int> { 0 }); // symetryczny, 0 wystarczy

        RoomTemplate tDeadEnd = GetOrCreateTemplate("T_Room_DeadEnd", "Room_DeadEnd", RoomTag.DeadEnd,
            new List<PortDirection> { PortDirection.North },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate tKey1 = GetOrCreateTemplate("T_KeyRoom_1", "KeyRoom_1", RoomTag.KeyRoom1,
            new List<PortDirection> { PortDirection.East, PortDirection.West },
            new List<int> { 0 }); // stala rotacja startowa

        // Port West w KeyRoom_1 jest wejsciem z tutoriala -> generator nie buduje tam labiryntu i nie stawia WallClosure
        if (tKey1 != null && tKey1.ports != null)
        {
            for (int i = 0; i < tKey1.ports.Count; i++)
            {
                if (tKey1.ports[i].direction == PortDirection.West)
                {
                    tKey1.ports[i].allowMazeConnection = false;
                }
            }
            EditorUtility.SetDirty(tKey1);
        }

        RoomTemplate tKey2 = GetOrCreateTemplate("T_KeyRoom_2", "KeyRoom_2", RoomTag.KeyRoom2,
            new List<PortDirection> { PortDirection.West },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate tSafe = GetOrCreateTemplate("T_SafeRoom", "SafeRoom", RoomTag.SafeRoom,
            new List<PortDirection> { PortDirection.North, PortDirection.South },
            new List<int> { 0, 90 });

        RoomTemplate tPuzzle = GetOrCreateTemplate("T_PuzzleRoom", "PuzzleRoom", RoomTag.PuzzleRoom,
            new List<PortDirection> { PortDirection.North, PortDirection.South },
            new List<int> { 0, 90 });

        // Duze pokoje 2x2 (4-w-1)
        RoomTemplate tBig1 = GetOrCreateBigTemplate("T_BigRoom_1Door", "BigRoom_1Door", RoomTag.DeadEnd,
            new List<(Vector2Int, PortDirection)> { (new Vector2Int(0, 1), PortDirection.North) },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate tBig2Opp = GetOrCreateBigTemplate("T_BigRoom_2Doors_Opposite", "BigRoom_2Doors_Opposite", RoomTag.Normal,
            new List<(Vector2Int, PortDirection)> { (new Vector2Int(0, 1), PortDirection.North), (new Vector2Int(0, 0), PortDirection.South) },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate tBig2Corner = GetOrCreateBigTemplate("T_BigRoom_2Doors_Corner", "BigRoom_2Doors_Corner", RoomTag.Normal,
            new List<(Vector2Int, PortDirection)> { (new Vector2Int(0, 1), PortDirection.North), (new Vector2Int(1, 0), PortDirection.East) },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate tBig3 = GetOrCreateBigTemplate("T_BigRoom_3Doors", "BigRoom_3Doors", RoomTag.Normal,
            new List<(Vector2Int, PortDirection)> { (new Vector2Int(0, 1), PortDirection.North), (new Vector2Int(1, 0), PortDirection.East), (new Vector2Int(0, 0), PortDirection.West) },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate tBig4 = GetOrCreateBigTemplate("T_BigRoom_4Doors", "BigRoom_4Doors", RoomTag.Normal,
            new List<(Vector2Int, PortDirection)> { (new Vector2Int(0, 1), PortDirection.North), (new Vector2Int(1, 0), PortDirection.East), (new Vector2Int(0, 0), PortDirection.South), (new Vector2Int(0, 0), PortDirection.West) },
            new List<int> { 0, 90, 180, 270 });

        // Pokoje w ksztalcie litery L (3 komorki)
        List<Vector2Int> lShapeCells = new List<Vector2Int>
        {
            new Vector2Int(0, 0),
            new Vector2Int(1, 0),
            new Vector2Int(0, 1)
        };
        RoomTemplate tL2 = GetOrCreateBigTemplate("T_LRoom_2Doors", "LRoom_2Doors", RoomTag.Normal,
            new List<(Vector2Int, PortDirection)> { (new Vector2Int(0, 1), PortDirection.North), (new Vector2Int(1, 0), PortDirection.East) },
            new List<int> { 0, 90, 180, 270 },
            lShapeCells);
        RoomTemplate tL3 = GetOrCreateBigTemplate("T_LRoom_3Doors", "LRoom_3Doors", RoomTag.Normal,
            new List<(Vector2Int, PortDirection)> { (new Vector2Int(0, 1), PortDirection.North), (new Vector2Int(1, 0), PortDirection.East), (new Vector2Int(0, 0), PortDirection.West) },
            new List<int> { 0, 90, 180, 270 },
            lShapeCells);

        // 4. Konfiguracja glowna MazeGeneratorConfig
        MazeGeneratorConfig config = AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<MazeGeneratorConfig>();
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                AssetDatabase.CreateFolder("Assets", "Settings");

            AssetDatabase.CreateAsset(config, ConfigPath);
        }

        config.cellSize = 19.0f;
        config.useRandomSeed = true;
        config.seed = 42;
        config.criticalPathLength = 8;
        config.safeRoomCriticalDepthMin = 2;
        config.safeRoomCriticalDepthMax = 4;
        config.puzzleRoomsOnCriticalPath = 1;
        config.maxBranchDepth = 4;
        config.minDeadEndBranchLength = 1;
        config.branchSpawnProbability = 0.6f;
        config.maxTotalSafeRooms = 3;
        config.minDistanceBetweenSafeRooms = 3;
        config.minRoomsBetweenSafeRooms = 3;
        config.minRoomsBetweenKeyRooms = 5;
        config.minRoomsBetweenKeyAndSafe = 2;
        config.maxTotalRooms = 45;
        config.useSoftConstraints = true;
        config.corridorLength = 8.0f;

        config.corridorPrefabs = new List<GameObject>();
        string corridorsPath = $"{PrefabsFolder}/Corridors";
        GameObject c1 = AssetDatabase.LoadAssetAtPath<GameObject>($"{corridorsPath}/Corridor_1_Standard.prefab");
        GameObject c2 = AssetDatabase.LoadAssetAtPath<GameObject>($"{corridorsPath}/Corridor_2_Narrow.prefab");
        GameObject c3 = AssetDatabase.LoadAssetAtPath<GameObject>($"{corridorsPath}/Corridor_3_Pillars.prefab");
        if (c1 != null) config.corridorPrefabs.Add(c1);
        if (c2 != null) config.corridorPrefabs.Add(c2);
        if (c3 != null) config.corridorPrefabs.Add(c3);

        config.keyRoom1Template = tKey1;
        config.keyRoom2Template = tKey2;
        config.safeRoomTemplate = tSafe;
        config.puzzleRoomTemplate = tPuzzle;
        config.deadEndTemplate = tDeadEnd;
        config.bigRoomDeadEndTemplate = tBig1;
        config.maxBigRooms = 3;

        config.normalRoomTemplates = new List<RoomTemplate>
        {
            t1Door,
            t2Opposite,
            t2Corner,
            t3Doors,
            t4Doors,
            tBig2Opp,
            tBig2Corner,
            tBig3,
            tBig4,
            tL2,
            tL3
        };

        config.wallClosurePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/WallClosure.prefab");
        config.cheeseKeyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/CheeseKey.prefab");
        config.wallTorchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/WallTorch.prefab");
        config.campfirePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/Campfire.prefab");

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();

        // 5. Utworzenie obiektu MazeGenerator w aktywnej scenie
        EnsureGeneratorInScene(config);

        Debug.Log("[MazeSetupHelper] Kompletna konfiguracja labiryntu zostala utworzona i polaczona z sukcesem!");
    }

    [MenuItem("Tools/Maze Generator/3. Dodaj Generator do Sceny", false, 30)]
    public static void AddGeneratorToSceneMenu()
    {
        MazeGeneratorConfig config = AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>(ConfigPath);
        if (config == null)
        {
            SetupAll();
            return;
        }
        EnsureGeneratorInScene(config);
    }

    private static RoomTemplate GetOrCreateTemplate(string templateName, string prefabName, RoomTag tag,
        List<PortDirection> portDirs, List<int> rotations)
    {
        string path = $"{TemplatesFolder}/{templateName}.asset";
        RoomTemplate tmpl = AssetDatabase.LoadAssetAtPath<RoomTemplate>(path);
        if (tmpl == null)
        {
            tmpl = ScriptableObject.CreateInstance<RoomTemplate>();
            AssetDatabase.CreateAsset(tmpl, path);
        }

        tmpl.roomName = prefabName;
        tmpl.tag = tag;
        tmpl.gridSize = Vector2Int.one;
        tmpl.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/{prefabName}.prefab");
        tmpl.allowedRotations = new List<int>(rotations);

        tmpl.ports = new List<RoomPort>();
        for (int i = 0; i < portDirs.Count; i++)
        {
            tmpl.ports.Add(new RoomPort(portDirs[i], Vector3.zero));
        }

        EditorUtility.SetDirty(tmpl);
        return tmpl;
    }

    private static RoomTemplate GetOrCreateBigTemplate(string templateName, string prefabName, RoomTag tag,
        List<(Vector2Int cell, PortDirection dir)> portsSpec, List<int> rotations, List<Vector2Int> customCells = null)
    {
        string path = $"{TemplatesFolder}/{templateName}.asset";
        RoomTemplate tmpl = AssetDatabase.LoadAssetAtPath<RoomTemplate>(path);
        if (tmpl == null)
        {
            tmpl = ScriptableObject.CreateInstance<RoomTemplate>();
            AssetDatabase.CreateAsset(tmpl, path);
        }

        tmpl.roomName = prefabName;
        tmpl.tag = tag;
        tmpl.gridSize = new Vector2Int(2, 2);
        tmpl.customOccupiedCells = customCells != null ? new List<Vector2Int>(customCells) : new List<Vector2Int>();
        tmpl.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/{prefabName}.prefab");
        tmpl.allowedRotations = new List<int>(rotations);

        tmpl.ports = new List<RoomPort>();
        for (int i = 0; i < portsSpec.Count; i++)
        {
            tmpl.ports.Add(new RoomPort(portsSpec[i].dir, Vector3.zero, true, portsSpec[i].cell));
        }

        EditorUtility.SetDirty(tmpl);
        return tmpl;
    }

    private static void EnsureGeneratorInScene(MazeGeneratorConfig config)
    {
        MazeGenerator generator = Object.FindFirstObjectByType<MazeGenerator>();
        if (generator == null)
        {
            GameObject genObj = new GameObject("MazeGenerator");
            generator = genObj.AddComponent<MazeGenerator>();
            Undo.RegisterCreatedObjectUndo(genObj, "Create MazeGenerator");
        }

        generator.config = config;
        EditorUtility.SetDirty(generator);
        Selection.activeGameObject = generator.gameObject;
        Debug.Log("[MazeSetupHelper] Obiekt MazeGenerator w scenie zostal skonfigurowany.");
    }

    [MenuItem("Tools/Maze Generator/7. Skonfiguruj Kontroler i Strefe Tutoriala w MazeTestScene", false, 70)]
    public static void SetupControllerAndTutorialZoneInMazeTestScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[MazeSetupHelper] Wylacz tryb Play Mode w Unity przed konfiguracja sceny!");
            return;
        }

        SetupAll();

        string scenePath = "Assets/Scenes/MazeTestScene.unity";
        if (System.IO.File.Exists(scenePath))
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        }

        MazeGeneratorConfig config = AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>(ConfigPath);

        // 1. Ogolny EmptyObject: MazeGenerationController
        MazeGenerationController controller = Object.FindFirstObjectByType<MazeGenerationController>();
        if (controller == null)
        {
            GameObject ctrlObj = new GameObject("MazeGenerationController");
            controller = ctrlObj.AddComponent<MazeGenerationController>();
            Undo.RegisterCreatedObjectUndo(ctrlObj, "Create MazeGenerationController");
        }

        MazeGenerator generator = Object.FindFirstObjectByType<MazeGenerator>();
        if (generator == null)
        {
            generator = controller.gameObject.AddComponent<MazeGenerator>();
        }

        controller.mazeGenerator = generator;
        controller.config = config;
        generator.config = config;
        generator.generateOnStart = false;

        // 2. Przykladowe pole zakazu generacji dla Tutoriala (Plane z BoxColliderem isTrigger + MazeExclusionZone)
        MazeExclusionZone existingZone = Object.FindFirstObjectByType<MazeExclusionZone>();
        if (existingZone == null)
        {
            GameObject tutorialPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            tutorialPlane.name = "Tutorial_NoMazeZone";
            // Po zachodniej stronie KeyRoom_1 (KeyRoom_1 jest na (0,0) i ma 19m -> zachodnia sciana jest na X = -9.5)
            tutorialPlane.transform.position = new Vector3(-30f, -0.05f, 0f);
            tutorialPlane.transform.localScale = new Vector3(4.0f, 1f, 5.0f); // 40m x 50m obszar tutoriala

            // Usun MeshCollider z Plane i dodaj BoxCollider jako Trigger
            MeshCollider mc = tutorialPlane.GetComponent<MeshCollider>();
            if (mc != null) Object.DestroyImmediate(mc);

            BoxCollider bc = tutorialPlane.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(10f, 8f, 10f);
            bc.center = new Vector3(0f, 4f, 0f);

            existingZone = tutorialPlane.AddComponent<MazeExclusionZone>();
            Undo.RegisterCreatedObjectUndo(tutorialPlane, "Create Tutorial_NoMazeZone");
        }

        // 3. Wygeneruj labirynt z nowymi zasadami
        controller.GenerateMazeFromController();

        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = controller.gameObject;

        Debug.Log("[MazeSetupHelper] Skonfigurowano MazeGenerationController oraz strefe Tutorial_NoMazeZone w MazeTestScene!");
    }
}
#endif
