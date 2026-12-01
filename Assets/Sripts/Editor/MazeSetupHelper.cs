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
            new List<PortDirection> { PortDirection.East },
            new List<int> { 0 }); // stala rotacja startowa

        RoomTemplate tKey2 = GetOrCreateTemplate("T_KeyRoom_2", "KeyRoom_2", RoomTag.KeyRoom2,
            new List<PortDirection> { PortDirection.West },
            new List<int> { 0, 90, 180, 270 });

        RoomTemplate tSafe = GetOrCreateTemplate("T_SafeRoom", "SafeRoom", RoomTag.SafeRoom,
            new List<PortDirection> { PortDirection.North, PortDirection.South },
            new List<int> { 0, 90 });

        RoomTemplate tPuzzle = GetOrCreateTemplate("T_PuzzleRoom", "PuzzleRoom", RoomTag.PuzzleRoom,
            new List<PortDirection> { PortDirection.North, PortDirection.South },
            new List<int> { 0, 90 });

        // 4. Konfiguracja glowna MazeGeneratorConfig
        MazeGeneratorConfig config = AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<MazeGeneratorConfig>();
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                AssetDatabase.CreateFolder("Assets", "Settings");

            AssetDatabase.CreateAsset(config, ConfigPath);
        }

        config.cellSize = 15.0f;
        config.useRandomSeed = false;
        config.seed = 42;
        config.criticalPathLength = 8;
        config.safeRoomCriticalDepthMin = 2;
        config.safeRoomCriticalDepthMax = 3;
        config.puzzleRoomsOnCriticalPath = 1;
        config.maxBranchDepth = 4;
        config.branchSpawnProbability = 0.6f;
        config.maxTotalSafeRooms = 3;
        config.minDistanceBetweenSafeRooms = 3;

        config.keyRoom1Template = tKey1;
        config.keyRoom2Template = tKey2;
        config.safeRoomTemplate = tSafe;
        config.puzzleRoomTemplate = tPuzzle;
        config.deadEndTemplate = tDeadEnd;

        config.normalRoomTemplates = new List<RoomTemplate>
        {
            t1Door,
            t2Opposite,
            t2Corner,
            t3Doors,
            t4Doors
        };

        config.wallClosurePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/WallClosure.prefab");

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
}
#endif
