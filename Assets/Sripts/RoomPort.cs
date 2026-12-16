using System;
using UnityEngine;

/// <summary>
/// Reprezentuje pojedynczy port (drzwi/otwor) w pokoju.
/// </summary>
[Serializable]
public class RoomPort
{
    [Tooltip("Kierunek swiata, w ktorym wychodzi ten port (w lokalnym ukladzie szablonu)")]
    public PortDirection direction;

    [Tooltip("Lokalna pozycja portu wzgledem srodka pokoju (domyslnie srodek danej sciany)")]
    public Vector3 localOffset = Vector3.zero;

    [Tooltip("Ktora komorka siatki wewnatrz szablonu posiada ten port (dla 1x1: (0,0); dla 2x2: (0,0)..(1,1))")]
    public Vector2Int cellOffset = Vector2Int.zero;

    [Tooltip("Czy generator moze rozbudowywac labirynt z tego portu i zaslepiac go scianka (false dla wejscia z tutoriala)")]
    public bool allowMazeConnection = true;

    public RoomPort()
    {
        direction = PortDirection.North;
        localOffset = Vector3.zero;
        cellOffset = Vector2Int.zero;
        allowMazeConnection = true;
    }

    public RoomPort(PortDirection direction)
    {
        this.direction = direction;
        this.localOffset = Vector3.zero;
        this.cellOffset = Vector2Int.zero;
        allowMazeConnection = true;
    }

    public RoomPort(PortDirection direction, Vector3 localOffset, bool allowMazeConnection = true, Vector2Int? cellOffset = null)
    {
        this.direction = direction;
        this.localOffset = localOffset;
        this.allowMazeConnection = allowMazeConnection;
        this.cellOffset = cellOffset ?? Vector2Int.zero;
    }

    /// <summary>
    /// Zwraca port po obrocie pokoju wokol osi Y o zadany kat w stopniach (0, 90, 180, 270).
    /// </summary>
    public RoomPort GetRotated(int degreesClockwise)
    {
        return GetRotated(degreesClockwise, Vector2Int.one);
    }

    /// <summary>
    /// Zwraca port po obrocie pokoju wielokomorkowego (np. 2x2) o zadany kat w stopniach.
    /// </summary>
    public RoomPort GetRotated(int degreesClockwise, Vector2Int gridSize)
    {
        int normalized = ((degreesClockwise % 360) + 360) % 360;
        PortDirection rotatedDir = direction.Rotate(normalized);
        Vector3 rotatedOffset = Quaternion.Euler(0, normalized, 0) * localOffset;
        Vector2Int rotatedCell = RotateCellOffset(cellOffset, normalized, gridSize);
        return new RoomPort(rotatedDir, rotatedOffset, allowMazeConnection, rotatedCell);
    }

    private static Vector2Int RotateCellOffset(Vector2Int cell, int normalizedAngle, Vector2Int size)
    {
        if (size.x <= 1 && size.y <= 1) return Vector2Int.zero;

        int maxX = size.x - 1;
        int maxY = size.y - 1;

        switch (normalizedAngle)
        {
            case 90: return new Vector2Int(cell.y, maxX - cell.x);
            case 180: return new Vector2Int(maxX - cell.x, maxY - cell.y);
            case 270: return new Vector2Int(maxY - cell.y, cell.x);
            default: return cell;
        }
    }

    /// <summary>
    /// Sprawdza, czy ten port pasuje do portu sasiada w swiecie (maja przeciwne kierunki).
    /// </summary>
    public bool CanConnectWith(RoomPort otherInWorld)
    {
        if (otherInWorld == null) return false;
        if (!allowMazeConnection || !otherInWorld.allowMazeConnection) return false;
        return direction.IsOppositeTo(otherInWorld.direction);
    }

    public override string ToString()
    {
        return $"Port({direction}, Cell:{cellOffset}, Maze:{allowMazeConnection})";
    }
}
