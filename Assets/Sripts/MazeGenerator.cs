using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glowny generator proceduralnego labiryntu 3D opartego na siatce (Grid).
/// Obsluguje zarowno pokoje 1x1, jak i duze hale 2x2 (4-w-1).
/// Realizuje 3 fazy:
/// 1. Sciezka krytyczna (KeyRoom1 -> SafeRoom z obejsciem -> PuzzleRoom -> KeyRoom2)
/// 2. Rozgalezienia (BFS z limitem dlugosci slepych zaulkow i limitem pokoi)
/// 3. Walidacja osiagalnosci (dla gracza i kota), wstawianie korytarzy i zamykanie wolnych portow
/// </summary>
public class MazeGenerator : MonoBehaviour
{
    [Header("Konfiguracja")]
    [Tooltip("Asset konfiguracji generatora")]
    public MazeGeneratorConfig config;

    [Tooltip("Czy generowac labirynt automatycznie w Start() (wylaczane przez MazeGenerationController)")]
    public bool generateOnStart = true;

    [Header("Stan generacji")]
    [SerializeField] private int lastUsedSeed = 0;
    [SerializeField] private int totalRoomsGenerated = 0;
    [SerializeField] private int bigRoomsGenerated = 0;
    [SerializeField] private bool relaxedConstraintsUsed = false;

    // Reprezentacja siatki labiryntu (kazda zajeta komorka -> PlacedRoom)
    private Dictionary<Vector2Int, PlacedRoom> grid = new Dictionary<Vector2Int, PlacedRoom>();
    private List<PlacedRoom> uniqueRooms = new List<PlacedRoom>();
    private List<PlacedRoom> criticalPath = new List<PlacedRoom>();
    private List<PlacedRoom> safeRooms = new List<PlacedRoom>();
    private List<MazeExclusionZone> exclusionZones = new List<MazeExclusionZone>();
    private PlacedRoom keyRoom1Instance;
    private PlacedRoom keyRoom2Instance;

    private GameObject generatedRoot;
    private System.Random rng;

    public IReadOnlyDictionary<Vector2Int, PlacedRoom> Grid => grid;
    public IReadOnlyList<PlacedRoom> UniqueRooms => uniqueRooms;
    public int LastUsedSeed => lastUsedSeed;

    private void Start()
    {
        if (generateOnStart && config != null && grid.Count == 0)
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

        RefreshExclusionZones();

        int maxAttempts = 20;
        int currentSeed = config.GetEffectiveSeed();
        relaxedConstraintsUsed = false;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            bool relaxConstraints = config.useSoftConstraints && attempt >= (maxAttempts / 2);

            ClearMaze();
            lastUsedSeed = currentSeed;
            rng = new System.Random(currentSeed);

            // FAZA 1: Sciezka krytyczna
            bool phase1Success = GenerateCriticalPath(relaxConstraints);
            if (!phase1Success)
            {
                currentSeed++;
                continue;
            }

            // FAZA 2: Rozgalezienia
            GenerateBranches(relaxConstraints);

            // Jesli sciezka krytyczna byla otoczona i nie miala pasa 3x3, dostawiamy MazeEndRoom na najdalszym krancu labiryntu
            if (mazeEndRoomInstance == null)
            {
                TryPlaceMazeEndRoom(uniqueRooms);
            }

            // FAZA 3: Walidacja
            bool isValid = ValidateMaze() && mazeEndRoomInstance != null;
            if (isValid)
            {
                relaxedConstraintsUsed = relaxConstraints;
                InstantiateRoomsVisuals();
                InstantiateFloorPresets();
                InstantiateCorridors();
                SealUnconnectedPorts();
                InstantiateTorches();
                InstantiateWallNotes();
                InstantiatePebbles();
                totalRoomsGenerated = uniqueRooms.Count;

                string softMsg = relaxConstraints ? " [Uzyto miekkich warunkow]" : "";
                Debug.Log($"[MazeGenerator] Labirynt wygenerowany pomyslnie! Pokoje: {totalRoomsGenerated} (w tym duze 2x2: {bigRoomsGenerated}), Seed: {lastUsedSeed} (Proba {attempt + 1}){softMsg}");
                return;
            }

            currentSeed++;
        }

