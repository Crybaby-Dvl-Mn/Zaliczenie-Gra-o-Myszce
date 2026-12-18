using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Minimapa w stylu The Binding of Isaac w prawym gornym rogu ekranu.
/// - Na starcie (przed wyjsciem z tutoriala) jest calkowicie pusta.
/// - Odkrywa pokoje dopiero po wejsciu gracza do ich wnetrza (Fog of War).
/// - Uzywa dokladnych kolorow z prefabow specjalnych pokoi oraz rysuje laczniki korytarzy.
/// - Przytrzymanie klawisza TAB plynnie powieksza mape na ~1/2 ekranu i wyswietla legende.
/// </summary>
public class MazeMinimap : MonoBehaviour
{
    [Header("Referencje (opcjonalne - wyszukaja sie automatycznie)")]
    public MazeGenerator mazeGenerator;
    public Transform player;
    public CameraRig cameraRig;

    [Header("Rozmiar i pozycja minimapy")]
    public float miniSize = 210f;
    public float miniPadding = 20f;
    [Range(0.35f, 0.75f)]
    public float expandedScreenRatio = 0.5f;
    public float expandLerpSpeed = 12f;

    [Header("Kafelki pokoi")]
    public float tileSize = 26f;
    public float tileSpacing = 14f;
    public float corridorThickness = 8f;
    public float panLerpSpeed = 10f;

    [Header("Kolory pokoi (zgodne z prefabami)")]
    public Color colorNormal = new Color(0.85f, 0.85f, 0.85f, 1f);
    public Color colorDeadEnd = new Color(0.90f, 0.40f, 0.40f, 1f);
    public Color colorKey1 = new Color(0.30f, 0.85f, 0.30f, 1f);
    public Color colorKey2 = new Color(0.95f, 0.85f, 0.20f, 1f);
    public Color colorSafe = new Color(0.30f, 0.60f, 0.95f, 1f);
    public Color colorPuzzle = new Color(0.75f, 0.35f, 0.95f, 1f);
    public Color colorEndRoom = new Color(1.0f, 0.55f, 0.12f, 1f);
    public Color colorCorridor = new Color(0.75f, 0.75f, 0.80f, 1f);
    public Color playerArrowColor = new Color(0.15f, 0.72f, 1.0f, 1f);

    // Elementy UI budowane dynamicznie
    private RectTransform canvasRect;
    private RectTransform panelRect;
    private Image panelBg;
    private RectTransform mapViewportRect;
    private RectTransform mapContentRect;
    private RectTransform playerMarkerRect;
    private GameObject legendPanel;

    // Stan odkrycia mapy
    private HashSet<Vector2Int> discoveredCells = new HashSet<Vector2Int>();
    private HashSet<PlacedRoom> discoveredRoomsSet = new HashSet<PlacedRoom>();
    private Dictionary<PlacedRoom, Image> roomTiles = new Dictionary<PlacedRoom, Image>();
    private List<GameObject> corridorObjects = new List<GameObject>();
    private List<Image> sniffArrowImages = new List<Image>();
    private HashSet<string> drawnCorridors = new HashSet<string>();
    private PlacedRoom currentRoom = null;

    public struct SniffArrowData
    {
        public Vector2Int fromCell;
        public PortDirection direction;
        public Color color;
    }

    private float currentExpandT = 0f;
    private Sprite arrowSprite;

    private void Start()
    {
        EnsureReferences();
        BuildMinimapUI();
    }

    private void EnsureReferences()
    {
        if (mazeGenerator == null)
            mazeGenerator = FindFirstObjectByType<MazeGenerator>();

        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
        }

