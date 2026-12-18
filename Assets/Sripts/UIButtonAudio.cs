using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Centralny odtwarzacz dzwiekow hover (impactGlass_light_004) i klikniecia (impactBell_heavy_000) dla przyciskow UI.
/// Automatycznie przycina poczatkowa cisze klipu hover i laduje dane audio z wyprzedzeniem, aby usunac opoznienie.
/// </summary>
public class UIButtonAudio : MonoBehaviour
{
    private static UIButtonAudio instance;
    public static UIButtonAudio Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<UIButtonAudio>();
                if (instance == null)
                {
                    GameObject obj = new GameObject("UIButtonAudio");
                    instance = obj.AddComponent<UIButtonAudio>();
                }
            }
            return instance;
        }
    }

    [Header("Klipy przyciskow UI")]
    public AudioClip hoverClip;
    public AudioClip clickClip;

    [Header("Klipy notatnika, ekwipunku i notatek")]
    public AudioClip bookOpenClip;
    public AudioClip bookCloseClip;
    public AudioClip[] bookFlipClips;
    public AudioClip beltOpenClip;
    public AudioClip beltCloseClip;
    public AudioClip[] drawKnifeClips;
    public AudioClip cheesePickupClip;
    public AudioClip[] doorInsertClips;
    public AudioClip playerSquealClip;

    [Header("Glosnosc")]
    [Range(0f, 1f)] public float hoverVolume = 0.40f;
    [Range(0f, 1f)] public float clickVolume = 0.55f;
    [Range(0f, 1f)] public float bookVolume = 0.65f;
    [Range(0f, 1f)] public float beltVolume = 0.60f;
    [Range(0f, 1f)] public float drawKnifeVolume = 0.60f;
    [Range(0f, 1f)] public float cheesePickupVolume = 0.65f;
    [Range(0f, 1f)] public float doorInsertVolume = 0.72f;
    [Range(0f, 1f)] public float squealVolume = 0.75f;
    public float squealPitch = 1.22f;
    public float squealDuration = 1.0f;

    [Header("Przyciecie poczatkowej ciszy (sekundy)")]
    [Tooltip("Automatycznie wykryte lub reczne przesuniecie startu hoverClip, zeby wyeliminowac delay")]
    public float hoverStartTrimSeconds = -1f;

    private AudioSource hoverSource;
    private AudioSource clickSource;
    private AudioSource squealSource;
    private Coroutine squealRoutine;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        hoverSource = gameObject.AddComponent<AudioSource>();
        hoverSource.playOnAwake = false;
        hoverSource.spatialBlend = 0f;
        hoverSource.ignoreListenerPause = true;

        clickSource = gameObject.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.spatialBlend = 0f;
        clickSource.ignoreListenerPause = true;

        squealSource = gameObject.AddComponent<AudioSource>();
        squealSource.playOnAwake = false;
        squealSource.spatialBlend = 0f;
        squealSource.ignoreListenerPause = true;

#if UNITY_EDITOR
        AutoLoadClipsInEditorIfMissing();