        Debug.LogError($"[MazeGenerator] Nie udalo sie wygenerowac poprawnego labiryntu po {maxAttempts} probach. Sprawdz strefy wykluczenia lub zwieksz limit siatki.");
    }

    [ContextMenu("Clear Maze")]
    public void ClearMaze()
    {
        if (generatedRoot != null)
        {
            DestroyImmediate(generatedRoot);
            generatedRoot = null;
        }

        Transform existing = transform.Find("GeneratedMaze");
        if (existing != null)
        {
            DestroyImmediate(existing.gameObject);
        }

        grid.Clear();
        uniqueRooms.Clear();
        criticalPath.Clear();
        safeRooms.Clear();
        keyRoom1Instance = null;
        keyRoom2Instance = null;
        mazeEndRoomInstance = null;
        reservedEndCells.Clear();
        totalRoomsGenerated = 0;
        bigRoomsGenerated = 0;
    }

    private void RegisterRoom(PlacedRoom room)
    {
        uniqueRooms.Add(room);
        for (int i = 0; i < room.occupiedCells.Count; i++)
        {
            grid[room.occupiedCells[i]] = room;
        }
        if (room.IsBigRoom) bigRoomsGenerated++;
    }

    private void RefreshExclusionZones()
    {
        exclusionZones.Clear();
        exclusionZones.AddRange(FindObjectsByType<MazeExclusionZone>(FindObjectsSortMode.None));
    }

    private bool IsPositionAllowed(Vector2Int pos)
    {
        if (reservedEndCells.Contains(pos))
        {
            return false;
        }

        if (config.useGridBounds)
        {
            if (Mathf.Abs(pos.x) > config.gridExtentX || Mathf.Abs(pos.y) > config.gridExtentZ)
            {
                return false;
            }
        }

        if (exclusionZones.Count > 0)
        {
            float gridStep = config.GetGridStep();
            Vector3 worldCenter = new Vector3(pos.x * gridStep, 0f, pos.y * gridStep);
            for (int i = 0; i < exclusionZones.Count; i++)
            {
                if (exclusionZones[i] != null && exclusionZones[i].gameObject.activeInHierarchy)
                {
                    if (exclusionZones[i].OverlapsRoom(worldCenter, config.cellSize))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private bool CanFitFootprint(Vector2Int anchorPos, RoomTemplate candidate, int rot)
    {
        if (config.maxTotalRooms > 0 && uniqueRooms.Count + 1 > config.maxTotalRooms)
            return false;

        List<Vector2Int> localCells = candidate.GetOccupiedCellsForRotation(rot);
        for (int i = 0; i < localCells.Count; i++)
        {
            Vector2Int cell = anchorPos + localCells[i];
            if (grid.ContainsKey(cell)) return false;
            if (!IsPositionAllowed(cell)) return false;
        }
        return true;
    }

    private bool TryComputeAnchorForEntry(RoomTemplate candidate, int rot, Vector2Int entryCell, PortDirection requiredEntryDir, out Vector2Int anchorPos)
    {
        anchorPos = entryCell;
        Vector2Int size = (candidate.gridSize.x >= 1 && candidate.gridSize.y >= 1) ? candidate.gridSize : Vector2Int.one;

        if (size.x > 1 || size.y > 1)
        {
            if (bigRoomsGenerated >= config.maxBigRooms)
                return false;
        }

        List<RoomPort> ports = candidate.GetPortsForRotation(rot);
        ShuffleList(ports);

        for (int i = 0; i < ports.Count; i++)
        {
            RoomPort p = ports[i];
            if (!p.allowMazeConnection || p.direction != requiredEntryDir) continue;

            Vector2Int candidateAnchor = entryCell - p.cellOffset;
            if (CanFitFootprint(candidateAnchor, candidate, rot))
            {
                anchorPos = candidateAnchor;
                return true;
            }
        }

        return false;
    }

    // =========================================================================
    // FAZA 1: SCIEZKA KRYTYCZNA
    // =========================================================================
    private bool GenerateCriticalPath(bool relaxConstraints)
    {
        Vector2Int currentPos = Vector2Int.zero;

        RoomTemplate kr1Template = config.keyRoom1Template;
        if (kr1Template == null)
        {
            Debug.LogError("[MazeGenerator] Brak szablonu KeyRoom1 w konfiguracji!");
            return false;
        }

        int kr1Rot = kr1Template.allowedRotations.Count > 0 ? kr1Template.allowedRotations[0] : 0;
        keyRoom1Instance = new PlacedRoom(currentPos, kr1Template, kr1Rot, depth: 0, isCritical: true);
        RegisterRoom(keyRoom1Instance);
        criticalPath.Add(keyRoom1Instance);

        int effectiveCritLength = config.criticalPathLength;
        if (!relaxConstraints && config.minRoomsBetweenKeyRooms > effectiveCritLength)
        {
            effectiveCritLength = config.minRoomsBetweenKeyRooms;
        }
        if (config.maxTotalRooms > 0 && effectiveCritLength >= config.maxTotalRooms)
        {
            effectiveCritLength = Mathf.Max(3, config.maxTotalRooms - 1);
        }

        int minSafeDepth = relaxConstraints
            ? Mathf.Clamp(config.safeRoomCriticalDepthMin, 1, effectiveCritLength - 1)
            : Mathf.Clamp(Mathf.Max(config.safeRoomCriticalDepthMin, config.minRoomsBetweenKeyAndSafe), 1, effectiveCritLength - 1);

        int maxSafeDepth = relaxConstraints
            ? Mathf.Clamp(config.safeRoomCriticalDepthMax, minSafeDepth, effectiveCritLength - 1)
            : Mathf.Clamp(Mathf.Min(config.safeRoomCriticalDepthMax, effectiveCritLength - config.minRoomsBetweenKeyAndSafe), minSafeDepth, effectiveCritLength - 1);

        int safeRoomDepth = rng.Next(minSafeDepth, maxSafeDepth + 1);
        int puzzleRoomDepth = Mathf.Clamp(safeRoomDepth + 2, 2, effectiveCritLength - 1);
        if (puzzleRoomDepth == safeRoomDepth && effectiveCritLength > 3)
        {
            puzzleRoomDepth = (safeRoomDepth + 1 < effectiveCritLength) ? safeRoomDepth + 1 : safeRoomDepth - 1;
        }

        PlacedRoom previousRoom = keyRoom1Instance;
        PlacedRoom roomBeforeSafe = null;
        PlacedRoom criticalSafeRoom = null;
        bool safeBypassBuilt = false;

        for (int depth = 1; depth <= effectiveCritLength; depth++)
        {
            RoomTag targetTag = RoomTag.Normal;
            if (depth == effectiveCritLength)
            {
                targetTag = RoomTag.KeyRoom2;
            }
            else if (depth == safeRoomDepth)
            {
                targetTag = RoomTag.SafeRoom;
            }
            else if (config.puzzleRoomsOnCriticalPath > 0 && depth == puzzleRoomDepth)
            {
                targetTag = RoomTag.PuzzleRoom;
            }

            var openPorts = previousRoom.GetOpenPorts();
            ShuffleList(openPorts);

            bool stepPlaced = false;
            foreach (var openPort in openPorts)
            {
                Vector2Int fromCell = openPort.worldCell;
                PortDirection exitDir = openPort.dir;
                Vector2Int nextEntryCell = fromCell + exitDir.ToGridOffset();

                if (grid.ContainsKey(nextEntryCell)) continue;
                if (!IsPositionAllowed(nextEntryCell)) continue;

                PortDirection requiredEntryDir = exitDir.GetOpposite();

                List<RoomTemplate> candidates = config.GetTemplatesByTag(targetTag);
                ShuffleList(candidates);

                foreach (RoomTemplate candidate in candidates)
                {
                    // Przed i tuz za SafeRoomem preferujemy pokoje 1x1, zeby obejscie mialo czysty ksztalt
                    bool nearSafe = (depth == safeRoomDepth - 1 || depth == safeRoomDepth + 1);
                    if (nearSafe && (candidate.gridSize.x > 1 || candidate.gridSize.y > 1))
                        continue;

                    List<int> validRotations = candidate.GetRotationsWithPortFacing(requiredEntryDir);
                    ShuffleList(validRotations);

                    foreach (int rot in validRotations)
                    {
                        if (!TryComputeAnchorForEntry(candidate, rot, nextEntryCell, requiredEntryDir, out Vector2Int anchorPos))
                            continue;

                        if (targetTag != RoomTag.KeyRoom2)
                        {
                            List<RoomPort> candidatePorts = candidate.GetPortsForRotation(rot);
                            bool hasAvailableExit = false;
                            foreach (RoomPort p in candidatePorts)
                            {
                                Vector2Int pWorldCell = anchorPos + p.cellOffset;
                                if (p.allowMazeConnection && !(pWorldCell == nextEntryCell && p.direction == requiredEntryDir))
                                {
                                    Vector2Int potentialNext = pWorldCell + p.direction.ToGridOffset();
                                    if (!grid.ContainsKey(potentialNext) && IsPositionAllowed(potentialNext))
                                    {
                                        hasAvailableExit = true;
                                        break;
                                    }
                                }
                            }
                            if (!hasAvailableExit) continue;
                        }

                        PlacedRoom newRoom = new PlacedRoom(anchorPos, candidate, rot, depth, isCritical: true);
                        RegisterRoom(newRoom);
                        previousRoom.ConnectNeighborAtCells(fromCell, exitDir, newRoom, nextEntryCell);
                        criticalPath.Add(newRoom);

                        if (targetTag == RoomTag.SafeRoom)
                        {
                            roomBeforeSafe = previousRoom;
                            criticalSafeRoom = newRoom;
                            safeRooms.Add(newRoom);
                        }
                        if (targetTag == RoomTag.KeyRoom2) keyRoom2Instance = newRoom;

                        if (criticalSafeRoom != null && !safeBypassBuilt && newRoom != criticalSafeRoom)
                        {
                            safeBypassBuilt = TryBuildSafeRoomBypass(roomBeforeSafe, criticalSafeRoom, newRoom);
                        }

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
                return false;
            }
        }

        if (keyRoom2Instance != null)
        {
            TryPlaceMazeEndRoom(criticalPath);
        }

        return keyRoom2Instance != null;
    }

    private PlacedRoom mazeEndRoomInstance;
    private PortDirection mazeEndDoorWallDir = PortDirection.North;
    private HashSet<Vector2Int> reservedEndCells = new HashSet<Vector2Int>();

    private bool TryPlaceMazeEndRoom(List<PlacedRoom> candidateAnchors)
    {
        if (mazeEndRoomInstance != null) return true;
        List<RoomTemplate> endCandidates = config.GetTemplatesByTag(RoomTag.MazeEndRoom);
        if (endCandidates == null || endCandidates.Count == 0 || candidateAnchors == null) return false;

        // Sortujemy pokoje od najdalszych (od konca sciezki krytycznej / najdalej od KeyRoom1), zeby EndRoom wyladowal na koncu labiryntu
        List<PlacedRoom> ordered = new List<PlacedRoom>(candidateAnchors);
        ordered.Sort((a, b) =>
        {
            int cmpDepth = b.depthFromStart.CompareTo(a.depthFromStart);
            if (cmpDepth != 0) return cmpDepth;
            return b.gridPosition.sqrMagnitude.CompareTo(a.gridPosition.sqrMagnitude);
        });

        foreach (PlacedRoom anchorRoom in ordered)
        {
            if (anchorRoom == null || anchorRoom.template == null) continue;
            if (anchorRoom.template.tag == RoomTag.SafeRoom || anchorRoom.template.tag == RoomTag.MazeEndRoom) continue;

            var openPorts = anchorRoom.GetOpenPorts();
            // Preferujemy porty wychodzace na zewnatrz (dalej od srodka (0,0))
            openPorts.Sort((p1, p2) =>
            {
                Vector2Int c1 = p1.worldCell + p1.dir.ToGridOffset();
                Vector2Int c2 = p2.worldCell + p2.dir.ToGridOffset();
                return c2.sqrMagnitude.CompareTo(c1.sqrMagnitude);
            });

            foreach (var openPort in openPorts)
            {
                Vector2Int fromCell = openPort.worldCell;
                PortDirection exitDir = openPort.dir;
                Vector2Int nextEntryCell = fromCell + exitDir.ToGridOffset();

                if (grid.ContainsKey(nextEntryCell)) continue;
                if (!IsPositionAllowed(nextEntryCell)) continue;

                PortDirection requiredEntryDir = exitDir.GetOpposite();
                foreach (RoomTemplate candidate in endCandidates)
                {
                    List<int> validRotations = candidate.GetRotationsWithPortFacing(requiredEntryDir);
                    ShuffleList(validRotations);

                    foreach (int rot in validRotations)
                    {
                        if (!TryComputeAnchorForEntry(candidate, rot, nextEntryCell, requiredEntryDir, out Vector2Int anchorPos))
                            continue;

                        PlacedRoom tempEndRoom = new PlacedRoom(anchorPos, candidate, rot, anchorRoom.depthFromStart + 1, isCritical: true);
                        if (!TryFindClearZoneForEndRoom(tempEndRoom, exitDir, out PortDirection bestDoorDir, out List<Vector2Int> toReserve))
                            continue;

                        RegisterRoom(tempEndRoom);
                        anchorRoom.ConnectNeighborAtCells(fromCell, exitDir, tempEndRoom, nextEntryCell);
                        criticalPath.Add(tempEndRoom);
                        mazeEndRoomInstance = tempEndRoom;
                        mazeEndDoorWallDir = bestDoorDir;
                        for (int r = 0; r < toReserve.Count; r++)
                        {
                            reservedEndCells.Add(toReserve[r]);
                        }
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private bool TryFindClearZoneForEndRoom(PlacedRoom endRoom, PortDirection preferredForwardDir, out PortDirection chosenDoorDir, out List<Vector2Int> zoneCells)
    {
        zoneCells = new List<Vector2Int>();
        chosenDoorDir = preferredForwardDir;

        // Najpierw sprawdzamy kierunek na wprost od wejscia, potem pozostale sciany
        PortDirection[] allDirs = { PortDirection.North, PortDirection.East, PortDirection.South, PortDirection.West };
        List<PortDirection> orderedDirs = new List<PortDirection> { preferredForwardDir };
        for (int i = 0; i < allDirs.Length; i++)
        {
            if (allDirs[i] != preferredForwardDir) orderedDirs.Add(allDirs[i]);
        }

        foreach (PortDirection dir in orderedDirs)
        {
            // Sciana pod wielkie drzwi nie moze miec polaczenia ani portu wejsciowego
            if (endRoom.HasWorldPortInDirection(dir, requireMazeConnection: false))
                continue;

            Vector2Int forward = dir.ToGridOffset();
            Vector2Int side = new Vector2Int(-forward.y, forward.x);

            List<Vector2Int> cells = new List<Vector2Int>(9);
            bool clear = true;

            // Pas szerokosci 3 komorek na glebokosc 3 komorek za sciana drzwi
            for (int depth = 1; depth <= 3 && clear; depth++)
            {
                for (int s = -1; s <= 1; s++)
                {
                    Vector2Int checkPos = endRoom.gridPosition + forward * depth + side * s;
                    if (grid.ContainsKey(checkPos) || IsInExclusionZone(checkPos))
                    {
                        clear = false;
                        break;
                    }
                    cells.Add(checkPos);
                }
            }

            if (clear)
            {
                chosenDoorDir = dir;
                zoneCells = cells;
                return true;
            }
        }

        return false;
    }

    private bool IsInExclusionZone(Vector2Int pos)
    {
        if (exclusionZones.Count == 0) return false;
        float gridStep = config.GetGridStep();
        Vector3 worldCenter = new Vector3(pos.x * gridStep, 0f, pos.y * gridStep);
        for (int i = 0; i < exclusionZones.Count; i++)
        {
            if (exclusionZones[i] != null && exclusionZones[i].gameObject.activeInHierarchy)
            {
                if (exclusionZones[i].OverlapsRoom(worldCenter, config.cellSize))
                    return true;
            }
        }
        return false;
    }

    private bool TryBuildSafeRoomBypass(PlacedRoom roomBefore, PlacedRoom safeRoom, PlacedRoom roomAfter)
    {
        if (roomBefore == null || safeRoom == null || roomAfter == null) return false;
        if (roomBefore.IsBigRoom || roomAfter.IsBigRoom) return false;

        PortDirection forwardDir = PortDirection.North;
        bool foundDir = false;
        foreach (var kvp in roomBefore.connectedNeighbors)
        {
            if (kvp.Value == safeRoom)
            {
                forwardDir = kvp.Key;
                foundDir = true;
                break;
            }
        }
        if (!foundDir) return false;

        if (roomAfter.gridPosition != safeRoom.gridPosition + forwardDir.ToGridOffset())
            return false;

        List<PortDirection> sideDirs = new List<PortDirection>
        {
            forwardDir.Rotate(90),
            forwardDir.Rotate(270)
        };
        ShuffleList(sideDirs);

        foreach (PortDirection sideDir in sideDirs)
        {
            Vector2Int p1 = roomBefore.gridPosition + sideDir.ToGridOffset();
            Vector2Int p2 = safeRoom.gridPosition + sideDir.ToGridOffset();
            Vector2Int p3 = roomAfter.gridPosition + sideDir.ToGridOffset();

            if (grid.ContainsKey(p1) || grid.ContainsKey(p2) || grid.ContainsKey(p3)) continue;
            if (!IsPositionAllowed(p1) || !IsPositionAllowed(p2) || !IsPositionAllowed(p3)) continue;

            if (!EnsureRoomHasPort(roomBefore, sideDir)) continue;
            if (!EnsureRoomHasPort(roomAfter, sideDir)) continue;

            PortDirection backToSide = sideDir.GetOpposite();
            PortDirection backDir = forwardDir.GetOpposite();

            if (!TryFindTemplateForPorts(new[] { backToSide, forwardDir }, out RoomTemplate t1, out int r1)) continue;
            if (!TryFindTemplateForPorts(new[] { backDir, forwardDir }, out RoomTemplate t2, out int r2)) continue;
            if (!TryFindTemplateForPorts(new[] { backDir, backToSide }, out RoomTemplate t3, out int r3)) continue;

            PlacedRoom b1 = new PlacedRoom(p1, t1, r1, roomBefore.depthFromStart + 1, isCritical: false, branch: 999);
            PlacedRoom b2 = new PlacedRoom(p2, t2, r2, roomBefore.depthFromStart + 2, isCritical: false, branch: 999);
            PlacedRoom b3 = new PlacedRoom(p3, t3, r3, roomBefore.depthFromStart + 3, isCritical: false, branch: 999);

            RegisterRoom(b1);
            RegisterRoom(b2);
            RegisterRoom(b3);

            roomBefore.ConnectNeighborAtCells(roomBefore.gridPosition, sideDir, b1, p1);
            b1.ConnectNeighborAtCells(p1, forwardDir, b2, p2);
            b2.ConnectNeighborAtCells(p2, forwardDir, b3, p3);
            b3.ConnectNeighborAtCells(p3, backToSide, roomAfter, roomAfter.gridPosition);

            return true;
        }

        return false;
    }

    private bool EnsureRoomHasPort(PlacedRoom room, PortDirection requiredNewDir)
    {
        if (room.HasWorldPortInDirection(requiredNewDir, requireMazeConnection: true))
            return true;

        List<PortDirection> requiredDirs = new List<PortDirection>(room.connectedNeighbors.Keys);
        if (!requiredDirs.Contains(requiredNewDir))
            requiredDirs.Add(requiredNewDir);

        if (room.template != null && room.template.tag != RoomTag.Normal)
            return false;

        if (TryFindTemplateForPorts(requiredDirs.ToArray(), out RoomTemplate newTemplate, out int newRot))
        {
            room.template = newTemplate;
            room.rotationAngle = newRot;
            room.worldPorts = newTemplate.GetPortsForRotation(newRot);
            return true;
        }

        return false;
    }

    private bool TryFindTemplateForPorts(PortDirection[] requiredDirs, out RoomTemplate chosenTemplate, out int chosenRotation)
    {
        chosenTemplate = null;
        chosenRotation = 0;

        List<RoomTemplate> normals = config.GetTemplatesByTag(RoomTag.Normal);
        ShuffleList(normals);

        foreach (RoomTemplate candidate in normals)
        {
            // Bypass uzywa wylacznie pokoi 1x1
            if (candidate.gridSize.x > 1 || candidate.gridSize.y > 1) continue;
            if (candidate.allowedRotations == null) continue;

            List<int> rots = new List<int>(candidate.allowedRotations);
            ShuffleList(rots);

            foreach (int rot in rots)
            {
                bool allPresent = true;
                for (int i = 0; i < requiredDirs.Length; i++)
                {
                    if (!candidate.HasPortInDirection(requiredDirs[i], rot))
                    {
                        allPresent = false;
                        break;
                    }
                }

                if (allPresent)
                {
                    chosenTemplate = candidate;
                    chosenRotation = rot;
                    return true;
                }
            }
        }
        return false;
    }

    // =========================================================================
    // FAZA 2: ROZGALEZIENIA (BFS z limitem glebokosci, maxTotalRooms i 2x2)
    // =========================================================================
    private struct BranchFrontier
    {
        public PlacedRoom parentRoom;
        public Vector2Int fromCell;
        public PortDirection exitDir;
        public int currentDepth;
        public int branchIndex;

        public BranchFrontier(PlacedRoom parent, Vector2Int cell, PortDirection dir, int depth, int branch)
        {
            parentRoom = parent;
            fromCell = cell;
            exitDir = dir;
            currentDepth = depth;
            branchIndex = branch;
        }
    }

    private void GenerateBranches(bool relaxConstraints)
    {
        Queue<BranchFrontier> frontier = new Queue<BranchFrontier>();
        int branchCounter = 0;

        for (int i = 0; i < criticalPath.Count; i++)
        {
            PlacedRoom critRoom = criticalPath[i];
            var openPorts = critRoom.GetOpenPorts();
            ShuffleList(openPorts);
            for (int d = 0; d < openPorts.Count; d++)
            {
                if (rng.NextDouble() <= config.branchSpawnProbability)
                {
                    frontier.Enqueue(new BranchFrontier(critRoom, openPorts[d].worldCell, openPorts[d].dir, 1, branchCounter++));
                }
            }
        }

        while (frontier.Count > 0)
        {
            if (config.maxTotalRooms > 0 && uniqueRooms.Count >= config.maxTotalRooms)
            {
                break;
            }

            BranchFrontier current = frontier.Dequeue();
            Vector2Int nextEntryCell = current.fromCell + current.exitDir.ToGridOffset();

            if (grid.TryGetValue(nextEntryCell, out PlacedRoom existingNeighbor))
            {
                PortDirection entryDir = current.exitDir.GetOpposite();
                if (existingNeighbor.HasWorldPortAtCell(nextEntryCell, entryDir, requireMazeConnection: true) &&
                    !existingNeighbor.cellConnections.ContainsKey((nextEntryCell, entryDir)))
                {
                    current.parentRoom.ConnectNeighborAtCells(current.fromCell, current.exitDir, existingNeighbor, nextEntryCell);
                }
                continue;
            }

            if (!IsPositionAllowed(nextEntryCell)) continue;

            bool reachedMaxDepth = current.currentDepth >= config.maxBranchDepth;
            bool nearRoomCap = config.maxTotalRooms > 0 && uniqueRooms.Count >= config.maxTotalRooms - 1;
            bool mustBeDeadEnd = reachedMaxDepth || nearRoomCap;

            RoomTag chosenTag = RoomTag.Normal;

            if (mustBeDeadEnd)
            {
                chosenTag = RoomTag.DeadEnd;
            }
            else
            {
                if (safeRooms.Count < config.maxTotalSafeRooms && CanPlaceSafeRoomAt(nextEntryCell, current.parentRoom, relaxConstraints))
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

            // Dla slepego zaulka dajemy szanse na duzy pokoj BigRoom_1Door
            if (chosenTag == RoomTag.DeadEnd && config.bigRoomDeadEndTemplate != null && bigRoomsGenerated < config.maxBigRooms)
            {
                if (rng.NextDouble() < 0.35)
                {
                    candidates.Insert(0, config.bigRoomDeadEndTemplate);
                }
                else
                {
                    candidates.Add(config.bigRoomDeadEndTemplate);
                }
            }

            if (candidates.Count == 0) candidates = config.GetTemplatesByTag(RoomTag.Normal);
            ShuffleList(candidates);

            bool placed = false;
            foreach (RoomTemplate candidate in candidates)
            {
                List<int> validRotations = candidate.GetRotationsWithPortFacing(requiredEntry);
                ShuffleList(validRotations);

                foreach (int rot in validRotations)
                {
                    if (!TryComputeAnchorForEntry(candidate, rot, nextEntryCell, requiredEntry, out Vector2Int anchorPos))
                        continue;

                    if (!mustBeDeadEnd && current.currentDepth < config.minDeadEndBranchLength && candidates.Count > 1)
                    {
                        List<RoomPort> ports = candidate.GetPortsForRotation(rot);
                        int extraExits = 0;
                        foreach (var p in ports)
                        {
                            Vector2Int pCell = anchorPos + p.cellOffset;
                            if (p.allowMazeConnection && !(pCell == nextEntryCell && p.direction == requiredEntry))
                                extraExits++;
                        }
                        if (extraExits == 0 && rng.NextDouble() < 0.85)
                            continue;
                    }

                    PlacedRoom newRoom = new PlacedRoom(anchorPos, candidate, rot,
                        depth: current.parentRoom.depthFromStart + 1,
                        isCritical: false,
                        branch: current.branchIndex);

                    RegisterRoom(newRoom);
                    current.parentRoom.ConnectNeighborAtCells(current.fromCell, current.exitDir, newRoom, nextEntryCell);
                    if (chosenTag == RoomTag.SafeRoom) safeRooms.Add(newRoom);

                    placed = true;

                    if (!mustBeDeadEnd && chosenTag != RoomTag.DeadEnd && chosenTag != RoomTag.SafeRoom)
                    {
                        var newOpenPorts = newRoom.GetOpenPorts();
                        ShuffleList(newOpenPorts);
                        for (int od = 0; od < newOpenPorts.Count; od++)
                        {
                            bool forceContinue = (current.currentDepth < config.minDeadEndBranchLength && od == 0);
                            if (forceContinue || rng.NextDouble() <= config.branchSpawnProbability)
                            {
                                frontier.Enqueue(new BranchFrontier(newRoom, newOpenPorts[od].worldCell, newOpenPorts[od].dir, current.currentDepth + 1, current.branchIndex));
                            }
                        }
                    }
                    break;
                }
                if (placed) break;
            }
        }
    }

    private bool CanPlaceSafeRoomAt(Vector2Int pos, PlacedRoom parentRoom, bool relaxConstraints)
    {
        int minGridDist = relaxConstraints ? 1 : config.minDistanceBetweenSafeRooms;
        int minRoomStepsSafe = relaxConstraints ? 1 : config.minRoomsBetweenSafeRooms;
        int minRoomStepsKey = relaxConstraints ? 1 : config.minRoomsBetweenKeyAndSafe;

        for (int i = 0; i < safeRooms.Count; i++)
        {
            int gridDist = Mathf.Abs(pos.x - safeRooms[i].gridPosition.x) + Mathf.Abs(pos.y - safeRooms[i].gridPosition.y);
            if (gridDist < minGridDist) return false;

            int roomSteps = GetRoomStepsBetween(parentRoom, safeRooms[i]) + 1;
            if (roomSteps < minRoomStepsSafe) return false;
        }

        if (keyRoom1Instance != null)
        {
            int stepsToK1 = GetRoomStepsBetween(parentRoom, keyRoom1Instance) + 1;
            if (stepsToK1 < minRoomStepsKey) return false;
        }
        if (keyRoom2Instance != null)
        {
            int stepsToK2 = GetRoomStepsBetween(parentRoom, keyRoom2Instance) + 1;
            if (stepsToK2 < minRoomStepsKey) return false;
        }

        return true;
    }

    private int GetRoomStepsBetween(PlacedRoom fromRoom, PlacedRoom targetRoom)
    {
        if (fromRoom == null || targetRoom == null) return 999;
        if (fromRoom == targetRoom) return 0;

        Queue<(PlacedRoom room, int dist)> q = new Queue<(PlacedRoom, int)>();
        HashSet<PlacedRoom> visited = new HashSet<PlacedRoom>();

        q.Enqueue((fromRoom, 0));
        visited.Add(fromRoom);

        while (q.Count > 0)
        {
            var (curr, d) = q.Dequeue();
            foreach (PlacedRoom neighbor in curr.GetAllConnectedNeighbors())
            {
                if (neighbor == targetRoom) return d + 1;
                if (!visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    q.Enqueue((neighbor, d + 1));
                }
            }
        }
        return 999;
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

            foreach (PlacedRoom neighbor in current.GetAllConnectedNeighbors())
            {
                if (!visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }
        }

        if (!visited.Contains(keyRoom2Instance)) return false;

        for (int i = 0; i < safeRooms.Count; i++)
        {
            if (!visited.Contains(safeRooms[i])) return false;
        }

        // Walidacja sciezki DLA KOTA (z pominieciem SafeRoomow)
        HashSet<PlacedRoom> catVisited = new HashSet<PlacedRoom>();
        Queue<PlacedRoom> catQueue = new Queue<PlacedRoom>();
        catQueue.Enqueue(keyRoom1Instance);
        catVisited.Add(keyRoom1Instance);

        while (catQueue.Count > 0)
        {
            PlacedRoom current = catQueue.Dequeue();
            foreach (PlacedRoom neighbor in current.GetAllConnectedNeighbors())
            {
                if (catVisited.Contains(neighbor)) continue;
                if (neighbor.template != null && neighbor.template.tag == RoomTag.SafeRoom) continue;

                catVisited.Add(neighbor);
                catQueue.Enqueue(neighbor);
            }
        }

        if (!catVisited.Contains(keyRoom2Instance)) return false;

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom r = uniqueRooms[i];
            if (r.template != null && r.template.tag == RoomTag.SafeRoom) continue;
            if (!catVisited.Contains(r)) return false;
        }

        return true;
    }

    // =========================================================================
    // WIZUALIZACJA, KORYTARZE I ZAMYKANIE PORTOW
    // =========================================================================
    private void InstantiateRoomsVisuals()
    {
        generatedRoot = new GameObject("GeneratedMaze");
        generatedRoot.transform.SetParent(this.transform, false);

        float gridStep = config.GetGridStep();

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];
            if (room.template != null && room.template.prefab != null)
            {
                Vector3 worldPos = room.GetWorldPosition(gridStep);
                Quaternion worldRot = room.GetWorldRotation();

                GameObject obj = Instantiate(room.template.prefab, worldPos, worldRot, generatedRoot.transform);
                obj.name = $"{room.template.roomName}_({room.gridPosition.x},{room.gridPosition.y})";
                room.instance = obj;

                if (room.template.tag == RoomTag.KeyRoom1 || room.template.tag == RoomTag.KeyRoom2)
                {
                    SpawnCheeseInKeyRoom(obj, room.template.tag);
                }
                else if (room.template.tag == RoomTag.SafeRoom)
                {
                    SafeRoomDecorator.DecorateSafeRoom(obj, config.cellSize, 0.4f, 1.5f);
                }
                else if (room.template.tag == RoomTag.MazeEndRoom)
                {
                    SetupMazeEndRoom(obj, room);
                }
            }
        }
    }

    private void SetupMazeEndRoom(GameObject roomObj, PlacedRoom room)
    {
        float gridStep = config.GetGridStep();
        float halfRoomSize = config.cellSize * 0.5f;

        // 1. Strefa bezpieczna dla MazeEndRoom (kot nie wchodzi do srodka)
        if (roomObj.GetComponentInChildren<ForbiddenZone>() == null)
        {
            GameObject fzObj = new GameObject("MazeEnd_ForbiddenZone");
            fzObj.transform.SetParent(roomObj.transform, false);
            BoxCollider fzCol = fzObj.AddComponent<BoxCollider>();
            fzCol.isTrigger = true;
            fzCol.center = new Vector3(0f, 1.5f, 0f);
            fzCol.size = new Vector3(config.cellSize * 0.9f, 3.2f, config.cellSize * 0.9f);
            fzObj.AddComponent<ForbiddenZone>();
        }

        // 2. Pomaranczowy akcent podlogi (jesli korzysta z domyslnego prefaba 1Door)
        if (config.mazeEndRoomTemplate == null || config.mazeEndRoomTemplate.prefab == null)
        {
            Material orangeMat = CreateUrpCompatibleMaterial(new Color(0.95f, 0.52f, 0.14f, 1f));
            Transform floor = roomObj.transform.Find("Floor");
            if (floor != null)
            {
                MeshRenderer fmr = floor.GetComponent<MeshRenderer>();
                if (fmr != null)
                {
                    fmr.sharedMaterial = orangeMat;
                }
            }
        }

        // 3. Wielkie drzwi wyjsciowe na pelnej scianie z gwarantowanym wolnym pasem 3x3 za nimi
        PortDirection[] allDirs = new PortDirection[] { PortDirection.North, PortDirection.East, PortDirection.South, PortDirection.West };
        PortDirection chosenWall = mazeEndDoorWallDir;
        bool foundWall = !room.HasWorldPortInDirection(mazeEndDoorWallDir, requireMazeConnection: false);

        if (!foundWall)
        {
            for (int d = 0; d < allDirs.Length; d++)
            {
                if (!room.HasWorldPortInDirection(allDirs[d], requireMazeConnection: false))
                {
                    chosenWall = allDirs[d];
                    foundWall = true;
                    break;
                }
            }
        }

        if (!foundWall) return;

        Vector3 roomCenter = room.GetWorldPosition(gridStep);
        Vector3 inwardDir = -chosenWall.ToWorldVector();
        Vector3 doorPos = roomCenter + chosenWall.ToWorldVector() * (halfRoomSize - 0.15f);
        Quaternion doorRot = Quaternion.LookRotation(inwardDir);

        GameObject doorObj = new GameObject("MazeEndDoor");
        doorObj.transform.SetParent(roomObj.transform, false);
        doorObj.transform.position = doorPos;
        doorObj.transform.rotation = doorRot;
        doorObj.AddComponent<MazeEndDoor>();
    }

    private Material CreateUrpCompatibleMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        return mat;
    }

    private void SpawnCheeseInKeyRoom(GameObject roomObj, RoomTag tag)
    {
        Transform customPoint = roomObj.transform.Find("CheeseSpawnPoint");
        Vector3 basePos = customPoint != null
            ? customPoint.position
            : roomObj.transform.position;

        // 1. Piedestal pod serkiem (zostaje w pokoju po podniesieniu serka)
        GameObject pedestal = new GameObject($"CheesePedestal_{tag}");
        pedestal.transform.SetParent(roomObj.transform, false);
        pedestal.transform.position = basePos;

        GameObject pedColumn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pedColumn.name = "Column";
        pedColumn.transform.SetParent(pedestal.transform, false);
        pedColumn.transform.localPosition = new Vector3(0f, 0.40f, 0f);
        pedColumn.transform.localScale = new Vector3(0.9f, 0.40f, 0.9f); // 0.80m wysokosci
        MeshRenderer colMr = pedColumn.GetComponent<MeshRenderer>();
        if (colMr != null) colMr.sharedMaterial = CreateUrpCompatibleMaterial(new Color(0.25f, 0.25f, 0.28f));

        GameObject pedTop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pedTop.name = "TopRim";
        pedTop.transform.SetParent(pedestal.transform, false);
        pedTop.transform.localPosition = new Vector3(0f, 0.825f, 0f);
        pedTop.transform.localScale = new Vector3(1.15f, 0.05f, 1.15f); // 0.10m plyta na gorze -> lacznie ~0.88m
        MeshRenderer topMr = pedTop.GetComponent<MeshRenderer>();
        if (topMr != null) topMr.sharedMaterial = CreateUrpCompatibleMaterial(new Color(0.45f, 0.45f, 0.50f));

        // 2. Serek lewitujacy nad piedestalem
        Vector3 cheeseSpawnPos = basePos + Vector3.up * 1.35f;

        GameObject cheeseObj;
        if (config.cheeseKeyPrefab != null)
        {
            cheeseObj = Instantiate(config.cheeseKeyPrefab, cheeseSpawnPos, Quaternion.identity, roomObj.transform);
        }
        else
        {
            cheeseObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cheeseObj.transform.SetParent(roomObj.transform, false);
            cheeseObj.transform.position = cheeseSpawnPos;
            cheeseObj.transform.localScale = new Vector3(0.65f, 0.22f, 0.65f);

            MeshRenderer mr = cheeseObj.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = CreateUrpCompatibleMaterial(new Color(1.0f, 0.85f, 0.15f));
            }

            Collider col = cheeseObj.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);

            SphereCollider sc = cheeseObj.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 1.2f;

            cheeseObj.AddComponent<CheeseKey>();
        }

        CheeseKey ck = cheeseObj.GetComponent<CheeseKey>();
        if (ck != null)
        {
            ck.sourceRoomTag = tag;
            ck.displayName = tag == RoomTag.KeyRoom1 ? "Serek (Key Room 1)" : "Serek (Key Room 2)";
        }

        cheeseObj.name = $"CheeseKey_{tag}";
    }

    private void InstantiateCorridors()
    {
        if (generatedRoot == null || config.corridorPrefabs == null || config.corridorPrefabs.Count == 0)
            return;

        if (config.corridorLength <= 0.01f) return;

        float gridStep = config.GetGridStep();

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];

            foreach (var conn in room.cellConnections)
            {
                Vector2Int fromCell = conn.Key.cell;
                PortDirection dir = conn.Key.dir;
                PlacedRoom neighbor = conn.Value;
                if (neighbor == null) continue;

                // Tworzymy korytarz tylko raz dla kazdej pary (kierunek North lub East)
                if (dir != PortDirection.North && dir != PortDirection.East) continue;

                Vector2Int toCell = fromCell + dir.ToGridOffset();
                Vector3 fromPos = new Vector3(fromCell.x * gridStep, 0f, fromCell.y * gridStep);
                Vector3 toPos = new Vector3(toCell.x * gridStep, 0f, toCell.y * gridStep);
                Vector3 midPoint = (fromPos + toPos) * 0.5f;
                Quaternion corridorRot = Quaternion.Euler(0f, dir.ToAngle(), 0f);

                GameObject chosenPrefab = config.corridorPrefabs[rng.Next(config.corridorPrefabs.Count)];
                if (chosenPrefab != null)
                {
                    GameObject corridorObj = Instantiate(chosenPrefab, midPoint, corridorRot, generatedRoot.transform);
                    corridorObj.name = $"Corridor_({fromCell.x},{fromCell.y})_to_({toCell.x},{toCell.y})";
                    SpawnRandomCorridorArches(corridorObj, chosenPrefab.name);
                }
            }
        }
    }

    private void SpawnRandomCorridorArches(GameObject corridorObj, string prefabName)
    {
        if (corridorObj == null) return;

        // Dopasuj szerokosc luku do konkretnego typu korytarza
        float width = 3.5f;
        if (!string.IsNullOrEmpty(prefabName))
        {
            if (prefabName.Contains("Narrow")) width = 3.0f;
            else if (prefabName.Contains("Pillars")) width = 4.0f;
        }

        // Losowo 0 (~25%), 1 (~45%) lub 2 (~30%) luki na korytarz
        double roll = rng.NextDouble();
        float[] zPositions;
        if (roll < 0.25) return;
        else if (roll < 0.70) zPositions = new float[] { 0f };
        else zPositions = new float[] { -2.2f, 2.2f };

        Material stoneMat = CreateUrpCompatibleMaterial(new Color(0.27f, 0.27f, 0.30f));
        Material woodMat = CreateUrpCompatibleMaterial(new Color(0.25f, 0.15f, 0.09f));

        for (int i = 0; i < zPositions.Length; i++)
        {
            bool useStoneArch = rng.NextDouble() < 0.55;
            if (useStoneArch)
                BuildStoneArch(corridorObj.transform, zPositions[i], width, stoneMat, i);
            else
                BuildTimberFrameArch(corridorObj.transform, zPositions[i], width, woodMat, i);
        }
    }

    private void BuildStoneArch(Transform parent, float localZ, float corridorWidth, Material stoneMat, int index)
    {
        GameObject arch = new GameObject($"StoneArch_{index}");
        arch.transform.SetParent(parent, false);
        arch.transform.localPosition = new Vector3(0f, 0f, localZ);

        float wallTopY = 7.0f;
        float halfW = corridorWidth * 0.5f;
        float pilasterX = halfW - 0.11f;

        // Pelnowymiarowe pilastry boczne az do gornej krawedzi sciany (7m) - bez colliderow
        CreateArchPart(arch.transform, "Pilaster_L", new Vector3(-pilasterX, wallTopY * 0.5f, 0f), new Vector3(0.22f, wallTopY, 0.64f), Quaternion.identity, stoneMat);
        CreateArchPart(arch.transform, "Pilaster_R", new Vector3(pilasterX, wallTopY * 0.5f, 0f), new Vector3(0.22f, wallTopY, 0.64f), Quaternion.identity, stoneMat);

        // Zaokraglony luk z segmentow + kamienne wypelnienie (spandrel) nad lukiem do 7m
        float springY = 4.05f;
        float archRadiusX = halfW - 0.08f;
        float archRadiusY = 1.55f;
        int segments = 9;
        for (int s = 0; s < segments; s++)
        {
            float t = (s + 0.5f) / segments;
            float angle = Mathf.Lerp(Mathf.PI, 0f, t);
            float x = Mathf.Cos(angle) * archRadiusX;
            float y = springY + Mathf.Sin(angle) * archRadiusY;
            float tiltZ = (angle - Mathf.PI * 0.5f) * Mathf.Rad2Deg;

            bool isKeystone = (s == segments / 2);
            Vector3 segScale = isKeystone
                ? new Vector3(0.66f, 0.58f, 0.72f)
                : new Vector3(0.72f, 0.38f, 0.64f);

            CreateArchPart(arch.transform, isKeystone ? "Keystone" : $"ArchSeg_{s}",
                new Vector3(x, y, 0f), segScale, Quaternion.Euler(0f, 0f, tiltZ), stoneMat);

            // Kamienny "filling" nad kazdym segmentem luku az do gornej krawedzi scian (7m)
            float fillBottomY = y + 0.05f;
            float fillHeight = Mathf.Max(0.25f, wallTopY - fillBottomY);
            CreateArchPart(arch.transform, $"ArchSpandrel_{s}",
                new Vector3(x, fillBottomY + fillHeight * 0.5f, 0f),
                new Vector3(corridorWidth / segments + 0.16f, fillHeight, 0.44f),
                Quaternion.identity, stoneMat);
        }

        // Gorna belka wienczaca luk na 7m
        CreateArchPart(arch.transform, "ArchCrownHeader",
            new Vector3(0f, wallTopY - 0.16f, 0f),
            new Vector3(corridorWidth + 0.1f, 0.34f, 0.68f),
            Quaternion.identity, stoneMat);
    }

    private void BuildTimberFrameArch(Transform parent, float localZ, float corridorWidth, Material woodMat, int index)
    {
        GameObject frame = new GameObject($"TimberArch_{index}");
        frame.transform.SetParent(parent, false);
        frame.transform.localPosition = new Vector3(0f, 0f, localZ);

        float wallTopY = 7.0f;
        float halfW = corridorWidth * 0.5f;
        float beamY = 5.15f;
        float postX = halfW - 0.11f;

        // Pelne pionowe slupy do 7m + glowna belka poprzeczna + gorna belka
        CreateArchPart(frame.transform, "Post_L", new Vector3(-postX, wallTopY * 0.5f, 0f), new Vector3(0.22f, wallTopY, 0.46f), Quaternion.identity, woodMat);
        CreateArchPart(frame.transform, "Post_R", new Vector3(postX, wallTopY * 0.5f, 0f), new Vector3(0.22f, wallTopY, 0.46f), Quaternion.identity, woodMat);
        CreateArchPart(frame.transform, "MainBeam", new Vector3(0f, beamY, 0f), new Vector3(corridorWidth + 0.1f, 0.38f, 0.52f), Quaternion.identity, woodMat);
        CreateArchPart(frame.transform, "TopHeaderBeam", new Vector3(0f, wallTopY - 0.16f, 0f), new Vector3(corridorWidth + 0.1f, 0.34f, 0.50f), Quaternion.identity, woodMat);

        // Wypelnienie (kratownica + belka srodkowa) miedzy glowna belka a gora sciany (5.15m -> 7.0m)
        float upperHeight = wallTopY - beamY;
        CreateArchPart(frame.transform, "UpperInfillPanel",
            new Vector3(0f, beamY + upperHeight * 0.5f, 0f),
            new Vector3(corridorWidth - 0.16f, upperHeight - 0.1f, 0.26f),
            Quaternion.identity, woodMat);

        float[] strutXs = { -halfW * 0.45f, 0f, halfW * 0.45f };
        for (int i = 0; i < strutXs.Length; i++)
        {
            CreateArchPart(frame.transform, $"UpperStrut_{i}",
                new Vector3(strutXs[i], beamY + upperHeight * 0.5f, 0f),
                new Vector3(0.20f, upperHeight, 0.42f),
                Quaternion.identity, woodMat);
        }

        // Skosne zastrzaly w naroznikach pod belka
        CreateArchPart(frame.transform, "Brace_L", new Vector3(-postX + 0.46f, beamY - 0.48f, 0f), new Vector3(0.20f, 1.35f, 0.34f), Quaternion.Euler(0f, 0f, -45f), woodMat);
        CreateArchPart(frame.transform, "Brace_R", new Vector3(postX - 0.46f, beamY - 0.48f, 0f), new Vector3(0.20f, 1.35f, 0.34f), Quaternion.Euler(0f, 0f, 45f), woodMat);
    }

    private static void CreateArchPart(Transform parent, string partName, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = partName;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = localRot;
        obj.transform.localScale = localScale;

        Collider col = obj.GetComponent<Collider>();
        if (col != null) DestroyImmediate(col);

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
            mr.sharedMaterial = mat;
    }

    private void SealUnconnectedPorts()
    {
        if (config.wallClosurePrefab == null || generatedRoot == null) return;

        float gridStep = config.GetGridStep();
        float halfRoomSize = config.cellSize * 0.5f;

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];
            var openPorts = room.GetOpenPorts();

            for (int p = 0; p < openPorts.Count; p++)
            {
                Vector2Int cell = openPorts[p].worldCell;
                PortDirection dir = openPorts[p].dir;

                Vector3 cellWorldPos = new Vector3(cell.x * gridStep, 0f, cell.y * gridStep);
                Vector3 wallOffset = dir.ToWorldVector() * halfRoomSize;
                Vector3 wallPos = cellWorldPos + wallOffset;
                Quaternion wallRot = Quaternion.Euler(0, dir.ToAngle(), 0);

                GameObject closure = Instantiate(config.wallClosurePrefab, wallPos, wallRot, generatedRoot.transform);
                closure.name = $"Closure_{dir}_({cell.x},{cell.y})";
            }
        }

        // Wielkie podwojne wrota w wejsciu ze strefy tutoriala do KeyRoom1 (port z allowMazeConnection == false)
        if (keyRoom1Instance != null && keyRoom1Instance.worldPorts != null)
        {
            for (int p = 0; p < keyRoom1Instance.worldPorts.Count; p++)
            {
                RoomPort wp = keyRoom1Instance.worldPorts[p];
                if (wp == null || wp.allowMazeConnection) continue;

                Vector2Int cell = keyRoom1Instance.gridPosition + wp.cellOffset;
                Vector3 cellWorldPos = new Vector3(cell.x * gridStep, 0f, cell.y * gridStep);
                Vector3 wallPos = cellWorldPos + wp.direction.ToWorldVector() * halfRoomSize;
                Quaternion wallRot = Quaternion.Euler(0, wp.direction.ToAngle(), 0);

                SpawnTutorialDoubleGate(wallPos, wallRot);
            }
        }
    }

    private void SpawnTutorialDoubleGate(Vector3 wallPos, Quaternion wallRot)
    {
        GameObject gateRoot = new GameObject("TutorialEntrance_DoubleGate");
        gateRoot.transform.SetParent(generatedRoot.transform, false);
        gateRoot.transform.position = wallPos;
        gateRoot.transform.rotation = wallRot;

        Material woodMat = CreateUrpCompatibleMaterial(new Color(0.20f, 0.12f, 0.07f));
        Material ironMat = CreateUrpCompatibleMaterial(new Color(0.11f, 0.11f, 0.13f));

        // Dwa potezne skrzydla wrot (4.0m x 6.0m)
        float[] sideX = { -1.01f, 1.01f };
        for (int s = 0; s < 2; s++)
        {
            GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = s == 0 ? "GateLeaf_Left" : "GateLeaf_Right";
            leaf.transform.SetParent(gateRoot.transform, false);
            leaf.transform.localPosition = new Vector3(sideX[s], 2.98f, 0f);
            leaf.transform.localScale = new Vector3(1.94f, 5.96f, 0.34f);
            leaf.GetComponent<MeshRenderer>().sharedMaterial = woodMat;

            // Okucia poziome na kazdym skrzydle
            float[] bandY = { 1.15f, 3.0f, 4.85f };
            for (int b = 0; b < bandY.Length; b++)
            {
                GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                band.name = $"IronBand_{s}_{b}";
                band.transform.SetParent(gateRoot.transform, false);
                band.transform.localPosition = new Vector3(sideX[s], bandY[b], 0f);
                band.transform.localScale = new Vector3(1.96f, 0.22f, 0.40f);
                band.GetComponent<MeshRenderer>().sharedMaterial = ironMat;
                Collider bc = band.GetComponent<Collider>();
                if (bc != null) DestroyImmediate(bc);
            }

            // Kladki / uchwyty
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = $"GateHandle_{s}";
            handle.transform.SetParent(gateRoot.transform, false);
            handle.transform.localPosition = new Vector3(s == 0 ? -0.26f : 0.26f, 2.0f, 0f);
            handle.transform.localScale = new Vector3(0.14f, 0.42f, 0.48f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = ironMat;
            Collider hc = handle.GetComponent<Collider>();
            if (hc != null) DestroyImmediate(hc);
        }

        // Srodkowa listwa laczaca i rama gorna
        GameObject seam = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seam.name = "GateCenterSeam";
        seam.transform.SetParent(gateRoot.transform, false);
        seam.transform.localPosition = new Vector3(0f, 2.98f, 0f);
        seam.transform.localScale = new Vector3(0.12f, 5.96f, 0.38f);
        seam.GetComponent<MeshRenderer>().sharedMaterial = ironMat;

        GameObject frameTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frameTop.name = "GateTopBeam";
        frameTop.transform.SetParent(gateRoot.transform, false);
        frameTop.transform.localPosition = new Vector3(0f, 6.02f, 0f);
        frameTop.transform.localScale = new Vector3(4.25f, 0.28f, 0.48f);
        frameTop.GetComponent<MeshRenderer>().sharedMaterial = ironMat;
        Collider fc = frameTop.GetComponent<Collider>();
        if (fc != null) DestroyImmediate(fc);
    }

    private void InstantiateWallNotes()
    {
        if (generatedRoot == null) return;

        float gridStep = config.GetGridStep();
        float halfRoomSize = config.cellSize * 0.5f;
        PortDirection[] allDirs = new PortDirection[] { PortDirection.North, PortDirection.East, PortDirection.South, PortDirection.West };
        int safeNoteCounter = 0;

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];
            if (room.instance == null || room.template == null) continue;

            RoomTag tag = room.template.tag;
            if (tag != RoomTag.KeyRoom1 && tag != RoomTag.KeyRoom2 && tag != RoomTag.SafeRoom)
                continue;

            List<PortDirection> solidWalls = new List<PortDirection>();
            for (int d = 0; d < allDirs.Length; d++)
            {
                if (!room.HasWorldPortInDirection(allDirs[d], requireMazeConnection: false))
                {
                    solidWalls.Add(allDirs[d]);
                }
            }

            if (solidWalls.Count == 0) continue;

            PortDirection chosenWall = solidWalls[0];
            Vector3 roomCenter = room.GetWorldPosition(gridStep);
            Vector3 inwardDir = -chosenWall.ToWorldVector();
            Vector3 lateralOffset = Vector3.Cross(Vector3.up, inwardDir).normalized * 1.4f;
            // Sciany maja grubosc 0.4m (wewnetrzna powierzchnia na halfRoomSize - 0.20m), wiec stawiamy notatke na -0.26m
            Vector3 notePos = roomCenter + chosenWall.ToWorldVector() * (halfRoomSize - 0.26f) + lateralOffset + Vector3.up * 1.45f;
            Quaternion noteRot = Quaternion.LookRotation(inwardDir);

            GameObject noteObj;
            if (config.wallNotePrefab != null)
            {
                noteObj = Instantiate(config.wallNotePrefab, notePos, noteRot, room.instance.transform);
            }
            else
            {
                noteObj = new GameObject($"WallNote_{tag}");
                noteObj.transform.SetParent(room.instance.transform, false);
                noteObj.transform.position = notePos;
                noteObj.transform.rotation = noteRot;
            }

            WallNote note = noteObj.GetComponent<WallNote>();
            if (note == null) note = noteObj.AddComponent<WallNote>();

            note.sourceRoomTag = tag;
            note.interactPrompt = "Press E to take note";

            if (tag == RoomTag.KeyRoom1)
            {
                note.noteId = "note_keyroom1";
                note.noteTitle = "Explorer's Warning";
                note.noteContent = "The blind beast hunts by sound and scent. Keep your head down, sniff for cheese with [X], and tear every note off the walls to learn more.";
            }
            else if (tag == RoomTag.KeyRoom2)
            {
                note.noteId = "note_keyroom2";
                note.noteTitle = "Yellow Vault Note";
                note.noteContent = "You made it deep into the maze. The exit won't unlock until you gather the cheese keys from both key rooms.";
            }
            else
            {
                safeNoteCounter++;
                note.noteId = $"note_saferoom_{safeNoteCounter}";
                if (safeNoteCounter == 1)
                {
                    note.noteTitle = "Safe Room Refuge";
                    note.noteContent = "The low doorway keeps the cat outside. Catch your breath by the campfire before heading back into the dark.";
                }
                else if (safeNoteCounter == 2)
                {
                    note.noteTitle = "Scratch Marks";
                    note.noteContent = "Someone stayed here before you. Remember: running draws attention, while crouching keeps you quiet.";
                }
                else
                {
                    note.noteTitle = "Survivor's Scrap";
                    note.noteContent = "If you hear heavy footsteps nearby, stop moving and wait by the hearth until the beast wanders off.";
                }
            }

            note.EnsureColliderAndVisual();
            noteObj.name = $"WallNote_{tag}_{i}";
        }
    }

    private void InstantiateTorches()
    {
        if (generatedRoot == null) return;

        float gridStep = config.GetGridStep();
        float halfRoomSize = config.cellSize * 0.5f;
        PortDirection[] allDirs = new PortDirection[] { PortDirection.North, PortDirection.East, PortDirection.South, PortDirection.West };

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];
            if (room.instance == null) continue;

            bool isSafe = room.template != null && room.template.tag == RoomTag.SafeRoom;

            // W SafeRoomie zamiast pochodni na scianach stawiamy ognisko na srodku pokoju
            if (isSafe)
            {
                Vector3 safeCenter = room.GetWorldPosition(gridStep);
                SpawnCampfireObject(safeCenter, room.instance.transform, $"Campfire_{room.gridPosition.x}_{room.gridPosition.y}");
                continue;
            }

            // Dla duzego pokoju 2x2 zawsze stawiamy po 1 pochodni na obu filarach w srodku hali
            if (room.IsBigRoom)
            {
                Vector3 roomCenterPos = room.instance.transform.position;
                string[] pillarNames = new string[] { "BigRoom_Pillar_1", "BigRoom_Pillar_2" };
                for (int p = 0; p < pillarNames.Length; p++)
                {
                    Transform pillar = room.instance.transform.Find(pillarNames[p]);
                    if (pillar == null) continue;

                    Vector3 toCenter = roomCenterPos - pillar.position;
                    toCenter.y = 0f;

                    // Wybieramy plaska scianke filaru w osi X lub Z skierowana do srodka sali (bez przekatnej)
                    Vector3 faceDir;
                    if (Mathf.Abs(toCenter.x) >= Mathf.Abs(toCenter.z))
                        faceDir = new Vector3(Mathf.Sign(toCenter.x), 0f, 0f);
                    else
                        faceDir = new Vector3(0f, 0f, Mathf.Sign(toCenter.z));

                    // Scianka filaru o szerokosci 2.5m (polowa = 1.25m + 0.05m marginesu)
                    Vector3 torchPos = pillar.position + faceDir * 1.30f;
                    torchPos.y = 2.4f;
                    Quaternion torchRot = Quaternion.LookRotation(faceDir);

                    SpawnTorchObject(torchPos, torchRot, room.instance.transform, $"WallTorch_{pillarNames[p]}", isSafeRoom: false);
                }
                continue;
            }

            if (!isSafe && rng.NextDouble() > config.roomTorchSpawnChance)
                continue;

            // Szukamy pelnych scian (bez zadnych drzwi), zeby pochodnia nie wisiala w przejsciu
            List<PortDirection> solidWalls = new List<PortDirection>();
            for (int d = 0; d < allDirs.Length; d++)
            {
                if (!room.HasWorldPortInDirection(allDirs[d], requireMazeConnection: false))
                {
                    solidWalls.Add(allDirs[d]);
                }
            }

            if (solidWalls.Count == 0) continue;

            Vector3 roomCenter = room.GetWorldPosition(gridStep);

            PortDirection chosenWall = solidWalls[rng.Next(solidWalls.Count)];
            Vector3 inwardDir = -chosenWall.ToWorldVector();
            Vector3 wallSurfacePos = roomCenter + chosenWall.ToWorldVector() * (halfRoomSize - 0.25f) + Vector3.up * 2.4f;
            Quaternion rot = Quaternion.LookRotation(inwardDir);
            SpawnTorchObject(wallSurfacePos, rot, room.instance.transform, $"WallTorch_{chosenWall}", isSafeRoom: false);
        }
    }

    private void SpawnCampfireObject(Vector3 pos, Transform parent, string objName)
    {
        GameObject fireObj;
        if (config.campfirePrefab != null)
        {
            fireObj = Instantiate(config.campfirePrefab, pos, Quaternion.identity, parent);
        }
        else
        {
            fireObj = new GameObject(objName);
            fireObj.transform.SetParent(parent, false);
            fireObj.transform.position = pos;

            // 11 zroznicowanych kamieni w kregu
            for (int i = 0; i < 11; i++)
            {
                float angle = i * Mathf.PI * 2f / 11f + (i % 2 == 0 ? 0.08f : -0.06f);
                float radius = 0.68f + ((i % 3) - 1) * 0.05f;
                GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                stone.name = $"Stone_{i}";
                stone.transform.SetParent(fireObj.transform, false);
                stone.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, 0.11f, Mathf.Sin(angle) * radius);
                stone.transform.localRotation = Quaternion.Euler((i * 17) % 25, angle * Mathf.Rad2Deg, (i * 13) % 20);
                float sx = 0.28f + (i % 3) * 0.06f;
                float sy = 0.18f + (i % 2) * 0.06f;
                stone.transform.localScale = new Vector3(sx, sy, sx * 0.92f);
                MeshRenderer sMr = stone.GetComponent<MeshRenderer>();
                float shade = 0.19f + (i % 3) * 0.045f;
                if (sMr != null) sMr.sharedMaterial = CreateUrpCompatibleMaterial(new Color(shade, shade, shade + 0.02f));
                Collider c = stone.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);
            }

            // Popiol pod drewnem
            GameObject ash = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ash.name = "AshBed";
            ash.transform.SetParent(fireObj.transform, false);
            ash.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ash.transform.localScale = new Vector3(0.92f, 0.03f, 0.92f);
            MeshRenderer ashMr = ash.GetComponent<MeshRenderer>();
            if (ashMr != null) ashMr.sharedMaterial = CreateUrpCompatibleMaterial(new Color(0.08f, 0.07f, 0.07f));
            Collider ashCol = ash.GetComponent<Collider>();
            if (ashCol != null) DestroyImmediate(ashCol);

            // Zarzace sie wegielki w srodku
            Material emberMat = CreateUrpCompatibleMaterial(new Color(0.85f, 0.22f, 0.04f));
            emberMat.EnableKeyword("_EMISSION");
            if (emberMat.HasProperty("_EmissionColor"))
                emberMat.SetColor("_EmissionColor", new Color(1.0f, 0.30f, 0.04f) * 1.6f);

            for (int i = 0; i < 6; i++)
            {
                float ea = i * Mathf.PI * 2f / 6f + 0.3f;
                float er = 0.12f + (i % 2) * 0.12f;
                GameObject ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ember.name = $"Ember_{i}";
                ember.transform.SetParent(fireObj.transform, false);
                ember.transform.localPosition = new Vector3(Mathf.Cos(ea) * er, 0.07f, Mathf.Sin(ea) * er);
                ember.transform.localScale = new Vector3(0.14f, 0.08f, 0.12f);
                MeshRenderer eMr = ember.GetComponent<MeshRenderer>();
                if (eMr != null) eMr.sharedMaterial = emberMat;
                Collider eCol = ember.GetComponent<Collider>();
                if (eCol != null) DestroyImmediate(eCol);
            }

            // 5 polan ulozonych w stos ogniska (2 dolne + 3 oparte w stozek)
            Material woodMat = CreateUrpCompatibleMaterial(new Color(0.28f, 0.17f, 0.09f));
            for (int i = 0; i < 2; i++)
            {
                GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                log.name = $"BaseLog_{i}";
                log.transform.SetParent(fireObj.transform, false);
                log.transform.localPosition = new Vector3(0f, 0.12f + i * 0.04f, 0f);
                log.transform.localRotation = Quaternion.Euler(88f, 35f + i * 90f, 0f);
                log.transform.localScale = new Vector3(0.16f, 0.56f, 0.16f);
                MeshRenderer lMr = log.GetComponent<MeshRenderer>();
                if (lMr != null) lMr.sharedMaterial = woodMat;
                Collider c = log.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);
            }

            for (int i = 0; i < 3; i++)
            {
                float la = i * Mathf.PI * 2f / 3f + 0.4f;
                GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                log.name = $"TeepeeLog_{i}";
                log.transform.SetParent(fireObj.transform, false);
                log.transform.localPosition = new Vector3(Mathf.Cos(la) * 0.18f, 0.25f, Mathf.Sin(la) * 0.18f);
                log.transform.localRotation = Quaternion.Euler(62f, la * Mathf.Rad2Deg + 90f, 0f);
                log.transform.localScale = new Vector3(0.14f, 0.52f, 0.14f);
                MeshRenderer lMr = log.GetComponent<MeshRenderer>();
                if (lMr != null) lMr.sharedMaterial = woodMat;
                Collider c = log.GetComponent<Collider>();
                if (c != null) DestroyImmediate(c);
            }

            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "CampfireFlame";
            flame.transform.SetParent(fireObj.transform, false);
            flame.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            flame.transform.localScale = new Vector3(0.45f, 0.70f, 0.45f);
            MeshRenderer fMr = flame.GetComponent<MeshRenderer>();
            if (fMr != null) fMr.material.color = new Color(1.0f, 0.58f, 0.15f);
            Collider fCol = flame.GetComponent<Collider>();
            if (fCol != null) DestroyImmediate(fCol);

            SphereCollider baseCol = fireObj.AddComponent<SphereCollider>();
            baseCol.radius = 0.75f;
            baseCol.center = new Vector3(0f, 0.35f, 0f);

            GameObject lightObj = new GameObject("CampfireLight", typeof(Light));
            lightObj.transform.SetParent(fireObj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            Light l = lightObj.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.62f, 0.22f, 1f);
            l.range = 22f;
            l.intensity = 48f;
            l.shadows = LightShadows.None;

            WallTorch wt = fireObj.AddComponent<WallTorch>();
            wt.torchLight = l;
            wt.flameRenderer = fMr;
            wt.baseIntensity = 48f;
            wt.lightRange = 22f;
            wt.flameColor = new Color(1.0f, 0.62f, 0.22f, 1f);
        }

        fireObj.name = objName;
    }

    private void SpawnTorchObject(Vector3 pos, Quaternion rot, Transform parent, string objName, bool isSafeRoom = false)
    {
        GameObject torchObj;
        if (config.wallTorchPrefab != null)
        {
            torchObj = Instantiate(config.wallTorchPrefab, pos, rot, parent);
        }
        else
        {
            torchObj = new GameObject(objName);
            torchObj.transform.SetParent(parent, false);
            torchObj.transform.position = pos;
            torchObj.transform.rotation = rot;

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "Handle";
            handle.transform.SetParent(torchObj.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.15f, 0.22f);
            handle.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
            handle.transform.localScale = new Vector3(0.12f, 0.40f, 0.12f);
            MeshRenderer hMr = handle.GetComponent<MeshRenderer>();
            if (hMr != null) hMr.material.color = new Color(0.28f, 0.18f, 0.10f);
            Collider hCol = handle.GetComponent<Collider>();
            if (hCol != null) DestroyImmediate(hCol);

            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "Flame";
            flame.transform.SetParent(torchObj.transform, false);
            flame.transform.localPosition = new Vector3(0f, 0.48f, 0.40f);
            flame.transform.localScale = new Vector3(0.24f, 0.34f, 0.24f);
            MeshRenderer fMr = flame.GetComponent<MeshRenderer>();
            if (fMr != null) fMr.material.color = new Color(1.0f, 0.58f, 0.15f);
            Collider fCol = flame.GetComponent<Collider>();
            if (fCol != null) DestroyImmediate(fCol);

            GameObject lightObj = new GameObject("TorchLight", typeof(Light));
            lightObj.transform.SetParent(torchObj.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0.60f, 0.65f);
            Light l = lightObj.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.58f, 0.18f, 1f);
            l.range = 13f;
            l.intensity = 12f;
            l.shadows = LightShadows.None;

            WallTorch wt = torchObj.AddComponent<WallTorch>();
            wt.torchLight = l;
            wt.flameRenderer = fMr;
        }

        WallTorch torchComp = torchObj.GetComponent<WallTorch>();
        if (torchComp != null && isSafeRoom)
        {
            torchComp.baseIntensity = 38f;
            torchComp.lightRange = 20f;
        }

        torchObj.name = objName;
    }

    private void InstantiateFloorPresets()
    {
        if (config == null || uniqueRooms == null || uniqueRooms.Count == 0) return;

        List<GameObject> presets = config.GetAllFloorPresets();
        if (presets == null || presets.Count == 0) return;

        float gridStep = config.GetGridStep();

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];
            if (room.instance == null || room.template == null) continue;

            // Tylko zwykle pokoje (Normal) oraz slepe zaulki (DeadEnd)
            if (room.template.tag != RoomTag.Normal && room.template.tag != RoomTag.DeadEnd)
                continue;

            if (room.occupiedCells == null || room.occupiedCells.Count == 0)
                continue;

            for (int c = 0; c < room.occupiedCells.Count; c++)
            {
                if (rng.NextDouble() > config.floorPresetSpawnChance) continue;

                GameObject presetPrefab = presets[rng.Next(presets.Count)];
                if (presetPrefab == null) continue;

                Vector2Int cell = room.occupiedCells[c];
                Vector3 cellCenter = new Vector3(cell.x * gridStep, 0f, cell.y * gridStep);
                Quaternion rot = Quaternion.Euler(0f, rng.Next(4) * 90f, 0f);

                GameObject presetObj = Instantiate(presetPrefab, cellCenter, rot, room.instance.transform);
                presetObj.name = $"FloorPreset_{cell.x}_{cell.y}_{presetPrefab.name}";
                if (presetPrefab.name.Contains("WaterDrain") && presetObj.GetComponent<WaterDrainPourEffect>() == null)
                {
                    presetObj.AddComponent<WaterDrainPourEffect>();
                }
            }
        }
    }

    private void InstantiatePebbles()
    {
        if (!GameSettings.ExperimentalPebblesEnabled) return;
        if (uniqueRooms == null || uniqueRooms.Count == 0 || config == null) return;

        List<PlacedRoom> candidates = new List<PlacedRoom>();
        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];
            if (room.instance == null || room.template == null) continue;
            if (room.template.tag == RoomTag.Normal)
            {
                candidates.Add(room);
            }
        }

        if (candidates.Count < 3)
        {
            for (int i = 0; i < uniqueRooms.Count; i++)
            {
                PlacedRoom room = uniqueRooms[i];
                if (room.instance == null || room.template == null) continue;
                if (room.template.tag != RoomTag.SafeRoom &&
                    room.template.tag != RoomTag.MazeEndRoom &&
                    !candidates.Contains(room))
                {
                    candidates.Add(room);
                }
            }
        }

        if (candidates.Count == 0) return;

        ShuffleList(candidates);
        float gridStep = config.GetGridStep();
        float maxOffset = config.cellSize * 0.25f;
        int count = Mathf.Min(3, candidates.Count);

        for (int i = 0; i < count; i++)
        {
            PlacedRoom room = candidates[i];
            Vector3 cellCenter = room.occupiedCells != null && room.occupiedCells.Count > 0
                ? new Vector3(
                    room.occupiedCells[rng.Next(room.occupiedCells.Count)].x * gridStep,
                    0f,
                    room.occupiedCells[rng.Next(room.occupiedCells.Count)].y * gridStep)
                : room.GetWorldPosition(gridStep);
            if (room.occupiedCells != null && room.occupiedCells.Count > 0)
            {
                Vector2Int chosenCell = room.occupiedCells[rng.Next(room.occupiedCells.Count)];
                cellCenter = new Vector3(chosenCell.x * gridStep, 0f, chosenCell.y * gridStep);
            }
            float offsetX = ((float)rng.NextDouble() * 2f - 1f) * maxOffset;
            float offsetZ = ((float)rng.NextDouble() * 2f - 1f) * maxOffset;

            GameObject pebbleObj = new GameObject($"PebblePickup_{i + 1}");
            pebbleObj.transform.SetParent(room.instance.transform, false);
            pebbleObj.transform.position = cellCenter + new Vector3(offsetX, 0.10f, offsetZ);

            PebblePickup pickup = pebbleObj.AddComponent<PebblePickup>();
            pickup.EnsureVisualAndCollider();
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
        if (config == null) return;

        float gridStep = config.GetGridStep();

        if (config.useGridBounds)
        {
            Gizmos.color = new Color(1f, 1f, 0f, 0.35f);
            float width = (config.gridExtentX * 2 + 1) * gridStep;
            float depth = (config.gridExtentZ * 2 + 1) * gridStep;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(width, 0.5f, depth));
        }

        if (uniqueRooms == null || uniqueRooms.Count == 0) return;

        for (int i = 0; i < uniqueRooms.Count; i++)
        {
            PlacedRoom room = uniqueRooms[i];
            Vector3 center = room.GetWorldPosition(gridStep, yOffset: 0.1f);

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

            float sizeX = config.cellSize + (room.gridSize.x - 1) * gridStep;
            float sizeZ = config.cellSize + (room.gridSize.y - 1) * gridStep;
            Gizmos.DrawWireCube(center, new Vector3(sizeX * 0.95f, 0.2f, sizeZ * 0.95f));
        }
    }
}
