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
    private GameObject settingsPanel;
    private GameObject loadingPanel;
    private GameObject pausePanel;

    private TextMeshProUGUI pebblesToggleLabel;
    private TextMeshProUGUI staminaToggleLabel;
    private TextMeshProUGUI volumeValueLabel;
    private TextMeshProUGUI sensValueLabel;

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

    private void Awake()
    {
        ResolveGameplayRefs();
        SetGameplayFrozen(true);
    }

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
        if (settingsPanel != null) settingsPanel.SetActive(false);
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
        if (settingsPanel != null) settingsPanel.SetActive(false);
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
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(true);
    }

    private void CloseControls()
    {
        if (controlsPanel != null) controlsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (controlsOpenedFromPause)
        {
            if (pausePanel != null) pausePanel.SetActive(true);
        }
        else
        {
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        }
    }

    private void OpenSettings(bool fromPause)
    {
        controlsOpenedFromPause = fromPause;
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
        RefreshSettingsLabels();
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

        RectTransform box = CreateRetroBox(mainMenuPanel.transform, "MainMenuBox", new Vector2(680f, 540f));
        CreateTitleText(box, gameTitle, 66f, new Color(0.86f, 0.72f, 0.42f, 1f), new Vector2(0f, 175f));

        CreateRetroButton(box, "PLAY", new Vector2(0f, 55f), new Vector2(320f, 54f), OnPlayClicked);
        CreateRetroButton(box, "SETTINGS", new Vector2(0f, -15f), new Vector2(320f, 54f), () => OpenSettings(false));
        CreateRetroButton(box, "CONTROLS", new Vector2(0f, -85f), new Vector2(320f, 54f), () => OpenControls(false));
        CreateRetroButton(box, "QUIT", new Vector2(0f, -155f), new Vector2(320f, 54f), QuitGame);

        CreateSubtitleText(box, "CATACOMBS EDITION  //  VER 0.1", 14f, new Color(0.48f, 0.42f, 0.34f, 1f), new Vector2(0f, -225f));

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
            "Q + HOLD LMB  -  Aim & Throw Pebble (Experimental)\n" +
            "E             -  Take Item / Tear Note / Open Door\n" +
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

        RectTransform pauseBox = CreateRetroBox(pausePanel.transform, "PauseBox", new Vector2(500f, 500f));
        CreateTitleText(pauseBox, "PAUSED", 48f, new Color(0.96f, 0.77f, 0.25f, 1f), new Vector2(0f, 175f));
        CreateRetroButton(pauseBox, "RESUME", new Vector2(0f, 82f), new Vector2(300f, 52f), () => SetPaused(false));
        CreateRetroButton(pauseBox, "SETTINGS", new Vector2(0f, 16f), new Vector2(300f, 52f), () => OpenSettings(true));
        CreateRetroButton(pauseBox, "CONTROLS", new Vector2(0f, -50f), new Vector2(300f, 52f), () => OpenControls(true));
        CreateRetroButton(pauseBox, "MAIN MENU", new Vector2(0f, -116f), new Vector2(300f, 52f), ReturnToMainMenu);
        CreateRetroButton(pauseBox, "QUIT", new Vector2(0f, -182f), new Vector2(300f, 52f), QuitGame);
        pausePanel.SetActive(false);

        BuildSettingsPanel(canvasObj.transform);

        UIButtonAudio.AttachAllIn(canvasObj.transform);
    }

    private void BuildSettingsPanel(Transform parent)
    {
        GameSettings.EnsureLoaded();

        settingsPanel = CreateFullScreenBackdrop(parent, "SettingsPanel", Color.black);
        BuildScanlines(settingsPanel.transform);

        RectTransform box = CreateRetroBox(settingsPanel.transform, "SettingsBox", new Vector2(720f, 560f));
        CreateTitleText(box, "SETTINGS", 44f, new Color(0.86f, 0.72f, 0.42f, 1f), new Vector2(0f, 215f));

        // 1. Master Volume
        volumeValueLabel = CreateRetroSlider(box, "MASTER VOLUME", new Vector2(0f, 128f), 0f, 1f, GameSettings.MasterVolume, val =>
        {
            GameSettings.MasterVolume = val;
            RefreshSettingsLabels();
        });

        // 2. Mouse Sensitivity
        sensValueLabel = CreateRetroSlider(box, "MOUSE SENSITIVITY", new Vector2(0f, 48f), 0.5f, 8f, GameSettings.MouseSensitivity, val =>
        {
            GameSettings.MouseSensitivity = val;
            RefreshSettingsLabels();
        });

        // 3. Sekcja Eksperymentalna
        CreateSubtitleText(box, "EXPERIMENTAL MECHANICS", 18f, new Color(0.82f, 0.26f, 0.22f, 1f), new Vector2(0f, -28f));

        CreateRetroButton(box, "THROWABLE PEBBLES: ON", new Vector2(0f, -82f), new Vector2(460f, 48f), () =>
        {
            GameSettings.ExperimentalPebblesEnabled = !GameSettings.ExperimentalPebblesEnabled;
            RefreshSettingsLabels();
        });
        Transform toggleBtn = box.Find("Btn_THROWABLE PEBBLES: ON");
        if (toggleBtn != null)
            pebblesToggleLabel = toggleBtn.Find("Label")?.GetComponent<TextMeshProUGUI>();

        CreateRetroButton(box, "STAMINA BAR: ON", new Vector2(0f, -140f), new Vector2(460f, 48f), () =>
        {
            GameSettings.ExperimentalStaminaEnabled = !GameSettings.ExperimentalStaminaEnabled;
            RefreshSettingsLabels();
        });
        Transform staminaBtn = box.Find("Btn_STAMINA BAR: ON");
        if (staminaBtn != null)
            staminaToggleLabel = staminaBtn.Find("Label")?.GetComponent<TextMeshProUGUI>();

        CreateRetroButton(box, "BACK", new Vector2(0f, -215f), new Vector2(260f, 52f), CloseControls);
        RefreshSettingsLabels();
        settingsPanel.SetActive(false);
    }

    private TextMeshProUGUI CreateRetroSlider(Transform parent, string title, Vector2 pos, float min, float max, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
    {
        GameObject row = new GameObject($"SliderRow_{title}", typeof(RectTransform));
        row.transform.SetParent(parent, false);
        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 0.5f);
        rowRt.anchorMax = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = pos;
        rowRt.sizeDelta = new Vector2(560f, 64f);

        GameObject lblObj = new GameObject("Label", typeof(RectTransform));
        lblObj.transform.SetParent(row.transform, false);
        RectTransform lblRt = lblObj.GetComponent<RectTransform>();
        lblRt.anchorMin = new Vector2(0f, 0.55f);
        lblRt.anchorMax = new Vector2(0.7f, 1f);
        lblRt.offsetMin = Vector2.zero;
        lblRt.offsetMax = Vector2.zero;
        TextMeshProUGUI lblTmp = lblObj.AddComponent<TextMeshProUGUI>();
        lblTmp.text = title;
        lblTmp.fontSize = 18f;
        lblTmp.fontStyle = FontStyles.Bold;
        lblTmp.color = new Color(0.92f, 0.85f, 0.68f, 1f);
        lblTmp.alignment = TextAlignmentOptions.MidlineLeft;

        GameObject valObj = new GameObject("Value", typeof(RectTransform));
        valObj.transform.SetParent(row.transform, false);
        RectTransform valRt = valObj.GetComponent<RectTransform>();
        valRt.anchorMin = new Vector2(0.7f, 0.55f);
        valRt.anchorMax = new Vector2(1f, 1f);
        valRt.offsetMin = Vector2.zero;
        valRt.offsetMax = Vector2.zero;
        TextMeshProUGUI valTmp = valObj.AddComponent<TextMeshProUGUI>();
        valTmp.fontSize = 18f;
        valTmp.fontStyle = FontStyles.Bold;
        valTmp.color = Color.white;
        valTmp.alignment = TextAlignmentOptions.MidlineRight;

        GameObject slObj = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        slObj.transform.SetParent(row.transform, false);
        RectTransform slRt = slObj.GetComponent<RectTransform>();
        slRt.anchorMin = new Vector2(0f, 0.08f);
        slRt.anchorMax = new Vector2(1f, 0.44f);
        slRt.offsetMin = Vector2.zero;
        slRt.offsetMax = Vector2.zero;

        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(slObj.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
        bgObj.GetComponent<Image>().color = new Color(0.14f, 0.12f, 0.11f, 1f);

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(slObj.transform, false);
        RectTransform faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one;
        faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(fillArea.transform, false);
        RectTransform fillRt = fillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
        fillObj.GetComponent<Image>().color = new Color(0.82f, 0.56f, 0.15f, 1f);

        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(slObj.transform, false);
        RectTransform haRt = handleArea.GetComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero; haRt.anchorMax = Vector2.one;
        haRt.offsetMin = Vector2.zero; haRt.offsetMax = Vector2.zero;

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleObj.transform.SetParent(handleArea.transform, false);
        RectTransform hRt = handleObj.GetComponent<RectTransform>();
        hRt.sizeDelta = new Vector2(16f, 28f);
        handleObj.GetComponent<Image>().color = new Color(0.95f, 0.85f, 0.55f, 1f);

        Slider slider = slObj.GetComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = hRt;
        slider.targetGraphic = handleObj.GetComponent<Image>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = initialValue;
        slider.onValueChanged.AddListener(onChanged);

        return valTmp;
    }

    private void RefreshSettingsLabels()
    {
        if (volumeValueLabel != null)
            volumeValueLabel.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
        if (sensValueLabel != null)
            sensValueLabel.text = $"{GameSettings.MouseSensitivity:F1}";
        if (pebblesToggleLabel != null)
            pebblesToggleLabel.text = $"THROWABLE PEBBLES: {(GameSettings.ExperimentalPebblesEnabled ? "ON" : "OFF")}";
        if (staminaToggleLabel != null)
            staminaToggleLabel.text = $"STAMINA BAR: {(GameSettings.ExperimentalStaminaEnabled ? "ON" : "OFF")}";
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

        boxObj.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.05f, 0.98f);
        Outline outline = boxObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.34f, 0.18f, 1f);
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
        img.color = new Color(0.11f, 0.09f, 0.085f, 1f);

        Outline outline = btnObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.34f, 0.18f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = btnObj.GetComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color(0.11f, 0.09f, 0.085f, 1f);
        colors.highlightedColor = new Color(0.36f, 0.09f, 0.09f, 1f);
        colors.pressedColor = new Color(0.50f, 0.12f, 0.12f, 1f);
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
