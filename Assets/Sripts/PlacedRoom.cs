using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reprezentuje instancje pokoju postawionego na siatce labiryntu (1x1 lub wielokomorkowego np. 2x2).
/// Przechowuje pozycje kotwicy siatki, zajete komorki, obrot, porty oraz polaczenia z sasiadami.
/// </summary>
public class PlacedRoom
{
    public struct PortConnection
    {
        public Vector2Int fromCell;
        public PortDirection direction;
        public PlacedRoom neighbor;
        public Vector2Int neighborCell;
    }

    public Vector2Int gridPosition; // Kotwica pokoju (lewy-dolny rog dla 2x2)
    public Vector2Int gridSize = Vector2Int.one;
    public RoomTemplate template;
    public int rotationAngle;
    public int depthFromStart;
    public bool isOnCriticalPath;
    public int branchIndex; // -1 dla sciezki krytycznej, >= 0 dla galezi

    public GameObject instance;
    public List<Vector2Int> occupiedCells = new List<Vector2Int>();
    public List<RoomPort> worldPorts = new List<RoomPort>();
    public Dictionary<PortDirection, PlacedRoom> connectedNeighbors = new Dictionary<PortDirection, PlacedRoom>();
    public Dictionary<(Vector2Int cell, PortDirection dir), PlacedRoom> cellConnections = new Dictionary<(Vector2Int, PortDirection), PlacedRoom>();

    public bool IsBigRoom => gridSize.x > 1 || gridSize.y > 1;

    public PlacedRoom(Vector2Int gridPos, RoomTemplate tmpl, int rotation, int depth, bool isCritical = false, int branch = -1)
    {
        this.gridPosition = gridPos;
        this.template = tmpl;
        this.rotationAngle = ((rotation % 360) + 360) % 360;
        this.depthFromStart = depth;
        this.isOnCriticalPath = isCritical;
        this.branchIndex = branch;

        if (tmpl != null)
        {
            this.gridSize = (tmpl.gridSize.x >= 1 && tmpl.gridSize.y >= 1) ? tmpl.gridSize : Vector2Int.one;
            this.worldPorts = tmpl.GetPortsForRotation(this.rotationAngle);
        }

        occupiedCells.Clear();
        if (tmpl != null)
        {
            List<Vector2Int> localCells = tmpl.GetOccupiedCellsForRotation(this.rotationAngle);
            for (int i = 0; i < localCells.Count; i++)
            {
                occupiedCells.Add(gridPosition + localCells[i]);
            }
        }
        else
        {
            for (int x = 0; x < gridSize.x; x++)
            {
                for (int y = 0; y < gridSize.y; y++)
                {
                    occupiedCells.Add(new Vector2Int(gridPosition.x + x, gridPosition.y + y));
                }
            }
        }
    }

    public bool HasWorldPortInDirection(PortDirection dir, bool requireMazeConnection = true)
    {
        for (int i = 0; i < worldPorts.Count; i++)
        {
            if (worldPorts[i].direction == dir)
            {
                if (!requireMazeConnection || worldPorts[i].allowMazeConnection)
                    return true;
            }
        }
        return false;
    }

    public bool HasWorldPortAtCell(Vector2Int worldCell, PortDirection dir, bool requireMazeConnection = true)
    {
        for (int i = 0; i < worldPorts.Count; i++)
        {
            Vector2Int portWorldCell = gridPosition + worldPorts[i].cellOffset;
            if (portWorldCell == worldCell && worldPorts[i].direction == dir)
            {
                if (!requireMazeConnection || worldPorts[i].allowMazeConnection)
                    return true;
            }
        }
        return false;
    }

    public RoomPort GetWorldPort(PortDirection dir)
    {
        for (int i = 0; i < worldPorts.Count; i++)
        {
            if (worldPorts[i].direction == dir) return worldPorts[i];
        }
        return null;
    }

