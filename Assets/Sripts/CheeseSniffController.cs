using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Mechanika wachania serkow pod klawiszem X:
/// - Podczas trzymania X gracz wchodzi w tryb FPS, moze obracac kamera, ale nie moze sie ruszac (WASD zablokowane).
/// - Slider na dole ekranu pokazuje postep ladowania (2.0s).
/// - Po naladowaniu pokazuje smugi woni (particles ponad mgla) i strzalki na minimapie w kolorach KeyRoomow
///   dla wszystkich niepodniesionych serkow.
/// - Po ruszeniu sie gracza particles i strzalki plynnie zanikaja (fade out).
/// </summary>
public class CheeseSniffController : MonoBehaviour
{
    [Header("Klawisz i czas ladowania")]
    public KeyCode sniffKey = KeyCode.X;
    public float chargeDuration = 2.0f;
    public float fadeOutDuration = 1.5f;

    [Header("Parametry czasteczek woni")]
    public float particlesPerMeter = 3.0f;
    public int minParticlesPerTrail = 60;
    public int maxParticlesPerTrail = 240;
    public int maxRoomsToShow = 3;
    public float particleSpeed = 8.5f;
    public float particleSize = 0.80f;
    public float trailHeight = 1.25f;

    [Header("Referencje (opcjonalne)")]
    public Transform player;
    public PlayerController playerController;
    public CameraRig cameraRig;
    public MazeGenerator mazeGenerator;
    public MazeMinimap minimap;

    [Header("Dzwiek wachania")]
    public AudioClip sniffClip;
    [Range(0f, 1f)] public float sniffVolume = 0.65f;
    public float sniffPitch = 1.30f;

    private AudioSource sniffSource;
    private bool isFadingSniffAudio = false;

    // UI Slidera na dole ekranu
    private GameObject sliderRoot;
    private Slider chargeSlider;
    private TextMeshProUGUI sliderLabel;

    // Stan ladowania i woni
    private float chargeTimer = 0f;
    private bool isCharging = false;
    private bool hasTriggeredThisHold = false;

    private bool scentActive = false;
    private bool isFadingOut = false;
    private float scentAlpha = 0f;

    private class ScentTrail
    {
        public GameObject hostObj;
        public ParticleSystem ps;
        public Material mat;
        public List<Vector3> waypoints;
        public float totalLength;
        public Color color;
        public ParticleSystem.Particle[] buffer;
        public float[] phases;
    }

    private List<ScentTrail> activeTrails = new List<ScentTrail>();
    private Texture2D softGlowTex;

    private void Start()
    {
        EnsureReferences();
        BuildSliderUI();
        softGlowTex = CreateSoftGlowTexture();
    }

