using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glowny generator proceduralnego labiryntu 3D opartego na siatce (Grid).
/// Realizuje 3 fazy:
/// 1. Sciezka krytyczna (KeyRoom1 -> SafeRoom -> PuzzleRoom -> KeyRoom2)
/// 2. Rozgalezienia (BFS z limitem glebokosci 4-5)
/// 3. Walidacja osiagalnosci i zamykanie wolnych portow sciankami
/// </summary>
public class MazeGenerator : MonoBehaviour
{
    [Header("Konfiguracja")]
    [Tooltip("Asset konfiguracji generatora (jesli brak, zostana uzyte wartosci domyslne)")]
    public MazeGeneratorConfig config;

    [Header("Stan generacji")]
    [SerializeField] private int lastUsedSeed = 0;
    [SerializeField] private int totalRoomsGenerated = 0;

    // Reprezentacja siatki labiryntu (pozycja siatki -> postawiony pokoj)
    private Dictionary<Vector2Int, PlacedRoom> grid = new Dictionary<Vector2Int, PlacedRoom>();
    private List<PlacedRoom> criticalPath = new List<PlacedRoom>();
    private List<PlacedRoom> safeRooms = new List<PlacedRoom>();
    private PlacedRoom keyRoom1Instance;
    private PlacedRoom keyRoom2Instance;

    private GameObject generatedRoot;
    private System.Random rng;

    public IReadOnlyDictionary<Vector2Int, PlacedRoom> Grid => grid;
    public int LastUsedSeed => lastUsedSeed;

    private void Start()
    {
        // Opcjonalne automatyczne wygenerowanie przy starcie sceny
        if (config != null && grid.Count == 0)
        {
            GenerateMaze();
        }
    }

    [ContextMenu("Generate Maze")]
    public void GenerateMaze()
    {
        if (config == null)
        {
            Debug.LogError("[MazeGenerator] Brak przypisanego assetu MazeGeneratorConfig!");
            return;
        }

        int maxAttempts = 10;
        int currentSeed = config.GetEffectiveSeed();

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            ClearMaze();
            lastUsedSeed = currentSeed;
            rng = new System.Random(currentSeed);

            // FAZA 1: Sciezka krytyczna
            bool phase1Success = GenerateCriticalPath();
            if (!phase1Success)
            {
                currentSeed++;
                continue;
            }

            // FAZA 2: Rozgalezienia
            GenerateBranches();

            // FAZA 3: Walidacja
            bool isValid = ValidateMaze();
            if (isValid)
            {
                // Sukces: instancjonowanie obiektow i zamykanie portow sciankami
                InstantiateRoomsVisuals();
                SealUnconnectedPorts();
                totalRoomsGenerated = grid.Count;
                Debug.Log($"[MazeGenerator] Labirynt wygenerowany pomyslnie! Liczba pokoi: {totalRoomsGenerated}, Seed: {lastUsedSeed} (Proba {attempt + 1})");
                return;
            }

            currentSeed++;
        }

