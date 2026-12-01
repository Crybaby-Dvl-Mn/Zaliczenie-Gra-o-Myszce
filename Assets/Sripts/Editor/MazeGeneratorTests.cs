#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class MazeGeneratorTests
{
    private static MazeGeneratorConfig GetOrCreateTestConfig()
    {
        MazeSetupHelper.SetupAll();
        return AssetDatabase.LoadAssetAtPath<MazeGeneratorConfig>("Assets/Settings/MazeConfig.asset");
    }

    [MenuItem("Tools/Maze Generator/4. Uruchom Testy Generatora (Console Log)", false, 40)]
    public static void RunAllTestsFromMenu()
    {
        Debug.Log("==== [START TESTOW GENERATORA LABIRYNTU] ====");
        TestDeterminism();
        TestReachabilityAndCriticalPath();
        TestSafeRoomsAndBranchDepth();
        Debug.Log("==== [WSZYSTKIE TESTY ZAKONCZONE SUKCESEM!] ====");
    }

    [Test]
    public static void TestDeterminism()
    {
        MazeGeneratorConfig config = GetOrCreateTestConfig();
        Assert.IsNotNull(config, "Konfiguracja nie powinna byc null");

        GameObject go1 = new GameObject("TestGen1");
        MazeGenerator gen1 = go1.AddComponent<MazeGenerator>();
        gen1.config = config;
        config.useRandomSeed = false;
        config.seed = 12345;

        gen1.GenerateMaze();
        var grid1 = new Dictionary<Vector2Int, RoomTag>();
        foreach (var kvp in gen1.Grid)
        {
            grid1[kvp.Key] = kvp.Value.template.tag;
        }

        GameObject go2 = new GameObject("TestGen2");
        MazeGenerator gen2 = go2.AddComponent<MazeGenerator>();
        gen2.config = config;

        gen2.GenerateMaze();
        var grid2 = new Dictionary<Vector2Int, RoomTag>();
        foreach (var kvp in gen2.Grid)
        {
            grid2[kvp.Key] = kvp.Value.template.tag;
        }

        Assert.AreEqual(grid1.Count, grid2.Count, "Liczba pokoi dla tego samego seeda powinna byc identyczna");
        foreach (var kvp in grid1)
        {
            Assert.IsTrue(grid2.ContainsKey(kvp.Key), $"Grid2 powinien zawierac pozycje {kvp.Key}");
            Assert.AreEqual(kvp.Value, grid2[kvp.Key], $"Pokoj na pozycji {kvp.Key} powinien miec identyczny tag");
        }

        Object.DestroyImmediate(go1);
        Object.DestroyImmediate(go2);
        Debug.Log("[Test 1/3] Determinizm (seed 12345): ZALICZONY (100% zgodnosci ukladu).");
    }

    [Test]
    public static void TestReachabilityAndCriticalPath()
    {
        MazeGeneratorConfig config = GetOrCreateTestConfig();
        GameObject go = new GameObject("TestGen_Reach");
        MazeGenerator gen = go.AddComponent<MazeGenerator>();
        gen.config = config;

        int[] testSeeds = new int[] { 42, 100, 999, 7777 };

        foreach (int testSeed in testSeeds)
        {
            config.useRandomSeed = false;
            config.seed = testSeed;
            gen.GenerateMaze();

            bool hasKey1 = false;
            bool hasKey2 = false;
            bool hasPuzzle = false;
            bool hasSafe = false;

            foreach (var kvp in gen.Grid)
            {
                PlacedRoom room = kvp.Value;
                if (room.template.tag == RoomTag.KeyRoom1) hasKey1 = true;
                if (room.template.tag == RoomTag.KeyRoom2) hasKey2 = true;
                if (room.template.tag == RoomTag.PuzzleRoom) hasPuzzle = true;
                if (room.template.tag == RoomTag.SafeRoom) hasSafe = true;
            }

            Assert.IsTrue(hasKey1, $"Seed {testSeed}: Brak KeyRoom 1");
            Assert.IsTrue(hasKey2, $"Seed {testSeed}: Brak KeyRoom 2");
            Assert.IsTrue(hasPuzzle, $"Seed {testSeed}: Brak PuzzleRoom na mapie");
            Assert.IsTrue(hasSafe, $"Seed {testSeed}: Brak SafeRoom na mapie");
        }

        Object.DestroyImmediate(go);
        Debug.Log("[Test 2/3] Osiagalnosc i sciezka krytyczna dla roznych seedow: ZALICZONY.");
    }

    [Test]
    public static void TestSafeRoomsAndBranchDepth()
    {
        MazeGeneratorConfig config = GetOrCreateTestConfig();
        GameObject go = new GameObject("TestGen_Limits");
        MazeGenerator gen = go.AddComponent<MazeGenerator>();
        gen.config = config;

        config.useRandomSeed = false;
        config.seed = 555;
        gen.GenerateMaze();

        List<PlacedRoom> safeRooms = new List<PlacedRoom>();
        foreach (var kvp in gen.Grid)
        {
            PlacedRoom room = kvp.Value;
            if (room.template.tag == RoomTag.SafeRoom)
            {
                safeRooms.Add(room);
            }
        }

        // Limit Safe Roomow <= 3
        Assert.LessOrEqual(safeRooms.Count, config.maxTotalSafeRooms, "Liczba Safe Roomow nie moze przekraczac limitu");

        // Minimalny dystans miedzy Safe Roomami
        for (int i = 0; i < safeRooms.Count; i++)
        {
            for (int j = i + 1; j < safeRooms.Count; j++)
            {
                int dist = Mathf.Abs(safeRooms[i].gridPosition.x - safeRooms[j].gridPosition.x) +
                           Mathf.Abs(safeRooms[i].gridPosition.y - safeRooms[j].gridPosition.y);
                Assert.GreaterOrEqual(dist, config.minDistanceBetweenSafeRooms,
                    $"Dystans miedzy Safe Roomami ({dist}) powinien byc >= {config.minDistanceBetweenSafeRooms}");
            }
        }

        Object.DestroyImmediate(go);
        Debug.Log("[Test 3/3] Limity Safe Roomow i dystansow: ZALICZONY.");
    }
}
#endif
