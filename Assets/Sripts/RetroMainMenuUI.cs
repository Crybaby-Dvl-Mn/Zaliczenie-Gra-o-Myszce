using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Retro Main Menu (PSX / CRT style) dla gry MOUSE RAIDER.
/// - Zawiera ekran startowy, ekran ladowania podczas generacji labiryntu oraz menu pauzy pod klawiszem Escape.
/// </summary>
public class RetroMainMenuUI : MonoBehaviour
{
    public static bool SkipMenuOnNextLoad = false;

    [Header("Ustawienia")]
    public string gameTitle = "MOUSE RAIDER";
    public KeyCode pauseKey = KeyCode.Escape;

    private Canvas menuCanvas;
    private GameObject mainMenuPanel;
    private GameObject controlsPanel;
    private GameObject loadingPanel;
    private GameObject pausePanel;

    private Image loadingBarFill;
    private TextMeshProUGUI loadingStatusText;
    private TextMeshProUGUI loadingTitleText;

    private bool isInMainMenu = false;
    private bool isLoading = false;
    private bool isPaused = false;
    private bool controlsOpenedFromPause = false;
    private bool wasInventoryOpenPrevFrame = false;

    private PlayerController playerController;
    private CameraRig cameraRig;
    private CheeseSniffController sniffController;
    private MinecraftInventoryUI inventoryUI;
    private PlayerHealth playerHealth;

    public bool IsMenuOrPauseActive => isInMainMenu || isLoading || isPaused;

    private void Start()
    {
        ResolveGameplayRefs();
        BuildRetroUI();

        if (SkipMenuOnNextLoad)
        {
            SkipMenuOnNextLoad = false;
            StartCoroutine(BeginGameWithLoadingSequence());
        }
        else
        {
            ShowMainMenu();
        }
    }

    private void Update()
    {
        if (inventoryUI == null) inventoryUI = FindFirstObjectByType<MinecraftInventoryUI>();
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();

        bool invOpenNow = inventoryUI != null && inventoryUI.IsOpen;

        if (!isInMainMenu && !isLoading && Input.GetKeyDown(pauseKey))
        {
            // Jesli w tej samej klatce lub chwile wczesniej zamykano ekwipunek przez Esc, nie otwieraj od razu pauzy
            if (!invOpenNow && !wasInventoryOpenPrevFrame && (playerHealth == null || !playerHealth.IsDead))
            {
                if (controlsPanel != null && controlsPanel.activeSelf)
                {
                    CloseControls();
                }
                else
                {
                    SetPaused(!isPaused);
                }
            }
        }

        wasInventoryOpenPrevFrame = invOpenNow;
    }

    private void ResolveGameplayRefs()
    {
        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        if (cameraRig == null) cameraRig = FindFirstObjectByType<CameraRig>();
        if (sniffController == null) sniffController = FindFirstObjectByType<CheeseSniffController>();
        if (inventoryUI == null) inventoryUI = FindFirstObjectByType<MinecraftInventoryUI>();
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
    }

    private void SetGameplayFrozen(bool frozen)
    {
        ResolveGameplayRefs();

        Time.timeScale = frozen ? 0f : 1f;
        if (playerController != null) playerController.enabled = !frozen;
        if (cameraRig != null) cameraRig.enabled = !frozen;
        if (sniffController != null) sniffController.enabled = !frozen;

        Cursor.lockState = frozen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = frozen;
    }

    public void ShowMainMenu()
    {
        isInMainMenu = true;
        isPaused = false;
        isLoading = false;

        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (controlsPanel != null) controlsPanel.SetActive(false);
        if (loadingPanel != null) loadingPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        SetGameplayFrozen(true);
    }

    private void OnPlayClicked()
    {
        if (isLoading) return;
        StartCoroutine(BeginGameWithLoadingSequence());
    }

    private IEnumerator BeginGameWithLoadingSequence()
    {
        isInMainMenu = false;
        isPaused = false;
        isLoading = true;

        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (loadingPanel != null) loadingPanel.SetActive(true);

        SetGameplayFrozen(true);

        SetLoadingProgress(0.20f, "CARVING MAZE CORRIDORS...");
        yield return null;
        yield return new WaitForSecondsRealtime(0.18f);

        MazeGenerationController mazeCtrl = FindFirstObjectByType<MazeGenerationController>();
        if (mazeCtrl != null)
        {
            SetLoadingProgress(0.55f, "PLACING ROOMS & BAKING NAVMESH...");
            yield return null;
            mazeCtrl.GenerateMazeFromController();
        }

        SetLoadingProgress(0.90f, "AWAKENING THE STALKER...");
        yield return null;
        yield return new WaitForSecondsRealtime(0.20f);

        SetLoadingProgress(1.0f, "READY!");
        yield return new WaitForSecondsRealtime(0.15f);

        if (loadingPanel != null) loadingPanel.SetActive(false);
        isLoading = false;
        SetGameplayFrozen(false);
    }

    private void SetLoadingProgress(float progress, string status)
    {
        if (loadingBarFill != null) loadingBarFill.fillAmount = Mathf.Clamp01(progress);
        if (loadingStatusText != null) loadingStatusText.text = status;
    }

