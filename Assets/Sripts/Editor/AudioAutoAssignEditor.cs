using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatycznie podpina klipy audio do Player.prefab oraz EnemyCat.prefab,
/// dzieki czemu referencje sa zapisane w prefabach bez recznego przeciagania w Inspectorze.
/// </summary>
[InitializeOnLoad]
public static class AudioAutoAssignEditor
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Player.prefab";
    private const string EnemyCatPrefabPath = "Assets/Prefabs/Gameplay/EnemyCat.prefab";

    static AudioAutoAssignEditor()
    {
        EditorApplication.delayCall += EnsurePrefabsAudio;
    }

    private static void EnsurePrefabsAudio()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        EnsurePlayerPrefabAudio();
        EnsureEnemyPrefabAudio();
    }

    private static void EnsurePlayerPrefabAudio()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefab == null) return;

        PlayerFootstepAudio existing = prefab.GetComponent<PlayerFootstepAudio>();
        if (existing != null && existing.stoneFootstepClips != null && existing.stoneFootstepClips.Length >= 5)
            return;

        AssignAudioToPlayerPrefab();
    }

    private static void EnsureEnemyPrefabAudio()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyCatPrefabPath);
        if (prefab == null) return;

        EnemyCatAudio existing = prefab.GetComponent<EnemyCatAudio>();
        if (existing != null && existing.tensionClip != null && existing.chaseClip != null && existing.heartbeatClip != null)
            return;

        AssignAudioToEnemyPrefab();
    }

    [MenuItem("Tools/Audio/Assign Catacombs Audio")]
    public static void AssignAllPrefabsAudio()
    {
        AssignAudioToPlayerPrefab();
        AssignAudioToEnemyPrefab();
    }

    public static void AssignAudioToPlayerPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        if (root == null) return;

        PlayerFootstepAudio footsteps = root.GetComponent<PlayerFootstepAudio>();
        if (footsteps == null)
        {
            footsteps = root.AddComponent<PlayerFootstepAudio>();
        }
        footsteps.AutoLoadClipsInEditorIfMissing();

        PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[AudioAutoAssignEditor] Podpieto dzwieki krokow i wslizgu do Player.prefab.");
    }

    public static void AssignAudioToEnemyPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(EnemyCatPrefabPath);
        if (root == null) return;

        EnemyCatAudio catAudio = root.GetComponent<EnemyCatAudio>();
        if (catAudio == null)
        {
            catAudio = root.AddComponent<EnemyCatAudio>();
        }
        catAudio.AutoLoadClipsInEditorIfMissing();

        PrefabUtility.SaveAsPrefabAsset(root, EnemyCatPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[AudioAutoAssignEditor] Podpieto dzwieki kota (kroki, tension/chase, heartbeat) do EnemyCat.prefab.");
    }
}
