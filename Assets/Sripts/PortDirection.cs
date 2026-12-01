using System;
using UnityEngine;

/// <summary>
/// Kierunki swiata dla portow (drzwi) pokoi na siatce 2D/3D.
/// </summary>
public enum PortDirection
{
    North = 0, // +Z w swiecie 3D, +Y na siatce (0, 1)
    East = 1,  // +X w swiecie 3D, +X na siatce (1, 0)
    South = 2, // -Z w swiecie 3D, -Y na siatce (0, -1)
    West = 3   // -X w swiecie 3D, -X na siatce (-1, 0)
}

/// <summary>
/// Metody rozszerzajace dla typu PortDirection.
/// </summary>
public static class PortDirectionExtensions
{
    /// <summary>
    /// Zwraca kierunek przeciwny (np. North <-> South, East <-> West).
    /// </summary>
    public static PortDirection GetOpposite(this PortDirection direction)
    {
        switch (direction)
        {
            case PortDirection.North: return PortDirection.South;
            case PortDirection.South: return PortDirection.North;
            case PortDirection.East:  return PortDirection.West;
            case PortDirection.West:  return PortDirection.East;
            default: throw new ArgumentOutOfRangeException(nameof(direction));
        }
    }

    /// <summary>
    /// Zwraca przesuniecie na siatce 2D dla danego kierunku.
    /// </summary>
    public static Vector2Int ToGridOffset(this PortDirection direction)
    {
        switch (direction)
        {
            case PortDirection.North: return new Vector2Int(0, 1);
            case PortDirection.East:  return new Vector2Int(1, 0);
            case PortDirection.South: return new Vector2Int(0, -1);
            case PortDirection.West:  return new Vector2Int(-1, 0);
            default: return Vector2Int.zero;
        }
    }

    /// <summary>
    /// Zwraca znormalizowany wektor 3D w osiach X/Z dla danego kierunku.
    /// </summary>
    public static Vector3 ToWorldVector(this PortDirection direction)
    {
        switch (direction)
        {
            case PortDirection.North: return Vector3.forward;
            case PortDirection.East:  return Vector3.right;
            case PortDirection.South: return Vector3.back;
            case PortDirection.West:  return Vector3.left;
            default: return Vector3.zero;
        }
    }

    /// <summary>
    /// Zwraca kat rotacji w stopniach (wzgledem North = 0).
    /// </summary>
    public static int ToAngle(this PortDirection direction)
    {
        return (int)direction * 90;
    }

    /// <summary>
    /// Obraca kierunek portu o podany kat w stopniach (0, 90, 180, 270) zgodnie z ruchem wskazowek zegara wokol osi Y.
    /// </summary>
    public static PortDirection Rotate(this PortDirection direction, int degreesClockwise)
    {
        int steps = Mathf.RoundToInt(degreesClockwise / 90f);
        int current = (int)direction;
        int rotated = (current + steps) % 4;
        if (rotated < 0) rotated += 4;
        return (PortDirection)rotated;
    }

    /// <summary>
    /// Sprawdza, czy dwa kierunki sa wzajemnie przeciwne (kompatybilne porty).
    /// </summary>
    public static bool IsOppositeTo(this PortDirection dirA, PortDirection dirB)
    {
        return dirA.GetOpposite() == dirB;
    }
}
