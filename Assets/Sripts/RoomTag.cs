/// <summary>
/// Tagi okreslajace typ i funkcje pokoju w generatorze labiryntu.
/// </summary>
public enum RoomTag
{
    Normal,     // Standardowy pokoj labiryntu
    KeyRoom1,   // Start sciezki krytycznej (docelowo oskryptowana scena, w testach placeholder)
    KeyRoom2,   // Glowny cel na sciezce krytycznej
    SafeRoom,   // Bezpieczny pokoj (max 3 na mape, z minimalnym dystansem)
    PuzzleRoom, // Obowiazkowa lub opcjonalna zagadka / brama logiczna
    DeadEnd,    // Slepy zaulek (koncowka galezi)
    MazeEndRoom // Pokoj koncowy z wielkimi drzwiami wyjsciowymi na serki
}
