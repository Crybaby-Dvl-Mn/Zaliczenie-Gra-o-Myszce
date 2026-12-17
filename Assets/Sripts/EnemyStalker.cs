using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyStalker : MonoBehaviour
{
    [Header("Patrol - strefy wokol gracza")]
    public float patrolRadius = 25f;
    public float wanderRadius = 20f;
    public float wanderMinDistance = 8f;
    public float patrolSpeed = 2f;
    public float patrolWaitTime = 2f;

    [Header("Sluch")]
    public float hearingRadius = 15f;
    public float investigateTimeLight = 5f;
    public float investigateTimeLoud = 3f;

    [Header("Zapach / wyczucie")]
    public float smellRadius = 8f;
    [Tooltip("Mnoznik zasiegu wechu gdy gracz kuca (np. 0.45 = zasieg spada do ~3.6m, umozliwiajac ciche skradanie sie)")]
    public float crouchSmellMultiplier = 0.45f;
    [Tooltip("Co ile sekund potwor odswieza trop wechowy (zamiast ciaglego radaru co klatke)")]
    public float smellInterval = 2.0f;

    [Header("Poscig i gubienie sladu")]
    public float chaseRadius = 6f;
    public float chaseSpeed = 5.5f;
    public float chaseGiveUpRadius = 20f;

    [Header("Opoznienie wejscia w Chase (przygotowanie do szarzy)")]
    public float chaseWindupTime = 1.5f;

    [Header("Predkosci - investigate")]
    public float investigateWalkSpeed = 2.5f;
    public float investigateRunSpeed = 5f;

    [Header("Strefy zakazane")]
    public float forbiddenZoneMargin = 1.5f;

    [Header("Spowolnienie podczas animacji gracza")]
    public float playerAnimSlowMultiplier = 0.3f;

    private NavMeshAgent agent;
    private Transform player;
    private PlayerController playerController;
    private PlayerHealth playerHealth;
    private ClimbController climbController;
    private EnemyAttack enemyAttack;
    private List<ForbiddenZone> forbiddenZones = new List<ForbiddenZone>();

    public enum State { Patrol, Investigate, Chase, ChaseWindup, Search, BlockedByZone }
    public State CurrentState { get; private set; } = State.Patrol;

    private Vector3 lastKnownPlayerPos;
    private float stateTimer;
    private float investigateDuration;
    private Vector3 investigateTarget;
    private float currentInvestigateSpeed = 2.5f;

    private float chaseWindupTimer;
    private float smellTimer;
    private float chaseLostTimer;

    // Zmienne dla aktywnego stanu Search (rozgladanie sie)
    private float searchLookTimer;
    private int searchLookPhase;
    private Quaternion searchStartRotation;

    // Tymczasowe spowolnienie (np. po teleporcie przez Climbable / TeleportPoint)
    private float tempSlowTimer = 0f;
    private float tempSlowMultiplier = 1f;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        enemyAttack = GetComponent<EnemyAttack>();
        if (GetComponent<EnemyCatAudio>() == null)
        {
            gameObject.AddComponent<EnemyCatAudio>();
        }

        if (agent != null)
        {
            // Bezpieczny dystans zatrzymania, aby wróg nie próbował wejść w środek gracza / wbić się w ścianę
            agent.stoppingDistance = 1.3f;
        }

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerController = playerObj.GetComponent<PlayerController>();
            climbController = playerObj.GetComponent<ClimbController>();
        }

        RefreshForbiddenZones();

        if (GetComponent<EnemyRedStain>() == null)
        {
            gameObject.AddComponent<EnemyRedStain>();
        }

        agent.speed = patrolSpeed;
        PickNextPatrolTarget();
    }

    /// <summary>
    /// Odswieza liste stref zakazanych (np. po wygenerowaniu nowego labiryntu).
    /// </summary>
    public void RefreshForbiddenZones()
    {
        forbiddenZones.Clear();
        forbiddenZones.AddRange(FindObjectsByType<ForbiddenZone>(FindObjectsSortMode.None));

        var teleporter = GetComponent<EnemyTeleporter>();
        if (teleporter != null)
        {
            teleporter.RefreshZones();
        }
    }

    /// <summary>
    /// Bezpiecznie przenosi przeciwnika na nowa pozycje na NavMeshu.
    /// </summary>
    private void HandleDeadPlayerBehavior()
    {
        CurrentState = State.Patrol;
        if (agent == null || !agent.enabled) return;

        Vector3 delta = player.position - transform.position;
        delta.y = 0f;
        float distXZ = delta.magnitude;

        if (distXZ > 1.75f && !IsPointInAnyZone(player.position))
        {
            agent.speed = patrolSpeed * 0.9f;
            agent.stoppingDistance = 1.65f;
            agent.SetDestination(player.position);
        }
        else
        {
            if (agent.hasPath) agent.ResetPath();
            agent.velocity = Vector3.zero;

            if (delta.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(delta.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 4f);
            }
        }
    }

    public void WarpTo(Vector3 position)
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (agent == null) return;

        if (NavMesh.SamplePosition(position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
        }
        else
        {
            agent.enabled = false;
            transform.position = position;
            agent.enabled = true;
        }
    }

    void Update()
    {
        if (player == null) return;

        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null && playerHealth.IsDead)
        {
            HandleDeadPlayerBehavior();
            return;
        }

        // Odliczanie tymczasowego spowolnienia
        if (tempSlowTimer > 0f)
        {
            tempSlowTimer -= Time.deltaTime;
            if (tempSlowTimer <= 0f)
                tempSlowMultiplier = 1f;
        }

        if (enemyAttack != null && enemyAttack.IsStunned)
        {
            if (agent.hasPath) agent.ResetPath();
            return;
        }

        float distToPlayer = Vector3.Distance(transform.position, player.position);

        ApplySpeedMultiplier();

        bool playerInForbidden = IsPointInAnyZone(player.position);

        // Obsluga stref zakazanych (bezpiecznych norek gracza)
        if (playerInForbidden)
        {
            if (CurrentState == State.Chase || CurrentState == State.ChaseWindup || CurrentState == State.Investigate)
            {
                CurrentState = State.BlockedByZone;
                stateTimer = 0f;
                if (agent.hasPath) agent.ResetPath();
            }
            else if (CurrentState == State.Patrol)
            {
                if (agent.hasPath && IsPointInAnyZone(agent.destination))
                {
                    if (agent.hasPath) agent.ResetPath();
                    stateTimer = 0f;
                    PickNextPatrolTarget();
                }
            }

            if (CurrentState == State.BlockedByZone)
            {
                UpdateBlockedByZone();
                return;
            }
        }
        else
        {
            if (CurrentState == State.BlockedByZone)
            {
                CurrentState = State.Patrol;
                stateTimer = 0f;
                PickNextPatrolTarget();
            }
        }

        // Wejscie w pościg (ChaseWindup), gdy gracz podejdzie zbyt blisko (chaseRadius)
        if (!playerInForbidden && distToPlayer <= chaseRadius &&
            CurrentState != State.Chase && CurrentState != State.ChaseWindup)
        {
            EnterChaseWindup();
        }

        // Ulepszony wech: odswiezany co interwal, z redukcja zasiegu gdy gracz kuca
        HandleSmellDetection(distToPlayer, playerInForbidden);

        switch (CurrentState)
        {
            case State.Patrol: UpdatePatrol(); break;
            case State.Investigate: UpdateInvestigate(); break;
            case State.Chase: UpdateChase(); break;
            case State.ChaseWindup: UpdateChaseWindup(); break;
            case State.Search: UpdateSearch(); break;
            case State.BlockedByZone: UpdateBlockedByZone(); break;
        }
    }

    void HandleSmellDetection(float distToPlayer, bool playerInForbidden)
    {
        if (playerInForbidden) return;
        if (CurrentState == State.Chase || CurrentState == State.ChaseWindup) return;

        smellTimer += Time.deltaTime;
        if (smellTimer >= smellInterval)
        {
            smellTimer = 0f;

            // Kucanie zmniejsza wydzielany zapach / szelest
            float currentSmellRange = (playerController != null && playerController.IsCrouching)
                ? smellRadius * crouchSmellMultiplier
                : smellRadius;

            if (distToPlayer <= currentSmellRange)
            {
                lastKnownPlayerPos = player.position;
                if (CurrentState != State.Investigate || Vector3.Distance(investigateTarget, player.position) > 2f)
                {
                    EnterInvestigate(player.position, investigateTimeLight, investigateWalkSpeed);
                }
            }
        }
    }

    // --- PUBLICZNE METODY DLA TeleportPoint ---

    public void TeleportTo(Vector3 position)
    {
        if (agent == null) return;

        agent.enabled = false;
        transform.position = position;
        agent.enabled = true;

        // Po teleporcie - kontynuuj poscig
        if (CurrentState == State.Chase || CurrentState == State.ChaseWindup)
            agent.SetDestination(player.position);
    }

    public void ApplyTemporarySlow(float duration, float multiplier)
    {
        tempSlowTimer = duration;
        tempSlowMultiplier = multiplier;
    }

    // --- CHASE WINDUP ---

    void EnterChaseWindup()
    {
        CurrentState = State.ChaseWindup;
        chaseWindupTimer = chaseWindupTime;
        if (agent.hasPath) agent.ResetPath();
    }

    void UpdateChaseWindup()
    {
        chaseWindupTimer -= Time.deltaTime;

        Vector3 lookTarget = new Vector3(player.position.x, transform.position.y, player.position.z);
        if (lookTarget != transform.position)
        {
            Quaternion lookRot = Quaternion.LookRotation(lookTarget - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 8f * Time.deltaTime);
        }

        if (chaseWindupTimer <= 0f)
        {
            CurrentState = State.Chase;
            chaseLostTimer = 0f;
        }
    }

    // --- CHASE ---

    void UpdateChase()
    {
        if (IsPointInAnyZone(player.position))
        {
            CurrentState = State.BlockedByZone;
            stateTimer = 0f;
            if (agent.hasPath) agent.ResetPath();
            return;
        }

        float dist = Vector3.Distance(transform.position, player.position);

        if (dist > chaseGiveUpRadius)
        {
            EnterSearch();
            return;
        }

        // Sprawdz czy potwor widzi gracza lub slyszy jego glosny bieg
        bool hasContact = HasContactWithPlayer(dist);

        if (hasContact)
        {
            lastKnownPlayerPos = player.position;
            agent.SetDestination(player.position);
            chaseLostTimer = 0f;
        }
        else
        {
            // Gracz zniknal za sciana i nie biega - potwor biegnie do ostatniego widzianego punktu
            chaseLostTimer += Time.deltaTime;
            agent.SetDestination(lastKnownPlayerPos);

            // Gdy potwor dobiegl do ostatniego miejsca, a gracza nie widac -> przechodzi w aktywne szukanie
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
            {
                EnterSearch();
            }
        }
    }

    bool HasContactWithPlayer(float distToPlayer)
    {
        // 1. Zawsze kontakt na bardzo bliskim dystansie (oddech / dotyk)
        if (distToPlayer <= 2.5f) return true;

        // 2. Gracz glosno biegnie - potwor go doskonale slyszy
        if (playerController != null && playerController.IsSprintActive) return true;

        // 3. Prosta linia wzroku bez scian (Raycast)
        Vector3 eyePos = transform.position + Vector3.up * 1.5f;
        Vector3 targetPos = player.position + Vector3.up * 1.0f;
        Vector3 dir = targetPos - eyePos;

        if (Physics.Raycast(eyePos, dir.normalized, out RaycastHit hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.gameObject != player.gameObject && !hit.collider.transform.IsChildOf(player))
            {
                // Przeszkoda zaslania gracza
                return false;
            }
        }

        return true;
    }

    // --- SEARCH ---

    void EnterSearch()
    {
        CurrentState = State.Search;
        stateTimer = 0f;
        searchLookTimer = 0f;
        searchLookPhase = 0;
        searchStartRotation = transform.rotation;
        agent.SetDestination(lastKnownPlayerPos);
    }

    void UpdateSearch()
    {
        // Dopoki dochodzi do miejsca szukania - niech idzie
        if (agent.pathPending || agent.remainingDistance > agent.stoppingDistance + 0.2f)
            return;

        stateTimer += Time.deltaTime;
        searchLookTimer += Time.deltaTime;

        // Plynne rozgladanie sie i weszenie w lewo/prawo (zamiast stania jak kolek)
        float angleOffset = Mathf.Sin(searchLookTimer * 2.5f) * 45f;
        transform.rotation = searchStartRotation * Quaternion.Euler(0f, angleOffset, 0f);

        // Faza 2: Po 2.5s rozgladania sprobuj sprawdzic pobliski punkt
        if (searchLookPhase == 0 && stateTimer >= 2.5f)
        {
            searchLookPhase = 1;
            Vector2 randCircle = Random.insideUnitCircle * 4f;
            Vector3 inspectNear = lastKnownPlayerPos + new Vector3(randCircle.x, 0f, randCircle.y);
            if (NavMesh.SamplePosition(inspectNear, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                searchStartRotation = Quaternion.LookRotation((hit.position - transform.position).normalized);
            }
        }

        if (stateTimer >= investigateTimeLight)
        {
            CurrentState = State.Patrol;
            stateTimer = 0f;
            PickNextPatrolTarget();
        }
    }

    // --- BLOCKED BY ZONE ---

    void UpdateBlockedByZone()
    {
        // Potwor stoi przed granica nory i obserwuje gracza, nie zamierajac w bezruchu
        Vector3 dirToPlayer = player.position - transform.position;
        dirToPlayer.y = 0f;
        if (dirToPlayer.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dirToPlayer);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 3f * Time.deltaTime);
        }

        stateTimer += Time.deltaTime;
        // Po 3.5s czekania potwor rezygnuje i wraca do patrolowania terenu wokol nory
        if (stateTimer >= 3.5f)
        {
            CurrentState = State.Patrol;
            stateTimer = 0f;
            PickNextPatrolTarget();
        }
    }

    // --- INVESTIGATE ---

    public void HearNoise(Vector3 noisePos, bool loud)
    {
        if (CurrentState == State.Chase || CurrentState == State.ChaseWindup || CurrentState == State.BlockedByZone) return;
        if (enemyAttack != null && enemyAttack.IsStunned) return;
        if (Vector3.Distance(transform.position, noisePos) > hearingRadius) return;
        if (IsPointInAnyZone(noisePos)) return;

        lastKnownPlayerPos = noisePos;
        EnterInvestigate(noisePos, loud ? investigateTimeLoud : investigateTimeLight,
                        loud ? investigateRunSpeed : investigateWalkSpeed);
    }

    /// <summary>
    /// Wabik (np. rzucony kamyczek): kot biegnie w to miejsce z pelna predkoscia poscigu,
    /// jakby cos gonil, i slucha z wiekszej odleglosci niz zwykly krok.
    /// </summary>
    public void HearDecoyNoise(Vector3 noisePos, float maxDistance)
    {
        if (CurrentState == State.Chase || CurrentState == State.ChaseWindup || CurrentState == State.BlockedByZone) return;
        if (enemyAttack != null && enemyAttack.IsStunned) return;
        if (Vector3.Distance(transform.position, noisePos) > maxDistance) return;
        if (IsPointInAnyZone(noisePos)) return;

        lastKnownPlayerPos = noisePos;
        EnterInvestigate(noisePos, investigateTimeLoud, chaseSpeed);
    }

    void EnterInvestigate(Vector3 target, float duration, float speed)
    {
        CurrentState = State.Investigate;
        stateTimer = 0f;
        investigateTarget = target;
        investigateDuration = duration;
        currentInvestigateSpeed = speed;

        Vector3 safeTarget = target;
        if (IsPointInAnyZone(target))
            safeTarget = FindSafePointOutsideZones(target);

        if (NavMesh.SamplePosition(safeTarget, out NavMeshHit navHit, 4f, NavMesh.AllAreas))
            safeTarget = navHit.position;

        agent.SetDestination(safeTarget);
    }

    Vector3 FindSafePointOutsideZones(Vector3 inside)
    {
        Vector3 dir = (transform.position - player.position).normalized;
        for (int i = 1; i <= 10; i++)
        {
            Vector3 candidate = inside + dir * (i * 0.5f);
            if (!IsPointInAnyZone(candidate) && NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1f, NavMesh.AllAreas))
                return hit.position;
        }
        return transform.position;
    }

    void UpdateInvestigate()
    {
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            stateTimer += Time.deltaTime;
            if (stateTimer >= investigateDuration)
            {
                CurrentState = State.Patrol;
                stateTimer = 0f;
                PickNextPatrolTarget();
            }
        }
    }

    // --- PATROL ---

    void UpdatePatrol()
    {
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            stateTimer += Time.deltaTime;
            if (stateTimer >= patrolWaitTime)
            {
                stateTimer = 0f;
                PickNextPatrolTarget();
            }
        }
    }

    void PickNextPatrolTarget()
    {
        PatrolPoint[] allPoints = FindObjectsByType<PatrolPoint>(FindObjectsSortMode.None);
        List<PatrolPoint> valid = new List<PatrolPoint>();

        foreach (var p in allPoints)
        {
            if (Vector3.Distance(p.transform.position, player.position) <= patrolRadius
                && !IsPointInAnyZone(p.transform.position))
            {
                valid.Add(p);
            }
        }

        if (valid.Count > 0)
        {
            PatrolPoint chosen = PickWeighted(valid);
            agent.SetDestination(chosen.transform.position);
            return;
        }

        // Jesli brak PatrolPointow, wybierz losowy pokoj z wygenerowanego labiryntu (poza SafeRoomem)
        MazeGenerator mazeGen = FindFirstObjectByType<MazeGenerator>();
        if (mazeGen != null && mazeGen.config != null && mazeGen.UniqueRooms != null && mazeGen.UniqueRooms.Count > 0)
        {
            float gridStep = mazeGen.config.GetGridStep();
            List<Vector3> roomTargets = new List<Vector3>();

            for (int i = 0; i < mazeGen.UniqueRooms.Count; i++)
            {
                PlacedRoom r = mazeGen.UniqueRooms[i];
                if (r.template != null && r.template.tag == RoomTag.SafeRoom) continue;
                Vector3 center = r.GetWorldPosition(gridStep);
                if (IsPointInAnyZone(center)) continue;
                if (Vector3.Distance(center, player.position) <= patrolRadius * 1.5f)
                {
                    roomTargets.Add(center);
                }
            }

            if (roomTargets.Count > 0)
            {
                Vector3 targetCenter = roomTargets[Random.Range(0, roomTargets.Count)];
                if (NavMesh.SamplePosition(targetCenter, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                    return;
                }
            }
        }

        PickWanderTarget();
    }

    PatrolPoint PickWeighted(List<PatrolPoint> points)
    {
        float total = 0f;
        foreach (var p in points) total += p.weight;
        float r = Random.value * total;
        float acc = 0f;
        foreach (var p in points)
        {
            acc += p.weight;
            if (r <= acc) return p;
        }
        return points[points.Count - 1];
    }

    void PickWanderTarget()
    {
        for (int i = 0; i < 10; i++)
        {
            Vector2 rand = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = player.position + new Vector3(rand.x, 0f, rand.y);

            if (Vector3.Distance(candidate, player.position) < wanderMinDistance) continue;
            if (IsPointInAnyZone(candidate)) continue;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
        if (agent.hasPath) agent.ResetPath();
    }

    // --- SPOWOLNIENIE ---

    void ApplySpeedMultiplier()
    {
        float mult = 1f;

        if (climbController != null && climbController.IsClimbing)
            mult *= playerAnimSlowMultiplier;

        // Zastosuj tymczasowe spowolnienie (np. z TeleportPoint)
        mult *= tempSlowMultiplier;

        float baseSpeed = patrolSpeed;
        switch (CurrentState)
        {
            case State.Patrol: baseSpeed = patrolSpeed; break;
            case State.Investigate: baseSpeed = currentInvestigateSpeed; break;
            case State.Chase: baseSpeed = chaseSpeed; break;
            case State.ChaseWindup: baseSpeed = 0f; break;
            case State.Search: baseSpeed = investigateWalkSpeed; break;
        }

        agent.speed = baseSpeed * mult;
    }

    // --- STREFY ---

    bool IsPointInAnyZone(Vector3 point)
    {
        foreach (var zone in forbiddenZones)
            if (zone != null && zone.ContainsPoint(point))
                return true;
        return false;
    }
}