    /// <summary>
    /// Zwraca wszystkie wolne porty (para: komorka swiata + kierunek).
    /// </summary>
    public List<(Vector2Int worldCell, PortDirection dir)> GetOpenPorts()
    {
        List<(Vector2Int, PortDirection)> result = new List<(Vector2Int, PortDirection)>();
        for (int i = 0; i < worldPorts.Count; i++)
        {
            if (!worldPorts[i].allowMazeConnection) continue;
            Vector2Int portCell = gridPosition + worldPorts[i].cellOffset;
            PortDirection dir = worldPorts[i].direction;

            if (!cellConnections.ContainsKey((portCell, dir)) || cellConnections[(portCell, dir)] == null)
            {
                result.Add((portCell, dir));
            }
        }
        return result;
    }

    public List<PortDirection> GetOpenPortDirections()
    {
        List<PortDirection> openDirs = new List<PortDirection>();
        var openPorts = GetOpenPorts();
        for (int i = 0; i < openPorts.Count; i++)
        {
            if (!openDirs.Contains(openPorts[i].dir))
                openDirs.Add(openPorts[i].dir);
        }
        return openDirs;
    }

    /// <summary>
    /// Laczy ten pokoj z sasiadem (dla 1x1 uzywa kotwicy, dla 2x2 dopasowuje dokladna komorke portu).
    /// </summary>
    public bool ConnectNeighbor(PortDirection dir, PlacedRoom neighbor)
    {
        if (neighbor == null) return false;
        PortDirection oppositeDir = dir.GetOpposite();

        for (int i = 0; i < worldPorts.Count; i++)
        {
            if (!worldPorts[i].allowMazeConnection || worldPorts[i].direction != dir) continue;
            Vector2Int myCell = gridPosition + worldPorts[i].cellOffset;
            Vector2Int targetCell = myCell + dir.ToGridOffset();

            if (neighbor.HasWorldPortAtCell(targetCell, oppositeDir, requireMazeConnection: true))
            {
                return ConnectNeighborAtCells(myCell, dir, neighbor, targetCell);
            }
        }
        return false;
    }

    public bool ConnectNeighborAtCells(Vector2Int myWorldCell, PortDirection dir, PlacedRoom neighbor, Vector2Int neighborWorldCell)
    {
        if (neighbor == null) return false;
        PortDirection oppositeDir = dir.GetOpposite();

        if (!HasWorldPortAtCell(myWorldCell, dir, requireMazeConnection: true)) return false;
        if (!neighbor.HasWorldPortAtCell(neighborWorldCell, oppositeDir, requireMazeConnection: true)) return false;

        cellConnections[(myWorldCell, dir)] = neighbor;
        neighbor.cellConnections[(neighborWorldCell, oppositeDir)] = this;

        connectedNeighbors[dir] = neighbor;
        neighbor.connectedNeighbors[oppositeDir] = this;
        return true;
    }

    public IEnumerable<PlacedRoom> GetAllConnectedNeighbors()
    {
        HashSet<PlacedRoom> unique = new HashSet<PlacedRoom>();
        foreach (var kvp in cellConnections)
        {
            if (kvp.Value != null) unique.Add(kvp.Value);
        }
        return unique;
    }

    public bool IsConnectedTo(PlacedRoom other)
    {
        if (other == null) return false;
        foreach (var kvp in cellConnections)
        {
            if (kvp.Value == other) return true;
        }
        return false;
    }

    /// <summary>
    /// Wylicza srodek geometryczny pokoju 3D w swiecie (dla 1x1 to srodek komorki, dla 2x2 srodek 4 komorek).
    /// </summary>
    public Vector3 GetWorldPosition(float gridStep, float yOffset = 0f)
    {
        float cx = (gridPosition.x + (gridSize.x - 1) * 0.5f) * gridStep;
        float cz = (gridPosition.y + (gridSize.y - 1) * 0.5f) * gridStep;
        return new Vector3(cx, yOffset, cz);
    }

    public Quaternion GetWorldRotation()
    {
        return Quaternion.Euler(0f, rotationAngle, 0f);
    }
}
