using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Konfiguracja parametrow proceduralnego generatora labiryntu.
/// </summary>
[CreateAssetMenu(fileName = "MazeConfig", menuName = "Maze Generator/Maze Configuration")]
public class MazeGeneratorConfig : ScriptableObject
{
    [Header("Siatka (Grid)")]
    [Tooltip("Rozmiar boku modulowego pokoju w metrach (domyslnie 19m)")]
    public float cellSize = 19.0f;

    [Tooltip("Czy ograniczyc wielkosc siatki generacji labiryntu")]
    public bool useGridBounds = false;

    [Tooltip("Maksymalny zasieg siatki w osi X (w komorkach od KeyRoom1)")]
    [Range(3, 30)]
    public int gridExtentX = 8;

    [Tooltip("Maksymalny zasieg siatki w osi Z (w komorkach od KeyRoom1)")]
    [Range(3, 30)]
    public int gridExtentZ = 8;

    [Header("Deterministycznosc (Seed)")]
    [Tooltip("Czy losowac seed przy kazdym generowaniu")]
    public bool useRandomSeed = true;

    [Tooltip("Wartosc ziarna (ten sam seed = dokladnie ten sam labirynt)")]
    public int seed = 42;

    [Header("Limity pokoi i miekkie warunki")]
    [Tooltip("Maksymalna liczba wszystkich pokoi na poziomie (0 = bez limitu)")]
    [Range(0, 120)]
    public int maxTotalRooms = 45;

    [Tooltip("Maksymalna liczba duzych pokoi 2x2 (4-w-1) na poziomie")]
    [Range(0, 6)]
    public int maxBigRooms = 2;

    [Tooltip("Miekki tryb warunkow: jesli restrykcyjne dystanse uniemozliwia generacje, generator stopniowo je poluzuje zamiast wyrzucac blad")]
    public bool useSoftConstraints = true;

    [Header("Faza 1 - Sciezka krytyczna")]
    [Tooltip("Liczba pokoi na sciezce krytycznej miedzy Key Room 1 a Key Room 2 (np. 6 - 10)")]
    [Range(4, 25)]
    public int criticalPathLength = 8;

    [Tooltip("Minimalna liczba pokoi miedzy KeyRoom 1 a KeyRoom 2")]
    [Range(2, 20)]
    public int minRoomsBetweenKeyRooms = 5;

    [Tooltip("Minimalna liczba pokoi miedzy dowolnym KeyRoom a SafeRoom")]
    [Range(1, 10)]
    public int minRoomsBetweenKeyAndSafe = 2;

    [Tooltip("Minimalna glebokosc na sciezce krytycznej, na ktorej moze pojawic sie pierwszy Safe Room")]
    public int safeRoomCriticalDepthMin = 2;

    [Tooltip("Maksymalna glebokosc na sciezce krytycznej, na ktorej moze pojawic sie pierwszy Safe Room")]
    public int safeRoomCriticalDepthMax = 4;

    [Tooltip("Liczba obowiazkowych pokoi-zagadek wstawianych na sciezke krytyczna")]
    public int puzzleRoomsOnCriticalPath = 1;

    [Header("Faza 2 - Rozgalezienia i slepe zaulki")]
    [Tooltip("Minimalna dlugosc bocznego korytarza przed slepym zaulkiem (DeadEnd)")]
    [Range(1, 8)]
    public int minDeadEndBranchLength = 1;

    [Tooltip("Maksymalna dopuszczalna glebokosc bocznej galezi / dlugosc slepego zaulka")]
    [Range(1, 12)]
    public int maxBranchDepth = 4;

    [Tooltip("Prawdopodobienstwo wypuszczenia nowej galezi z wolnego portu")]
    [Range(0f, 1f)]
    public float branchSpawnProbability = 0.6f;

    [Tooltip("Maksymalna dopuszczalna liczba Safe Roomow na calej mapie (max 3)")]
    [Range(1, 5)]
    public int maxTotalSafeRooms = 3;

    [Tooltip("Minimalny dystans w komorkach siatki (metryka Manhattan) miedzy Safe Roomami")]
    public int minDistanceBetweenSafeRooms = 3;

    [Tooltip("Minimalna liczba pokoi do przejscia pomiedzy dwoma Safe Roomami")]
    [Range(1, 15)]
    public int minRoomsBetweenSafeRooms = 3;

    [Header("Korytarze pomiedzy pokojami")]
    [Tooltip("Stala dlugosc lacznika/korytarza miedzy pokojami w metrach (gwarantuje dopasowanie siatki)")]
    public float corridorLength = 8.0f;

    [Tooltip("Lista prefabow cienszych korytarzy losowanych pomiedzy polaczonymi pokojami")]
    public List<GameObject> corridorPrefabs = new List<GameObject>();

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

    [Tooltip("Szablon duzego slepego zaulka 2x2 (BigRoom_1Door)")]
    public RoomTemplate bigRoomDeadEndTemplate;

