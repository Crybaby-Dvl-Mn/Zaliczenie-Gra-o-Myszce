using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Odtwarza klimatyczne tlo dzwiekowe katakumb podczas rozgrywki:
/// - Przemyslowy/podziemny droning w petli
/// - Niska czestotliwosc "19 Hz ghost frequency" (lekko wzmacniana przy zagrożeniu)
/// Wycisza sie automatycznie w Main Menu i podczas pauzy (Time.timeScale == 0).
/// </summary>
public class CatacombsAmbience : MonoBehaviour
{
    [Header("Klipy tła")]
    public AudioClip droneClip;
    public AudioClip ghost19HzClip;

    [Header("Glosnosc podczas gameplayu")]
    [Range(0f, 1f)]
    public float droneVolume = 0.26f;
    [Range(0f, 1f)]
    public float ghost19HzBaseVolume = 0.20f;
    [Range(0f, 1f)]
    public float ghost19HzThreatVolume = 0.36f;
    public float fadeSpeed = 3.5f;

    private AudioSource droneSource;
    private AudioSource ghostSource;
    private RetroMainMenuUI mainMenu;
    private EnemyStalker[] enemies;
    private Transform player;

    private void Awake()
    {
#if UNITY_EDITOR
        AutoLoadClipsInEditorIfMissing();
#endif
        SetupAudioSources();
    }

    private void SetupAudioSources()
    {
        if (droneSource == null)
        {
            droneSource = gameObject.AddComponent<AudioSource>();
            droneSource.playOnAwake = false;
            droneSource.loop = true;
            droneSource.spatialBlend = 0f;
            droneSource.volume = 0f;
            droneSource.ignoreListenerPause = true;
        }

        if (ghostSource == null)
        {
            ghostSource = gameObject.AddComponent<AudioSource>();
            ghostSource.playOnAwake = false;
            ghostSource.loop = true;
            ghostSource.spatialBlend = 0f;
            ghostSource.volume = 0f;
            ghostSource.ignoreListenerPause = true;
        }

        if (droneClip != null && droneSource.clip != droneClip)
        {
            droneSource.clip = droneClip;
        }
        if (ghost19HzClip != null && ghostSource.clip != ghost19HzClip)
        {
            ghostSource.clip = ghost19HzClip;
        }
    }

    private void Update()
    {
        if (mainMenu == null) mainMenu = FindFirstObjectByType<RetroMainMenuUI>();
        bool menuActive = (mainMenu != null && mainMenu.IsMenuOrPauseActive) || Time.timeScale <= 0.01f;

        if (menuActive)
        {
            FadeOutSources();
            return;
        }

        if (droneClip != null && droneSource != null && !droneSource.isPlaying)
        {
            droneSource.clip = droneClip;
            droneSource.Play();
        }
        if (ghost19HzClip != null && ghostSource != null && !ghostSource.isPlaying)
        {
            ghostSource.clip = ghost19HzClip;
            ghostSource.Play();
        }

        float threatFactor = ComputeThreatFactor();
        float targetDrone = droneVolume;
        float targetGhost = Mathf.Lerp(ghost19HzBaseVolume, ghost19HzThreatVolume, threatFactor);

        if (droneSource != null)
            droneSource.volume = Mathf.MoveTowards(droneSource.volume, targetDrone, fadeSpeed * Time.unscaledDeltaTime);
        if (ghostSource != null)
            ghostSource.volume = Mathf.MoveTowards(ghostSource.volume, targetGhost, fadeSpeed * Time.unscaledDeltaTime);
    }

    private void FadeOutSources()
    {
        if (droneSource != null && droneSource.volume > 0.001f)
            droneSource.volume = Mathf.MoveTowards(droneSource.volume, 0f, fadeSpeed * 2f * Time.unscaledDeltaTime);
        if (ghostSource != null && ghostSource.volume > 0.001f)
            ghostSource.volume = Mathf.MoveTowards(ghostSource.volume, 0f, fadeSpeed * 2f * Time.unscaledDeltaTime);
    }

    private float ComputeThreatFactor()
    {
        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }
        if (player == null) return 0f;

        if (enemies == null || enemies.Length == 0)
            enemies = FindObjectsByType<EnemyStalker>(FindObjectsSortMode.None);

        float maxThreat = 0f;
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] == null) continue;
            if (enemies[i].CurrentState == EnemyStalker.State.Chase)
            {
                maxThreat = Mathf.Max(maxThreat, 1f);
                break;
            }

            float dist = Vector3.Distance(player.position, enemies[i].transform.position);
            if (dist < 18f)
            {
                maxThreat = Mathf.Max(maxThreat, Mathf.InverseLerp(18f, 6f, dist) * 0.7f);
            }
        }
        return maxThreat;
    }

#if UNITY_EDITOR
    public void AutoLoadClipsInEditorIfMissing()
    {
        if (droneClip == null)
            droneClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/883872__qvantor__industrial-hall-drone.wav");
        if (ghost19HzClip == null)
            ghost19HzClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/733439__audiomarauder__binaural-d-1947hz-d0-3894-d1.wav");
    }
#endif
}