        if (cameraRig == null)
            cameraRig = FindFirstObjectByType<CameraRig>();
    }

    private void Update()
    {
        if (mazeGenerator == null || player == null || panelRect == null) return;

        UpdateDiscovery();
        UpdatePlayerMarkerAndPan();
        UpdateTabExpansion();
    }

    // =========================================================================
    // ODKRYWANIE POKOI (FOG OF WAR)
    // =========================================================================
    private void UpdateDiscovery()
    {
        if (mazeGenerator.config == null || mazeGenerator.Grid == null || mazeGenerator.Grid.Count == 0)
            return;

        float gridStep = mazeGenerator.config.GetGridStep();
        float halfRoom = mazeGenerator.config.cellSize * 0.5f;

        Vector3 pPos = player.position;
        int gx = Mathf.RoundToInt(pPos.x / gridStep);
        int gz = Mathf.RoundToInt(pPos.z / gridStep);
        Vector2Int candidatePos = new Vector2Int(gx, gz);

        PlacedRoom matchedRoom = null;

        float dx = Mathf.Abs(pPos.x - gx * gridStep);
        float dz = Mathf.Abs(pPos.z - gz * gridStep);

        if (dx <= halfRoom && dz <= halfRoom && mazeGenerator.Grid.TryGetValue(candidatePos, out PlacedRoom cellRoom))
        {
            matchedRoom = cellRoom;
        }
        else if (mazeGenerator.UniqueRooms != null)
        {
            // Dla duzych pokoi 2x2 sprawdzamy cala powierzchnie 46x46m (wlacznie ze srodkiem hali)
            for (int i = 0; i < mazeGenerator.UniqueRooms.Count; i++)
            {
                PlacedRoom r = mazeGenerator.UniqueRooms[i];
                if (!r.IsBigRoom) continue;

                Vector3 center = r.GetWorldPosition(gridStep);
                float halfSpanX = (mazeGenerator.config.cellSize + (r.gridSize.x - 1) * gridStep) * 0.5f;
                float halfSpanZ = (mazeGenerator.config.cellSize + (r.gridSize.y - 1) * gridStep) * 0.5f;

                if (Mathf.Abs(pPos.x - center.x) <= halfSpanX && Mathf.Abs(pPos.z - center.z) <= halfSpanZ)
                {
                    matchedRoom = r;
                    break;
                }
            }
        }

        if (matchedRoom != null)
        {
            if (currentRoom != matchedRoom)
            {
                SetCurrentRoomHighlight(matchedRoom);
            }

            if (!discoveredRoomsSet.Contains(matchedRoom))
            {
                DiscoverRoom(matchedRoom);
            }
        }
    }

    private void DiscoverRoom(PlacedRoom room)
    {
        discoveredRoomsSet.Add(room);
        for (int i = 0; i < room.occupiedCells.Count; i++)
        {
            discoveredCells.Add(room.occupiedCells[i]);
        }

        // Tworzenie kafelka pokoju na minimapie (1x1, 2x2 lub nieregularny ksztalt L)
        if (!roomTiles.ContainsKey(room))
        {
            float stepUI = tileSize + tileSpacing;
            Color roomCol = GetColorForRoom(room);
            bool hasCustomShape = room.template != null &&
                                  room.template.customOccupiedCells != null &&
                                  room.template.customOccupiedCells.Count > 0 &&
                                  room.occupiedCells != null &&
                                  room.occupiedCells.Count > 0;

            if (hasCustomShape)
            {
                Image firstImg = null;
                for (int c = 0; c < room.occupiedCells.Count; c++)
                {
                    Vector2Int cell = room.occupiedCells[c];
                    GameObject tileObj = new GameObject($"Tile_{cell.x}_{cell.y}", typeof(RectTransform), typeof(Image));
                    tileObj.transform.SetParent(mapContentRect, false);

                    RectTransform rt = tileObj.GetComponent<RectTransform>();
                    rt.anchoredPosition = new Vector2(cell.x * stepUI, cell.y * stepUI);
                    rt.sizeDelta = new Vector2(tileSize, tileSize);

                    Image img = tileObj.GetComponent<Image>();
                    img.color = roomCol;
                    if (firstImg == null) firstImg = img;

                    Outline outline = tileObj.AddComponent<Outline>();
                    outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                    outline.effectDistance = new Vector2(1.5f, -1.5f);

                    // Lacznik miedzy sasiednimi komorkami tego samego pokoju L
                    if (room.occupiedCells.Contains(cell + Vector2Int.right))
                        CreateHalfCorridorStub(cell, PortDirection.East);
                    if (room.occupiedCells.Contains(cell + Vector2Int.up))
                        CreateHalfCorridorStub(cell, PortDirection.North);
                }
                if (firstImg != null) roomTiles[room] = firstImg;
            }
            else
            {
                GameObject tileObj = new GameObject($"Tile_{room.gridPosition.x}_{room.gridPosition.y}", typeof(RectTransform), typeof(Image));
                tileObj.transform.SetParent(mapContentRect, false);

                RectTransform rt = tileObj.GetComponent<RectTransform>();
                float centerX = (room.gridPosition.x + (room.gridSize.x - 1) * 0.5f) * stepUI;
                float centerY = (room.gridPosition.y + (room.gridSize.y - 1) * 0.5f) * stepUI;
                rt.anchoredPosition = new Vector2(centerX, centerY);

                float widthUI = tileSize * room.gridSize.x + tileSpacing * (room.gridSize.x - 1);
                float heightUI = tileSize * room.gridSize.y + tileSpacing * (room.gridSize.y - 1);
                rt.sizeDelta = new Vector2(widthUI, heightUI);

                Image img = tileObj.GetComponent<Image>();
                img.color = roomCol;

                Outline outline = tileObj.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                roomTiles[room] = img;
            }

            if (playerMarkerRect != null)
                playerMarkerRect.SetAsLastSibling();
        }

        // Rysowanie lacznikow korytarzy ze wszystkich polaczonych wyjsc tego pokoju (z uwzglednieniem komorek 2x2)
        foreach (var kvp in room.cellConnections)
        {
            if (kvp.Value == null) continue;
            CreateHalfCorridorStub(kvp.Key.cell, kvp.Key.dir);
        }
    }

    private void CreateHalfCorridorStub(Vector2Int roomPos, PortDirection dir)
    {
        string key = $"{roomPos.x},{roomPos.y}_{dir}";
        if (drawnCorridors.Contains(key)) return;
        drawnCorridors.Add(key);

        GameObject connObj = new GameObject($"Conn_{key}", typeof(RectTransform), typeof(Image));
        connObj.transform.SetParent(mapContentRect, false);
        connObj.transform.SetAsFirstSibling(); // Pod kafelkami pokoi
        corridorObjects.Add(connObj);

        RectTransform rt = connObj.GetComponent<RectTransform>();
        float stepUI = tileSize + tileSpacing;
        Vector2 roomCenterUI = new Vector2(roomPos.x * stepUI, roomPos.y * stepUI);
        Vector2Int offset = dir.ToGridOffset();
        Vector2 dirVec = new Vector2(offset.x, offset.y);

        // Od krawedzi kafelka pokoju do polowy przerwy (gdy sasiad zostanie odkryty, dwie polowki lacza sie w pelny korytarz)
        float halfGap = tileSpacing * 0.5f + 2f;
        float distFromCenter = tileSize * 0.5f + (tileSpacing * 0.25f);
        rt.anchoredPosition = roomCenterUI + dirVec * distFromCenter;

        bool horizontal = Mathf.Abs(offset.x) > 0;
        rt.sizeDelta = horizontal
            ? new Vector2(halfGap, corridorThickness)
            : new Vector2(corridorThickness, halfGap);

        Image img = connObj.GetComponent<Image>();
        img.color = colorCorridor;
        img.raycastTarget = false;
    }

    /// <summary>
    /// Czysci minimape (np. po wygenerowaniu nowego losowego labiryntu w trakcie gry).
    /// </summary>
    public void ResetMinimap()
    {
        discoveredCells.Clear();
        discoveredRoomsSet.Clear();
        drawnCorridors.Clear();
        currentRoom = null;

        foreach (var kvp in roomTiles)
        {
            if (kvp.Value != null) Destroy(kvp.Value.gameObject);
        }
        roomTiles.Clear();

        for (int i = 0; i < corridorObjects.Count; i++)
        {
            if (corridorObjects[i] != null) Destroy(corridorObjects[i]);
        }
        corridorObjects.Clear();

        if (playerMarkerRect != null)
            playerMarkerRect.gameObject.SetActive(false);

        ClearSniffArrows();
    }

    /// <summary>
    /// Wyswietla na minimapie kolorowe strzalki wskazujace wyjscia do niepodniesionych serkow.
    /// </summary>
    public void ShowSniffArrows(List<SniffArrowData> arrows)
    {
        ClearSniffArrows();
        if (mapContentRect == null || arrows == null) return;

        if (arrowSprite == null) arrowSprite = CreateArrowSprite();
        float stepUI = tileSize + tileSpacing;

        for (int i = 0; i < arrows.Count; i++)
        {
            SniffArrowData data = arrows[i];
            GameObject arrowObj = new GameObject($"SniffArrow_{i}", typeof(RectTransform), typeof(Image));
            arrowObj.transform.SetParent(mapContentRect, false);

            RectTransform rt = arrowObj.GetComponent<RectTransform>();
            Vector2 cellCenter = new Vector2(data.fromCell.x * stepUI, data.fromCell.y * stepUI);
            Vector2Int offset = data.direction.ToGridOffset();
            Vector2 dirVec = new Vector2(offset.x, offset.y);

            // Strzalka na krawedzi wyjscia z pokoju
            rt.anchoredPosition = cellCenter + dirVec * (tileSize * 0.5f + 7f);
            rt.sizeDelta = new Vector2(14f, 14f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -data.direction.ToAngle());

            Image img = arrowObj.GetComponent<Image>();
            img.sprite = arrowSprite;
            img.color = data.color;
            img.raycastTarget = false;

            sniffArrowImages.Add(img);
        }

        if (playerMarkerRect != null)
            playerMarkerRect.SetAsLastSibling();
    }

    public void SetSniffArrowsAlpha(float alpha)
    {
        for (int i = 0; i < sniffArrowImages.Count; i++)
        {
            if (sniffArrowImages[i] != null)
            {
                Color c = sniffArrowImages[i].color;
                c.a = Mathf.Clamp01(alpha);
                sniffArrowImages[i].color = c;
            }
        }
    }

    public void ClearSniffArrows()
    {
        for (int i = 0; i < sniffArrowImages.Count; i++)
        {
            if (sniffArrowImages[i] != null) Destroy(sniffArrowImages[i].gameObject);
        }
        sniffArrowImages.Clear();
    }

    private void SetCurrentRoomHighlight(PlacedRoom newCurrent)
    {
        if (currentRoom != null && roomTiles.TryGetValue(currentRoom, out Image oldImg))
        {
            Outline oldOut = oldImg.GetComponent<Outline>();
            if (oldOut != null) oldOut.effectColor = new Color(0f, 0f, 0f, 0.85f);
        }

        currentRoom = newCurrent;

        if (newCurrent != null && roomTiles.TryGetValue(newCurrent, out Image newImg))
        {
            Outline newOut = newImg.GetComponent<Outline>();
            if (newOut != null) newOut.effectColor = Color.white;
        }
    }

    private Color GetColorForRoom(PlacedRoom room)
    {
        if (room == null || room.template == null) return colorNormal;
        return GetColorForRoomTag(room.template.tag);
    }

    public Color GetColorForRoomTag(RoomTag tag)
    {
        switch (tag)
        {
            case RoomTag.KeyRoom1: return colorKey1;
            case RoomTag.KeyRoom2: return colorKey2;
            case RoomTag.SafeRoom: return colorSafe;
            case RoomTag.PuzzleRoom: return colorPuzzle;
            case RoomTag.MazeEndRoom: return colorEndRoom;
            case RoomTag.DeadEnd: return colorDeadEnd;
            case RoomTag.Normal:
            default:
                return colorNormal;
        }
    }

    // =========================================================================
    // CENTROWANIE MAPY I ZNACZNIK GRACZA
    // =========================================================================
    private void UpdatePlayerMarkerAndPan()
    {
        if (mazeGenerator.config == null || mapContentRect == null || playerMarkerRect == null) return;

        bool hasDiscoveredAny = discoveredRoomsSet.Count > 0;
        playerMarkerRect.gameObject.SetActive(hasDiscoveredAny);
        if (!hasDiscoveredAny) return;

        float gridStep = mazeGenerator.config.GetGridStep();
        float stepUI = tileSize + tileSpacing;

        // Pozycja gracza w przestrzeni UI minimapy
        Vector2 playerUIPos = new Vector2(
            (player.position.x / gridStep) * stepUI,
            (player.position.z / gridStep) * stepUI
        );

        playerMarkerRect.anchoredPosition = playerUIPos;

        // Kierunek patrzenia gracza
        float yaw = cameraRig != null ? cameraRig.CurrentYaw : player.eulerAngles.y;
        playerMarkerRect.localRotation = Quaternion.Euler(0f, 0f, -yaw);

        // Plynne centrowanie mapy na graczu z uwzglednieniem aktualnej skali mapContentRect
        float currentScale = mapContentRect.localScale.x;
        Vector2 targetContentPos = -playerUIPos * currentScale;
        mapContentRect.anchoredPosition = Vector2.Lerp(mapContentRect.anchoredPosition, targetContentPos, panLerpSpeed * Time.deltaTime);
    }

    // =========================================================================
    // POWIEKSZENIE POD KLAWISZEM TAB + LEGENDA
    // =========================================================================
    private void UpdateTabExpansion()
    {
        bool isExpanded = Input.GetKey(KeyCode.Tab);
        currentExpandT = Mathf.Lerp(currentExpandT, isExpanded ? 1f : 0f, expandLerpSpeed * Time.deltaTime);

        Vector2 canvasSize = canvasRect != null ? canvasRect.rect.size : new Vector2(1920f, 1080f);
        if (canvasSize.x <= 1f || canvasSize.y <= 1f) canvasSize = new Vector2(1920f, 1080f);

        float expandedHeight = canvasSize.y * expandedScreenRatio;
        float expandedWidth = expandedHeight * 1.35f; // Szerzej, zeby wygodnie zmiescic legende po prawej

        Vector2 targetSize = Vector2.Lerp(
            new Vector2(miniSize, miniSize),
            new Vector2(expandedWidth, expandedHeight),
            currentExpandT
        );

        // Pozycja w prawym gornym rogu (wzgledem srodka Canvasa) -> Srodek ekranu (0, 0)
        Vector2 miniAnchorPos = new Vector2(
            canvasSize.x * 0.5f - miniSize * 0.5f - miniPadding,
            canvasSize.y * 0.5f - miniSize * 0.5f - miniPadding
        );
        Vector2 targetPos = Vector2.Lerp(miniAnchorPos, Vector2.zero, currentExpandT);

        panelRect.sizeDelta = targetSize;
        panelRect.anchoredPosition = targetPos;

        if (panelBg != null)
        {
            Color bg = panelBg.color;
            bg.a = Mathf.Lerp(0.45f, 0.65f, currentExpandT);
            panelBg.color = bg;
        }

        // Skala kafelkow lekko mniejsza w duzym trybie, zeby zmiescic wiecej pokoi
        float mapScale = Mathf.Lerp(1.0f, 0.8f, currentExpandT);
        mapContentRect.localScale = new Vector3(mapScale, mapScale, 1f);

        // Gdy pojawia sie legenda po prawej (215 px), zwezamy viewport mapy, zeby wycentrowac ja w wolnym miejscu
        if (mapViewportRect != null)
        {
            float rightInset = Mathf.Lerp(-6f, -221f, currentExpandT);
            mapViewportRect.offsetMax = new Vector2(rightInset, -6f);
        }

        // Widocznosc legendy tylko przy przytrzymaniu TAB
        if (legendPanel != null)
        {
            bool showLegend = currentExpandT > 0.35f;
            if (legendPanel.activeSelf != showLegend)
                legendPanel.SetActive(showLegend);
        }
    }

    // =========================================================================
    // BUDOWANIE INTERFEJSU UI
    // =========================================================================
    private void BuildMinimapUI()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();

        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("MinimapCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
        }

        canvasRect = canvas.GetComponent<RectTransform>();

        // 1. Glowny panel minimapy (z wlasnym Canvasem nad celownikiem przy trzymaniu TAB)
        GameObject panelObj = new GameObject("MinimapPanel", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image), typeof(Outline));
        panelObj.transform.SetParent(canvas.transform, false);
        Canvas panelCanvas = panelObj.GetComponent<Canvas>();
        panelCanvas.overrideSorting = true;
        panelCanvas.sortingOrder = 50;
        panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(miniSize, miniSize);

        panelBg = panelObj.GetComponent<Image>();
        panelBg.color = new Color(0.04f, 0.038f, 0.035f, 0.80f);
        panelBg.raycastTarget = false;

        Outline panelOutline = panelObj.GetComponent<Outline>();
        panelOutline.effectColor = new Color(0.60f, 0.49f, 0.29f, 0.92f);
        panelOutline.effectDistance = new Vector2(1.5f, -1.5f);

        // 2. Viewport z maska RectMask2D
        GameObject viewportObj = new GameObject("MapViewport", typeof(RectTransform), typeof(RectMask2D));
        viewportObj.transform.SetParent(panelObj.transform, false);
        mapViewportRect = viewportObj.GetComponent<RectTransform>();
        mapViewportRect.anchorMin = Vector2.zero;
        mapViewportRect.anchorMax = Vector2.one;
        mapViewportRect.offsetMin = new Vector2(6f, 6f);
        mapViewportRect.offsetMax = new Vector2(-6f, -6f);

        // 3. Kontener na kafelki mapy
        GameObject contentObj = new GameObject("MapContent", typeof(RectTransform));
        contentObj.transform.SetParent(viewportObj.transform, false);
        mapContentRect = contentObj.GetComponent<RectTransform>();
        mapContentRect.anchorMin = new Vector2(0.5f, 0.5f);
        mapContentRect.anchorMax = new Vector2(0.5f, 0.5f);
        mapContentRect.pivot = new Vector2(0.5f, 0.5f);
        mapContentRect.sizeDelta = Vector2.zero;

        // 4. Znacznik gracza (niebieska strzalka z czarnym konturem)
        arrowSprite = CreateArrowSprite();
        GameObject markerObj = new GameObject("PlayerMarker", typeof(RectTransform), typeof(Image), typeof(Outline));
        markerObj.transform.SetParent(mapContentRect, false);
        playerMarkerRect = markerObj.GetComponent<RectTransform>();
        playerMarkerRect.sizeDelta = new Vector2(16f, 16f);
        Image markerImg = markerObj.GetComponent<Image>();
        markerImg.sprite = arrowSprite;
        markerImg.color = playerArrowColor;
        markerImg.raycastTarget = false;
        Outline markerOutline = markerObj.GetComponent<Outline>();
        markerOutline.effectColor = Color.black;
        markerOutline.effectDistance = new Vector2(1.5f, -1.5f);
        markerObj.SetActive(false);

        // 5. Panel Legendy (widoczny przy trzymaniu TAB)
        BuildLegendPanel(panelObj.transform);
    }

    private void BuildLegendPanel(Transform parent)
    {
        legendPanel = new GameObject("LegendPanel", typeof(RectTransform), typeof(Image));
        legendPanel.transform.SetParent(parent, false);

        RectTransform rt = legendPanel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.sizeDelta = new Vector2(215f, 0f);
        rt.anchoredPosition = Vector2.zero;

        Image bg = legendPanel.GetComponent<Image>();
        bg.color = new Color(0.04f, 0.035f, 0.03f, 0.94f);
        bg.raycastTarget = false;

        Outline legOut = legendPanel.AddComponent<Outline>();
        legOut.effectColor = new Color(0.56f, 0.45f, 0.26f, 0.85f);
        legOut.effectDistance = new Vector2(1.5f, -1.5f);

        VerticalLayoutGroup vlg = legendPanel.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 16, 16);
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // English Demon's Souls-styled map legend
        CreateLegendHeader(legendPanel.transform, "MAP LEGEND");

        GameObject divObj = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        divObj.transform.SetParent(legendPanel.transform, false);
        divObj.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 1.5f);
        Image divImg = divObj.GetComponent<Image>();
        divImg.color = new Color(0.60f, 0.49f, 0.29f, 0.75f);
        divImg.raycastTarget = false;

        CreateLegendRow(legendPanel.transform, colorKey1, "Start (Key Room 1)");
        CreateLegendRow(legendPanel.transform, colorKey2, "Goal (Key Room 2)");
        CreateLegendRow(legendPanel.transform, colorEndRoom, "Exit (End Room)");
        CreateLegendRow(legendPanel.transform, colorSafe, "Safe Room");
        CreateLegendRow(legendPanel.transform, colorPuzzle, "Puzzle Room");
        CreateLegendRow(legendPanel.transform, colorDeadEnd, "Dead End");
        CreateLegendRow(legendPanel.transform, colorNormal, "Chamber");

        legendPanel.SetActive(false);
    }

    private void CreateLegendHeader(Transform parent, string title)
    {
        GameObject headerObj = new GameObject("Header", typeof(RectTransform));
        headerObj.transform.SetParent(parent, false);
        RectTransform rt = headerObj.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(0f, 26f);

        TextMeshProUGUI tmp = headerObj.AddComponent<TextMeshProUGUI>();
        tmp.text = title;
        tmp.fontSize = 15f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(0.86f, 0.78f, 0.56f, 1f);
        tmp.characterSpacing = 3f;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.raycastTarget = false;
    }

    private void CreateLegendRow(Transform parent, Color swatchColor, string label)
    {
        GameObject rowObj = new GameObject($"Row_{label}", typeof(RectTransform));
        rowObj.transform.SetParent(parent, false);
        RectTransform rowRt = rowObj.GetComponent<RectTransform>();
        rowRt.sizeDelta = new Vector2(0f, 22f);

        HorizontalLayoutGroup hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        // Kwadrat z kolorem
        GameObject swatchObj = new GameObject("Swatch", typeof(RectTransform), typeof(Image));
        swatchObj.transform.SetParent(rowObj.transform, false);
        RectTransform swatchRt = swatchObj.GetComponent<RectTransform>();
        swatchRt.sizeDelta = new Vector2(16f, 16f);
        Image swatchImg = swatchObj.GetComponent<Image>();
        swatchImg.color = swatchColor;
        swatchImg.raycastTarget = false;

        // Tekst opisu
        GameObject textObj = new GameObject("Label", typeof(RectTransform));
        textObj.transform.SetParent(rowObj.transform, false);
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.sizeDelta = new Vector2(155f, 22f);
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 13.5f;
        tmp.color = new Color(0.89f, 0.86f, 0.78f, 1f);
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.raycastTarget = false;
    }

    private Sprite CreateArrowSprite()
    {
        int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float ny = (float)y / (size - 1); // 0 na dole, 1 na gorze (szpic)
            float halfWidth = (1f - ny) * 0.42f;
            for (int x = 0; x < size; x++)
            {
                float nx = ((float)x / (size - 1)) - 0.5f;
                bool inside = Mathf.Abs(nx) <= halfWidth && ny >= 0.1f && ny <= 0.92f;
                // Male wciecie na dole dla ksztaltu strzalki
                if (inside && ny < 0.25f && Mathf.Abs(nx) < 0.12f)
                    inside = false;

                pixels[y * size + x] = inside ? Color.white : Color.clear;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