#endif

        PrepareClips();
    }

    private void PrepareClips()
    {
        if (hoverClip != null)
        {
            if (hoverClip.loadState != AudioDataLoadState.Loaded)
                hoverClip.LoadAudioData();

            if (hoverStartTrimSeconds < 0f)
                hoverStartTrimSeconds = DetectLeadingSilenceSeconds(hoverClip, 0.015f);
        }

        if (clickClip != null && clickClip.loadState != AudioDataLoadState.Loaded)
        {
            clickClip.LoadAudioData();
        }
    }

    private static float DetectLeadingSilenceSeconds(AudioClip clip, float threshold)
    {
        if (clip == null || clip.samples <= 0 || clip.channels <= 0) return 0f;

        int maxFramesToScan = Mathf.Min(clip.samples, Mathf.RoundToInt(clip.frequency * 0.35f));
        if (maxFramesToScan <= 0) return 0f;

        float[] data = new float[maxFramesToScan * clip.channels];
        if (!clip.GetData(data, 0)) return 0f;

        int channels = clip.channels;
        for (int frame = 0; frame < maxFramesToScan; frame++)
        {
            for (int ch = 0; ch < channels; ch++)
            {
                if (Mathf.Abs(data[frame * channels + ch]) >= threshold)
                {
                    // Zostawiamy malutki 2ms margines przed pikiem, zeby nie uciac ataku
                    return Mathf.Max(0f, (frame / (float)clip.frequency) - 0.002f);
                }
            }
        }

        return 0f;
    }

    public void PlayHover()
    {
        if (hoverClip == null || hoverSource == null) return;

        hoverSource.Stop();
        hoverSource.clip = hoverClip;
        hoverSource.volume = hoverVolume;
        hoverSource.pitch = Random.Range(0.98f, 1.04f);

        float startTime = Mathf.Clamp(hoverStartTrimSeconds, 0f, Mathf.Max(0f, hoverClip.length - 0.02f));
        hoverSource.time = startTime;
        hoverSource.Play();
    }

    public void PlayClick()
    {
        if (clickClip == null || clickSource == null) return;
        clickSource.pitch = 1f;
        clickSource.PlayOneShot(clickClip, clickVolume);
    }

    public void PlayBookOpen()
    {
        if (bookOpenClip == null || clickSource == null) return;
        clickSource.pitch = 1f;
        clickSource.PlayOneShot(bookOpenClip, bookVolume);
    }

    public void PlayBookClose()
    {
        if (bookCloseClip == null || clickSource == null) return;
        clickSource.pitch = 1f;
        clickSource.PlayOneShot(bookCloseClip, bookVolume);
    }

    public void PlayBookFlip()
    {
        if (bookFlipClips == null || bookFlipClips.Length == 0 || clickSource == null) return;
        AudioClip clip = bookFlipClips[Random.Range(0, bookFlipClips.Length)];
        if (clip == null) return;
        clickSource.pitch = Random.Range(0.96f, 1.06f);
        clickSource.PlayOneShot(clip, bookVolume);
    }

    public void PlayBeltOpen()
    {
        if (beltOpenClip == null || clickSource == null) return;
        clickSource.pitch = 1f;
        clickSource.PlayOneShot(beltOpenClip, beltVolume);
    }

    public void PlayBeltClose()
    {
        if (beltCloseClip == null || clickSource == null) return;
        clickSource.pitch = 1f;
        clickSource.PlayOneShot(beltCloseClip, beltVolume);
    }

    public void PlayDrawKnife()
    {
        if (drawKnifeClips == null || drawKnifeClips.Length == 0 || clickSource == null) return;
        AudioClip clip = drawKnifeClips[Random.Range(0, drawKnifeClips.Length)];
        if (clip == null) return;
        clickSource.pitch = Random.Range(0.95f, 1.08f);
        clickSource.PlayOneShot(clip, drawKnifeVolume);
    }

    public void PlayCheesePickup()
    {
        if (cheesePickupClip == null || clickSource == null) return;
        clickSource.pitch = Random.Range(0.96f, 1.05f);
        clickSource.PlayOneShot(cheesePickupClip, cheesePickupVolume);
    }

    public void PlayDoorCheeseInsert()
    {
        if (doorInsertClips == null || doorInsertClips.Length == 0 || clickSource == null) return;
        AudioClip clip = doorInsertClips[Random.Range(0, doorInsertClips.Length)];
        if (clip == null) return;
        clickSource.pitch = Random.Range(0.95f, 1.05f);
        clickSource.PlayOneShot(clip, doorInsertVolume);
    }

    /// <summary>
    /// Odtwarza pierwsza sekunde pisku myszy (plastic packaging) z plynnych fade-outem.
    /// </summary>
    public void PlayPlayerSqueal()
    {
        if (playerSquealClip == null || squealSource == null) return;
        if (squealRoutine != null) StopCoroutine(squealRoutine);
        squealRoutine = StartCoroutine(PlaySquealCoroutine());
    }

    private System.Collections.IEnumerator PlaySquealCoroutine()
    {
        squealSource.Stop();
        squealSource.clip = playerSquealClip;
        squealSource.time = 0f;
        squealSource.pitch = squealPitch;
        squealSource.volume = squealVolume;
        squealSource.Play();

        float total = Mathf.Max(0.2f, squealDuration);
        float fadeStart = total * 0.55f;
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= fadeStart)
            {
                float fadeT = Mathf.Clamp01((elapsed - fadeStart) / Mathf.Max(0.05f, total - fadeStart));
                squealSource.volume = Mathf.Lerp(squealVolume, 0f, fadeT);
            }
            yield return null;
        }

        squealSource.Stop();
        squealSource.volume = squealVolume;
        squealRoutine = null;
    }

    /// <summary>
    /// Podpina dzwieki hover i klikniecia pod wszystkie przyciski Button w podanym obiekcie/Canvasie.
    /// </summary>
    public static void AttachAllIn(Transform root)
    {
        if (root == null) return;
        _ = Instance;

        Button[] buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null && buttons[i].GetComponent<UIButtonSoundHook>() == null)
            {
                buttons[i].gameObject.AddComponent<UIButtonSoundHook>();
            }
        }
    }

