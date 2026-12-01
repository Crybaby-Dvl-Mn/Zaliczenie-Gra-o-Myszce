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

    public RoomPort()
    {
        direction = PortDirection.North;
        localOffset = Vector3.zero;
    }

    public RoomPort(PortDirection direction)
    {
        this.direction = direction;
        this.localOffset = Vector3.zero;
    }

    public RoomPort(PortDirection direction, Vector3 localOffset)
    {
        this.direction = direction;
        this.localOffset = localOffset;
    }

    /// <summary>
    /// Zwraca port po obrocie pokoju wokol osi Y o zadany kat w stopniach (0, 90, 180, 270).
    /// </summary>
    public RoomPort GetRotated(int degreesClockwise)
    {
        PortDirection rotatedDir = direction.Rotate(degreesClockwise);
        Vector3 rotatedOffset = Quaternion.Euler(0, degreesClockwise, 0) * localOffset;
        return new RoomPort(rotatedDir, rotatedOffset);
    }

    /// <summary>
    /// Sprawdza, czy ten port pasuje do portu sasiada w swiecie (maja przeciwne kierunki).
    /// </summary>
    public bool CanConnectWith(RoomPort otherInWorld)
    {
        if (otherInWorld == null) return false;
        return direction.IsOppositeTo(otherInWorld.direction);
    }

    public override string ToString()
    {
        return $"Port({direction}, Offset:{localOffset})";
    }
}
