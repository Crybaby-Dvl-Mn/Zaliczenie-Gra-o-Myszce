using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

/// <summary>
/// Glowny kontroler generacji labiryntu na scenie.
/// W Awake() generuje losowy labirynt, wypala nowy NavMesh dla kota
/// i bezpiecznie ustawia przeciwnika oraz gracza na nowej mapie.
/// </summary>
public class MazeGenerationController : MonoBehaviour
{
    [Header("Referencje")]
    [Tooltip("Komponent MazeGenerator (jesli pusty, zostanie wyszukany lub dodany automatycznie)")]
    public MazeGenerator mazeGenerator;

    [Tooltip("Asset konfiguracji MazeGeneratorConfig")]
    public MazeGeneratorConfig config;

    [Tooltip("NavMeshSurface do automatycznego wypalania siatki po wygenerowaniu labiryntu")]
    public NavMeshSurface navMeshSurface;

    [Header("Losowosc i Start")]
    [Tooltip("Czy losowac nowy seed przy kazdym wygenerowaniu")]
    public bool useRandomSeed = true;
    [Tooltip("Reczny seed (uzywany gdy useRandomSeed jest odznaczone)")]
    public int manualSeed = 42;
    [Tooltip("Czy generowac labirynt i NavMesh automatycznie przy uruchomieniu gry (w Awake)")]
    public bool generateOnStart = true;

    [Header("NavMesh i Pozycjonowanie")]
    [Tooltip("Czy automatycznie wypalac NavMesh po wygenerowaniu labiryntu")]
    public bool buildNavMeshOnGenerate = true;
    [Tooltip("Czy po wygenerowaniu nowego labiryntu przenosic kota do dalekiego pokoju (KeyRoom2/PuzzleRoom), zeby nie utknal w nowej scianie")]
    public bool repositionEnemyOnGenerate = true;

    [Header("Rozmiar siatki (Grid Bounds)")]
    [Tooltip("Czy ograniczyc obszar generacji labiryntu do prostokata siatki")]
    public bool useGridBounds = true;
    [Range(4, 30)]
    public int gridExtentX = 8;
    [Range(4, 30)]
    public int gridExtentZ = 8;

    [Header("Limity pokoi")]
    [Tooltip("Maksymalna liczba pokoi na calym poziomie (0 = bez limitu)")]
    [Range(0, 120)]
    public int maxTotalRooms = 45;
    [Tooltip("Maksymalna liczba duzych pokoi 2x2 (4-w-1) na poziomie")]
    [Range(0, 6)]
    public int maxBigRooms = 2;
    [Tooltip("Dlugosc glownej sciezki od KeyRoom1 do KeyRoom2")]
    [Range(4, 25)]
    public int criticalPathLength = 8;

    [Header("Zasady dystansu (w liczbie pokoi)")]
    [Tooltip("Minimalna liczba pokoi miedzy dwoma Safe Roomami")]
    [Range(1, 15)]
    public int minRoomsBetweenSafeRooms = 3;
    [Tooltip("Minimalna liczba pokoi miedzy KeyRoom1 a KeyRoom2")]
    [Range(2, 20)]
    public int minRoomsBetweenKeyRooms = 5;
    [Tooltip("Minimalna liczba pokoi miedzy KeyRoom a SafeRoom")]
    [Range(1, 10)]
    public int minRoomsBetweenKeyAndSafe = 2;
    [Range(1, 5)]
    public int maxTotalSafeRooms = 3;

    [Header("Slepe zaulki (Dead Ends)")]
    [Tooltip("Minimalna dlugosc odnogi przed pojawieniem sie slepego zaulka")]
    [Range(1, 8)]
    public int minDeadEndBranchLength = 1;
    [Tooltip("Maksymalna dlugosc odnogi / slepego zaulka")]
    [Range(1, 12)]
    public int maxDeadEndBranchLength = 4;
    [Range(0f, 1f)]
    public float branchSpawnProbability = 0.6f;

    [Header("Miekkie warunki")]
    [Tooltip("Gdy warunki sa zbyt ciasne, generator automatycznie je poluzuje zamiast przerwac generacje")]
    public bool useSoftConstraints = true;

    [Header("Menu Glowne")]
    [Tooltip("Czy na starcie gry pokazac retro Main Menu (generacja labiryntu z ekranem ladowania po kliknieciu PLAY)")]
    public bool showMainMenuOnStart = true;

