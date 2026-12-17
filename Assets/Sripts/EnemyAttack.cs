using UnityEngine;

public class EnemyAttack : MonoBehaviour
{
    [Header("Atak")]
    public float attackRange = 2.8f;
    public float attackDamage = 25f;
    public float attackCooldown = 1.5f;

    [Tooltip("Czy atakowac wylacznie w stanie poscigu (Chase)")]
    public bool onlyAttackInChase = true;

    [Header("Ochrona przed atakiem przez sciany")]
    public bool checkLineOfSight = true;
    public LayerMask obstacleMask = ~0;

    [Header("Ogluszenie po ataku")]
    [Tooltip("Czas trwania ogluszenia przeciwnika po udanym ataku (w sekundach)")]
    public float attackStunDuration = 2.5f;

    [Header("Blokada ataku podczas animacji gracza")]
    [Tooltip("Czy nie atakowac, gdy gracz jest w animacji (np. wspinaczka)")]
    public bool blockAttackDuringPlayerAnim = true;

    public bool IsStunned { get; private set; }

    private float lastAttackTime = -999f;
    private float stunEndTime = -1f;

    private PlayerHealth playerHealth;
    private Transform player;
    private ClimbController climbController;
    private EnemyStalker enemyStalker;

    void Start()
    {
        enemyStalker = GetComponent<EnemyStalker>();
        ResolvePlayerReferences();
    }

    private void ResolvePlayerReferences()
    {
        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                player = pc.transform;
            }
            else
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) player = playerObj.transform;
            }
        }

        if (player != null && playerHealth == null)
        {
            playerHealth = player.GetComponentInChildren<PlayerHealth>();
            if (playerHealth == null) playerHealth = player.GetComponentInParent<PlayerHealth>();
        }

        if (climbController == null)
        {
            climbController = player != null
                ? player.GetComponent<ClimbController>() ?? player.GetComponentInChildren<ClimbController>()
                : FindFirstObjectByType<ClimbController>();
        }
    }

    void Update()
    {
        if (IsStunned && Time.time >= stunEndTime)
            IsStunned = false;

        if (player == null || playerHealth == null)
        {
            ResolvePlayerReferences();
            if (player == null || playerHealth == null) return;
        }

        if (playerHealth.IsDead || IsStunned) return;

        // Atak tylko podczas poscigu (Chase)
        if (onlyAttackInChase && enemyStalker != null && enemyStalker.CurrentState != EnemyStalker.State.Chase)
            return;

        // Blokada ataku podczas animacji gracza
        if (blockAttackDuringPlayerAnim && climbController != null && climbController.IsClimbing)
            return;

        // Ochrona w SafeRoomie i MazeEndRoomie: brak ataku jesli gracz lub kot jest w ForbiddenZone
        if (IsInAnyForbiddenZone(player.position) || IsInAnyForbiddenZone(transform.position))
            return;

        Vector3 delta = player.position - transform.position;
        float horizontalDist = new Vector2(delta.x, delta.z).magnitude;
        float verticalDiff = Mathf.Abs(delta.y);

        if (horizontalDist <= attackRange && verticalDiff <= 2.2f && Time.time - lastAttackTime >= attackCooldown)
        {
            if (checkLineOfSight && !HasClearLineOfSight())
                return;

            lastAttackTime = Time.time;
            playerHealth.TakeDamage(attackDamage, transform.position);

            PlayerController pc = player.GetComponent<PlayerController>() ?? player.GetComponentInParent<PlayerController>();
            if (pc != null && !playerHealth.IsDead)
            {
                pc.ApplyHitImpact(transform.position);
            }

            IsStunned = true;
            stunEndTime = Time.time + attackStunDuration;
        }
    }

    private bool HasClearLineOfSight()
    {
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        Vector3 target = player.position + Vector3.up * 0.8f;
        Vector3 dir = target - origin;
        float dist = dir.magnitude;
        if (dist <= 0.05f) return true;

        RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist, obstacleMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (col.transform == player || col.transform.IsChildOf(player)) continue;
            return false;
        }

        return true;
    }

    private bool IsInAnyForbiddenZone(Vector3 point)
    {
        ForbiddenZone[] zones = FindObjectsByType<ForbiddenZone>(FindObjectsSortMode.None);
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] != null && zones[i].ContainsPoint(point))
                return true;
        }
        return false;
    }
}
