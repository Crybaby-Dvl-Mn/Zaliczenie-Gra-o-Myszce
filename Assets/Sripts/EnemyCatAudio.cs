using UnityEngine;
using UnityEngine.AI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Emiter audio dla kota:
/// - Kroki 3D: impactPlate_medium (patrol/szukanie) oraz impactPlate_heavy (Chase)
/// - Emiter Tension & Chase na kocie (czesc 1 gdy blisko, czesc 2 podczas poscigu)
/// - Heartbeat gracza narastajacy z bliskoscia kota, utrzymujacy sie w poscigu i powoli zanikajacy po zgubieniu.
/// </summary>
[RequireComponent(typeof(EnemyStalker))]
public class EnemyCatAudio : MonoBehaviour
{
    [Header("Kroki kota (3D)")]
    public AudioClip[] mediumStepClips;
    public AudioClip[] heavyStepClips;
    public float normalStepInterval = 0.50f;
    public float chaseStepInterval = 0.30f;
    [Range(0f, 1f)] public float normalStepVolume = 0.65f;
    [Range(0f, 1f)] public float chaseStepVolume = 0.90f;
    [Range(0f, 1f)] public float wallMuffleMultiplier = 0.20f;

    [Header("Muzyka na kocie (Tension / Chase)")]
    public AudioClip tensionClip;
    public AudioClip chaseClip;
    public float tensionStartDistance = 18f;
    [Range(0f, 1f)] public float tensionMaxVolume = 0.55f;
    [Range(0f, 1f)] public float chaseMaxVolume = 0.65f;
    public float musicFadeSpeed = 1.6f;

    [Header("Heartbeat gracza (2D)")]
    public AudioClip heartbeatClip;
    public float heartbeatStartDistance = 20f;
    [Range(0f, 1f)] public float heartbeatMaxVolume = 0.68f;
    public float heartbeatFadeInSpeed = 1.2f;
    public float heartbeatFadeOutSpeed = 0.24f;

    [Header("Echo krokow kota (rosnie z odlegloscia)")]
    public bool enableFootstepEcho = true;
    public float echoDelayMs = 190f;
    public float echoNearDistance = 4f;
    public float echoFarDistance = 24f;
    [Range(0f, 1f)] public float echoNearWetMix = 0.15f;
    [Range(0f, 1f)] public float echoFarWetMix = 0.75f;
    [Range(0f, 0.9f)] public float echoNearDecay = 0.25f;
    [Range(0f, 0.9f)] public float echoFarDecay = 0.55f;

    private EnemyStalker stalker;
    private EnemyAttack enemyAttack;
    private NavMeshAgent agent;
    private Transform player;
    private PlayerHealth playerHealth;

    private AudioSource footstepSource;
    private AudioEchoFilter footstepEchoFilter;
    private AudioSource tensionSource;
    private AudioSource chaseSource;
    private AudioSource heartbeatSource;

    private float stepTimer = 0f;
    private int lastStepIdx = -1;
    private float currentHeartbeatVol = 0f;
    private bool cachedHasLineOfSight = false;
    private float nextLosCheckTime = 0f;

    private void Awake()
    {
        stalker = GetComponent<EnemyStalker>();
        enemyAttack = GetComponent<EnemyAttack>();
        agent = GetComponent<NavMeshAgent>();

#if UNITY_EDITOR
        AutoLoadClipsInEditorIfMissing();
#endif
        SetupSources();
    }

    private void SetupSources()
    {
        // Dedykowany obiekt-dziecko dla krokow kota, aby AudioEchoFilter dzialal wylacznie na kroki
        Transform stepEmitterT = transform.Find("CatFootstepsEmitter");
        GameObject stepEmitterObj = stepEmitterT != null ? stepEmitterT.gameObject : new GameObject("CatFootstepsEmitter");
        if (stepEmitterT == null) stepEmitterObj.transform.SetParent(transform, false);

        footstepSource = stepEmitterObj.GetComponent<AudioSource>();
        if (footstepSource == null) footstepSource = stepEmitterObj.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;
        footstepSource.loop = false;
        footstepSource.spatialBlend = 1.0f;
        footstepSource.rolloffMode = AudioRolloffMode.Linear;
        footstepSource.minDistance = 2.5f;
        footstepSource.maxDistance = 26f;
        footstepSource.volume = 1f;

        if (enableFootstepEcho)
        {
            footstepEchoFilter = stepEmitterObj.GetComponent<AudioEchoFilter>();
            if (footstepEchoFilter == null) footstepEchoFilter = stepEmitterObj.AddComponent<AudioEchoFilter>();
            footstepEchoFilter.delay = echoDelayMs;
            footstepEchoFilter.decayRatio = echoNearDecay;
            footstepEchoFilter.dryMix = 1.0f;
            footstepEchoFilter.wetMix = echoNearWetMix;
        }

        tensionSource = CreateSource("CatTension", spatialBlend: 0.85f, loop: true, minDist: 3.0f, maxDist: 24f);
        chaseSource = CreateSource("CatChase", spatialBlend: 0.85f, loop: true, minDist: 3.0f, maxDist: 28f);
        heartbeatSource = CreateSource("PlayerHeartbeat", spatialBlend: 0f, loop: true, minDist: 1f, maxDist: 100f);

        if (tensionClip != null) tensionSource.clip = tensionClip;
        if (chaseClip != null) chaseSource.clip = chaseClip;
        if (heartbeatClip != null) heartbeatSource.clip = heartbeatClip;
    }

