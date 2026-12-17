using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Odtwarza dzwieki krokow myszy na kamieniu (chód, bieg, kucanie) oraz szelest wslizgu.
/// Wykorzystuje podbity Pitch dla lekkich lapek i losowa wariacje miedzy próbkami.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerFootstepAudio : MonoBehaviour
{
    [Header("Klipy krokow i wslizgu")]
    public AudioClip[] stoneFootstepClips;
    public AudioClip[] slideClothClips;

    [Header("Odstepy miedzy krokami (sekundy)")]
    public float walkStepInterval = 0.42f;
    public float sprintStepInterval = 0.25f;
    public float crouchStepInterval = 0.58f;

    [Header("Glosnosc")]
    [Range(0f, 1f)] public float walkVolume = 0.36f;
    [Range(0f, 1f)] public float sprintVolume = 0.55f;
    [Range(0f, 1f)] public float crouchVolume = 0.18f;
    [Range(0f, 1f)] public float slideVolume = 0.48f;

    [Header("Pitch (efekt drobnych lapek na kamieniu)")]
    public Vector2 walkPitchRange = new Vector2(1.48f, 1.68f);
    public Vector2 sprintPitchRange = new Vector2(1.56f, 1.82f);
    public Vector2 crouchPitchRange = new Vector2(1.38f, 1.54f);

    [Header("Echo katakumb")]
    public bool enableEcho = true;
    public float echoDelayMs = 130f;
    public float echoDecayRatio = 0.25f;
    [Range(0f, 1f)] public float corridorEchoWetMix = 0.22f;
    [Range(0f, 1f)] public float safeRoomEchoWetMix = 0.06f;

    private PlayerController playerController;
    private CharacterController characterController;
    private ClimbController climbController;
    private PlayerHealth playerHealth;
    private AudioSource audioSource;
    private AudioEchoFilter echoFilter;
    private ForbiddenZone[] cachedZones;
    private float nextZoneCheckTime = 0f;

    private float stepTimer = 0f;
    private bool wasSliding = false;
    private int lastClipIndex = -1;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        characterController = GetComponent<CharacterController>();
        climbController = GetComponent<ClimbController>();
        playerHealth = GetComponent<PlayerHealth>() ?? GetComponentInChildren<PlayerHealth>();

        // Dedykowany obiekt-dziecko, aby AudioEchoFilter dzialal wylacznie na kroki gracza
        Transform emitterT = transform.Find("PlayerFootstepsEmitter");
        GameObject emitterObj;
        if (emitterT != null)
        {
            emitterObj = emitterT.gameObject;
        }
        else
        {
            emitterObj = new GameObject("PlayerFootstepsEmitter");
            emitterObj.transform.SetParent(transform, false);
        }

        audioSource = emitterObj.GetComponent<AudioSource>();
        if (audioSource == null) audioSource = emitterObj.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D dla wyraznych krokow gracza

        if (enableEcho)
        {
            echoFilter = emitterObj.GetComponent<AudioEchoFilter>();
            if (echoFilter == null) echoFilter = emitterObj.AddComponent<AudioEchoFilter>();
            echoFilter.delay = echoDelayMs;
            echoFilter.decayRatio = echoDecayRatio;
            echoFilter.dryMix = 1.0f;
            echoFilter.wetMix = corridorEchoWetMix;
        }

#if UNITY_EDITOR
        AutoLoadClipsInEditorIfMissing();
#endif
    }

    private void Update()
    {
        if (Time.timeScale <= 0.01f || playerController == null || characterController == null) return;
        if (playerHealth != null && playerHealth.IsDead) return;
        if (climbController != null && climbController.IsClimbing) return;
        if (playerController.IsSniffing) return;

        UpdateSafeRoomEchoDamping();

        // Szelest na start wslizgu
        if (playerController.IsSliding && !wasSliding)
        {
            PlaySlideSound();
        }
        wasSliding = playerController.IsSliding;

        if (playerController.IsSliding)
        {
            stepTimer = 0f;
            return;
        }

        if (!characterController.isGrounded) return;

        Vector3 horizVel = new Vector3(characterController.velocity.x, 0f, characterController.velocity.z);
        if (horizVel.magnitude < 0.5f)
        {
            // Pozwala na natychmiastowy pierwszy krok po ruszeniu
            stepTimer = Mathf.Min(stepTimer, 0.08f);
            return;
        }

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            float interval;
            float volume;
            Vector2 pitchRange;

            if (playerController.IsSprintActive)
            {
                interval = sprintStepInterval;
                volume = sprintVolume;
                pitchRange = sprintPitchRange;
            }
            else if (playerController.IsCrouching)
            {
                interval = crouchStepInterval;
                volume = crouchVolume;
                pitchRange = crouchPitchRange;
            }
            else
            {
                interval = walkStepInterval;
                volume = walkVolume;
                pitchRange = walkPitchRange;
            }

            PlayFootstep(volume, pitchRange);
            stepTimer = interval;
        }
    }

    private void PlayFootstep(float volume, Vector2 pitchRange)
    {
        if (stoneFootstepClips == null || stoneFootstepClips.Length == 0 || audioSource == null) return;

        int index = Random.Range(0, stoneFootstepClips.Length);
        if (stoneFootstepClips.Length > 1 && index == lastClipIndex)
        {
            index = (index + 1) % stoneFootstepClips.Length;
        }
        lastClipIndex = index;

        AudioClip clip = stoneFootstepClips[index];
        if (clip == null) return;

        audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        audioSource.PlayOneShot(clip, volume);
    }

    private void PlaySlideSound()
    {
        if (slideClothClips == null || slideClothClips.Length == 0 || audioSource == null) return;
        AudioClip clip = slideClothClips[Random.Range(0, slideClothClips.Length)];
        if (clip == null) return;

        audioSource.pitch = Random.Range(0.95f, 1.12f);
        audioSource.PlayOneShot(clip, slideVolume);
    }

    private void UpdateSafeRoomEchoDamping()
    {
        if (!enableEcho || echoFilter == null) return;

        if (Time.time >= nextZoneCheckTime)
        {
            cachedZones = FindObjectsByType<ForbiddenZone>(FindObjectsSortMode.None);
            nextZoneCheckTime = Time.time + 1.5f;
        }

        bool inSafeRoom = false;
        if (cachedZones != null)
        {
            for (int i = 0; i < cachedZones.Length; i++)
            {
                if (cachedZones[i] != null && cachedZones[i].ContainsPoint(transform.position))
                {
                    inSafeRoom = true;
                    break;
                }
            }
        }

        float targetWet = inSafeRoom ? safeRoomEchoWetMix : corridorEchoWetMix;
        echoFilter.wetMix = Mathf.Lerp(echoFilter.wetMix, targetWet, 5f * Time.deltaTime);
    }

#if UNITY_EDITOR
    public void AutoLoadClipsInEditorIfMissing()
    {
        if (stoneFootstepClips == null || stoneFootstepClips.Length == 0)
        {
            stoneFootstepClips = new AudioClip[5];
            for (int i = 0; i < 5; i++)
            {
                stoneFootstepClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/footstep_concrete_00{i}.ogg");
            }
        }

        if (slideClothClips == null || slideClothClips.Length == 0)
        {
            slideClothClips = new AudioClip[4];
            for (int i = 0; i < 4; i++)
            {
                slideClothClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/cloth{i + 1}.ogg");
            }
        }
    }
#endif
}
