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
        for (int i = 0; i < ports.Count; i++)
        {
            if (ports[i] != null)
            {
                rotated.Add(ports[i].GetRotated(rotationAngle));
            }
        }
        return rotated;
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