    private AudioSource CreateSource(string suffix, float spatialBlend, bool loop, float minDist, float maxDist)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = spatialBlend;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = minDist;
        src.maxDistance = maxDist;
        src.volume = loop ? 0f : 1f;
        return src;
    }

    private void Update()
    {
        if (Time.timeScale <= 0.01f)
        {
            SilenceLoopingSources(Time.unscaledDeltaTime * 3f);
            return;
        }

        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
            if (player == null) return;
        }
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();

        bool playerDead = playerHealth != null && playerHealth.IsDead;
        if (playerDead)
        {
            SilenceLoopingSources(Time.deltaTime * 1.5f);
            return;
        }

        if (Time.time >= nextLosCheckTime)
        {
            cachedHasLineOfSight = CheckLineOfSight();
            nextLosCheckTime = Time.time + 0.12f;
        }

        UpdateFootsteps();
        UpdateTensionAndChase();
        UpdateHeartbeat();
    }

    private void UpdateFootsteps()
    {
        if (enableFootstepEcho && footstepEchoFilter != null && player != null)
        {
            float dist = Vector3.Distance(transform.position, player.position);
            float t = Mathf.InverseLerp(echoNearDistance, echoFarDistance, dist);
            footstepEchoFilter.wetMix = Mathf.Lerp(echoNearWetMix, echoFarWetMix, t);
            footstepEchoFilter.decayRatio = Mathf.Lerp(echoNearDecay, echoFarDecay, t);
        }

        if (agent == null || !agent.enabled) return;
        if (enemyAttack != null && enemyAttack.IsStunned) return;

        float speed = agent.velocity.magnitude;
        if (speed < 0.4f)
        {
            stepTimer = Mathf.Min(stepTimer, 0.1f);
            return;
        }

        bool isChasing = stalker != null && stalker.CurrentState == EnemyStalker.State.Chase;
        float interval = isChasing ? chaseStepInterval : normalStepInterval;

        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            PlayCatStep(isChasing);
            stepTimer = interval;
        }
    }

    private void PlayCatStep(bool isChasing)
    {
        AudioClip[] clips = isChasing ? heavyStepClips : mediumStepClips;
        if (clips == null || clips.Length == 0 || footstepSource == null) return;

        int idx = Random.Range(0, clips.Length);
        if (clips.Length > 1 && idx == lastStepIdx) idx = (idx + 1) % clips.Length;
        lastStepIdx = idx;

        AudioClip clip = clips[idx];
        if (clip == null) return;

        float vol = isChasing ? chaseStepVolume : normalStepVolume;
        if (!isChasing && !cachedHasLineOfSight)
        {
            vol *= wallMuffleMultiplier;
        }

        footstepSource.pitch = isChasing ? Random.Range(0.92f, 1.05f) : Random.Range(0.95f, 1.08f);
        footstepSource.PlayOneShot(clip, vol);
    }

    private void UpdateTensionAndChase()
    {
        float dist = Vector3.Distance(transform.position, player.position);
        bool isChasing = stalker != null &&
            (stalker.CurrentState == EnemyStalker.State.Chase || stalker.CurrentState == EnemyStalker.State.ChaseWindup);

        float targetTension = 0f;
        float targetChase = 0f;

        if (isChasing)
        {
            targetChase = chaseMaxVolume;
        }
        else if (cachedHasLineOfSight && dist <= tensionStartDistance)
        {
            float proximity = Mathf.InverseLerp(tensionStartDistance, 4f, dist);
            targetTension = tensionMaxVolume * Mathf.Clamp01(0.35f + proximity * 0.65f);
        }

        if (tensionClip != null && tensionSource != null)
        {
            if (targetTension > 0.01f && !tensionSource.isPlaying)
            {
                tensionSource.clip = tensionClip;
                tensionSource.Play();
            }
            tensionSource.volume = Mathf.MoveTowards(tensionSource.volume, targetTension, musicFadeSpeed * Time.deltaTime);
            if (tensionSource.volume <= 0.002f && targetTension <= 0f && tensionSource.isPlaying)
            {
                tensionSource.Pause();
            }
        }

        if (chaseClip != null && chaseSource != null)
        {
            if (targetChase > 0.01f && !chaseSource.isPlaying)
            {
                chaseSource.clip = chaseClip;
                chaseSource.Play();
            }
            chaseSource.volume = Mathf.MoveTowards(chaseSource.volume, targetChase, musicFadeSpeed * Time.deltaTime);
            if (chaseSource.volume <= 0.002f && targetChase <= 0f && chaseSource.isPlaying)
            {
                chaseSource.Stop();
            }
        }
    }

    private void UpdateHeartbeat()
    {
        if (heartbeatClip == null || heartbeatSource == null) return;

        float dist = Vector3.Distance(transform.position, player.position);
        bool isChasing = stalker != null &&
            (stalker.CurrentState == EnemyStalker.State.Chase || stalker.CurrentState == EnemyStalker.State.ChaseWindup);

        float targetVol = 0f;
        float targetPitch = 1.0f;

        if (isChasing)
        {
            targetVol = heartbeatMaxVolume;
            targetPitch = 1.28f;
        }
        else if (cachedHasLineOfSight && dist <= heartbeatStartDistance)
        {
            float proximity = Mathf.InverseLerp(heartbeatStartDistance, 4.5f, dist);
            targetVol = heartbeatMaxVolume * 0.80f * proximity;
            targetPitch = Mathf.Lerp(0.95f, 1.22f, proximity);
        }

        // Szybciej narasta, ale po zgubieniu poscigu powoli zanika
        float speed = (targetVol > currentHeartbeatVol) ? heartbeatFadeInSpeed : heartbeatFadeOutSpeed;
        currentHeartbeatVol = Mathf.MoveTowards(currentHeartbeatVol, targetVol, speed * Time.deltaTime);

        if (currentHeartbeatVol > 0.005f && !heartbeatSource.isPlaying)
        {
            heartbeatSource.clip = heartbeatClip;
            heartbeatSource.Play();
        }
        else if (currentHeartbeatVol <= 0.002f && targetVol <= 0f && heartbeatSource.isPlaying)
        {
            heartbeatSource.Stop();
        }

        heartbeatSource.volume = currentHeartbeatVol;
        heartbeatSource.pitch = Mathf.Lerp(heartbeatSource.pitch, targetPitch, 2.5f * Time.deltaTime);
    }

    private void SilenceLoopingSources(float step)
    {
        if (tensionSource != null) tensionSource.volume = Mathf.MoveTowards(tensionSource.volume, 0f, step);
        if (chaseSource != null) chaseSource.volume = Mathf.MoveTowards(chaseSource.volume, 0f, step);
        if (heartbeatSource != null)
        {
            currentHeartbeatVol = Mathf.MoveTowards(currentHeartbeatVol, 0f, step);
            heartbeatSource.volume = currentHeartbeatVol;
        }
    }

    private bool CheckLineOfSight()
    {
        if (player == null) return false;

        Vector3 origin = player.position + Vector3.up * 1.1f;
        Vector3 target = transform.position + Vector3.up * 0.9f;
        Vector3 dir = target - origin;
        float dist = dir.magnitude;
        if (dist <= 0.1f) return true;

        RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.transform == player || col.transform.IsChildOf(player)) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            return false;
        }

        return true;
    }

#if UNITY_EDITOR
    public void AutoLoadClipsInEditorIfMissing()
    {
        if (mediumStepClips == null || mediumStepClips.Length == 0)
        {
            mediumStepClips = new AudioClip[5];
            for (int i = 0; i < 5; i++)
                mediumStepClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/impactPlate_medium_00{i}.ogg");
        }

        if (heavyStepClips == null || heavyStepClips.Length == 0)
        {
            heavyStepClips = new AudioClip[5];
            for (int i = 0; i < 5; i++)
                heavyStepClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/impactPlate_heavy_00{i}.ogg");
        }

        if (tensionClip == null)
            tensionClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/cat_tension.wav");
        if (chaseClip == null)
            chaseClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/cat_chase.wav");
        if (heartbeatClip == null)
            heartbeatClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/418866__name__heartbeat-loop.wav");
    }
#endif
}
