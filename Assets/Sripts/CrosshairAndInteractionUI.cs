using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Obsluguje dwa celowniki oraz podnoszenie przedmiotow (serkow) klawiszem E:
/// - Tryb FPS (kucanie/sprint/wspinaczka): statyczny celownik na srodku ekranu.
/// - Tryb TPS (chod): dynamiczny celownik "lotniczy", ktory podaza za kierunkiem modelu gracza (player.forward).
/// </summary>
public class CrosshairAndInteractionUI : MonoBehaviour
{
    [Header("Referencje (opcjonalne - wyszukaja sie automatycznie)")]
    public Transform player;
    public CameraRig cameraRig;
    public Camera mainCam;

    [Header("Parametry celowania")]
    [Tooltip("Wysokosc od pozycji gracza, z ktorej celuje myszka w trybie TPS")]
    public float tpsAimOriginHeight = 0.1f;
    [Tooltip("Maksymalny dystans projekcji celownika TPS w metrach")]
    public float tpsAimProjectionDistance = 10f;
    [Tooltip("Szybkosc plywania celownika TPS na ekranie")]
    public float tpsCrosshairSmoothSpeed = 20f;
    [Tooltip("Promien wspomagajacy SphereCast, zeby latwiej bylo nacelowac na serek")]
    public float aimSphereRadius = 0.65f;

    [Header("Kolory celownikow")]
    public Color normalColor = new Color(1f, 1f, 1f, 0.9f);
    public Color highlightColor = new Color(1f, 0.9f, 0.15f, 1f);

    private RectTransform canvasRect;
    private RectTransform fpsCrosshairRect;
    private Image fpsCrosshairImg;

    private RectTransform tpsCrosshairRect;
    private Image tpsCrosshairImg;

    private RectTransform promptRect;
    private TextMeshProUGUI promptText;

    private CheeseKey currentTargetCheese;
    private WallNote currentTargetNote;
    private MazeEndDoor currentTargetDoor;
    private PebblePickup currentTargetPebble;
    private Vector2 currentTpsScreenLocalPos;

    private readonly RaycastHit[] sphereCastBuffer = new RaycastHit[32];
    private CheeseKey[] cachedCheeses;
    private WallNote[] cachedNotes;
    private MazeEndDoor[] cachedDoors;
    private PebblePickup[] cachedPebbles;
    private float interactableCacheTimer = 0f;

    private void Start()
    {
        EnsureReferences();
        BuildUI();
    }

    private void EnsureReferences()
    {
        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }
        if (cameraRig == null)
            cameraRig = FindFirstObjectByType<CameraRig>();