    public void SetPaused(bool paused)
    {
        isPaused = paused;
        if (pausePanel != null) pausePanel.SetActive(paused);
        if (!paused && controlsPanel != null) controlsPanel.SetActive(false);

        if (paused && inventoryUI != null && inventoryUI.IsOpen)
        {
            inventoryUI.SetInventoryOpen(false);
        }

        SetGameplayFrozen(paused);
    }

    private void OpenControls(bool fromPause)
    {
        controlsOpenedFromPause = fromPause;
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(true);
    }

    private void CloseControls()
    {
        if (controlsPanel != null) controlsPanel.SetActive(false);
        if (controlsOpenedFromPause)
        {
            if (pausePanel != null) pausePanel.SetActive(true);
        }
        else
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        }
    }

    private void ReturnToMainMenu()
    {
        SkipMenuOnNextLoad = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // =========================================================================
    // BUDOWANIE RETRO INTERFEJSU
    // =========================================================================
    private void BuildRetroUI()
    {
        if (menuCanvas != null) return;

        GameObject canvasObj = new GameObject("RetroMainMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        menuCanvas = canvasObj.GetComponent<Canvas>();
        menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        menuCanvas.sortingOrder = 150;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // 1. Ekran glowny (Main Menu) - w pelni czarne tlo
        mainMenuPanel = CreateFullScreenBackdrop(canvasObj.transform, "MainMenuPanel", Color.black);
        BuildScanlines(mainMenuPanel.transform);

        RectTransform box = CreateRetroBox(mainMenuPanel.transform, "MainMenuBox", new Vector2(680f, 520f));
        CreateTitleText(box, gameTitle, 64f, new Color(0.96f, 0.77f, 0.25f, 1f), new Vector2(0f, 165f));
        CreateSubtitleText(box, "ESCAPE THE BLIND STALKER", 20f, new Color(0.82f, 0.26f, 0.22f, 1f), new Vector2(0f, 102f));

        CreateRetroButton(box, "PLAY", new Vector2(0f, 10f), new Vector2(320f, 58f), OnPlayClicked);
        CreateRetroButton(box, "CONTROLS", new Vector2(0f, -66f), new Vector2(320f, 58f), () => OpenControls(false));
        CreateRetroButton(box, "QUIT", new Vector2(0f, -142f), new Vector2(320f, 58f), QuitGame);

        CreateSubtitleText(box, "VER 0.1  //  PSX EDITION", 14f, new Color(0.55f, 0.55f, 0.58f, 1f), new Vector2(0f, -220f));

        // 2. Ekran sterowania (Controls)
        controlsPanel = CreateFullScreenBackdrop(canvasObj.transform, "ControlsPanel", Color.black);
        BuildScanlines(controlsPanel.transform);

        RectTransform ctrlBox = CreateRetroBox(controlsPanel.transform, "ControlsBox", new Vector2(720f, 560f));
        CreateTitleText(ctrlBox, "CONTROLS", 44f, new Color(0.96f, 0.77f, 0.25f, 1f), new Vector2(0f, 215f));

        string controlsText =
            "WASD          -  Move\n" +
            "SHIFT         -  Sprint\n" +
            "CTRL          -  Crouch / Slide (while sprinting)\n" +
            "SPACE         -  Climb low obstacles\n" +
            "HOLD X        -  Sniff for Cheese\n" +
            "E             -  Take Cheese / Tear Wall Note / Open Door\n" +
            "I             -  Inventory & Notebook\n" +
            "TAB           -  Expand Minimap\n" +
            "ESC           -  Pause Menu";

        GameObject cTextObj = new GameObject("ControlsList", typeof(RectTransform));
        cTextObj.transform.SetParent(ctrlBox, false);
        RectTransform cRt = cTextObj.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0.5f, 0.5f);
        cRt.anchorMax = new Vector2(0.5f, 0.5f);
        cRt.anchoredPosition = new Vector2(0f, 10f);
        cRt.sizeDelta = new Vector2(620f, 320f);

        TextMeshProUGUI cTmp = cTextObj.AddComponent<TextMeshProUGUI>();
        cTmp.text = controlsText;
        cTmp.fontSize = 21f;
        cTmp.color = new Color(0.90f, 0.90f, 0.88f, 1f);
        cTmp.alignment = TextAlignmentOptions.Left;
        cTmp.lineSpacing = 12f;

        CreateRetroButton(ctrlBox, "BACK", new Vector2(0f, -210f), new Vector2(260f, 54f), CloseControls);
        controlsPanel.SetActive(false);

        // 3. Ekran ladowania labiryntu (Loading Screen)
        loadingPanel = CreateFullScreenBackdrop(canvasObj.transform, "LoadingPanel", Color.black);
        BuildScanlines(loadingPanel.transform);

        RectTransform loadBox = CreateRetroBox(loadingPanel.transform, "LoadingBox", new Vector2(640f, 240f));
        loadingTitleText = CreateTitleText(loadBox, "LOADING MAZE...", 38f, new Color(0.96f, 0.77f, 0.25f, 1f), new Vector2(0f, 48f));
        loadingStatusText = CreateSubtitleText(loadBox, "PREPARING...", 18f, new Color(0.80f, 0.80f, 0.82f, 1f), new Vector2(0f, -48f));

        GameObject barBgObj = new GameObject("LoadingBarBg", typeof(RectTransform), typeof(Image), typeof(Outline));
        barBgObj.transform.SetParent(loadBox, false);
        RectTransform barBgRt = barBgObj.GetComponent<RectTransform>();
        barBgRt.anchorMin = new Vector2(0.5f, 0.5f);
        barBgRt.anchorMax = new Vector2(0.5f, 0.5f);
        barBgRt.anchoredPosition = new Vector2(0f, -4f);
        barBgRt.sizeDelta = new Vector2(500f, 28f);
        barBgObj.GetComponent<Image>().color = new Color(0.10f, 0.10f, 0.12f, 1f);
        Outline barOut = barBgObj.GetComponent<Outline>();
        barOut.effectColor = new Color(0.85f, 0.62f, 0.18f, 1f);
        barOut.effectDistance = new Vector2(2f, -2f);

        GameObject barFillObj = new GameObject("LoadingBarFill", typeof(RectTransform), typeof(Image));
        barFillObj.transform.SetParent(barBgObj.transform, false);
        RectTransform fillRt = barFillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(4f, 4f);
        fillRt.offsetMax = new Vector2(-4f, -4f);

        loadingBarFill = barFillObj.GetComponent<Image>();
        loadingBarFill.color = new Color(0.96f, 0.77f, 0.25f, 1f);
        loadingBarFill.type = Image.Type.Filled;
        loadingBarFill.fillMethod = Image.FillMethod.Horizontal;
        loadingBarFill.fillAmount = 0f;
        loadingPanel.SetActive(false);

        // 4. Menu pauzy pod Escape (Pause Menu)
        pausePanel = CreateFullScreenBackdrop(canvasObj.transform, "PausePanel", new Color(0.02f, 0.02f, 0.04f, 0.85f));
        BuildScanlines(pausePanel.transform);

        RectTransform pauseBox = CreateRetroBox(pausePanel.transform, "PauseBox", new Vector2(500f, 440f));
        CreateTitleText(pauseBox, "PAUSED", 48f, new Color(0.96f, 0.77f, 0.25f, 1f), new Vector2(0f, 150f));
        CreateRetroButton(pauseBox, "RESUME", new Vector2(0f, 52f), new Vector2(300f, 54f), () => SetPaused(false));
        CreateRetroButton(pauseBox, "CONTROLS", new Vector2(0f, -18f), new Vector2(300f, 54f), () => OpenControls(true));
        CreateRetroButton(pauseBox, "MAIN MENU", new Vector2(0f, -88f), new Vector2(300f, 54f), ReturnToMainMenu);
        CreateRetroButton(pauseBox, "QUIT", new Vector2(0f, -158f), new Vector2(300f, 54f), QuitGame);
        pausePanel.SetActive(false);
    }

    private GameObject CreateFullScreenBackdrop(Transform parent, string name, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        obj.GetComponent<Image>().color = color;
        return obj;
    }

    private void BuildScanlines(Transform parent)
    {
        // Subtelne poziome linie CRT nadajace retro klimat
        for (int i = 0; i < 45; i++)
        {
            GameObject line = new GameObject($"Scanline_{i}", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(parent, false);
            RectTransform rt = line.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, i / 45f);
            rt.anchorMax = new Vector2(1f, i / 45f);
            rt.sizeDelta = new Vector2(0f, 2f);
            Image img = line.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.22f);
            img.raycastTarget = false;
        }
    }

    private RectTransform CreateRetroBox(Transform parent, string name, Vector2 size)
    {
        GameObject boxObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        boxObj.transform.SetParent(parent, false);
        RectTransform rt = boxObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;

        boxObj.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.09f, 0.96f);
        Outline outline = boxObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.62f, 0.18f, 1f);
        outline.effectDistance = new Vector2(3f, -3f);

        return rt;
    }

    private TextMeshProUGUI CreateTitleText(Transform parent, string text, float fontSize, Color color, Vector2 pos)
    {
        GameObject obj = new GameObject("Title", typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(640f, 90f);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private TextMeshProUGUI CreateSubtitleText(Transform parent, string text, float fontSize, Color color, Vector2 pos)
    {
        GameObject obj = new GameObject("Subtitle", typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(600f, 40f);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void CreateRetroButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject($"Btn_{label}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        btnObj.transform.SetParent(parent, false);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        img.color = new Color(0.12f, 0.12f, 0.16f, 1f);

        Outline outline = btnObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.75f, 0.55f, 0.18f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = btnObj.GetComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color(0.12f, 0.12f, 0.16f, 1f);
        colors.highlightedColor = new Color(0.26f, 0.20f, 0.08f, 1f);
        colors.pressedColor = new Color(0.36f, 0.27f, 0.10f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        GameObject txtObj = new GameObject("Label", typeof(RectTransform));
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 24f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }
}
