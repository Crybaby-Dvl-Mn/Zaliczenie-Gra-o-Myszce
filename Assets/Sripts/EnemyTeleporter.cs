using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyTeleporter : MonoBehaviour
{
    [Header("Teleportacja")]
    [Tooltip("Jesli przeciwnik jest dalej niz to od gracza - teleportuj")]
    public float teleportTriggerDistance = 60f;
    [Tooltip("Na jaka odleglosc od gracza teleportowac (min)")]
    public float teleportMinDistance = 25f;
    [Tooltip("Na jaka odleglosc od gracza teleportowac (max)")]
    public float teleportMaxDistance = 40f;
    [Tooltip("Minimalna odleglosc od gracza, zeby nie pojawil sie tuz obok")]
    public float teleportSafetyDistance = 22f;

    [Header("Widocznosc i bezpieczenstwo")]
    [Tooltip("Dodatkowy kat zapasu poza kadrem kamery (w stopniach)")]
    public float extraVisibilityMarginAngle = 15f;
    [Tooltip("Wysokosc modelu kota do testow widocznosci (stopy, tulow, glowa)")]
    public float enemyHeight = 5.4f;
    [Tooltip("Czy blokowac teleportacje podczas aktywnego poscigu")]
    public bool dontTeleportDuringChase = true;

    [Header("Proby i Cooldown")]
    public int maxAttempts = 15;
    public float attemptCooldown = 1.5f;

    [Header("Debug")]
    public bool debugLogs = false;

    private Transform player;
    private Camera playerCamera;
    private CameraRig cameraRig;
    private NavMeshAgent agent;
    private EnemyStalker stalker;

    private List<ForbiddenZone> forbiddenZones = new List<ForbiddenZone>();
    private List<MazeExclusionZone> exclusionZones = new List<MazeExclusionZone>();
    private float nextAttemptTime = 0f;
    private float nextZoneRefreshTime = 0f;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        stalker = GetComponent<EnemyStalker>();

        var playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
        }

        cameraRig = FindFirstObjectByType<CameraRig>();
        if (cameraRig != null && cameraRig.cam != null)
            playerCamera = cameraRig.cam;
        else
            playerCamera = Camera.main;

        RefreshZones();
    }

    public void RefreshZones()
    {
        forbiddenZones.Clear();
        forbiddenZones.AddRange(FindObjectsByType<ForbiddenZone>(FindObjectsSortMode.None));

        exclusionZones.Clear();
        exclusionZones.AddRange(FindObjectsByType<MazeExclusionZone>(FindObjectsSortMode.None));
    }

    void Update()
    {
        if (Time.time >= nextZoneRefreshTime)
        {
            RefreshZones();
            nextZoneRefreshTime = Time.time + 1.5f;
        }

        // Jesli kot znalazl sie wewnatrz SafeRoomu lub MazeEndRoomu -> natychmiast wyrzuc go na zewnatrz
        if (IsCandidateInForbiddenZone(transform.position, 0.1f))
        {
            ForceEjectFromForbiddenZone();
            return;
        }

        if (player == null) return;
        if (Time.time < nextAttemptTime) return;

        if (dontTeleportDuringChase && stalker != null &&
            (stalker.CurrentState == EnemyStalker.State.Chase || stalker.CurrentState == EnemyStalker.State.ChaseWindup))
        {
            return;
        }

        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > teleportTriggerDistance)
        {
            nextAttemptTime = Time.time + attemptCooldown;

            // Kot nie moze zniknac na oczach gracza
            if (IsPositionVisibleToPlayer(transform.position))
            {
                if (debugLogs)
                    Debug.Log("[Teleporter] Kot jest aktualnie widoczny dla gracza - nie znika.");
                return;
            }

            TryTeleport();
        }
    }

    void TryTeleport()
    {
        RefreshZones();

        for (int i = 0; i < maxAttempts; i++)
        {
            Vector3 candidate = PickCandidate();
            if (candidate == Vector3.zero) continue;

            // 1. Najpierw przyciagnij do NavMesh, zeby testowac ostateczna pozycje
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                continue;

            Vector3 finalPos = hit.position;

            // 2. Bezpieczny dystans od gracza
            if (Vector3.Distance(finalPos, player.position) < teleportSafetyDistance)
                continue;

            // 3. Strefy zakazane (SafeRoom, MazeEndRoom) z marginesem 1.8m i strefa tutoriala
            if (IsCandidateInForbiddenZone(finalPos, 1.8f) || IsCandidateInExclusionZone(finalPos))
                continue;

            // 4. Pelny test widocznosci (Frustum + 3 wysokosci kota)
            if (IsPositionVisibleToPlayer(finalPos))
                continue;

            // 5. Upewnij sie, ze z nowego miejsca da sie dojsc do gracza po NavMeshu
            if (!HasPathTowardPlayer(finalPos))
                continue;

            Teleport(finalPos);
            return;
        }

        if (debugLogs)
            Debug.Log("[Teleporter] Nie udalo sie znalezc bezpiecznego, niewidocznego miejsca - zostaje na miejscu.");
    }

    void ForceEjectFromForbiddenZone()
    {
        RefreshZones();

        // Proba 1: Bezpieczny, niewidoczny punkt z dala od gracza
        if (player != null)
        {
            for (int i = 0; i < maxAttempts * 2; i++)
            {
                Vector3 candidate = PickCandidate();
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    continue;

                Vector3 finalPos = hit.position;
                if (IsCandidateInForbiddenZone(finalPos, 1.8f) || IsCandidateInExclusionZone(finalPos))
                    continue;
                if (Vector3.Distance(finalPos, player.position) < teleportSafetyDistance)
                    continue;
                if (IsPositionVisibleToPlayer(finalPos))
                    continue;

                Teleport(finalPos);
                if (debugLogs) Debug.Log("[Teleporter] Wyrzucono kota ze strefy zakazanej (SafeRoom/MazeEndRoom).");
                return;
            }
        }

        // Proba 2 (awaryjna): Dowolny punkt NavMesh poza strefami zakazanymi (ignoruje widocznosc)
        Vector3 anchor = player != null ? player.position : transform.position;
        for (int i = 0; i < 40; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float dist = Random.Range(14f, 45f);
            Vector3 candidate = anchor + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                continue;

            Vector3 finalPos = hit.position;
            if (IsCandidateInForbiddenZone(finalPos, 1.8f) || IsCandidateInExclusionZone(finalPos))
                continue;

            Teleport(finalPos);
            if (debugLogs) Debug.Log("[Teleporter] Awaryjnie wyrzucono kota ze strefy zakazanej.");
            return;
        }
    }

    Vector3 PickCandidate()
    {
        float angle = Random.value * Mathf.PI * 2f;
        float dist = Random.Range(teleportMinDistance, teleportMaxDistance);

        Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        return player.position + dir * dist;
    }

    bool IsCandidateInForbiddenZone(Vector3 pos, float margin = 0f)
    {
        for (int i = 0; i < forbiddenZones.Count; i++)
        {
            if (forbiddenZones[i] != null && forbiddenZones[i].ContainsPoint(pos, margin))
                return true;
        }
        return false;
    }

    bool IsCandidateInExclusionZone(Vector3 pos)
    {
        for (int i = 0; i < exclusionZones.Count; i++)
        {
            if (exclusionZones[i] != null && exclusionZones[i].gameObject.activeInHierarchy &&
                exclusionZones[i].OverlapsRoom(pos, 3f))
            {
                return true;
            }
        }
        return false;
    }

    bool IsPositionVisibleToPlayer(Vector3 pos)
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
            if (playerCamera == null) return false;
        }

        Vector3 camPos = playerCamera.transform.position;
        Vector3 camForward = playerCamera.transform.forward;

        // Sprawdzamy, czy cala sylwetka kota (~2.8m x 5.4m x 2.8m) miesci sie w kadrze kamery (Frustum)
        Bounds enemyBounds = new Bounds(pos + Vector3.up * (enemyHeight * 0.5f), new Vector3(2.8f, enemyHeight, 2.8f));
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCamera);
        bool inFrustum = GeometryUtility.TestPlanesAABB(planes, enemyBounds);

        // Dodatkowy zapas katowy, zeby nie pojawial sie tuz na krawedzi ekranu
        Vector3 toCenter = (pos + Vector3.up * (enemyHeight * 0.5f)) - camPos;
        float halfHorizontalFov = Camera.VerticalToHorizontalFieldOfView(playerCamera.fieldOfView, playerCamera.aspect) * 0.5f;
        bool inMarginAngle = Vector3.Angle(camForward, toCenter) <= (halfHorizontalFov + extraVisibilityMarginAngle);

        if (!inFrustum && !inMarginAngle)
            return false; // Poza kadrem kamery - niewidoczny

        // Test 3 wysokosci kota: stopy, tulow, glowa - jesli choc jeden punkt nie jest zasloniety sciana, kot bylby widoczny
        float[] checkHeights = new float[] { 0.6f, enemyHeight * 0.5f, enemyHeight * 0.9f };
        for (int i = 0; i < checkHeights.Length; i++)
        {
            Vector3 targetPoint = pos + Vector3.up * checkHeights[i];
            Vector3 dir = targetPoint - camPos;
            float dist = dir.magnitude;

            if (dist < 0.1f) return true;

            RaycastHit[] hits = Physics.RaycastAll(camPos, dir.normalized, dist, ~0, QueryTriggerInteraction.Ignore);
            bool blockedByWall = false;

            for (int h = 0; h < hits.Length; h++)
            {
                Collider col = hits[h].collider;
                if (col == null) continue;
                // Ignoruj samego kota i gracza
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (player != null && (col.transform == player || col.transform.IsChildOf(player))) continue;

                // Trafiono sciane lub przeszkode przed punktem docelowym -> ten punkt jest zasloniety
                blockedByWall = true;
                break;
            }

            if (!blockedByWall)
            {
                // Przynajmniej jedna czesc kota bylaby widoczna bez przeszkod!
                return true;
            }
        }

        return false; // Wszystkie 3 punkty sa zasloniete scianami
    }

    bool HasPathTowardPlayer(Vector3 fromPos)
    {
        if (player == null) return true;

        if (!NavMesh.SamplePosition(player.position, out NavMeshHit playerNavHit, 4f, NavMesh.AllAreas))
            return true;

        NavMeshPath path = new NavMeshPath();
        if (NavMesh.CalculatePath(fromPos, playerNavHit.position, NavMesh.AllAreas, path))
        {
            return path.status == NavMeshPathStatus.PathComplete;
        }
        return false;
    }

    void Teleport(Vector3 pos)
    {
        if (agent != null)
        {
            agent.Warp(pos);
        }
        else
        {
            transform.position = pos;
        }

        if (debugLogs)
            Debug.Log($"[Teleporter] Teleport na {pos} | dystans od gracza: {Vector3.Distance(pos, player.position):F1}");
    }
}
