using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reprezentuje instancje pokoju postawionego na siatce labiryntu.
/// Przechowuje pozycje siatki, obrot, porty w ukladzie swiata oraz polaczenia z sasiadami.
/// </summary>
public class PlacedRoom
{
    public Vector2Int gridPosition;
    public RoomTemplate template;
    public int rotationAngle;
    public int depthFromStart;
    public bool isOnCriticalPath;
    public int branchIndex; // -1 dla sciezki krytycznej, >= 0 dla galezi

    public GameObject instance;
    public List<RoomPort> worldPorts = new List<RoomPort>();
    public Dictionary<PortDirection, PlacedRoom> connectedNeighbors = new Dictionary<PortDirection, PlacedRoom>();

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
            this.worldPorts = tmpl.GetPortsForRotation(this.rotationAngle);
        }
    }

    /// <summary>
    /// Sprawdza, czy pokój ma port w zadanym kierunku świata.
    /// </summary>
    public bool HasWorldPortInDirection(PortDirection dir)
    {
        for (int i = 0; i < worldPorts.Count; i++)
        {
            if (worldPorts[i].direction == dir) return true;
        }
        return false;
    }

    /// <summary>
    /// Pobiera port w danym kierunku świata (lub null, jeśli brak).
    /// </summary>
    public RoomPort GetWorldPort(PortDirection dir)
    {
        for (int i = 0; i < worldPorts.Count; i++)
        {
            if (worldPorts[i].direction == dir) return worldPorts[i];
        }
        return null;
    }

    /// <summary>
    /// Zwraca kierunki portów, które nie mają jeszcze podłączonego sąsiada.
    /// </summary>
    public List<PortDirection> GetOpenPortDirections()
    {
        List<PortDirection> openDirs = new List<PortDirection>();
        for (int i = 0; i < worldPorts.Count; i++)
        {
            PortDirection dir = worldPorts[i].direction;
            if (!connectedNeighbors.ContainsKey(dir) || connectedNeighbors[dir] == null)
            {
                openDirs.Add(dir);
            }
        }
        return openDirs;
    }

    /// <summary>
    /// Łączy ten pokój z sąsiadem w danym kierunku świata (dwustronnie).
    /// </summary>
    public bool ConnectNeighbor(PortDirection dir, PlacedRoom neighbor)
    {
        if (neighbor == null) return false;
        if (!HasWorldPortInDirection(dir)) return false;

        PortDirection oppositeDir = dir.GetOpposite();
        if (!neighbor.HasWorldPortInDirection(oppositeDir)) return false;

        connectedNeighbors[dir] = neighbor;
        neighbor.connectedNeighbors[oppositeDir] = this;
        return true;
    }

    /// <summary>
    /// Sprawdza, czy dany pokój jest bezpośrednio połączony drzwiami z innym.
    /// </summary>
    public bool IsConnectedTo(PlacedRoom other)
    {
        if (other == null) return false;
        foreach (var kvp in connectedNeighbors)
        {
            if (kvp.Value == other) return true;
        }
        return false;
    }

    /// <summary>
    /// Wylicza pozycję 3D w świecie gry na podstawie rozmiaru komórki siatki.
    /// </summary>
    public Vector3 GetWorldPosition(float cellSize, float yOffset = 0f)
    {
        return new Vector3(gridPosition.x * cellSize, yOffset, gridPosition.y * cellSize);
    }

    /// <summary>
    /// Zwraca rotację w świecie gry w osi Y.
    /// </summary>
    public Quaternion GetWorldRotation()
    {
        return Quaternion.Euler(0f, rotationAngle, 0f);
    }

    public override string ToString()
    {
        string name = template != null ? template.roomName : "Unknown";
        return $"{name} at ({gridPosition.x}, {gridPosition.y}), Rot:{rotationAngle}°, Depth:{depthFromStart}, Critical:{isOnCriticalPath}";
    }
}
