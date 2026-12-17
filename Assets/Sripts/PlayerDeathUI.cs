using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Obsluguje sekwencje smierci gracza:
/// 1. Wylacza sterowanie i opuszcza kamere na poziom podlogi z lekkim przechylem.
/// 2. Stopniowo przyciemnia ekran do czerni.
/// 3. Po chwili pokazuje prosty ekran GAME OVER z przyciskiem Restart.
/// </summary>
public class PlayerDeathUI : MonoBehaviour
{
    [Header("Parametry sekwencji smierci")]
    public float cameraDropDuration = 1.15f;
    public float floorHeightOffset = 0.20f;
    public float fallRollAngle = 68f;
    public float fadeDuration = 1.85f;
    public float gameOverShowDelay = 1.65f;

    private PlayerHealth playerHealth;
    private PlayerController playerController;
    private CameraRig cameraRig;
    private Transform camTransform;

    private CanvasGroup fadeGroup;
    private CanvasGroup gameOverGroup;
    private bool isDeathSequenceActive = false;
    private float deathTimer = 0f;

    private Vector3 camStartPos;
    private Vector3 camTargetPos;
    private Quaternion camStartRot;
    private Quaternion camTargetRot;

    private void Start()
    {
        ResolveReferences();
        BuildUI();
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnPlayerDied -= StartDeathSequence;
        }
    }

    private void ResolveReferences()
    {
        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.OnPlayerDied -= StartDeathSequence;
                playerHealth.OnPlayerDied += StartDeathSequence;
            }
        }

        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        if (cameraRig == null) cameraRig = FindFirstObjectByType<CameraRig>();

        if (camTransform == null)
        {
            Camera cam = (cameraRig != null && cameraRig.cam != null) ? cameraRig.cam : Camera.main;
            if (cam != null) camTransform = cam.transform;
        }
    }

    private void Update()
    {
        if (!isDeathSequenceActive)
        {
            if (playerHealth == null)
            {
                ResolveReferences();
            }
            return;
        }

        deathTimer += Time.unscaledDeltaTime;

        // 1. Opadanie kamery na podloge
        if (camTransform != null)
        {
            float dropT = Mathf.Clamp01(deathTimer / Mathf.Max(0.1f, cameraDropDuration));
            float easedDrop = 1f - Mathf.Pow(1f - dropT, 3f);
            camTransform.position = Vector3.Lerp(camStartPos, camTargetPos, easedDrop);
            camTransform.rotation = Quaternion.Slerp(camStartRot, camTargetRot, easedDrop);
        }

        // 2. Coraz ciemniejszy ekran
        if (fadeGroup != null)
        {
            float fadeT = Mathf.Clamp01(deathTimer / Mathf.Max(0.1f, fadeDuration));
            fadeGroup.alpha = Mathf.Lerp(0f, 0.94f, fadeT);
        }

        // 3. Pojawienie sie napisu GAME OVER i przycisku Restart
        if (gameOverGroup != null && deathTimer >= gameOverShowDelay)
        {
            float uiT = Mathf.Clamp01((deathTimer - gameOverShowDelay) / 0.65f);
            gameOverGroup.alpha = uiT;
            gameOverGroup.interactable = uiT > 0.8f;
            gameOverGroup.blocksRaycasts = uiT > 0.8f;
        }
    }

    public void StartDeathSequence()
    {
        if (isDeathSequenceActive) return;
        isDeathSequenceActive = true;
        deathTimer = 0f;

        ResolveReferences();

        if (playerController != null) playerController.enabled = false;
        if (cameraRig != null) cameraRig.enabled = false;

        CheeseSniffController sniff = FindFirstObjectByType<CheeseSniffController>();
        if (sniff != null) sniff.enabled = false;

        MinecraftInventoryUI inv = FindFirstObjectByType<MinecraftInventoryUI>();
        if (inv != null && inv.IsOpen) inv.SetInventoryOpen(false);

        if (camTransform != null)
        {
            // 1. Błyskawiczne przełączenie kamery na pozycję FPS gracza
            if (cameraRig != null && cameraRig.cameraSprintAnchor != null)
            {
                camTransform.position = cameraRig.cameraSprintAnchor.position;
            }
            else if (playerController != null)
            {
                camTransform.position = playerController.transform.position + Vector3.up * 1.45f;
            }

            // 2. Ukrycie modelu gracza, żeby nie przesłaniał kamery FPS podczas upadku
            HidePlayerModel();

            camStartPos = camTransform.position;
            camStartRot = camTransform.rotation;

            float groundY = playerController != null
                ? playerController.transform.position.y
                : camStartPos.y - 1.5f;

            if (Physics.Raycast(camStartPos, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                groundY = hit.point.y;
            }

            camTargetPos = new Vector3(camStartPos.x, groundY + floorHeightOffset, camStartPos.z);

            // 3. Obrót kamery w stronę najbliższego kota podczas upadku na podłogę
            EnemyStalker nearestCat = FindNearestCat(camTargetPos);
            if (nearestCat != null)
            {
                Vector3 catLookTarget = nearestCat.transform.position + Vector3.up * 0.75f;
                Vector3 toCat = catLookTarget - camTargetPos;
                if (toCat.sqrMagnitude > 0.01f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(toCat.normalized, Vector3.up);
                    camTargetRot = lookRot * Quaternion.Euler(-8f, 0f, fallRollAngle);
                }
                else
                {
                    Vector3 euler = camStartRot.eulerAngles;
                    camTargetRot = Quaternion.Euler(-12f, euler.y, fallRollAngle);
                }
            }
            else
            {
                Vector3 euler = camStartRot.eulerAngles;
                camTargetRot = Quaternion.Euler(-12f, euler.y, fallRollAngle);
            }
        }

        if (fadeGroup != null) fadeGroup.gameObject.SetActive(true);
        if (gameOverGroup != null) gameOverGroup.gameObject.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void HidePlayerModel()
    {
        if (cameraRig != null && cameraRig.fadeRenderers != null && cameraRig.fadeRenderers.Length > 0)
        {
            for (int i = 0; i < cameraRig.fadeRenderers.Length; i++)
            {
                if (cameraRig.fadeRenderers[i] != null)
                    cameraRig.fadeRenderers[i].enabled = false;
            }
            return;
        }

        if (playerController != null)
        {
            Renderer[] renderers = playerController.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].enabled = false;
            }
        }
    }

    private EnemyStalker FindNearestCat(Vector3 fromPos)
    {
        EnemyStalker[] cats = FindObjectsByType<EnemyStalker>(FindObjectsSortMode.None);
        EnemyStalker best = null;
        float bestDist = 18f;

        for (int i = 0; i < cats.Length; i++)
        {
            if (cats[i] == null) continue;
            float d = Vector3.Distance(fromPos, cats[i].transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = cats[i];
            }
        }

        return best;
    }

    private void RestartScene()
    {
        RetroMainMenuUI.SkipMenuOnNextLoad = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void GoToMainMenu()
    {
        RetroMainMenuUI.SkipMenuOnNextLoad = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void BuildUI()
    {
        if (fadeGroup != null) return;

        GameObject canvasObj = new GameObject("PlayerDeathCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Czarna nakladka sciemniajaca ekran
        GameObject fadeObj = new GameObject("DeathFadeOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        fadeObj.transform.SetParent(canvas.transform, false);
        RectTransform fadeRt = fadeObj.GetComponent<RectTransform>();
        fadeRt.anchorMin = Vector2.zero;
        fadeRt.anchorMax = Vector2.one;
        fadeRt.offsetMin = Vector2.zero;
        fadeRt.offsetMax = Vector2.zero;

        Image fadeImg = fadeObj.GetComponent<Image>();
        fadeImg.color = Color.black;
        fadeImg.raycastTarget = false;

        fadeGroup = fadeObj.GetComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeObj.SetActive(false);

        // Panel GAME OVER
        GameObject goPanel = new GameObject("GameOverPanel", typeof(RectTransform), typeof(CanvasGroup));
        goPanel.transform.SetParent(canvas.transform, false);
        RectTransform goRt = goPanel.GetComponent<RectTransform>();
        goRt.anchorMin = new Vector2(0.5f, 0.5f);
        goRt.anchorMax = new Vector2(0.5f, 0.5f);
        goRt.sizeDelta = new Vector2(620f, 300f);

        gameOverGroup = goPanel.GetComponent<CanvasGroup>();
        gameOverGroup.alpha = 0f;
        gameOverGroup.interactable = false;
        gameOverGroup.blocksRaycasts = false;
        goPanel.SetActive(false);

        // Napis GAME OVER
        GameObject titleObj = new GameObject("GameOverText", typeof(RectTransform));
        titleObj.transform.SetParent(goPanel.transform, false);
        RectTransform titleRt = titleObj.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 1f);
        titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, -10f);
        titleRt.sizeDelta = new Vector2(600f, 96f);

        TextMeshProUGUI titleTmp = titleObj.AddComponent<TextMeshProUGUI>();
        titleTmp.text = "GAME OVER";
        titleTmp.fontSize = 72f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = new Color(0.86f, 0.14f, 0.14f, 1f);
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.raycastTarget = false;

        // Podtytul
        GameObject subObj = new GameObject("SubtitleText", typeof(RectTransform));
        subObj.transform.SetParent(goPanel.transform, false);
        RectTransform subRt = subObj.GetComponent<RectTransform>();
        subRt.anchorMin = new Vector2(0.5f, 0.5f);
        subRt.anchorMax = new Vector2(0.5f, 0.5f);
        subRt.anchoredPosition = new Vector2(0f, 10f);
        subRt.sizeDelta = new Vector2(520f, 40f);

        TextMeshProUGUI subTmp = subObj.AddComponent<TextMeshProUGUI>();
        subTmp.text = "The cat caught you.";
        subTmp.fontSize = 24f;
        subTmp.color = new Color(0.82f, 0.82f, 0.82f, 1f);
        subTmp.alignment = TextAlignmentOptions.Center;
        subTmp.raycastTarget = false;

        // Przycisk RESTART (po lewej)
        CreateActionButton(goPanel.transform, "RestartButton", "RESTART", new Vector2(-120f, 20f), RestartScene);
        // Przycisk MAIN MENU (po prawej)
        CreateActionButton(goPanel.transform, "MainMenuButton", "MAIN MENU", new Vector2(120f, 20f), GoToMainMenu);

        UIButtonAudio.AttachAllIn(canvas.transform);
    }

    private void CreateActionButton(Transform parent, string name, string label, Vector2 anchoredPos, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        btnObj.transform.SetParent(parent, false);
        RectTransform btnRt = btnObj.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0f);
        btnRt.anchorMax = new Vector2(0.5f, 0f);
        btnRt.pivot = new Vector2(0.5f, 0f);
        btnRt.anchoredPosition = anchoredPos;
        btnRt.sizeDelta = new Vector2(210f, 54f);

        Image btnImg = btnObj.GetComponent<Image>();
        btnImg.color = new Color(0.18f, 0.18f, 0.20f, 0.95f);

        Outline btnOut = btnObj.GetComponent<Outline>();
        btnOut.effectColor = new Color(0.86f, 0.14f, 0.14f, 0.9f);
        btnOut.effectDistance = new Vector2(2f, -2f);

        Button btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        GameObject btnTextObj = new GameObject("Label", typeof(RectTransform));
        btnTextObj.transform.SetParent(btnObj.transform, false);
        RectTransform btnTextRt = btnTextObj.GetComponent<RectTransform>();
        btnTextRt.anchorMin = Vector2.zero;
        btnTextRt.anchorMax = Vector2.one;
        btnTextRt.offsetMin = Vector2.zero;
        btnTextRt.offsetMax = Vector2.zero;

        TextMeshProUGUI btnTmp = btnTextObj.AddComponent<TextMeshProUGUI>();
        btnTmp.text = label;
        btnTmp.fontSize = 22f;
        btnTmp.fontStyle = FontStyles.Bold;
        btnTmp.color = Color.white;
        btnTmp.alignment = TextAlignmentOptions.Center;
        btnTmp.raycastTarget = false;
    }
}
