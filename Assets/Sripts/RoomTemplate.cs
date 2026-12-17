using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Szablon pokoju uzywany przez generator labiryntu.
/// Definiuje prefab, porty wyjsciowe, dozwolone rotacje oraz kategorie (tag).
/// </summary>
[CreateAssetMenu(fileName = "RoomTemplate_", menuName = "Maze Generator/Room Template")]
public class RoomTemplate : ScriptableObject
{
    [Header("Identyfikacja")]
    [Tooltip("Czytelna nazwa szablonu pokoju")]
    public string roomName = "New Room";

    [Tooltip("Kategoria pokoju (normalny, klucz, bezpieczny, zagadka, slepy zaulek)")]
    public RoomTag tag = RoomTag.Normal;

    [Header("Rozmiar na siatce")]
    [Tooltip("Ile komorek siatki zajmuje pokoj (1x1 dla zwyklych, 2x2 dla duzej hali 4-w-1 lub ksztaltu L)")]
    public Vector2Int gridSize = Vector2Int.one;

    [Tooltip("Opcjonalna lista zajmowanych komorek (np. dla pokoju L: (0,0), (1,0), (0,1)). Pusta = caly prostokat gridSize.")]
    public List<Vector2Int> customOccupiedCells = new List<Vector2Int>();

    [Header("Prefab")]
    [Tooltip("Prefab pokoju, ktory zostanie postawiony na siatce")]
    public GameObject prefab;

    [Header("Porty (wyjscia)")]
    [Tooltip("Lista portow (drzwi) pokoju zdefiniowana w lokalnym ukladzie (przed obrotem)")]
    public List<RoomPort> ports = new List<RoomPort>();

    [Header("Dozwolone rotacje")]
    [Tooltip("Dozwolone katy obrotu pokoju w stopniach (np. 0, 90, 180, 270)")]
    public List<int> allowedRotations = new List<int> { 0, 90, 180, 270 };

    /// <summary>
    /// Sprawdza, czy szablon dopuszcza obrot o zadany kat.
    /// </summary>
    public bool IsRotationAllowed(int rotationAngle)
    {
        int normalized = ((rotationAngle % 360) + 360) % 360;
        return allowedRotations != null && allowedRotations.Contains(normalized);
    }

    /// <summary>
    /// Zwraca liste portow przetransformowanych o zadany kat rotacji pokoju.
    /// </summary>
    public List<RoomPort> GetPortsForRotation(int rotationAngle)
    {
        List<RoomPort> rotated = new List<RoomPort>(ports.Count);
        Vector2Int size = (gridSize.x >= 1 && gridSize.y >= 1) ? gridSize : Vector2Int.one;
        for (int i = 0; i < ports.Count; i++)
        {
            if (ports[i] != null)
            {
                rotated.Add(ports[i].GetRotated(rotationAngle, size));
            }
        }
        return rotated;
    }

    /// <summary>
    /// Zwraca liste zajmowanych komorek (lokalnych) po obrocie o zadany kat.
    /// </summary>
    public List<Vector2Int> GetOccupiedCellsForRotation(int rotationAngle)
    {
        Vector2Int size = (gridSize.x >= 1 && gridSize.y >= 1) ? gridSize : Vector2Int.one;
        int normalized = ((rotationAngle % 360) + 360) % 360;
        List<Vector2Int> result = new List<Vector2Int>();

        if (customOccupiedCells != null && customOccupiedCells.Count > 0)
        {
            for (int i = 0; i < customOccupiedCells.Count; i++)
            {
                result.Add(RoomPort.RotateCellOffset(customOccupiedCells[i], normalized, size));
            }
            return result;
        }

        for (int x = 0; x < size.x; x++)
        {
            for (int y = 0; y < size.y; y++)
            {
                result.Add(new Vector2Int(x, y));
            }
        }
        return result;
    }

    /// <summary>
    /// Sprawdza, czy pokoj po obrocie o rotationAngle bedzie posiadal port w zadanym kierunku swiata.
    /// </summary>
    public bool HasPortInDirection(PortDirection worldDir, int rotationAngle)
    {
        if (!IsRotationAllowed(rotationAngle)) return false;

        for (int i = 0; i < ports.Count; i++)
        {
            if (ports[i] != null && ports[i].direction.Rotate(rotationAngle) == worldDir)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Zwraca wszystkie dozwolone katy obrotu, ktore zapewniaja obecnosc portu w zadanym kierunku swiata.
    /// </summary>
    public List<int> GetRotationsWithPortFacing(PortDirection worldDir)
    {
        List<int> validRotations = new List<int>();
        if (allowedRotations == null) return validRotations;

        for (int i = 0; i < allowedRotations.Count; i++)
        {
            int angle = allowedRotations[i];
            if (HasPortInDirection(worldDir, angle))
            {
                validRotations.Add(angle);
            }
        }
        return validRotations;
    }
}