    private void Awake()
    {
        EnsureGenerator();
        if (mazeGenerator != null)
        {
            mazeGenerator.generateOnStart = false;
        }

        if (Application.isPlaying && showMainMenuOnStart)
        {
            if (FindFirstObjectByType<RetroMainMenuUI>() == null)
            {
                gameObject.AddComponent<RetroMainMenuUI>();
            }
            return;
        }

        // Generujemy labirynt i wypalamy NavMesh w Awake(), zanim uruchomia sie Start() w EnemyStalker i innych skryptach
        if (generateOnStart && Application.isPlaying)
        {
            GenerateMazeFromController();
        }
    }

    private void EnsureGenerator()
    {
        if (mazeGenerator == null)
            mazeGenerator = GetComponent<MazeGenerator>();
        if (mazeGenerator == null)
            mazeGenerator = FindFirstObjectByType<MazeGenerator>();
        if (mazeGenerator == null)
            mazeGenerator = gameObject.AddComponent<MazeGenerator>();

        if (config == null && mazeGenerator.config != null)
            config = mazeGenerator.config;
        else if (config != null)
            mazeGenerator.config = config;

        if (navMeshSurface == null && mazeGenerator != null)
            navMeshSurface = mazeGenerator.GetComponent<NavMeshSurface>();
        if (navMeshSurface == null)
            navMeshSurface = FindFirstObjectByType<NavMeshSurface>();
    }

    /// <summary>
    /// Przepisuje ustawienia z kontrolera do MazeGeneratorConfig.
    /// </summary>
    public void ApplySettingsToConfig()
    {
        EnsureGenerator();
        if (config == null) return;

        config.useRandomSeed = useRandomSeed;
        config.seed = manualSeed;

        config.useGridBounds = useGridBounds;
        config.gridExtentX = gridExtentX;
        config.gridExtentZ = gridExtentZ;

        config.maxTotalRooms = maxTotalRooms;
        config.maxBigRooms = maxBigRooms;
        config.criticalPathLength = Mathf.Max(4, criticalPathLength);

        config.minRoomsBetweenSafeRooms = minRoomsBetweenSafeRooms;
        config.minDistanceBetweenSafeRooms = minRoomsBetweenSafeRooms;
        config.minRoomsBetweenKeyRooms = minRoomsBetweenKeyRooms;
        config.minRoomsBetweenKeyAndSafe = minRoomsBetweenKeyAndSafe;
        config.maxTotalSafeRooms = maxTotalSafeRooms;

        config.minDeadEndBranchLength = Mathf.Min(minDeadEndBranchLength, maxDeadEndBranchLength);
        config.maxBranchDepth = Mathf.Max(minDeadEndBranchLength, maxDeadEndBranchLength);
        config.branchSpawnProbability = branchSpawnProbability;

        config.useSoftConstraints = useSoftConstraints;

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(config);
#endif
    }

    [ContextMenu("Generuj Nowy Losowy Labirynt")]
    public void GenerateRandomMaze()
    {
        useRandomSeed = true;
        GenerateMazeFromController();
    }

    [ContextMenu("Generuj Labirynt (z ustawien Kontrolera)")]
    public void GenerateMazeFromController()
    {
        ApplySettingsToConfig();
        if (mazeGenerator == null) return;

        mazeGenerator.GenerateMaze();

        if (buildNavMeshOnGenerate)
        {
            RebuildNavMesh();
        }

        if (Application.isPlaying)
        {
            SyncGameplayActorsAfterGeneration();
        }
    }

    public void RebuildNavMesh()
    {
        EnsureGenerator();
        if (navMeshSurface == null && mazeGenerator != null)
        {
            navMeshSurface = mazeGenerator.gameObject.AddComponent<NavMeshSurface>();
        }

        if (navMeshSurface != null)
        {
            navMeshSurface.collectObjects = CollectObjects.All;
            navMeshSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navMeshSurface.BuildNavMesh();
            Debug.Log("[MazeGenerationController] Wygenerowano nowy NavMesh dla labiryntu.");
        }
    }

