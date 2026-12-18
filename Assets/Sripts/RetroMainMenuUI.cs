using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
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
    private TextMeshProUGUI watcherEyesToggleLabel;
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
                if ((controlsPanel != null && controlsPanel.activeSelf) ||
                    (settingsPanel != null && settingsPanel.activeSelf))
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

    private static Sprite crimsonGlowSprite;
    private static Sprite steelBlueBarSprite;
    private static Sprite slateHeaderSprite;

    // =========================================================================
    // BUDOWANIE INTERFEJSU W STYLU DEMON'S SOULS (2009)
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

        // 1. Ekran glowny (Main Menu) - styl Demon's Souls 2009 (czyste czarne tlo, bialy tytul, czerwony glow pod opcjami)
        mainMenuPanel = CreateFullScreenBackdrop(canvasObj.transform, "MainMenuPanel", Color.black);

        GameObject titleObj = new GameObject("MainTitle", typeof(RectTransform));
        titleObj.transform.SetParent(mainMenuPanel.transform, false);
        RectTransform titleRt = titleObj.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 0.5f);
        titleRt.anchorMax = new Vector2(0.5f, 0.5f);
        titleRt.anchoredPosition = new Vector2(0f, 145f);
        titleRt.sizeDelta = new Vector2(1100f, 180f);
        TextMeshProUGUI mainTitleTmp = titleObj.AddComponent<TextMeshProUGUI>();
        mainTitleTmp.text = gameTitle;
        mainTitleTmp.fontSize = 112f;
        mainTitleTmp.fontStyle = FontStyles.Bold;
        mainTitleTmp.characterSpacing = 10f;
        mainTitleTmp.color = new Color(0.95f, 0.94f, 0.90f, 1f);
        mainTitleTmp.alignment = TextAlignmentOptions.Center;
        mainTitleTmp.raycastTarget = false;

        CreateDeSMainMenuOption(mainMenuPanel.transform, "PLAY", new Vector2(0f, -65f), OnPlayClicked, defaultHighlighted: true);
        CreateDeSMainMenuOption(mainMenuPanel.transform, "SETTINGS", new Vector2(0f, -125f), () => OpenSettings(false));
        CreateDeSMainMenuOption(mainMenuPanel.transform, "CONTROLS", new Vector2(0f, -185f), () => OpenControls(false));
        CreateDeSMainMenuOption(mainMenuPanel.transform, "QUIT", new Vector2(0f, -245f), QuitGame);

        CreateSubtitleText(mainMenuPanel.transform, "MOUSE RAIDER  //  CATACOMBS EDITION", 15f, new Color(0.50f, 0.48f, 0.44f, 1f), new Vector2(0f, -390f));

        // 2. Ekran sterowania (Controls) - styl panelu System z Demon's Souls
        controlsPanel = CreateFullScreenBackdrop(canvasObj.transform, "ControlsPanel", new Color(0.02f, 0.02f, 0.02f, 0.92f));
        BuildDeSScreenChrome(controlsPanel.transform, "Controls", "Review key bindings and actions.", "Click: Select   Esc: Back");

        RectTransform ctrlBox = CreateDeSFrameBox(controlsPanel.transform, "ControlsBox", new Vector2(860f, 540f), new Vector2(0f, -10f));
        string controlsText =
            "WASD              Move\n" +
            "SHIFT             Sprint (uses Stamina)\n" +
            "CTRL              Crouch / Slide while sprinting\n" +
            "SPACE             Climb low obstacles\n" +
            "HOLD X            Sniff for Cheese\n" +
            "Q + HOLD LMB      Aim & Throw Pebble (Experimental)\n" +
            "E                 Take Item / Tear Note / Open Door\n" +
            "I                 Inventory & Notebook\n" +
            "TAB               Expand Minimap\n" +
            "ESC               Pause / System Menu";

        GameObject cTextObj = new GameObject("ControlsList", typeof(RectTransform));
        cTextObj.transform.SetParent(ctrlBox, false);
        RectTransform cRt = cTextObj.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0.5f, 0.5f);
        cRt.anchorMax = new Vector2(0.5f, 0.5f);
        cRt.anchoredPosition = new Vector2(0f, 34f);
        cRt.sizeDelta = new Vector2(760f, 360f);

        TextMeshProUGUI cTmp = cTextObj.AddComponent<TextMeshProUGUI>();
        cTmp.text = controlsText;
        cTmp.fontSize = 21f;
        cTmp.color = new Color(0.86f, 0.82f, 0.74f, 1f);
        cTmp.alignment = TextAlignmentOptions.Left;
        cTmp.lineSpacing = 14f;

        CreateDeSBarButton(ctrlBox, "Back", new Vector2(0f, -210f), new Vector2(360f, 48f), CloseControls);
        controlsPanel.SetActive(false);

        // 3. Ekran ladowania (Loading Screen) - styl Demon's Souls 2009
        loadingPanel = CreateFullScreenBackdrop(canvasObj.transform, "LoadingPanel", new Color(0.05f, 0.045f, 0.035f, 1f));
        GameObject loadVignette = CreateFullScreenBackdrop(loadingPanel.transform, "WarmSepiaFog", new Color(0.32f, 0.27f, 0.16f, 0.28f));
        loadVignette.GetComponent<Image>().raycastTarget = false;

        loadingTitleText = CreateTitleText(loadingPanel.transform, "NOW LOADING", 34f, new Color(0.88f, 0.82f, 0.62f, 1f), new Vector2(0f, -280f));
        loadingStatusText = CreateSubtitleText(loadingPanel.transform, "PREPARING...", 16f, new Color(0.76f, 0.72f, 0.60f, 1f), new Vector2(0f, -360f));

        GameObject barBgObj = new GameObject("LoadingBarBg", typeof(RectTransform), typeof(Image), typeof(Outline));
        barBgObj.transform.SetParent(loadingPanel.transform, false);
        RectTransform barBgRt = barBgObj.GetComponent<RectTransform>();
        barBgRt.anchorMin = new Vector2(0.5f, 0.5f);
        barBgRt.anchorMax = new Vector2(0.5f, 0.5f);
        barBgRt.anchoredPosition = new Vector2(0f, -322f);
        barBgRt.sizeDelta = new Vector2(560f, 14f);
        barBgObj.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.04f, 0.92f);
        Outline barOut = barBgObj.GetComponent<Outline>();
        barOut.effectColor = new Color(0.58f, 0.48f, 0.28f, 0.90f);
        barOut.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject barFillObj = new GameObject("LoadingBarFill", typeof(RectTransform), typeof(Image));
        barFillObj.transform.SetParent(barBgObj.transform, false);
        RectTransform fillRt = barFillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(2f, 2f);
        fillRt.offsetMax = new Vector2(-2f, -2f);

        loadingBarFill = barFillObj.GetComponent<Image>();
        loadingBarFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        loadingBarFill.color = new Color(0.84f, 0.72f, 0.40f, 1f);
        loadingBarFill.type = Image.Type.Filled;
        loadingBarFill.fillMethod = Image.FillMethod.Horizontal;
        loadingBarFill.fillAmount = 0f;
        loadingPanel.SetActive(false);

        // 4. Menu pauzy pod Escape (Pause / System Menu) - styl Demon's Souls 2009
        pausePanel = CreateFullScreenBackdrop(canvasObj.transform, "PausePanel", new Color(0.02f, 0.02f, 0.02f, 0.78f));
        BuildDeSScreenChrome(pausePanel.transform, "System", "Configure individual settings.", "Hover: Select Item   Click: Enter   Esc: Close");

        RectTransform pauseBox = CreateDeSFrameBox(pausePanel.transform, "PauseBox", new Vector2(680f, 430f), new Vector2(-120f, -10f));
        CreateDeSBarButton(pauseBox, "Resume", new Vector2(0f, 136f), new Vector2(610f, 56f), () => SetPaused(false));
        CreateDeSBarButton(pauseBox, "Options", new Vector2(0f, 68f), new Vector2(610f, 56f), () => OpenSettings(true));
        CreateDeSBarButton(pauseBox, "Controls", new Vector2(0f, 0f), new Vector2(610f, 56f), () => OpenControls(true));
        CreateDeSBarButton(pauseBox, "Main Menu", new Vector2(0f, -68f), new Vector2(610f, 56f), ReturnToMainMenu);
        CreateDeSBarButton(pauseBox, "Quit Game", new Vector2(0f, -136f), new Vector2(610f, 56f), QuitGame);
        pausePanel.SetActive(false);

        BuildSettingsPanel(canvasObj.transform);

        UIButtonAudio.AttachAllIn(canvasObj.transform);
    }

    private void BuildSettingsPanel(Transform parent)
    {
        GameSettings.EnsureLoaded();

        settingsPanel = CreateFullScreenBackdrop(parent, "SettingsPanel", new Color(0.02f, 0.02f, 0.02f, 0.90f));
        BuildDeSScreenChrome(settingsPanel.transform, "System", "Please adjust the settings.", "Drag: Change Option   Click: Toggle   Esc: Back");

        RectTransform box = CreateDeSFrameBox(settingsPanel.transform, "SettingsBox", new Vector2(980f, 560f), new Vector2(0f, -10f));

        // 1. Master Volume & Mouse Sensitivity (dwukolumnowe paski w stylu Demon's Souls)
        volumeValueLabel = CreateDeSSettingSliderRow(box, "AUDIO", "Master Volume", new Vector2(0f, 200f), 0f, 1f, GameSettings.MasterVolume, val =>
        {
            GameSettings.MasterVolume = val;
            RefreshSettingsLabels();
        });

        sensValueLabel = CreateDeSSettingSliderRow(box, "CAMERA", "Mouse Sensitivity", new Vector2(0f, 142f), 0.5f, 8f, GameSettings.MouseSensitivity, val =>
        {
            GameSettings.MouseSensitivity = val;
            RefreshSettingsLabels();
        });

        // 2. Experimental Mechanics (dwukolumnowe wiersze z < ON > / < OFF >)
        pebblesToggleLabel = CreateDeSSettingToggleRow(box, "EXPERIMENTAL", "Throwable Pebbles", new Vector2(0f, 56f), () =>
        {
            GameSettings.ExperimentalPebblesEnabled = !GameSettings.ExperimentalPebblesEnabled;
            RefreshSettingsLabels();
        });

        staminaToggleLabel = CreateDeSSettingToggleRow(box, "", "Stamina Bar", new Vector2(0f, -2f), () =>
        {
            GameSettings.ExperimentalStaminaEnabled = !GameSettings.ExperimentalStaminaEnabled;
            RefreshSettingsLabels();
        });

        watcherEyesToggleLabel = CreateDeSSettingToggleRow(box, "", "Watcher Eyes", new Vector2(0f, -60f), () =>
        {
            GameSettings.ExperimentalWatcherEyesEnabled = !GameSettings.ExperimentalWatcherEyesEnabled;
            RefreshSettingsLabels();
        });

        CreateDeSBarButton(box, "OK", new Vector2(0f, -195f), new Vector2(360f, 50f), CloseControls);
        RefreshSettingsLabels();
        settingsPanel.SetActive(false);
    }

    private void BuildDeSScreenChrome(Transform parent, string headerTitle, string subtitle, string footerHint)
    {
        // Gorny pasek z postarzanego kamienia/lupku (jak w Demon's Souls 2009)
        GameObject topBar = new GameObject("TopSlateBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        topBar.transform.SetParent(parent, false);
        RectTransform topRt = topBar.GetComponent<RectTransform>();
        topRt.anchorMin = new Vector2(0f, 1f);
        topRt.anchorMax = new Vector2(1f, 1f);
        topRt.pivot = new Vector2(0.5f, 1f);
        topRt.anchoredPosition = new Vector2(0f, -24f);
        topRt.sizeDelta = new Vector2(0f, 92f);
        Image topImg = topBar.GetComponent<Image>();
        topImg.sprite = GetSlateHeaderSprite();
        topImg.color = Color.white;
        topImg.raycastTarget = false;
        Outline topOut = topBar.GetComponent<Outline>();
        topOut.effectColor = new Color(0.45f, 0.40f, 0.34f, 0.7f);
        topOut.effectDistance = new Vector2(0f, -1.5f);

        GameObject hObj = new GameObject("HeaderTitle", typeof(RectTransform));
        hObj.transform.SetParent(topBar.transform, false);
        RectTransform hRt = hObj.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0f, 0f);
        hRt.anchorMax = new Vector2(1f, 1f);
        hRt.offsetMin = new Vector2(180f, 0f);
        hRt.offsetMax = new Vector2(-180f, 0f);
        TextMeshProUGUI hTmp = hObj.AddComponent<TextMeshProUGUI>();
        hTmp.text = headerTitle;
        hTmp.fontSize = 32f;
        hTmp.color = new Color(0.84f, 0.80f, 0.72f, 1f);
        hTmp.alignment = TextAlignmentOptions.MidlineLeft;
        hTmp.raycastTarget = false;

        // Podtytul pod gornym paskiem
        GameObject subObj = new GameObject("HeaderSub", typeof(RectTransform));
        subObj.transform.SetParent(parent, false);
        RectTransform subRt = subObj.GetComponent<RectTransform>();
        subRt.anchorMin = new Vector2(0f, 1f);
        subRt.anchorMax = new Vector2(1f, 1f);
        subRt.pivot = new Vector2(0.5f, 1f);
        subRt.anchoredPosition = new Vector2(0f, -124f);
        subRt.sizeDelta = new Vector2(0f, 34f);
        TextMeshProUGUI subTmp = subObj.AddComponent<TextMeshProUGUI>();
        subTmp.text = $"        {subtitle}";
        subTmp.fontSize = 18f;
        subTmp.color = new Color(0.76f, 0.72f, 0.62f, 0.95f);
        subTmp.alignment = TextAlignmentOptions.MidlineLeft;
        subTmp.raycastTarget = false;

        // Dolny pasek z podpowiedziami sterowania
        GameObject botBar = new GameObject("BottomSlateBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        botBar.transform.SetParent(parent, false);
        RectTransform botRt = botBar.GetComponent<RectTransform>();
        botRt.anchorMin = new Vector2(0f, 0f);
        botRt.anchorMax = new Vector2(1f, 0f);
        botRt.pivot = new Vector2(0.5f, 0f);
        botRt.anchoredPosition = new Vector2(0f, 24f);
        botRt.sizeDelta = new Vector2(0f, 52f);
        Image botImg = botBar.GetComponent<Image>();
        botImg.sprite = GetSlateHeaderSprite();
        botImg.color = Color.white;
        botImg.raycastTarget = false;
        Outline botOut = botBar.GetComponent<Outline>();
        botOut.effectColor = new Color(0.45f, 0.40f, 0.34f, 0.7f);
        botOut.effectDistance = new Vector2(0f, 1.5f);

        GameObject fObj = new GameObject("FooterHint", typeof(RectTransform));
        fObj.transform.SetParent(botBar.transform, false);
        RectTransform fRt = fObj.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero;
        fRt.anchorMax = Vector2.one;
        fRt.offsetMin = new Vector2(140f, 0f);
        fRt.offsetMax = new Vector2(-140f, 0f);
        TextMeshProUGUI fTmp = fObj.AddComponent<TextMeshProUGUI>();
        fTmp.text = footerHint;
        fTmp.fontSize = 18f;
        fTmp.color = new Color(0.76f, 0.72f, 0.62f, 0.9f);
        fTmp.alignment = TextAlignmentOptions.MidlineLeft;
        fTmp.raycastTarget = false;
    }

    private RectTransform CreateDeSFrameBox(Transform parent, string name, Vector2 size, Vector2 pos)
    {
        GameObject boxObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        boxObj.transform.SetParent(parent, false);
        RectTransform rt = boxObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        boxObj.GetComponent<Image>().color = new Color(0.03f, 0.028f, 0.026f, 0.88f);
        Outline outline = boxObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.36f, 0.32f, 0.28f, 0.90f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        return rt;
    }

    private void CreateDeSMainMenuOption(Transform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick, bool defaultHighlighted = false)
    {
        GameObject btnObj = new GameObject($"MainOption_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(420f, 44f);

        Image glowImg = btnObj.GetComponent<Image>();
        glowImg.sprite = GetCrimsonGlowSprite();
        glowImg.color = defaultHighlighted ? new Color(1f, 1f, 1f, 0.85f) : new Color(1f, 1f, 1f, 0f);

        Button btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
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
        tmp.fontSize = 26f;
        tmp.characterSpacing = 4f;
        tmp.color = new Color(0.86f, 0.82f, 0.72f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        DeSMenuRowHover hover = btnObj.AddComponent<DeSMenuRowHover>();
        hover.Initialize(glowImg, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.92f));
    }

    private void CreateDeSBarButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject($"BarBtn_{label}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        btnObj.transform.SetParent(parent, false);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Color normalCol = new Color(0.14f, 0.12f, 0.115f, 0.94f);
        Color hoverCol = new Color(0.58f, 0.16f, 0.15f, 0.96f);

        Image img = btnObj.GetComponent<Image>();
        img.color = normalCol;

        Outline outline = btnObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.32f, 0.28f, 0.25f, 0.95f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // Cienka ramka wewnetrzna jak na przyciskach Demon's Souls
        GameObject inner = new GameObject("InnerTrim", typeof(RectTransform), typeof(Image), typeof(Outline));
        inner.transform.SetParent(btnObj.transform, false);
        RectTransform inRt = inner.GetComponent<RectTransform>();
        inRt.anchorMin = Vector2.zero; inRt.anchorMax = Vector2.one;
        inRt.offsetMin = new Vector2(5f, 5f); inRt.offsetMax = new Vector2(-5f, -5f);
        Image inImg = inner.GetComponent<Image>();
        inImg.color = Color.clear;
        inImg.raycastTarget = false;
        Outline inOut = inner.GetComponent<Outline>();
        inOut.effectColor = new Color(0.45f, 0.38f, 0.32f, 0.45f);
        inOut.effectDistance = new Vector2(1f, -1f);

        Button btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(onClick);

        GameObject txtObj = new GameObject("Label", typeof(RectTransform));
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(22f, 0f); txtRt.offsetMax = new Vector2(-22f, 0f);

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 24f;
        tmp.color = new Color(0.88f, 0.85f, 0.78f, 1f);
        tmp.alignment = size.x > 450f ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        DeSMenuRowHover hover = btnObj.AddComponent<DeSMenuRowHover>();
        hover.Initialize(img, normalCol, hoverCol);
    }

    private TextMeshProUGUI CreateDeSSettingSliderRow(Transform parent, string section, string title, Vector2 pos, float min, float max, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
    {
        GameObject row = new GameObject($"DeSSlider_{title}", typeof(RectTransform));
        row.transform.SetParent(parent, false);
        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 0.5f);
        rowRt.anchorMax = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = pos;
        rowRt.sizeDelta = new Vector2(900f, 46f);

        if (!string.IsNullOrEmpty(section))
        {
            GameObject secObj = new GameObject("SectionLabel", typeof(RectTransform));
            secObj.transform.SetParent(row.transform, false);
            RectTransform secRt = secObj.GetComponent<RectTransform>();
            secRt.anchorMin = new Vector2(0f, 0f); secRt.anchorMax = new Vector2(0.16f, 1f);
            secRt.offsetMin = Vector2.zero; secRt.offsetMax = Vector2.zero;
            TextMeshProUGUI secTmp = secObj.AddComponent<TextMeshProUGUI>();
            secTmp.text = section;
            secTmp.fontSize = 18f;
            secTmp.color = new Color(0.65f, 0.62f, 0.54f, 1f);
            secTmp.alignment = TextAlignmentOptions.MidlineRight;
        }

        // Lewa etykieta w ciemnym pasku
        GameObject leftBox = new GameObject("LeftCell", typeof(RectTransform), typeof(Image), typeof(Outline));
        leftBox.transform.SetParent(row.transform, false);
        RectTransform lRt = leftBox.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0.18f, 0.08f); lRt.anchorMax = new Vector2(0.49f, 0.92f);
        lRt.offsetMin = Vector2.zero; lRt.offsetMax = Vector2.zero;
        leftBox.GetComponent<Image>().color = new Color(0.15f, 0.13f, 0.125f, 0.94f);
        leftBox.GetComponent<Outline>().effectColor = new Color(0.32f, 0.28f, 0.25f, 0.9f);

        GameObject lblObj = new GameObject("Label", typeof(RectTransform));
        lblObj.transform.SetParent(leftBox.transform, false);
        RectTransform lblRt = lblObj.GetComponent<RectTransform>();
        lblRt.anchorMin = Vector2.zero; lblRt.anchorMax = Vector2.one;
        lblRt.offsetMin = new Vector2(14f, 0f); lblRt.offsetMax = new Vector2(-10f, 0f);
        TextMeshProUGUI lblTmp = lblObj.AddComponent<TextMeshProUGUI>();
        lblTmp.text = title;
        lblTmp.fontSize = 20f;
        lblTmp.color = new Color(0.88f, 0.85f, 0.78f, 1f);
        lblTmp.alignment = TextAlignmentOptions.MidlineLeft;

        // Prawy pasek suwaka (stalowo-niebieski Demon's Souls)
        GameObject slObj = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(Outline));
        slObj.transform.SetParent(row.transform, false);
        RectTransform slRt = slObj.GetComponent<RectTransform>();
        slRt.anchorMin = new Vector2(0.51f, 0.08f); slRt.anchorMax = new Vector2(0.98f, 0.92f);
        slRt.offsetMin = Vector2.zero; slRt.offsetMax = Vector2.zero;
        slObj.GetComponent<Outline>().effectColor = new Color(0.32f, 0.28f, 0.25f, 0.9f);

        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(slObj.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
        bgObj.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.09f, 0.96f);

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(slObj.transform, false);
        RectTransform faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one;
        faRt.offsetMin = new Vector2(2f, 2f); faRt.offsetMax = new Vector2(-2f, -2f);

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(fillArea.transform, false);
        RectTransform fillRt = fillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
        Image fillImg = fillObj.GetComponent<Image>();
        fillImg.sprite = GetSteelBlueBarSprite();
        fillImg.color = Color.white;

        GameObject valObj = new GameObject("Value", typeof(RectTransform));
        valObj.transform.SetParent(slObj.transform, false);
        RectTransform valRt = valObj.GetComponent<RectTransform>();
        valRt.anchorMin = Vector2.zero; valRt.anchorMax = Vector2.one;
        valRt.offsetMin = Vector2.zero; valRt.offsetMax = Vector2.zero;
        TextMeshProUGUI valTmp = valObj.AddComponent<TextMeshProUGUI>();
        valTmp.fontSize = 20f;
        valTmp.color = new Color(0.92f, 0.90f, 0.84f, 1f);
        valTmp.alignment = TextAlignmentOptions.Center;
        valTmp.raycastTarget = false;

        Slider slider = slObj.GetComponent<Slider>();
        slider.fillRect = fillRt;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = initialValue;
        slider.onValueChanged.AddListener(onChanged);

        return valTmp;
    }

    private TextMeshProUGUI CreateDeSSettingToggleRow(Transform parent, string section, string title, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        GameObject row = new GameObject($"DeSToggle_{title}", typeof(RectTransform));
        row.transform.SetParent(parent, false);
        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 0.5f);
        rowRt.anchorMax = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = pos;
        rowRt.sizeDelta = new Vector2(900f, 46f);

        if (!string.IsNullOrEmpty(section))
        {
            GameObject secObj = new GameObject("SectionLabel", typeof(RectTransform));
            secObj.transform.SetParent(row.transform, false);
            RectTransform secRt = secObj.GetComponent<RectTransform>();
            secRt.anchorMin = new Vector2(0f, 0f); secRt.anchorMax = new Vector2(0.16f, 1f);
            secRt.offsetMin = Vector2.zero; secRt.offsetMax = Vector2.zero;
            TextMeshProUGUI secTmp = secObj.AddComponent<TextMeshProUGUI>();
            secTmp.text = section;
            secTmp.fontSize = 18f;
            secTmp.color = new Color(0.65f, 0.62f, 0.54f, 1f);
            secTmp.alignment = TextAlignmentOptions.MidlineRight;
        }

        Color leftNormal = new Color(0.15f, 0.13f, 0.125f, 0.94f);
        Color leftHover = new Color(0.58f, 0.16f, 0.15f, 0.96f);

        GameObject leftBox = new GameObject("LeftCell", typeof(RectTransform), typeof(Image), typeof(Outline));
        leftBox.transform.SetParent(row.transform, false);
        RectTransform lRt = leftBox.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0.18f, 0.08f); lRt.anchorMax = new Vector2(0.49f, 0.92f);
        lRt.offsetMin = Vector2.zero; lRt.offsetMax = Vector2.zero;
        Image leftImg = leftBox.GetComponent<Image>();
        leftImg.color = leftNormal;
        leftBox.GetComponent<Outline>().effectColor = new Color(0.32f, 0.28f, 0.25f, 0.9f);

        GameObject lblObj = new GameObject("Label", typeof(RectTransform));
        lblObj.transform.SetParent(leftBox.transform, false);
        RectTransform lblRt = lblObj.GetComponent<RectTransform>();
        lblRt.anchorMin = Vector2.zero; lblRt.anchorMax = Vector2.one;
        lblRt.offsetMin = new Vector2(14f, 0f); lblRt.offsetMax = new Vector2(-10f, 0f);
        TextMeshProUGUI lblTmp = lblObj.AddComponent<TextMeshProUGUI>();
        lblTmp.text = title;
        lblTmp.fontSize = 20f;
        lblTmp.color = new Color(0.88f, 0.85f, 0.78f, 1f);
        lblTmp.alignment = TextAlignmentOptions.MidlineLeft;
        lblTmp.raycastTarget = false;

        GameObject rightBox = new GameObject($"Btn_{title}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        rightBox.transform.SetParent(row.transform, false);
        RectTransform rRt = rightBox.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(0.51f, 0.08f); rRt.anchorMax = new Vector2(0.98f, 0.92f);
        rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
        rightBox.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.05f, 0.94f);
        rightBox.GetComponent<Outline>().effectColor = new Color(0.32f, 0.28f, 0.25f, 0.9f);

        Button btn = rightBox.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(onClick);

        GameObject valObj = new GameObject("Value", typeof(RectTransform));
        valObj.transform.SetParent(rightBox.transform, false);
        RectTransform valRt = valObj.GetComponent<RectTransform>();
        valRt.anchorMin = Vector2.zero; valRt.anchorMax = Vector2.one;
        valRt.offsetMin = Vector2.zero; valRt.offsetMax = Vector2.zero;
        TextMeshProUGUI valTmp = valObj.AddComponent<TextMeshProUGUI>();
        valTmp.fontSize = 20f;
        valTmp.color = new Color(0.90f, 0.86f, 0.76f, 1f);
        valTmp.alignment = TextAlignmentOptions.Center;
        valTmp.raycastTarget = false;

        DeSMenuRowHover hover = rightBox.AddComponent<DeSMenuRowHover>();
        hover.Initialize(leftImg, leftNormal, leftHover);

        return valTmp;
    }

    private void RefreshSettingsLabels()
    {
        if (volumeValueLabel != null)
            volumeValueLabel.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
        if (sensValueLabel != null)
            sensValueLabel.text = $"{GameSettings.MouseSensitivity:F1}";
        if (pebblesToggleLabel != null)
            pebblesToggleLabel.text = GameSettings.ExperimentalPebblesEnabled ? "<color=#C79C3E>◀</color>   ON   <color=#C79C3E>▶</color>" : "<color=#C79C3E>◀</color>   OFF   <color=#C79C3E>▶</color>";
        if (staminaToggleLabel != null)
            staminaToggleLabel.text = GameSettings.ExperimentalStaminaEnabled ? "<color=#C79C3E>◀</color>   ON   <color=#C79C3E>▶</color>" : "<color=#C79C3E>◀</color>   OFF   <color=#C79C3E>▶</color>";
        if (watcherEyesToggleLabel != null)
            watcherEyesToggleLabel.text = GameSettings.ExperimentalWatcherEyesEnabled ? "<color=#C79C3E>◀</color>   ON   <color=#C79C3E>▶</color>" : "<color=#C79C3E>◀</color>   OFF   <color=#C79C3E>▶</color>";
    }

    private static Sprite GetCrimsonGlowSprite()
    {
        if (crimsonGlowSprite != null) return crimsonGlowSprite;
        const int w = 128, h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            float vy = 1f - Mathf.Abs((y / (float)(h - 1)) * 2f - 1f);
            float alphaY = Mathf.Pow(vy, 0.7f);
            for (int x = 0; x < w; x++)
            {
                float vx = 1f - Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                float alphaX = Mathf.SmoothStep(0f, 1f, vx);
                tex.SetPixel(x, y, new Color(0.56f, 0.11f, 0.10f, alphaX * alphaY * 0.92f));
            }
        }
        tex.Apply();
        crimsonGlowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return crimsonGlowSprite;
    }

    private static Sprite GetSteelBlueBarSprite()
    {
        if (steelBlueBarSprite != null) return steelBlueBarSprite;
        const int w = 64, h = 16;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            float vy = 1f - Mathf.Abs((y / (float)(h - 1)) * 2f - 1f);
            Color c = Color.Lerp(new Color(0.06f, 0.14f, 0.20f, 1f), new Color(0.14f, 0.30f, 0.42f, 1f), vy);
            for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
        }
        tex.Apply();
        steelBlueBarSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return steelBlueBarSprite;
    }

    private static Sprite GetSlateHeaderSprite()
    {
        if (slateHeaderSprite != null) return slateHeaderSprite;
        const int w = 128, h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.08f, y * 0.14f);
                float v = 0.11f + n * 0.08f;
                tex.SetPixel(x, y, new Color(v, v * 0.96f, v * 0.92f, 0.94f));
            }
        }
        tex.Apply();
        slateHeaderSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return slateHeaderSprite;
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

        boxObj.GetComponent<Image>().color = new Color(0.035f, 0.032f, 0.028f, 0.96f);
        Outline outline = boxObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.60f, 0.49f, 0.29f, 0.92f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // Podwojna cienka ramka w stylu Demon's Souls
        GameObject innerFrame = new GameObject("InnerFrame", typeof(RectTransform), typeof(Image), typeof(Outline));
        innerFrame.transform.SetParent(boxObj.transform, false);
        RectTransform inRt = innerFrame.GetComponent<RectTransform>();
        inRt.anchorMin = Vector2.zero;
        inRt.anchorMax = Vector2.one;
        inRt.offsetMin = new Vector2(7f, 7f);
        inRt.offsetMax = new Vector2(-7f, -7f);
        Image inImg = innerFrame.GetComponent<Image>();
        inImg.color = new Color(0f, 0f, 0f, 0f);
        inImg.raycastTarget = false;
        Outline inOut = innerFrame.GetComponent<Outline>();
        inOut.effectColor = new Color(0.45f, 0.36f, 0.20f, 0.55f);
        inOut.effectDistance = new Vector2(1f, -1f);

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
        tmp.characterSpacing = 6f;
        tmp.color = new Color(0.89f, 0.83f, 0.67f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        // Cienka zlota linia pod tytulem w stylu Demon's Souls
        GameObject lineObj = new GameObject("TitleDivider", typeof(RectTransform), typeof(Image));
        lineObj.transform.SetParent(parent, false);
        RectTransform lRt = lineObj.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0.5f, 0.5f);
        lRt.anchorMax = new Vector2(0.5f, 0.5f);
        lRt.anchoredPosition = pos + new Vector2(0f, -38f);
        lRt.sizeDelta = new Vector2(360f, 1.5f);
        Image lImg = lineObj.GetComponent<Image>();
        lImg.color = new Color(0.60f, 0.49f, 0.29f, 0.75f);
        lImg.raycastTarget = false;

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
        img.color = new Color(0.06f, 0.055f, 0.048f, 0.88f);

        Outline outline = btnObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.56f, 0.45f, 0.26f, 0.78f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);

        Button btn = btnObj.GetComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color(0.06f, 0.055f, 0.048f, 0.88f);
        colors.highlightedColor = new Color(0.28f, 0.22f, 0.12f, 0.96f);
        colors.pressedColor = new Color(0.42f, 0.32f, 0.16f, 1f);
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
        tmp.fontSize = 21f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 2.5f;
        tmp.color = new Color(0.90f, 0.87f, 0.78f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }
}

/// <summary>
/// Plynne podswietlenie elementu menu na czerwono (lub czerwona poswiata w Main Menu) jak w Demon's Souls (2009).
/// </summary>
public class DeSMenuRowHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Image targetImage;
    private Color normalColor;
    private Color hoverColor;

    public void Initialize(Image img, Color normal, Color hover)
    {
        targetImage = img;
        normalColor = normal;
        hoverColor = hover;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (targetImage != null) targetImage.color = hoverColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (targetImage != null) targetImage.color = normalColor;
    }
}
