using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyTeleporter : MonoBehaviour
{
    [Header("Teleportacja")]
    [Tooltip("Jesli przeciwnik jest dalej niz to od gracza - teleportuj")]
    public float teleportTriggerDistance = 35f;
    [Tooltip("Na jaka odleglosc od gracza teleportowac (min)")]
    public float teleportMinDistance = 18f;
    [Tooltip("Na jaka odleglosc od gracza teleportowac (max)")]
    public float teleportMaxDistance = 25f;
    [Tooltip("Minimalna odleglosc od gracza, zeby nie pojawil sie tuz obok")]
    public float teleportSafetyDistance = 15f;

    [Header("Widocznosc")]
    [Tooltip("Kat stozka widzenia kamery, w ktorym przeciwnik nie moze sie pojawic")]
    public float cameraFovAngle = 70f;
    [Tooltip("Zasieg widzenia kamery (raycast)")]
    public float cameraSightRange = 60f;

    [Header("Proby")]
    public int maxAttempts = 10;

    [Header("Debug")]
    public bool debugLogs = false;

    private Transform player;
    private Camera playerCamera;
    private NavMeshAgent agent;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerCamera = Camera.main;
        }
    }

    void Update()
    {
        if (player == null) return;

        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > teleportTriggerDistance)
        {
            TryTeleport();
        }
    }

    void TryTeleport()
    {
        for (int i = 0; i < maxAttempts; i++)
        {
            Vector3 candidate = PickCandidate();

            if (candidate == Vector3.zero) continue;
            if (Vector3.Distance(candidate, player.position) < teleportSafetyDistance) continue;
            if (IsVisibleToPlayer(candidate)) continue;
            if (IsCandidateInForbiddenZone(candidate)) continue;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                Teleport(hit.position);
                return;
            }
        }

        if (debugLogs)
            Debug.Log("[Teleporter] Nie udalo sie znalezc miejsca - zostaje na miejscu");
    }

    Vector3 PickCandidate()
    {
        // Losowy kierunek i odleglosc od gracza
        float angle = Random.value * Mathf.PI * 2f;
        float dist = Random.Range(teleportMinDistance, teleportMaxDistance);

        Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        return player.position + dir * dist;
    }

    bool IsCandidateInForbiddenZone(Vector3 pos)
    {
        ForbiddenZone[] zones = FindObjectsByType<ForbiddenZone>(FindObjectsSortMode.None);
        foreach (var z in zones)
        {
            if (z != null && z.ContainsPoint(pos)) return true;
        }
        return false;
    }

    bool IsVisibleToPlayer(Vector3 pos)
    {
        if (playerCamera == null) return false;

        Vector3 camPos = playerCamera.transform.position;
        Vector3 camForward = playerCamera.transform.forward;

        // Wektor od kamery do pozycji
        Vector3 toPos = pos - camPos;

        // Sprawdz kat w stozku widzenia
        float angle = Vector3.Angle(camForward, toPos);
        if (angle > cameraFovAngle * 0.5f) return false; // poza stozkiem - niewidoczny

        // Raycast - czy nic nie zaslania
        if (Physics.Raycast(camPos, toPos.normalized, out RaycastHit hit, toPos.magnitude))
        {
            // Jesli trafil cos innego niz grunt - zasloniete
            if (hit.collider.gameObject != gameObject && hit.collider.gameObject.layer != LayerMask.NameToLayer("Ground"))
                return false;
        }

        // W zasiegu, w stozku, bez przeszkod - widoczny
        return true;
    }

    void Teleport(Vector3 pos)
    {
        agent.enabled = false;
        transform.position = pos;
        agent.enabled = true;

        if (debugLogs)
            Debug.Log($"[Teleporter] Teleport na {pos} | dystans od gracza: {Vector3.Distance(pos, player.position):F1}");
    }
}