        Debug.LogError($"[MazeGenerator] Nie udalo sie wygenerowac poprawnego labiryntu po {maxAttempts} probach.");
    }

    [ContextMenu("Clear Maze")]
    public void ClearMaze()
    {
        if (generatedRoot != null)
        {
            DestroyImmediate(generatedRoot);
            generatedRoot = null;
        }

        // Usuniecie ewentualnych starych obiektow-dzieci
        Transform existing = transform.Find("GeneratedMaze");
        if (existing != null)
        {
            DestroyImmediate(existing.gameObject);
        }

        grid.Clear();
        criticalPath.Clear();
        safeRooms.Clear();
        keyRoom1Instance = null;
        keyRoom2Instance = null;
        totalRoomsGenerated = 0;
    }

    // =========================================================================
    // FAZA 1: SCIEZKA KRYTYCZNA
    // =========================================================================
    private bool GenerateCriticalPath()
    {
        Vector2Int currentPos = Vector2Int.zero;

        // 1. Key Room 1 na pozycji (0, 0)
        RoomTemplate kr1Template = config.keyRoom1Template;
        if (kr1Template == null)
        {
            Debug.LogError("[MazeGenerator] Brak szablonu KeyRoom1 w konfiguracji!");
            return false;
        }

        int kr1Rot = kr1Template.allowedRotations.Count > 0 ? kr1Template.allowedRotations[0] : 0;
        keyRoom1Instance = new PlacedRoom(currentPos, kr1Template, kr1Rot, depth: 0, isCritical: true);
        grid[currentPos] = keyRoom1Instance;
        criticalPath.Add(keyRoom1Instance);

        // Wyznaczenie glebokosci dla Safe Roomu i Puzzle Roomu
        int safeRoomDepth = rng.Next(config.safeRoomCriticalDepthMin, config.safeRoomCriticalDepthMax + 1);
        int puzzleRoomDepth = Mathf.Clamp(safeRoomDepth + 2, 3, config.criticalPathLength - 1);

        PlacedRoom previousRoom = keyRoom1Instance;

        for (int depth = 1; depth <= config.criticalPathLength; depth++)
        {
            // Okreslenie wymaganego typu pokoju
            RoomTag targetTag = RoomTag.Normal;
            if (depth == config.criticalPathLength)
            {
                targetTag = RoomTag.KeyRoom2;
            }
            else if (depth == safeRoomDepth)
            {
                targetTag = RoomTag.SafeRoom;
            }
            else if (depth == puzzleRoomDepth)
            {
                targetTag = RoomTag.PuzzleRoom;
            }

            // Znalezienie wolnego kierunku wyjscia z poprzedniego pokoju
            List<PortDirection> openDirs = previousRoom.GetOpenPortDirections();
            ShuffleList(openDirs);

            bool stepPlaced = false;
            foreach (PortDirection exitDir in openDirs)
            {
                Vector2Int nextPos = previousRoom.gridPosition + exitDir.ToGridOffset();
                if (grid.ContainsKey(nextPos)) continue; // Pole zajete

                PortDirection requiredEntryDir = exitDir.GetOpposite();

                // Wybor szablonu i rotacji
                List<RoomTemplate> candidates = config.GetTemplatesByTag(targetTag);
                ShuffleList(candidates);

                foreach (RoomTemplate candidate in candidates)
                {
                    List<int> validRotations = candidate.GetRotationsWithPortFacing(requiredEntryDir);
                    ShuffleList(validRotations);

                    foreach (int rot in validRotations)
                    {
                        // Jesli to nie jest KeyRoom 2, sprawdz czy pokoj ma choc jeden inny port wychodzacy
                        if (targetTag != RoomTag.KeyRoom2)
                        {
                            List<RoomPort> candidatePorts = candidate.GetPortsForRotation(rot);
                            bool hasAvailableExit = false;
                            foreach (RoomPort p in candidatePorts)
                            {
                                if (p.direction != requiredEntryDir)
                                {
                                    Vector2Int potentialNext = nextPos + p.direction.ToGridOffset();
                                    if (!grid.ContainsKey(potentialNext))
                                    {
                                        hasAvailableExit = true;
                                        break;
                                    }
                                }
                            }
                            if (!hasAvailableExit) continue;
                        }

                        // Postawienie pokoju
                        PlacedRoom newRoom = new PlacedRoom(nextPos, candidate, rot, depth, isCritical: true);
                        grid[nextPos] = newRoom;
                        previousRoom.ConnectNeighbor(exitDir, newRoom);
                        criticalPath.Add(newRoom);

                        if (targetTag == RoomTag.SafeRoom) safeRooms.Add(newRoom);
                        if (targetTag == RoomTag.KeyRoom2) keyRoom2Instance = newRoom;

                        previousRoom = newRoom;
                        stepPlaced = true;
                        break;
                    }
                    if (stepPlaced) break;
                }
                if (stepPlaced) break;
            }

            if (!stepPlaced)
            {
                // Sciezka krytyczna zapetlila sie w slepy zaulek
                return false;
            }
        }

        return keyRoom2Instance != null;
    }

    // =========================================================================
    // FAZA 2: ROZGALEZIENIA (BFS z limitem glebokosci 4-5)
    // =========================================================================
    private struct BranchFrontier
    {
        public PlacedRoom parentRoom;
        public PortDirection exitDir;
        public int currentDepth;
        public int branchIndex;

        public BranchFrontier(PlacedRoom parent, PortDirection dir, int depth, int branch)
        {
            parentRoom = parent;
            exitDir = dir;
            currentDepth = depth;
            branchIndex = branch;
        }
    }

    private void GenerateBranches()
    {
        Queue<BranchFrontier> frontier = new Queue<BranchFrontier>();
        int branchCounter = 0;

        // Zebranie wolnych portow ze sciezki krytycznej
        for (int i = 0; i < criticalPath.Count; i++)
        {
            PlacedRoom critRoom = criticalPath[i];
            List<PortDirection> openDirs = critRoom.GetOpenPortDirections();
            for (int d = 0; d < openDirs.Count; d++)
            {
                if (rng.NextDouble() <= config.branchSpawnProbability)
                {
                    frontier.Enqueue(new BranchFrontier(critRoom, openDirs[d], 1, branchCounter++));
                }
            }
        }

        // Przetwarzanie BFS
        while (frontier.Count > 0)
        {
            BranchFrontier current = frontier.Dequeue();
            Vector2Int nextPos = current.parentRoom.gridPosition + current.exitDir.ToGridOffset();

            // Jesli pole jest juz zajete, sprawdz czy mozemy polaczyc kompatybilne porty
            if (grid.TryGetValue(nextPos, out PlacedRoom existingNeighbor))
            {
                PortDirection entryDir = current.exitDir.GetOpposite();
                if (existingNeighbor.HasWorldPortInDirection(entryDir) && !existingNeighbor.connectedNeighbors.ContainsKey(entryDir))
                {
                    current.parentRoom.ConnectNeighbor(current.exitDir, existingNeighbor);
                }
                continue;
            }

            // Osiagnieto maksymalna glebokosc galezi -> stawiamy DeadEnd
            bool mustBeDeadEnd = current.currentDepth >= config.maxBranchDepth;
            RoomTag chosenTag = RoomTag.Normal;

            if (mustBeDeadEnd)
            {
                chosenTag = RoomTag.DeadEnd;
            }
            else
            {
                // Sprawdzenie, czy mozna postawic dodatkowy Safe Room
                if (safeRooms.Count < config.maxTotalSafeRooms && CanPlaceSafeRoomAt(nextPos))
                {
                    if (rng.NextDouble() < 0.25)
                    {
                        chosenTag = RoomTag.SafeRoom;
                    }
                }
                else if (rng.NextDouble() < 0.15)
                {
                    chosenTag = RoomTag.PuzzleRoom;
                }
            }

            PortDirection requiredEntry = current.exitDir.GetOpposite();
            List<RoomTemplate> candidates = config.GetTemplatesByTag(chosenTag);
            if (candidates.Count == 0) candidates = config.GetTemplatesByTag(RoomTag.Normal);
            ShuffleList(candidates);

            bool placed = false;
            foreach (RoomTemplate candidate in candidates)
            {
                List<int> validRotations = candidate.GetRotationsWithPortFacing(requiredEntry);
                ShuffleList(validRotations);

                foreach (int rot in validRotations)
                {
                    PlacedRoom newRoom = new PlacedRoom(nextPos, candidate, rot,
                        depth: current.parentRoom.depthFromStart + 1,
                        isCritical: false,
                        branch: current.branchIndex);

                    grid[nextPos] = newRoom;
                    current.parentRoom.ConnectNeighbor(current.exitDir, newRoom);
                    if (chosenTag == RoomTag.SafeRoom) safeRooms.Add(newRoom);

                    placed = true;

                    // Jesli nie jest to slepy zaulek, dodaj wolne porty do kolejki BFS
                    if (!mustBeDeadEnd && chosenTag != RoomTag.DeadEnd)
                    {
                        List<PortDirection> newOpenDirs = newRoom.GetOpenPortDirections();
                        for (int od = 0; od < newOpenDirs.Count; od++)
                        {
                            if (rng.NextDouble() <= config.branchSpawnProbability)
                            {
                                frontier.Enqueue(new BranchFrontier(newRoom, newOpenDirs[od], current.currentDepth + 1, current.branchIndex));
                            }
                        }
                    }
                    break;
                }
                if (placed) break;
            }
        }
    }

    private bool CanPlaceSafeRoomAt(Vector2Int pos)
    {
        for (int i = 0; i < safeRooms.Count; i++)
        {
            int dist = Mathf.Abs(pos.x - safeRooms[i].gridPosition.x) + Mathf.Abs(pos.y - safeRooms[i].gridPosition.y);
            if (dist < config.minDistanceBetweenSafeRooms)
            {
                return false;
            }
        }
        return true;
    }

    // =========================================================================
    // FAZA 3: WALIDACJA OSIAGALNOSCI (BFS)
    // =========================================================================
    private bool ValidateMaze()
    {
        if (keyRoom1Instance == null || keyRoom2Instance == null) return false;

        HashSet<PlacedRoom> visited = new HashSet<PlacedRoom>();
        Queue<PlacedRoom> queue = new Queue<PlacedRoom>();

        queue.Enqueue(keyRoom1Instance);
        visited.Add(keyRoom1Instance);

        while (queue.Count > 0)
        {
            PlacedRoom current = queue.Dequeue();

            foreach (var kvp in current.connectedNeighbors)
            {
                PlacedRoom neighbor = kvp.Value;
                if (neighbor != null && !visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }
        }

        // 1. Sprawdzenie osiagalnosci Key Room 2
        if (!visited.Contains(keyRoom2Instance))
        {
            return false;
        }

        // 2. Sprawdzenie osiagalnosci wszystkich Safe Roomow
        for (int i = 0; i < safeRooms.Count; i++)
        {
            if (!visited.Contains(safeRooms[i]))
            {
                return false;
            }
        }

        return true;
    }

    // =========================================================================
    // WIZUALIZACJA I ZAMYKANIE PORTOW
    // =========================================================================
    private void InstantiateRoomsVisuals()
    {
        generatedRoot = new GameObject("GeneratedMaze");
        generatedRoot.transform.SetParent(this.transform, false);

        float cellSize = config.cellSize;

        foreach (var kvp in grid)
        {
            PlacedRoom room = kvp.Value;
            if (room.template != null && room.template.prefab != null)
            {
                Vector3 worldPos = room.GetWorldPosition(cellSize);
                Quaternion worldRot = room.GetWorldRotation();

                GameObject obj = Instantiate(room.template.prefab, worldPos, worldRot, generatedRoot.transform);
                obj.name = $"{room.template.roomName}_({room.gridPosition.x},{room.gridPosition.y})";
                room.instance = obj;
            }
        }
    }

    private void SealUnconnectedPorts()
    {
        if (config.wallClosurePrefab == null || generatedRoot == null) return;

        float cellSize = config.cellSize;
        float halfSize = cellSize * 0.5f;

        foreach (var kvp in grid)
        {
            PlacedRoom room = kvp.Value;
            List<PortDirection> openDirs = room.GetOpenPortDirections();

            for (int i = 0; i < openDirs.Count; i++)
            {
                PortDirection dir = openDirs[i];
                Vector3 roomWorldPos = room.GetWorldPosition(cellSize);
                Vector3 wallOffset = dir.ToWorldVector() * halfSize;
                Vector3 wallPos = roomWorldPos + wallOffset;
                Quaternion wallRot = Quaternion.Euler(0, dir.ToAngle(), 0);

                GameObject closure = Instantiate(config.wallClosurePrefab, wallPos, wallRot, generatedRoot.transform);
                closure.name = $"Closure_{dir}_({room.gridPosition.x},{room.gridPosition.y})";
            }
        }
    }

    private void ShuffleList<T>(IList<T> list)
    {
        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = rng.Next(n + 1);
            T value = list[k];
            list[k] = list[n];
            list[n] = value;
        }
    }

    // =========================================================================
    // GIZMOS DEBUGGING
    // =========================================================================
    private void OnDrawGizmos()
    {
        if (grid == null || grid.Count == 0 || config == null) return;

        float cellSize = config.cellSize;

        foreach (var kvp in grid)
        {
            PlacedRoom room = kvp.Value;
            Vector3 center = room.GetWorldPosition(cellSize, yOffset: 0.1f);

            // Kolor pokoju wg kategorii
            if (room.isOnCriticalPath)
            {
                Gizmos.color = room.template != null && room.template.tag == RoomTag.KeyRoom1 ? Color.green :
                               room.template != null && room.template.tag == RoomTag.KeyRoom2 ? Color.yellow :
                               room.template != null && room.template.tag == RoomTag.SafeRoom ? Color.cyan :
                               room.template != null && room.template.tag == RoomTag.PuzzleRoom ? new Color(0.8f, 0.2f, 0.9f) :
                               Color.white;
            }
            else
            {
                Gizmos.color = room.template != null && room.template.tag == RoomTag.SafeRoom ? Color.cyan :
                               room.template != null && room.template.tag == RoomTag.DeadEnd ? Color.red :
                               new Color(0.6f, 0.6f, 0.6f);
            }

            Gizmos.DrawWireCube(center, new Vector3(cellSize * 0.95f, 0.2f, cellSize * 0.95f));

            // Rysowanie polaczen miedzy pokojami
            Gizmos.color = Color.blue;
            foreach (var conn in room.connectedNeighbors)
            {
                if (conn.Value != null)
                {
                    Vector3 neighborCenter = conn.Value.GetWorldPosition(cellSize, yOffset: 0.1f);
                    Gizmos.DrawLine(center, Vector3.Lerp(center, neighborCenter, 0.5f));
                }
            }
        }
    }
}