    private void EnsureReferences()
    {
        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }
        if (playerController == null && player != null)
            playerController = player.GetComponent<PlayerController>();
        if (cameraRig == null)
            cameraRig = FindFirstObjectByType<CameraRig>();
        if (mazeGenerator == null)
            mazeGenerator = FindFirstObjectByType<MazeGenerator>();
        if (minimap == null)
            minimap = FindFirstObjectByType<MazeMinimap>();
    }

    private void Update()
    {
        if (player == null)
        {
            EnsureReferences();
            if (player == null) return;
        }

        HandleSniffInput();
        UpdateSniffAudioFade();
        UpdateTrails();
    }

    private void HandleSniffInput()
    {
        bool keyHeld = Input.GetKey(sniffKey);

        if (keyHeld)
        {
            if (!isCharging)
            {
                isCharging = true;
                hasTriggeredThisHold = false;
                chargeTimer = 0f;
                if (playerController != null) playerController.SetSniffing(true);
                if (cameraRig != null) cameraRig.ForceSniffFPS = true;
                StartSniffAudio();
            }

            if (!hasTriggeredThisHold)
            {
                chargeTimer += Time.deltaTime;
                float progress = Mathf.Clamp01(chargeTimer / Mathf.Max(0.1f, chargeDuration));

                if (sliderRoot != null) sliderRoot.SetActive(true);
                if (chargeSlider != null) chargeSlider.value = progress;
                if (sliderLabel != null) sliderLabel.text = $"Sniffing for cheese... {Mathf.RoundToInt(progress * 100f)}%";

                if (progress >= 1f)
                {
                    hasTriggeredThisHold = true;
                    StopSniffAudio();
                    ActivateScentTrails();
                    if (sliderRoot != null) sliderRoot.SetActive(false);
                }
            }
        }
        else
        {
            if (isCharging)
            {
                isCharging = false;
                chargeTimer = 0f;
                StopSniffAudio();
                if (playerController != null) playerController.SetSniffing(false);
                if (cameraRig != null) cameraRig.ForceSniffFPS = false;
                if (sliderRoot != null) sliderRoot.SetActive(false);
            }

            // Jesli zapach jest aktywny i gracz zaczal sie ruszac -> plynny fade out
            if (scentActive && !isFadingOut)
            {
                bool moved = Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.05f ||
                             Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.05f;
                if (moved)
                {
                    isFadingOut = true;
                }
            }
        }
    }

    private void ActivateScentTrails()
    {
        ClearTrails();
        EnsureReferences();

        CheeseKey[] allCheeses = FindObjectsByType<CheeseKey>(FindObjectsSortMode.None);
        List<MazeMinimap.SniffArrowData> arrows = new List<MazeMinimap.SniffArrowData>();

        PlacedRoom playerRoom = FindNearestPlayerRoom(out Vector2Int playerCell);

        for (int i = 0; i < allCheeses.Length; i++)
        {
            CheeseKey cheese = allCheeses[i];
            if (cheese == null || cheese.IsCollected) continue;

            PlacedRoom cheeseRoom = FindRoomContainingWorldPos(cheese.transform.position, out Vector2Int cheeseCell);
            RoomTag tag = (cheeseRoom != null && cheeseRoom.template != null) ? cheeseRoom.template.tag : RoomTag.KeyRoom2;
            Color trailColor = GetKeyRoomColor(tag);

            List<Vector3> waypoints = BuildScentWaypoints(playerRoom, playerCell, cheeseRoom, cheese.transform.position, trailColor, arrows);
            if (waypoints.Count >= 2)
            {
                CreateTrail(waypoints, trailColor, i);
            }
        }

        if (minimap != null)
        {
            minimap.ShowSniffArrows(arrows);
            minimap.SetSniffArrowsAlpha(1f);
        }

        scentActive = activeTrails.Count > 0 || arrows.Count > 0;
        isFadingOut = false;
        scentAlpha = 1f;
    }

    private List<Vector3> BuildScentWaypoints(PlacedRoom playerRoom, Vector2Int playerCell, PlacedRoom cheeseRoom,
        Vector3 cheeseWorldPos, Color trailColor, List<MazeMinimap.SniffArrowData> arrows)
    {
        List<Vector3> pts = new List<Vector3>();
        Vector3 startPt = player.position + Vector3.up * trailHeight;
        pts.Add(startPt);

        if (playerRoom == null || cheeseRoom == null || mazeGenerator == null || mazeGenerator.config == null)
        {
            pts.Add(cheeseWorldPos + Vector3.up * 0.4f);
            return pts;
        }

        if (playerRoom == cheeseRoom)
        {
            pts.Add(cheeseWorldPos + Vector3.up * 0.4f);
            return pts;
        }

        // BFS po cellConnections od pokoju gracza do pokoju z serkiem
        List<PathStep> path = FindRoomPathBFS(playerRoom, cheeseRoom);
        if (path == null || path.Count < 2)
        {
            pts.Add(cheeseWorldPos + Vector3.up * 0.4f);
            return pts;
        }

        float gridStep = mazeGenerator.config.GetGridStep();
        float halfRoom = mazeGenerator.config.cellSize * 0.5f;

        // Strzalka na minimapie wychodzaca z aktualnego pokoju gracza
        arrows.Add(new MazeMinimap.SniffArrowData
        {
            fromCell = path[1].fromCell,
            direction = path[1].dirFromPrev,
            color = trailColor
        });

        // Prowadzimy trase przez dokladne progi drzwi i srodki korytarzy, zeby nigdy nie scinac scian
        int maxSteps = Mathf.Min(path.Count, maxRoomsToShow + 1);
        for (int s = 1; s < maxSteps; s++)
        {
            PathStep step = path[s];
            Vector3 fromCenter = new Vector3(step.fromCell.x * gridStep, trailHeight, step.fromCell.y * gridStep);
            Vector3 toCenter = new Vector3(step.toCell.x * gridStep, trailHeight, step.toCell.y * gridStep);
            Vector3 dirVec = step.dirFromPrev.ToWorldVector();

            // Jesli gracz stoi z boku pokoju, najpierw kierujemy won przed drzwi wyjsciowe
            if (s == 1)
            {
                Vector3 approachPt = fromCenter + dirVec * (halfRoom * 0.45f);
                pts.Add(approachPt);
            }
            else if (pts.Count > 0 && Vector3.Distance(pts[pts.Count - 1], fromCenter) > 1f)
            {
                pts.Add(fromCenter);
            }

            // Przejscie przez drzwi -> srodek korytarza -> drzwi nastepnego pokoju -> srodek pokoju
            pts.Add(fromCenter + dirVec * halfRoom);
            pts.Add((fromCenter + toCenter) * 0.5f);
            pts.Add(toCenter - dirVec * halfRoom);
            pts.Add(toCenter);
        }

        if (maxSteps == path.Count)
        {
            pts.Add(cheeseWorldPos + Vector3.up * 0.4f);
        }

        return pts;
    }

    private struct PathStep
    {
        public PlacedRoom room;
        public Vector2Int fromCell;
        public Vector2Int toCell;
        public PortDirection dirFromPrev;
    }

    private List<PathStep> FindRoomPathBFS(PlacedRoom startRoom, PlacedRoom targetRoom)
    {
        Queue<PlacedRoom> q = new Queue<PlacedRoom>();
        Dictionary<PlacedRoom, (PlacedRoom prev, Vector2Int fromCell, PortDirection dir)> cameFrom =
            new Dictionary<PlacedRoom, (PlacedRoom, Vector2Int, PortDirection)>();

        q.Enqueue(startRoom);
        cameFrom[startRoom] = (null, Vector2Int.zero, PortDirection.North);

        bool found = false;
        while (q.Count > 0)
        {
            PlacedRoom curr = q.Dequeue();
            if (curr == targetRoom)
            {
                found = true;
                break;
            }

            foreach (var kvp in curr.cellConnections)
            {
                PlacedRoom neighbor = kvp.Value;
                if (neighbor == null || cameFrom.ContainsKey(neighbor)) continue;
                cameFrom[neighbor] = (curr, kvp.Key.cell, kvp.Key.dir);
                q.Enqueue(neighbor);
            }
        }

        if (!found) return null;

        List<PathStep> reversed = new List<PathStep>();
        PlacedRoom step = targetRoom;
        while (step != null)
        {
            var info = cameFrom[step];
            Vector2Int toCell = info.prev != null ? (info.fromCell + info.dir.ToGridOffset()) : step.gridPosition;
            reversed.Add(new PathStep
            {
                room = step,
                fromCell = info.fromCell,
                toCell = toCell,
                dirFromPrev = info.dir
            });
            step = info.prev;
        }
        reversed.Reverse();
        return reversed;
    }

    private void CreateTrail(List<Vector3> waypoints, Color color, int index)
    {
        float totalLen = 0f;
        for (int i = 0; i < waypoints.Count - 1; i++)
        {
            totalLen += Vector3.Distance(waypoints[i], waypoints[i + 1]);
        }
        if (totalLen < 0.1f) totalLen = 1f;

        int particleCount = Mathf.Clamp(Mathf.RoundToInt(totalLen * particlesPerMeter), minParticlesPerTrail, maxParticlesPerTrail);

        GameObject obj = new GameObject($"ScentTrail_{index}");
        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.maxParticles = particleCount;
        main.startLifetime = 100f;
        main.startSize = particleSize;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = false;

        ParticleSystemRenderer pr = obj.GetComponent<ParticleSystemRenderer>();
        Shader scentShader = Shader.Find("Custom/ScentParticle");
        if (scentShader == null) scentShader = Shader.Find("Particles/Standard Unlit");

        Material mat = new Material(scentShader);
        if (softGlowTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", softGlowTex);
        if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", Color.white);
        if (mat.HasProperty("_GlobalAlpha")) mat.SetFloat("_GlobalAlpha", 1f);
        pr.sharedMaterial = mat;

        ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[particleCount];
        float[] phases = new float[particleCount];

        for (int i = 0; i < particleCount; i++)
        {
            phases[i] = (float)i / particleCount;
            buffer[i].position = EvaluatePath(waypoints, totalLen, phases[i]);
            buffer[i].startColor = color;
            buffer[i].startSize = particleSize * Random.Range(0.75f, 1.3f);
            buffer[i].remainingLifetime = 100f;
            buffer[i].startLifetime = 100f;
        }
        ps.SetParticles(buffer, particleCount);

        activeTrails.Add(new ScentTrail
        {
            hostObj = obj,
            ps = ps,
            mat = mat,
            waypoints = waypoints,
            totalLength = totalLen,
            color = color,
            buffer = buffer,
            phases = phases
        });
    }

    private void UpdateTrails()
    {
        if (!scentActive) return;

        if (isFadingOut)
        {
            scentAlpha -= Time.deltaTime / Mathf.Max(0.1f, fadeOutDuration);
            scentAlpha = Mathf.Clamp01(scentAlpha);

            if (minimap != null)
                minimap.SetSniffArrowsAlpha(scentAlpha);

            if (scentAlpha <= 0.001f)
            {
                ClearTrails();
                if (minimap != null) minimap.ClearSniffArrows();
                scentActive = false;
                isFadingOut = false;
                return;
            }
        }

        for (int t = 0; t < activeTrails.Count; t++)
        {
            ScentTrail trail = activeTrails[t];
            if (trail.ps == null) continue;

            if (trail.mat != null && trail.mat.HasProperty("_GlobalAlpha"))
            {
                trail.mat.SetFloat("_GlobalAlpha", scentAlpha);
            }

            // Plynny przeplyw czasteczek wzdluz trasy do serka
            float phaseStep = (particleSpeed / trail.totalLength) * Time.deltaTime;
            for (int i = 0; i < trail.phases.Length; i++)
            {
                trail.phases[i] = (trail.phases[i] + phaseStep) % 1f;
                Vector3 basePos = EvaluatePath(trail.waypoints, trail.totalLength, trail.phases[i]);
                float wave = Mathf.Sin(Time.time * 4f + i) * 0.18f;
                trail.buffer[i].position = basePos + new Vector3(0f, wave, 0f);

                // Lagodne wygaszanie na poczatku i koncu fali
                float edgeAlpha = Mathf.Sin(trail.phases[i] * Mathf.PI);
                Color c = trail.color;
                c.a = edgeAlpha * scentAlpha;
                trail.buffer[i].startColor = c;
            }
            trail.ps.SetParticles(trail.buffer, trail.buffer.Length);
        }
    }

    private Vector3 EvaluatePath(List<Vector3> pts, float totalLen, float t)
    {
        float targetDist = Mathf.Clamp01(t) * totalLen;
        float acc = 0f;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            float seg = Vector3.Distance(pts[i], pts[i + 1]);
            if (acc + seg >= targetDist && seg > 0.001f)
            {
                float localT = (targetDist - acc) / seg;
                return Vector3.Lerp(pts[i], pts[i + 1], localT);
            }
            acc += seg;
        }
        return pts[pts.Count - 1];
    }

    private void ClearTrails()
    {
        for (int i = 0; i < activeTrails.Count; i++)
        {
            if (activeTrails[i].hostObj != null)
                Destroy(activeTrails[i].hostObj);
        }
        activeTrails.Clear();
    }

    private PlacedRoom FindNearestPlayerRoom(out Vector2Int nearestCell)
    {
        nearestCell = Vector2Int.zero;
        if (mazeGenerator == null || mazeGenerator.config == null || mazeGenerator.Grid == null) return null;

        float gridStep = mazeGenerator.config.GetGridStep();
        Vector3 pPos = player.position;
        int gx = Mathf.RoundToInt(pPos.x / gridStep);
        int gz = Mathf.RoundToInt(pPos.z / gridStep);
        nearestCell = new Vector2Int(gx, gz);

        if (mazeGenerator.Grid.TryGetValue(nearestCell, out PlacedRoom r))
            return r;

        // Jesli stoi w korytarzu/na granicy, znajdz najblizsza komorke w Grid
        float bestDist = float.MaxValue;
        PlacedRoom bestRoom = null;
        foreach (var kvp in mazeGenerator.Grid)
        {
            Vector3 cellCenter = new Vector3(kvp.Key.x * gridStep, 0f, kvp.Key.y * gridStep);
            float d = Vector3.SqrMagnitude(new Vector3(pPos.x, 0f, pPos.z) - cellCenter);
            if (d < bestDist)
            {
                bestDist = d;
                bestRoom = kvp.Value;
                nearestCell = kvp.Key;
            }
        }
        return bestRoom;
    }

    private PlacedRoom FindRoomContainingWorldPos(Vector3 worldPos, out Vector2Int cell)
    {
        cell = Vector2Int.zero;
        if (mazeGenerator == null || mazeGenerator.config == null || mazeGenerator.Grid == null) return null;

        float gridStep = mazeGenerator.config.GetGridStep();
        cell = new Vector2Int(Mathf.RoundToInt(worldPos.x / gridStep), Mathf.RoundToInt(worldPos.z / gridStep));
        mazeGenerator.Grid.TryGetValue(cell, out PlacedRoom r);
        return r;
    }

    private Color GetKeyRoomColor(RoomTag tag)
    {
        if (minimap != null) return minimap.GetColorForRoomTag(tag);
        return tag == RoomTag.KeyRoom1 ? new Color(0.30f, 0.85f, 0.30f, 1f) : new Color(0.95f, 0.85f, 0.20f, 1f);
    }

    private void BuildSliderUI()
    {
        GameObject canvasObj = new GameObject("SniffCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        sliderRoot = new GameObject("SniffSliderPanel", typeof(RectTransform), typeof(Image), typeof(Outline));
        sliderRoot.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = sliderRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0.5f, 0f);
        rootRt.anchorMax = new Vector2(0.5f, 0f);
        rootRt.pivot = new Vector2(0.5f, 0f);
        rootRt.anchoredPosition = new Vector2(0f, 105f);
        rootRt.sizeDelta = new Vector2(360f, 44f);
        sliderRoot.GetComponent<Image>().color = new Color(0.04f, 0.035f, 0.03f, 0.94f);
        Outline slOut = sliderRoot.GetComponent<Outline>();
        slOut.effectColor = new Color(0.60f, 0.49f, 0.29f, 0.95f);
        slOut.effectDistance = new Vector2(1.5f, -1.5f);

        // Slider
        GameObject slObj = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        slObj.transform.SetParent(sliderRoot.transform, false);
        RectTransform slRt = slObj.GetComponent<RectTransform>();
        slRt.anchorMin = new Vector2(0.05f, 0.15f);
        slRt.anchorMax = new Vector2(0.95f, 0.45f);
        slRt.offsetMin = Vector2.zero;
        slRt.offsetMax = Vector2.zero;

        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(slObj.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        bgObj.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.22f, 1f);

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(slObj.transform, false);
        RectTransform faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = Vector2.zero;
        faRt.anchorMax = Vector2.one;
        faRt.offsetMin = Vector2.zero;
        faRt.offsetMax = Vector2.zero;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(fillArea.transform, false);
        RectTransform fillRt = fillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        fillObj.GetComponent<Image>().color = new Color(0.76f, 0.62f, 0.30f, 1f);

        chargeSlider = slObj.GetComponent<Slider>();
        chargeSlider.fillRect = fillRt;
        chargeSlider.minValue = 0f;
        chargeSlider.maxValue = 1f;
        chargeSlider.value = 0f;
        chargeSlider.interactable = false;

        // Tekst nad paskiem
        GameObject lblObj = new GameObject("Label", typeof(RectTransform));
        lblObj.transform.SetParent(sliderRoot.transform, false);
        RectTransform lblRt = lblObj.GetComponent<RectTransform>();
        lblRt.anchorMin = new Vector2(0.05f, 0.50f);
        lblRt.anchorMax = new Vector2(0.95f, 0.95f);
        lblRt.offsetMin = Vector2.zero;
        lblRt.offsetMax = Vector2.zero;

        sliderLabel = lblObj.AddComponent<TextMeshProUGUI>();
        sliderLabel.text = "Sniffing for cheese...";
        sliderLabel.fontSize = 14f;
        sliderLabel.fontStyle = FontStyles.Bold;
        sliderLabel.characterSpacing = 1.5f;
        sliderLabel.color = new Color(0.89f, 0.85f, 0.74f, 1f);
        sliderLabel.alignment = TextAlignmentOptions.Center;
        sliderLabel.raycastTarget = false;

        sliderRoot.SetActive(false);
    }

    private Texture2D CreateSoftGlowTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private void StartSniffAudio()
    {
        if (sniffClip == null)
        {
#if UNITY_EDITOR
            sniffClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/580218__trashcan_studios__004-dog-sniffing.wav");
#endif
            if (sniffClip == null) return;
        }

        if (sniffSource == null)
        {
            sniffSource = gameObject.AddComponent<AudioSource>();
            sniffSource.playOnAwake = false;
            sniffSource.loop = true;
            sniffSource.spatialBlend = 0f;
        }

        isFadingSniffAudio = false;
        sniffSource.clip = sniffClip;
        sniffSource.volume = sniffVolume;
        sniffSource.pitch = sniffPitch;
        sniffSource.time = 0f;
        sniffSource.Play();
    }

    private void StopSniffAudio()
    {
        if (sniffSource != null && sniffSource.isPlaying)
        {
            isFadingSniffAudio = true;
        }
    }

    private void UpdateSniffAudioFade()
    {
        if (!isFadingSniffAudio || sniffSource == null) return;

        if (!sniffSource.isPlaying)
        {
            isFadingSniffAudio = false;
            return;
        }

        float fadeSpeed = sniffVolume / 0.45f;
        sniffSource.volume = Mathf.MoveTowards(sniffSource.volume, 0f, fadeSpeed * Time.deltaTime);
        if (sniffSource.volume <= 0.005f)
        {
            sniffSource.Stop();
            sniffSource.volume = sniffVolume;
            isFadingSniffAudio = false;
        }
    }
}
