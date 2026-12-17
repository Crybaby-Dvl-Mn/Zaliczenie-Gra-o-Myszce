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
                if (promptText != null) promptText.gameObject.SetActive(false);
            }
            else if (currentTargetNote != null)
            {
                currentTargetNote.Collect();
                currentTargetNote = null;
                if (promptText != null) promptText.gameObject.SetActive(false);
            }
            else if (currentTargetDoor != null)
            {
                currentTargetDoor.Interact();
            }
            else if (currentTargetPebble != null)
            {
                currentTargetPebble.Collect();
                currentTargetPebble = null;
                if (promptText != null) promptText.gameObject.SetActive(false);
            }
        }
    }

    private Vector2 UpdateTPSCrosshairPosition(Ray aimRay)
    {
        Vector3 targetPoint = aimRay.origin + aimRay.direction * tpsAimProjectionDistance;

        RaycastHit[] hits = Physics.SphereCastAll(aimRay, 0.25f, tpsAimProjectionDistance, ~0, QueryTriggerInteraction.Ignore);
        float closestDist = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            if (IsPlayerCollider(hits[i].collider)) continue;
            if (hits[i].distance < closestDist)
            {
                closestDist = hits[i].distance;
                targetPoint = hits[i].point;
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
        RaycastHit[] hits = Physics.SphereCastAll(aimRay, aimSphereRadius, maxRayDist, ~0, QueryTriggerInteraction.Collide);

        float closestDist = float.MaxValue;
        CheeseKey foundCheese = null;
        WallNote foundNote = null;
        MazeEndDoor foundDoor = null;
        PebblePickup foundPebble = null;

        for (int i = 0; i < hits.Length; i++)
        {
            if (IsPlayerCollider(hits[i].collider)) continue;

            CheeseKey cheese = hits[i].collider.GetComponent<CheeseKey>();
            if (cheese == null) cheese = hits[i].collider.GetComponentInParent<CheeseKey>();

            if (cheese != null && !cheese.IsCollected)
            {
                float distFromPlayer = Vector3.Distance(player.position, cheese.transform.position);
                if (distFromPlayer <= cheese.interactRange && hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    foundCheese = cheese;
                    foundNote = null;
                    foundDoor = null;
                }
            }

            WallNote note = hits[i].collider.GetComponent<WallNote>();
            if (note == null) note = hits[i].collider.GetComponentInParent<WallNote>();

            if (note != null && !note.IsCollected)
            {
                float distFromPlayer = Vector3.Distance(player.position, note.transform.position);
                if (distFromPlayer <= note.interactRange && hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    foundNote = note;
                    foundCheese = null;
                    foundDoor = null;
                }
            }

            MazeEndDoor door = hits[i].collider.GetComponent<MazeEndDoor>();
            if (door == null) door = hits[i].collider.GetComponentInParent<MazeEndDoor>();

            if (door != null && !door.IsUnlocked)
            {
                float distFromPlayer = Vector3.Distance(player.position, door.transform.position);
                if (distFromPlayer <= door.interactRange && hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    foundDoor = door;
                    foundCheese = null;
                    foundNote = null;
                    foundPebble = null;
                }
            }

            PebblePickup pebble = hits[i].collider.GetComponent<PebblePickup>();
            if (pebble == null) pebble = hits[i].collider.GetComponentInParent<PebblePickup>();

            if (pebble != null && !pebble.IsCollected)
            {
                float distFromPlayer = Vector3.Distance(player.position, pebble.transform.position);
                if (distFromPlayer <= pebble.interactRange && hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                    foundPebble = pebble;
                    foundCheese = null;
                    foundNote = null;
                    foundDoor = null;
                }
            }
        }

        // Dodatkowe wsparcie: jesli jestes bardzo blisko i patrzysz w strone obiektu (w tym samym kierunku co celownik)
        if (foundCheese == null && foundNote == null && foundDoor == null && foundPebble == null)
        {
            Vector3 aimDirFlat = isFPS ? mainCam.transform.forward : player.forward;
            aimDirFlat.y = 0f;
            if (aimDirFlat.sqrMagnitude > 0.001f) aimDirFlat.Normalize();

            float bestProximityDist = float.MaxValue;

            CheeseKey[] allCheeses = FindObjectsByType<CheeseKey>(FindObjectsSortMode.None);
            foreach (var c in allCheeses)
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

            WallNote[] allNotes = FindObjectsByType<WallNote>(FindObjectsSortMode.None);
            foreach (var n in allNotes)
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

            MazeEndDoor[] allDoors = FindObjectsByType<MazeEndDoor>(FindObjectsSortMode.None);
            foreach (var d in allDoors)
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

            PebblePickup[] allPebbles = FindObjectsByType<PebblePickup>(FindObjectsSortMode.None);
            foreach (var p in allPebbles)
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
            promptText.gameObject.SetActive(hasTarget);
            if (hasTarget)
            {
                promptText.text = currentTargetCheese != null
                    ? currentTargetCheese.interactPrompt
                    : (currentTargetNote != null ? currentTargetNote.interactPrompt
                    : (currentTargetDoor != null ? currentTargetDoor.interactPrompt : currentTargetPebble.interactPrompt));
                promptRect.anchoredPosition = activeCrosshairLocalPos + new Vector2(0f, -34f);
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

        // 3. Podpowiedz "Kliknij E aby podniesc"
        GameObject promptObj = new GameObject("InteractPrompt", typeof(RectTransform));
        promptObj.transform.SetParent(canvas.transform, false);
        promptRect = promptObj.GetComponent<RectTransform>();
        promptRect.anchorMin = new Vector2(0.5f, 0.5f);
        promptRect.anchorMax = new Vector2(0.5f, 0.5f);
        promptRect.sizeDelta = new Vector2(320f, 36f);
        promptRect.anchoredPosition = new Vector2(0f, -34f);

        promptText = promptObj.AddComponent<TextMeshProUGUI>();
        promptText.text = "Kliknij E aby podniesc";
        promptText.fontSize = 18f;
        promptText.fontStyle = FontStyles.Bold;
        promptText.color = new Color(0.92f, 0.85f, 0.68f, 1f);
        promptText.alignment = TextAlignmentOptions.Center;
        promptText.raycastTarget = false;

        Outline promptOut = promptObj.AddComponent<Outline>();
        promptOut.effectColor = new Color(0f, 0f, 0f, 0.92f);
        promptOut.effectDistance = new Vector2(1.5f, -1.5f);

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
