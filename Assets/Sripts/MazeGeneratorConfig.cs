using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Konfiguracja parametrow proceduralnego generatora labiryntu.
/// </summary>
[CreateAssetMenu(fileName = "MazeConfig", menuName = "Maze Generator/Maze Configuration")]
public class MazeGeneratorConfig : ScriptableObject
{
    [Header("Siatka (Grid)")]
    [Tooltip("Rozmiar boku modulowego pokoju w metrach (domyslnie 15m)")]
    public float cellSize = 15.0f;

    [Header("Deterministycznosc (Seed)")]
    [Tooltip("Czy losowac seed przy kazdym generowaniu")]
    public bool useRandomSeed = false;

    [Tooltip("Wartosc ziarna (ten sam seed = dokladnie ten sam labirynt)")]
    public int seed = 42;

    [Header("Faza 1 - Sciezka krytyczna")]
    [Tooltip("Liczba pokoi na sciezce krytycznej miedzy Key Room 1 a Key Room 2 (np. 6 - 10)")]
    [Range(4, 20)]
    public int criticalPathLength = 8;

    [Tooltip("Minimalna glebokosc na sciezce krytycznej, na ktorej moze pojawic sie pierwszy Safe Room")]
    public int safeRoomCriticalDepthMin = 2;

    [Tooltip("Maksymalna glebokosc na sciezce krytycznej, na ktorej moze pojawic sie pierwszy Safe Room")]
    public int safeRoomCriticalDepthMax = 3;

    [Tooltip("Liczba obowiazkowych pokoi-zagadek wstawianych na sciezke krytyczna")]
    public int puzzleRoomsOnCriticalPath = 1;

    [Header("Faza 2 - Rozgalezienia")]
    [Tooltip("Maksymalna dopuszczalna glebokosc bocznej galezi (4 - 5 pokoi)")]
    [Range(1, 10)]
    public int maxBranchDepth = 4;

    [Tooltip("Prawdopodobienstwo wypuszczenia nowej galezi z wolnego portu")]
    [Range(0f, 1f)]
    public float branchSpawnProbability = 0.6f;

    [Tooltip("Maksymalna dopuszczalna liczba Safe Roomow na calej mapie (max 3)")]
    [Range(1, 3)]
    public int maxTotalSafeRooms = 3;

    [Tooltip("Minimalny dystans w komorkach siatki (metryka Manhattan) miedzy Safe Roomami")]
    public int minDistanceBetweenSafeRooms = 3;

    [Header("Szablony specjalne")]
    [Tooltip("Szablon Key Room 1 (start sciezki)")]
    public RoomTemplate keyRoom1Template;

    [Tooltip("Szablon Key Room 2 (kotwica celu na sciezce krytycznej)")]
    public RoomTemplate keyRoom2Template;

    [Tooltip("Szablon Safe Roomu")]
    public RoomTemplate safeRoomTemplate;

    [Tooltip("Szablon pokoju z zagadka (Puzzle Room)")]
    public RoomTemplate puzzleRoomTemplate;

    [Tooltip("Szablon slepego zaulka (Dead End)")]
    public RoomTemplate deadEndTemplate;

    [Header("Pula pokoi standardowych")]
    [Tooltip("Pula normalnych modulow (1Door, 2Doors, 3Doors, 4Doors itp.)")]
    public List<RoomTemplate> normalRoomTemplates = new List<RoomTemplate>();

    [Header("Zaslepianie portow")]
    [Tooltip("Prefab scianki wstawianej w wolne, niepolaczone porty na obrzezach")]
    public GameObject wallClosurePrefab;

    /// <summary>
    /// Zwraca efektywny seed do uzycia w generatorze.
    /// </summary>
    public int GetEffectiveSeed()
    {
        if (useRandomSeed)
        {
            return Random.Range(1, 1000000);
        }
        return seed;
    }

    /// <summary>
    /// Pobiera szablony odpowiadajace danemu tagowi.
    /// </summary>
    public List<RoomTemplate> GetTemplatesByTag(RoomTag tag)
    {
        List<RoomTemplate> result = new List<RoomTemplate>();
        switch (tag)
        {
            case RoomTag.KeyRoom1:
                if (keyRoom1Template != null) result.Add(keyRoom1Template);
                break;
            case RoomTag.KeyRoom2:
                if (keyRoom2Template != null) result.Add(keyRoom2Template);
                break;
            case RoomTag.SafeRoom:
                if (safeRoomTemplate != null) result.Add(safeRoomTemplate);
                break;
            case RoomTag.PuzzleRoom:
                if (puzzleRoomTemplate != null) result.Add(puzzleRoomTemplate);
                break;
            case RoomTag.DeadEnd:
                if (deadEndTemplate != null) result.Add(deadEndTemplate);
                break;
            case RoomTag.Normal:
            default:
                result.AddRange(normalRoomTemplates);
                break;
        }
        return result;
    }
}