    private void SyncGameplayActorsAfterGeneration()
    {
        float gridStep = config != null ? config.GetGridStep() : 27f;

        // Odswiez strefy zakazane (SafeRoomy) u wszystkich przeciwnikow i ustaw ich na bezpiecznym punkcie NavMeshu
        EnemyStalker[] enemies = FindObjectsByType<EnemyStalker>(FindObjectsSortMode.None);
        if (enemies.Length > 0)
        {
            Vector3 enemySpawn = Vector3.zero;
            bool foundSpawn = false;

            if (repositionEnemyOnGenerate && mazeGenerator != null)
            {
                foreach (var kvp in mazeGenerator.Grid)
                {
                    if (kvp.Value.template != null &&
                        (kvp.Value.template.tag == RoomTag.KeyRoom2 || kvp.Value.template.tag == RoomTag.PuzzleRoom))
                    {
                        enemySpawn = kvp.Value.GetWorldPosition(gridStep) + Vector3.up * 0.5f;
                        foundSpawn = true;
                        break;
                    }
                }
            }

            foreach (var enemy in enemies)
            {
                if (enemy == null) continue;
                enemy.RefreshForbiddenZones();
                if (foundSpawn)
                {
                    enemy.WarpTo(enemySpawn);
                }
                else
                {
                    enemy.WarpTo(enemy.transform.position);
                }
            }
        }

        // Ustaw gracza lekko z tylu w KeyRoom_1 (X = -5.5), przodem na wschod (90 st.) do piedestalu i labiryntu
        if (repositionEnemyOnGenerate)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                Vector3 spawnPos = new Vector3(-5.5f, 1.1f, 0f);
                CharacterController cc = playerObj.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                playerObj.transform.position = spawnPos;
                playerObj.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                if (cc != null) cc.enabled = true;

                CameraRig rig = FindFirstObjectByType<CameraRig>();
                if (rig != null)
                {
                    rig.SetYaw(90f);
                }
            }
        }

        // Upewnij sie, ze minimapa istnieje na scenie
        MazeMinimap minimap = FindFirstObjectByType<MazeMinimap>();
        if (minimap == null)
        {
            Canvas hudCanvas = FindFirstObjectByType<Canvas>();
            GameObject targetObj = hudCanvas != null ? hudCanvas.gameObject : gameObject;
            minimap = targetObj.AddComponent<MazeMinimap>();
        }
        minimap.mazeGenerator = mazeGenerator;
        minimap.ResetMinimap();

        // Upewnij sie, ze CheeseManager oraz celownik istnieja na scenie
        CheeseManager cheeseManager = FindFirstObjectByType<CheeseManager>();
        if (cheeseManager == null)
        {
            Canvas hudCanvas = FindFirstObjectByType<Canvas>();
            GameObject targetObj = hudCanvas != null ? hudCanvas.gameObject : gameObject;
            cheeseManager = targetObj.AddComponent<CheeseManager>();
        }
        cheeseManager.ResetCounts();

        CrosshairAndInteractionUI crosshairUI = FindFirstObjectByType<CrosshairAndInteractionUI>();
        if (crosshairUI == null)
        {
            Canvas hudCanvas = FindFirstObjectByType<Canvas>();
            GameObject targetObj = hudCanvas != null ? hudCanvas.gameObject : gameObject;
            targetObj.AddComponent<CrosshairAndInteractionUI>();
        }

        DarknessController darkness = FindFirstObjectByType<DarknessController>();
        if (darkness == null)
        {
            gameObject.AddComponent<DarknessController>();
        }

        CheeseSniffController sniffCtrl = FindFirstObjectByType<CheeseSniffController>();
        if (sniffCtrl == null)
        {
            gameObject.AddComponent<CheeseSniffController>();
        }

        NotebookManager notebookMgr = FindFirstObjectByType<NotebookManager>();
        if (notebookMgr == null)
        {
            notebookMgr = gameObject.AddComponent<NotebookManager>();
        }
        notebookMgr.ResetNotes();

        MinecraftInventoryUI invUI = FindFirstObjectByType<MinecraftInventoryUI>();
        if (invUI == null)
        {
            invUI = gameObject.AddComponent<MinecraftInventoryUI>();
        }
        invUI.ResetInventory();

        if (FindFirstObjectByType<PlayerHealthUI>() == null)
        {
            gameObject.AddComponent<PlayerHealthUI>();
        }

        if (FindFirstObjectByType<PlayerDeathUI>() == null)
        {
            gameObject.AddComponent<PlayerDeathUI>();
        }

        if (FindFirstObjectByType<CatacombsAmbience>() == null)
        {
            gameObject.AddComponent<CatacombsAmbience>();
        }

        PlayerController pc = FindFirstObjectByType<PlayerController>();
        if (pc != null && pc.GetComponent<PlayerFootstepAudio>() == null)
        {
            pc.gameObject.AddComponent<PlayerFootstepAudio>();
        }
    }

    [ContextMenu("Wyczysc Labirynt")]
    public void ClearMaze()
    {
        EnsureGenerator();
        if (mazeGenerator != null)
        {
            mazeGenerator.ClearMaze();
        }
    }
}