        if (mainCam == null && cameraRig != null)
            mainCam = cameraRig.cam != null ? cameraRig.cam : cameraRig.GetComponent<Camera>();
        if (mainCam == null)
            mainCam = Camera.main;
        if (mainCam == null)
            mainCam = FindFirstObjectByType<Camera>();
    }

    private void Update()
    {
        if (player == null || mainCam == null)
        {
            EnsureReferences();
            if (player == null || mainCam == null) return;
        }

        if (fpsCrosshairRect == null || tpsCrosshairRect == null)
        {
            BuildUI();
        }

        bool isFPS = cameraRig != null && cameraRig.IsFPSMode;

        if (fpsCrosshairRect != null) fpsCrosshairRect.gameObject.SetActive(isFPS);
        if (tpsCrosshairRect != null) tpsCrosshairRect.gameObject.SetActive(!isFPS);

        Ray aimRay;
        if (isFPS)
        {
            aimRay = new Ray(mainCam.transform.position, mainCam.transform.forward);
            UpdateCheeseDetection(aimRay, Vector2.zero, isFPS: true);
        }
        else
        {
            Vector3 origin = player.position + Vector3.up * tpsAimOriginHeight;
            aimRay = new Ray(origin, player.forward);
            Vector2 tpsLocalPos = UpdateTPSCrosshairPosition(aimRay);
            UpdateCheeseDetection(aimRay, tpsLocalPos, isFPS: false);
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (currentTargetCheese != null)
            {
                currentTargetCheese.Collect();
                currentTargetCheese = null;
                if (promptRect != null) promptRect.gameObject.SetActive(false);
            }
            else if (currentTargetNote != null)
            {
                currentTargetNote.Collect();
                currentTargetNote = null;
                if (promptRect != null) promptRect.gameObject.SetActive(false);
            }
            else if (currentTargetDoor != null)
            {
                currentTargetDoor.Interact();
            }
            else if (currentTargetPebble != null)
            {
                currentTargetPebble.Collect();
                currentTargetPebble = null;
                if (promptRect != null) promptRect.gameObject.SetActive(false);
            }
        }
    }

    private Vector2 UpdateTPSCrosshairPosition(Ray aimRay)
    {
        Vector3 targetPoint = aimRay.origin + aimRay.direction * tpsAimProjectionDistance;

        int hitCount = Physics.SphereCastNonAlloc(aimRay, 0.25f, sphereCastBuffer, tpsAimProjectionDistance, ~0, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            if (IsPlayerCollider(sphereCastBuffer[i].collider)) continue;
            if (sphereCastBuffer[i].distance < closestDist)
            {
                closestDist = sphereCastBuffer[i].distance;
                targetPoint = sphereCastBuffer[i].point;
            }
        }

        Vector3 screenPos = mainCam.WorldToScreenPoint(targetPoint);
        if (screenPos.z > 0.01f && canvasRect != null)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 localPos))
            {
                currentTpsScreenLocalPos = Vector2.Lerp(currentTpsScreenLocalPos, localPos, tpsCrosshairSmoothSpeed * Time.deltaTime);
            }
        }

        if (tpsCrosshairRect != null)
        {
            tpsCrosshairRect.anchoredPosition = currentTpsScreenLocalPos;
        }

        return currentTpsScreenLocalPos;
    }

    private void UpdateCheeseDetection(Ray aimRay, Vector2 activeCrosshairLocalPos, bool isFPS)
    {
        currentTargetCheese = null;
        currentTargetNote = null;
        currentTargetDoor = null;
        currentTargetPebble = null;

        float maxRayDist = isFPS ? 10f : 6f;
        int hitCount = Physics.SphereCastNonAlloc(aimRay, aimSphereRadius, sphereCastBuffer, maxRayDist, ~0, QueryTriggerInteraction.Collide);

        float closestDist = float.MaxValue;
        CheeseKey foundCheese = null;
        WallNote foundNote = null;
        MazeEndDoor foundDoor = null;
        PebblePickup foundPebble = null;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = sphereCastBuffer[i];
            if (IsPlayerCollider(hit.collider)) continue;

            CheeseKey cheese = hit.collider.GetComponent<CheeseKey>();
            if (cheese == null) cheese = hit.collider.GetComponentInParent<CheeseKey>();

            if (cheese != null && !cheese.IsCollected)
            {
                float distFromPlayer = Vector3.Distance(player.position, cheese.transform.position);
                if (distFromPlayer <= cheese.interactRange && hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    foundCheese = cheese;
                    foundNote = null;
                    foundDoor = null;
                }
            }

            WallNote note = hit.collider.GetComponent<WallNote>();
            if (note == null) note = hit.collider.GetComponentInParent<WallNote>();

            if (note != null && !note.IsCollected)
            {
                float distFromPlayer = Vector3.Distance(player.position, note.transform.position);
                if (distFromPlayer <= note.interactRange && hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    foundNote = note;
                    foundCheese = null;
                    foundDoor = null;
                }
            }

            MazeEndDoor door = hit.collider.GetComponent<MazeEndDoor>();
            if (door == null) door = hit.collider.GetComponentInParent<MazeEndDoor>();

            if (door != null && !door.IsUnlocked)
            {
                float distFromPlayer = Vector3.Distance(player.position, door.transform.position);
                if (distFromPlayer <= door.interactRange && hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    foundDoor = door;
                    foundCheese = null;
                    foundNote = null;
                    foundPebble = null;
                }
            }

            PebblePickup pebble = hit.collider.GetComponent<PebblePickup>();
            if (pebble == null) pebble = hit.collider.GetComponentInParent<PebblePickup>();

            if (pebble != null && !pebble.IsCollected)
            {
                float distFromPlayer = Vector3.Distance(player.position, pebble.transform.position);
                if (distFromPlayer <= pebble.interactRange && hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    foundPebble = pebble;
                    foundCheese = null;
                    foundNote = null;
                    foundDoor = null;
                }
            }
        }

        // Dodatkowe wsparcie: jesli jestes bardzo blisko i patrzysz w strone obiektu (z cache'em odswiezanym co 1.5s)
        interactableCacheTimer -= Time.deltaTime;
        if (foundCheese == null && foundNote == null && foundDoor == null && foundPebble == null)
        {
            if (interactableCacheTimer <= 0f || cachedCheeses == null)
            {
                interactableCacheTimer = 1.5f;
                cachedCheeses = FindObjectsByType<CheeseKey>(FindObjectsSortMode.None);
                cachedNotes = FindObjectsByType<WallNote>(FindObjectsSortMode.None);
                cachedDoors = FindObjectsByType<MazeEndDoor>(FindObjectsSortMode.None);
                cachedPebbles = FindObjectsByType<PebblePickup>(FindObjectsSortMode.None);
            }

            Vector3 aimDirFlat = isFPS ? mainCam.transform.forward : player.forward;
            aimDirFlat.y = 0f;
            if (aimDirFlat.sqrMagnitude > 0.001f) aimDirFlat.Normalize();

            float bestProximityDist = float.MaxValue;

            foreach (var c in cachedCheeses)
            {
                if (c == null || c.IsCollected) continue;
                Vector3 toCheese = c.transform.position - player.position;
                float dist = toCheese.magnitude;
                if (dist > c.interactRange || dist >= bestProximityDist) continue;

                toCheese.y = 0f;
                if (toCheese.sqrMagnitude < 0.01f || Vector3.Dot(aimDirFlat, toCheese.normalized) >= 0.65f)
                {
                    bestProximityDist = dist;
                    foundCheese = c;
                    foundNote = null;
                    foundDoor = null;
                }
            }

            foreach (var n in cachedNotes)
            {
                if (n == null || n.IsCollected) continue;
                Vector3 toNote = n.transform.position - player.position;
                float dist = toNote.magnitude;
                if (dist > n.interactRange || dist >= bestProximityDist) continue;

                toNote.y = 0f;
                if (toNote.sqrMagnitude < 0.01f || Vector3.Dot(aimDirFlat, toNote.normalized) >= 0.65f)
                {
                    bestProximityDist = dist;
                    foundNote = n;
                    foundCheese = null;
                    foundDoor = null;
                }
            }

            foreach (var d in cachedDoors)
            {
                if (d == null || d.IsUnlocked) continue;
                Vector3 toDoor = d.transform.position - player.position;
                float dist = toDoor.magnitude;
                if (dist > d.interactRange || dist >= bestProximityDist) continue;

                toDoor.y = 0f;
                if (toDoor.sqrMagnitude < 0.01f || Vector3.Dot(aimDirFlat, toDoor.normalized) >= 0.65f)
                {
                    bestProximityDist = dist;
                    foundDoor = d;
                    foundCheese = null;
                    foundNote = null;
                    foundPebble = null;
                }
            }

            foreach (var p in cachedPebbles)
            {
                if (p == null || p.IsCollected) continue;
                Vector3 toPebble = p.transform.position - player.position;
                float dist = toPebble.magnitude;
                if (dist > p.interactRange || dist >= bestProximityDist) continue;

                toPebble.y = 0f;
                if (toPebble.sqrMagnitude < 0.01f || Vector3.Dot(aimDirFlat, toPebble.normalized) >= 0.45f)
                {
                    bestProximityDist = dist;
                    foundPebble = p;
                    foundCheese = null;
                    foundNote = null;
                    foundDoor = null;
                }
            }
        }

        currentTargetCheese = foundCheese;
        currentTargetNote = foundNote;
        currentTargetDoor = foundDoor;
        currentTargetPebble = foundPebble;
        bool hasTarget = currentTargetCheese != null || currentTargetNote != null || currentTargetDoor != null || currentTargetPebble != null;

        // Gdy gracz patrzy/jest w zasiegu podniesienia kamyczka w TPS, przesun celownik bezposrednio na kamyczek
        if (!isFPS && currentTargetPebble != null && mainCam != null && canvasRect != null && tpsCrosshairRect != null)
        {
            Vector3 screenPos = mainCam.WorldToScreenPoint(currentTargetPebble.transform.position);
            if (screenPos.z > 0.01f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 pebbleLocalPos))
            {
                currentTpsScreenLocalPos = Vector2.Lerp(currentTpsScreenLocalPos, pebbleLocalPos, tpsCrosshairSmoothSpeed * 1.6f * Time.deltaTime);
                tpsCrosshairRect.anchoredPosition = currentTpsScreenLocalPos;
                activeCrosshairLocalPos = currentTpsScreenLocalPos;
            }
        }

        if (fpsCrosshairImg != null) fpsCrosshairImg.color = hasTarget ? highlightColor : normalColor;
        if (tpsCrosshairImg != null) tpsCrosshairImg.color = hasTarget ? highlightColor : normalColor;

        if (promptRect != null && promptText != null)
        {
            promptRect.gameObject.SetActive(hasTarget);
            if (hasTarget)
            {
                string rawPrompt = currentTargetCheese != null
                    ? currentTargetCheese.interactPrompt
                    : (currentTargetNote != null ? currentTargetNote.interactPrompt
                    : (currentTargetDoor != null ? currentTargetDoor.interactPrompt : currentTargetPebble.interactPrompt));
                promptText.text = $"<color=#C79C3E>[E]</color>  :  {rawPrompt.Replace("Press E to ", "")}";
            }
        }
    }

    private bool IsPlayerCollider(Collider col)
    {
        if (col == null || player == null) return false;
        return col.transform == player || col.transform.IsChildOf(player);
    }

    // =========================================================================
    // BUDOWANIE UI CELOWNIKOW I PODPOWIEDZI
    // =========================================================================
    private void BuildUI()
    {
        if (fpsCrosshairRect != null) return;

        // Dedykowany niezalezny Canvas dla celownikow (pod powiekszona minimapa o sortingOrder = 50)
        GameObject canvasObj = new GameObject("CrosshairCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        canvasRect = canvas.GetComponent<RectTransform>();

        // 1. Celownik FPS (statyczna kropka na srodku)
        GameObject fpsObj = new GameObject("Crosshair_FPS", typeof(RectTransform), typeof(Image));
        fpsObj.transform.SetParent(canvas.transform, false);
        fpsCrosshairRect = fpsObj.GetComponent<RectTransform>();
        fpsCrosshairRect.anchorMin = new Vector2(0.5f, 0.5f);
        fpsCrosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
        fpsCrosshairRect.sizeDelta = new Vector2(10f, 10f);
        fpsCrosshairRect.anchoredPosition = Vector2.zero;
        fpsCrosshairImg = fpsObj.GetComponent<Image>();
        fpsCrosshairImg.sprite = CreateCircleSprite(16, hollow: false);
        fpsCrosshairImg.color = normalColor;
        fpsCrosshairImg.raycastTarget = false;

        // 2. Celownik TPS (dynamiczny okrag lotniczy podazajacy za modelem gracza)
        GameObject tpsObj = new GameObject("Crosshair_TPS", typeof(RectTransform), typeof(Image));
        tpsObj.transform.SetParent(canvas.transform, false);
        tpsCrosshairRect = tpsObj.GetComponent<RectTransform>();
        tpsCrosshairRect.anchorMin = new Vector2(0.5f, 0.5f);
        tpsCrosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
        tpsCrosshairRect.sizeDelta = new Vector2(28f, 28f);
        tpsCrosshairRect.anchoredPosition = Vector2.zero;
        tpsCrosshairImg = tpsObj.GetComponent<Image>();
        tpsCrosshairImg.sprite = CreateCircleSprite(32, hollow: true);
        tpsCrosshairImg.color = normalColor;
        tpsCrosshairImg.raycastTarget = false;

        // 3. Pasek interakcji w stylu Demon's Souls (na dole nad paskiem zdrowia)
        GameObject promptObj = new GameObject("InteractPromptBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        promptObj.transform.SetParent(canvas.transform, false);
        promptRect = promptObj.GetComponent<RectTransform>();
        promptRect.anchorMin = new Vector2(0.5f, 0f);
        promptRect.anchorMax = new Vector2(0.5f, 0f);
        promptRect.pivot = new Vector2(0.5f, 0f);
        promptRect.sizeDelta = new Vector2(540f, 44f);
        promptRect.anchoredPosition = new Vector2(0f, 88f);

        Image pBg = promptObj.GetComponent<Image>();
        pBg.color = new Color(0.03f, 0.028f, 0.025f, 0.90f);
        pBg.raycastTarget = false;

        Outline pOut = promptObj.GetComponent<Outline>();
        pOut.effectColor = new Color(0.45f, 0.38f, 0.30f, 0.90f);
        pOut.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject pInner = new GameObject("InnerTrim", typeof(RectTransform), typeof(Image), typeof(Outline));
        pInner.transform.SetParent(promptObj.transform, false);
        RectTransform pInRt = pInner.GetComponent<RectTransform>();
        pInRt.anchorMin = Vector2.zero; pInRt.anchorMax = Vector2.one;
        pInRt.offsetMin = new Vector2(4f, 4f); pInRt.offsetMax = new Vector2(-4f, -4f);
        Image pInImg = pInner.GetComponent<Image>();
        pInImg.color = Color.clear;
        pInImg.raycastTarget = false;
        Outline pInOut = pInner.GetComponent<Outline>();
        pInOut.effectColor = new Color(0.45f, 0.38f, 0.30f, 0.40f);
        pInOut.effectDistance = new Vector2(1f, -1f);

        GameObject pTxtObj = new GameObject("PromptLabel", typeof(RectTransform));
        pTxtObj.transform.SetParent(promptObj.transform, false);
        RectTransform pTxtRt = pTxtObj.GetComponent<RectTransform>();
        pTxtRt.anchorMin = Vector2.zero; pTxtRt.anchorMax = Vector2.one;
        pTxtRt.offsetMin = new Vector2(16f, 0f); pTxtRt.offsetMax = new Vector2(-16f, 0f);

        promptText = pTxtObj.AddComponent<TextMeshProUGUI>();
        promptText.text = "[E] : Pick up";
        promptText.fontSize = 20f;
        promptText.characterSpacing = 1.5f;
        promptText.color = new Color(0.90f, 0.87f, 0.78f, 1f);
        promptText.alignment = TextAlignmentOptions.Center;
        promptText.raycastTarget = false;

        promptObj.SetActive(false);
    }

    private Sprite CreateCircleSprite(int size, bool hollow)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;
        float outerR = center * 0.9f;
        float innerR = hollow ? center * 0.62f : 0f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                bool draw = hollow ? (d <= outerR && d >= innerR) : (d <= outerR);
                if (hollow && d <= center * 0.18f) draw = true;
                pixels[y * size + x] = draw ? Color.white : Color.clear;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
