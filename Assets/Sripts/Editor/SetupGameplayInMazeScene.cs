#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

/// <summary>
/// Importuje i konfiguruje Myszke (Player), Kota (Enemy), Kamere TPP, HUD
/// oraz piecze NavMesh w scenie MazeTestScene, umozliwiajac natychmiastowy test gameplayu w labiryncie.
/// </summary>
public static class SetupGameplayInMazeScene
{
    [InitializeOnLoadMethod]
    private static void AutoImportOnLoad()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!System.IO.File.Exists("Assets/Prefabs/Gameplay/Player.prefab"))
            {
                ImportGameplayElements();
            }
        };
    }

    [MenuItem("Tools/Maze Generator/6. Importuj Myszke i Kota do MazeTestScene", false, 60)]
    public static void ImportGameplayElements()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[SetupGameplayInMazeScene] Wylacz tryb Play Mode w Unity przed wykonaniem importu!");
            return;
        }

        // 1. Zapisz obecna scene jesli potrzeba
        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

        // 2. Otworz MazeTestScene
        Scene mazeScene = EditorSceneManager.OpenScene("Assets/Scenes/MazeTestScene.unity", OpenSceneMode.Single);

        // 3. Otworz SampleScene addytywnie
        Scene sampleScene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);

        // Usun ewentualna stara kamere podgladowa z MazeTestScene
        GameObject oldCam = null;
        foreach (var root in mazeScene.GetRootGameObjects())
        {
            if (root.name == "Main Camera" && root.GetComponent<CameraRig>() == null)
            {
                oldCam = root;
                break;
            }
        }
        if (oldCam != null) Object.DestroyImmediate(oldCam);

        // Wyznacz pozycje startowa gracza w KeyRoom 1 oraz wroga w dalszym pokoju
        Vector3 playerSpawnPos = new Vector3(0f, 0.5f, 0f);
        Vector3 enemySpawnPos = new Vector3(30f, 0.5f, 30f);

        MazeGenerator generator = Object.FindFirstObjectByType<MazeGenerator>();
        if (generator != null)
        {
            float cellSize = generator.config != null ? generator.config.cellSize : 15f;
            foreach (var kvp in generator.Grid)
            {
                if (kvp.Value.template != null && kvp.Value.template.tag == RoomTag.KeyRoom1)
                {
                    playerSpawnPos = kvp.Value.GetWorldPosition(cellSize) + new Vector3(-5.5f, 1.1f, 0f);
                }
                else if (kvp.Value.template != null && (kvp.Value.template.tag == RoomTag.PuzzleRoom || kvp.Value.template.tag == RoomTag.KeyRoom2))
                {
                    enemySpawnPos = kvp.Value.GetWorldPosition(cellSize) + Vector3.up * 0.5f;
                }
            }
        }

        // Klonowanie obiektow z SampleScene do MazeTestScene
        GameObject clonedPlayer = null;
        GameObject clonedCam = null;
        GameObject clonedEnemy = null;
        GameObject clonedHUD = null;
        GameObject clonedVolume = null;
        GameObject clonedEvent = null;

        foreach (var root in sampleScene.GetRootGameObjects())
        {
            if (root.name == "Player")
            {
                clonedPlayer = Object.Instantiate(root);
                clonedPlayer.name = "Player";
                clonedPlayer.transform.position = playerSpawnPos;
                SceneManager.MoveGameObjectToScene(clonedPlayer, mazeScene);
            }
            else if (root.name == "Main Camera" && root.GetComponent<CameraRig>() != null)
            {
                clonedCam = Object.Instantiate(root);
                clonedCam.name = "Main Camera";
                clonedCam.transform.position = playerSpawnPos + new Vector3(0, 1.5f, -3f);
                SceneManager.MoveGameObjectToScene(clonedCam, mazeScene);
            }
            else if (root.name == "Enemy")
            {
                clonedEnemy = Object.Instantiate(root);
                clonedEnemy.name = "Enemy";
                clonedEnemy.transform.position = enemySpawnPos;
                SceneManager.MoveGameObjectToScene(clonedEnemy, mazeScene);
            }
            else if (root.name == "HUD")
            {
                clonedHUD = Object.Instantiate(root);
                clonedHUD.name = "HUD";
                SceneManager.MoveGameObjectToScene(clonedHUD, mazeScene);
            }
            else if (root.name == "Global Volume")
            {
                clonedVolume = Object.Instantiate(root);
                clonedVolume.name = "Global Volume";
                SceneManager.MoveGameObjectToScene(clonedVolume, mazeScene);
            }
            else if (root.name == "EventSystem")
            {
                clonedEvent = Object.Instantiate(root);
                clonedEvent.name = "EventSystem";
                SceneManager.MoveGameObjectToScene(clonedEvent, mazeScene);
            }
        }

        // Zamknij SampleScene bez modyfikacji
        EditorSceneManager.CloseScene(sampleScene, true);

        // Polaczenie referencji gracza i kamery TPP
        if (clonedPlayer != null && clonedCam != null)
        {
            CameraRig rig = clonedCam.GetComponent<CameraRig>();
            if (rig != null)
            {
                rig.player = clonedPlayer.transform;
                Transform anchor = clonedPlayer.transform.Find("CameraSprintAnchor");
                if (anchor != null) rig.cameraSprintAnchor = anchor;
                rig.cam = clonedCam.GetComponent<Camera>();
            }

            PlayerController pc = clonedPlayer.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.cameraTransform = clonedCam.transform;
                pc.cameraRig = rig;
            }
        }

        // Polaczenie referencji UI przeciwnika
        if (clonedHUD != null && clonedEnemy != null)
        {
            EnemyUI enemyUI = clonedHUD.GetComponentInChildren<EnemyUI>();
            if (enemyUI != null)
            {
                enemyUI.enemy = clonedEnemy.GetComponent<EnemyStalker>();
            }
        }

        // Polaczenie paska zdrowia i minimapy
        if (clonedPlayer != null && clonedHUD != null)
        {
            PlayerHealth health = clonedPlayer.GetComponent<PlayerHealth>();
            if (health != null)
            {
                Transform healthbarTransform = clonedHUD.transform.Find("Healthbar");
                if (healthbarTransform != null)
                {
                    health.healthBarObject = healthbarTransform.gameObject;
                }
            }

            if (clonedHUD.GetComponent<MazeMinimap>() == null)
            {
                clonedHUD.AddComponent<MazeMinimap>();
            }
            if (clonedHUD.GetComponent<CheeseManager>() == null)
            {
                clonedHUD.AddComponent<CheeseManager>();
            }
            if (clonedHUD.GetComponent<CrosshairAndInteractionUI>() == null)
            {
                clonedHUD.AddComponent<CrosshairAndInteractionUI>();
            }
            if (clonedHUD.GetComponent<CheeseSniffController>() == null)
            {
                clonedHUD.AddComponent<CheeseSniffController>();
            }
            if (clonedHUD.GetComponent<MinecraftInventoryUI>() == null)
            {
                clonedHUD.AddComponent<MinecraftInventoryUI>();
            }
            if (clonedHUD.GetComponent<PlayerHealthUI>() == null)
            {
                clonedHUD.AddComponent<PlayerHealthUI>();
            }
        }

        // Zapisz obiekty jako prefaby dla wygody gracza na przyszlosc
        EnsureGameplayPrefabs(clonedPlayer, clonedEnemy, clonedHUD);

        // 4. Pieczenie NavMesh dla kota na geometrii labiryntu
        if (generator != null)
        {
            NavMeshSurface navSurface = generator.GetComponent<NavMeshSurface>();
            if (navSurface == null)
            {
                navSurface = generator.gameObject.AddComponent<NavMeshSurface>();
            }
            navSurface.collectObjects = CollectObjects.All;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.BuildNavMesh();
            Debug.Log("[SetupGameplayInMazeScene] NavMesh dla kota zostal wygenerowany na siatce labiryntu.");
        }

        // Zapisz zaktualizowana scene
        EditorSceneManager.MarkSceneDirty(mazeScene);
        EditorSceneManager.SaveScene(mazeScene);
        AssetDatabase.SaveAssets();

        Debug.Log("[SetupGameplayInMazeScene] SUKCES! Myszka (Player), Kot (Enemy), Kamera TPP, HUD oraz NavMesh zostaly zaimportowane do MazeTestScene.");
    }

    private static void EnsureGameplayPrefabs(GameObject player, GameObject enemy, GameObject hud)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Gameplay"))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            AssetDatabase.CreateFolder("Assets/Prefabs", "Gameplay");
        }

        if (player != null && !System.IO.File.Exists("Assets/Prefabs/Gameplay/Player.prefab"))
            PrefabUtility.SaveAsPrefabAsset(player, "Assets/Prefabs/Gameplay/Player.prefab");

        if (enemy != null && !System.IO.File.Exists("Assets/Prefabs/Gameplay/EnemyCat.prefab"))
            PrefabUtility.SaveAsPrefabAsset(enemy, "Assets/Prefabs/Gameplay/EnemyCat.prefab");

        if (hud != null && !System.IO.File.Exists("Assets/Prefabs/Gameplay/GameHUD.prefab"))
            PrefabUtility.SaveAsPrefabAsset(hud, "Assets/Prefabs/Gameplay/GameHUD.prefab");
    }
}
#endif