#if UNITY_EDITOR
    public void AutoLoadClipsInEditorIfMissing()
    {
        if (hoverClip == null)
        {
            hoverClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/impactGlass_light_004_trimmed.wav");
            if (hoverClip == null)
                hoverClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/impactGlass_light_004.ogg");
        }
        if (clickClip == null)
            clickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/impactBell_heavy_000.ogg");
        if (bookOpenClip == null)
        {
            bookOpenClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bookOpen_trimmed.wav");
            if (bookOpenClip == null)
                bookOpenClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bookOpen.ogg");
        }
        if (bookCloseClip == null)
        {
            bookCloseClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bookClose_trimmed.wav");
            if (bookCloseClip == null)
                bookCloseClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bookClose.ogg");
        }
        if (bookFlipClips == null || bookFlipClips.Length == 0)
        {
            bookFlipClips = new AudioClip[3];
            for (int i = 0; i < 3; i++)
            {
                bookFlipClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/bookFlip{i + 1}_trimmed.wav");
                if (bookFlipClips[i] == null)
                    bookFlipClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/bookFlip{i + 1}.ogg");
            }
        }
        if (beltOpenClip == null)
            beltOpenClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/beltHandle1.ogg");
        if (beltCloseClip == null)
            beltCloseClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/beltHandle2.ogg");
        if (drawKnifeClips == null || drawKnifeClips.Length == 0)
        {
            drawKnifeClips = new AudioClip[3];
            for (int i = 0; i < 3; i++)
                drawKnifeClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/drawKnife{i + 1}.ogg");
        }
        if (cheesePickupClip == null)
        {
            cheesePickupClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bookPlace1_trimmed.wav");
            if (cheesePickupClip == null)
                cheesePickupClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bookPlace1.ogg");
        }
        if (doorInsertClips == null || doorInsertClips.Length == 0)
        {
            doorInsertClips = new AudioClip[5];
            for (int i = 0; i < 5; i++)
                doorInsertClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/impactMetal_00{i}.ogg");
        }
        if (playerSquealClip == null)
        {
            playerSquealClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/140702__afleetingspeck__plastic-packaging-of-packaging-paper-squeaking.wav");
        }
    }
#endif
}

/// <summary>
/// Lekki hook na przycisku UI wykrywajacy najechanie myszka (PointerEnter) i klikniecie (PointerClick).
/// </summary>
public class UIButtonSoundHook : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    public bool playClickSound = true;
    private Button cachedButton;

    private void Awake()
    {
        cachedButton = GetComponent<Button>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (cachedButton != null && !cachedButton.IsInteractable()) return;
        UIButtonAudio.Instance.PlayHover();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!playClickSound) return;
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
        if (cachedButton != null && !cachedButton.IsInteractable()) return;
        UIButtonAudio.Instance.PlayClick();
    }
}