    [Tooltip("Szablon pokoju koncowego (Maze End Room) - jesli pusty, uzywa wariantu 1Door z pomaranczowym akcentem")]
    public RoomTemplate mazeEndRoomTemplate;

    [Header("Pula pokoi standardowych")]
    [Tooltip("Pula normalnych modulow (1Door, 2Doors, 3Doors, 4Doors itp.)")]
    public List<RoomTemplate> normalRoomTemplates = new List<RoomTemplate>();

    [Header("Zaslepianie portow")]
    [Tooltip("Prefab scianki wstawianej w wolne, niepolaczone porty na obrzezach")]
    public GameObject wallClosurePrefab;

    [Header("Przedmioty (Serki-Klucze i Notatki)")]
    [Tooltip("Prefab serka-klucza wstawianego automatycznie po 1 sztuce w kazdym KeyRoomie")]
    public GameObject cheeseKeyPrefab;
    [Tooltip("Prefab notatki na scianie (jesli pusty, tworzy sie automatycznie)")]
    public GameObject wallNotePrefab;

    [Header("Pochodnie i Ognisko")]
    [Tooltip("Prefab pochodni stawianej na pelnych scianach w pokojach")]
    public GameObject wallTorchPrefab;
    [Tooltip("Prefab ogniska stawianego na srodku kazdego SafeRoomu")]
    public GameObject campfirePrefab;
    [Tooltip("Szansa (0-1) na pojawienie sie pochodni w zwyklym pokoju (SafeRoom ma zawsze)")]
    [Range(0f, 1f)]
    public float roomTorchSpawnChance = 0.5f;

    [Header("Presety podlogi (Propy dla pokoi Normal i DeadEnd)")]
    [Tooltip("Opcjonalna lista prefabow presetow podlogi 19x19m. Dodatkowo automatycznie wczytywane sa prefaby z Assets/Resources/FloorPresets.")]
    public List<GameObject> floorPresetPrefabs = new List<GameObject>();
    [Tooltip("Szansa (0-1) na wstawienie presetu podlogi w pojedynczej komorce pokoju Normal/DeadEnd")]
    [Range(0f, 1f)]
    public float floorPresetSpawnChance = 1.0f;

    /// <summary>
    /// Zwraca wszystkie dostepne presety podlogi (z Resources/FloorPresets oraz recznej listy).
    /// </summary>
    public List<GameObject> GetAllFloorPresets()
    {
        List<GameObject> result = new List<GameObject>();
        GameObject[] loaded = Resources.LoadAll<GameObject>("FloorPresets");
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && !result.Contains(loaded[i]))
                    result.Add(loaded[i]);
            }
        }
        if (floorPresetPrefabs != null)
        {
            for (int i = 0; i < floorPresetPrefabs.Count; i++)
            {
                if (floorPresetPrefabs[i] != null && !result.Contains(floorPresetPrefabs[i]))
                    result.Add(floorPresetPrefabs[i]);
            }
        }
        return result;
    }

    /// <summary>
    /// Zwraca krok siatki (rozmiar pokoju + dlugosc korytarza jesli korytarze sa uzywane).
    /// </summary>
    public float GetGridStep()
    {
        if (corridorPrefabs != null && corridorPrefabs.Count > 0 && corridorLength > 0.01f)
        {
            return cellSize + corridorLength;
        }
        return cellSize;
    }

    /// <summary>
    /// Zwraca efektywny seed do uzycia w generatorze.
    /// Gdy useRandomSeed == true, generuje niepowtarzalny seed oparty o GUID i czas systemowy.
    /// </summary>
    public int GetEffectiveSeed()
    {
        if (useRandomSeed)
        {
            int raw = Guid.NewGuid().GetHashCode() ^ Environment.TickCount;
            return (raw & 0x7FFFFFFF) % 999999 + 1;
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
            case RoomTag.MazeEndRoom:
                if (mazeEndRoomTemplate != null && mazeEndRoomTemplate.prefab != null)
                {
                    result.Add(mazeEndRoomTemplate);
                }
                else
                {
                    RoomTemplate fallbackSource = deadEndTemplate != null && deadEndTemplate.prefab != null
                        ? deadEndTemplate
                        : (normalRoomTemplates.Count > 0 ? normalRoomTemplates[0] : null);
                    if (fallbackSource != null && fallbackSource.prefab != null)
                    {
                        RoomTemplate runtimeEnd = ScriptableObject.CreateInstance<RoomTemplate>();
                        runtimeEnd.roomName = "MazeEndRoom";
                        runtimeEnd.prefab = fallbackSource.prefab;
                        runtimeEnd.tag = RoomTag.MazeEndRoom;
                        runtimeEnd.gridSize = fallbackSource.gridSize;
                        runtimeEnd.ports = new List<RoomPort>(fallbackSource.ports);
                        runtimeEnd.allowedRotations = new List<int>(fallbackSource.allowedRotations);
                        result.Add(runtimeEnd);
                    }
                }
                break;
            case RoomTag.Normal:
            default:
                result.AddRange(normalRoomTemplates);
                break;
        }
        return result;
    }
}
