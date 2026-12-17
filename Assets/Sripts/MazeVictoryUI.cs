using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Tymczasowy ekran zwyciestwa po przejsciu przez otwarte drzwi w MazeEndRoom.
/// </summary>
public class MazeVictoryUI : MonoBehaviour
{
    private CanvasGroup panelGroup;
    private bool isShown = false;

    public void ShowVictory()
    {
        if (isShown) return;
        isShown = true;

        BuildUI();

        PlayerController pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) pc.enabled = false;

        CameraRig rig = FindFirstObjectByType<CameraRig>();
        if (rig != null) rig.enabled = false;

        CheeseSniffController sniff = FindFirstObjectByType<CheeseSniffController>();
        if (sniff != null) sniff.enabled = false;

        MinecraftInventoryUI inv = FindFirstObjectByType<MinecraftInventoryUI>();
        if (inv != null && inv.IsOpen) inv.SetInventoryOpen(false);

        if (panelGroup != null)
        {
            panelGroup.gameObject.SetActive(true);
            panelGroup.alpha = 1f;
            panelGroup.interactable = true;
            panelGroup.blocksRaycasts = true;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestartLevel()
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
        if (panelGroup != null) return;

        GameObject canvasObj = new GameObject("MazeVictoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 210;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject root = new GameObject("VictoryRoot", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        root.transform.SetParent(canvas.transform, false);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image bg = root.GetComponent<Image>();
        bg.color = new Color(0.04f, 0.05f, 0.07f, 0.88f);

        panelGroup = root.GetComponent<CanvasGroup>();

        GameObject titleObj = new GameObject("Title", typeof(RectTransform));
        titleObj.transform.SetParent(root.transform, false);
        RectTransform tRt = titleObj.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0.5f, 0.5f);
        tRt.anchorMax = new Vector2(0.5f, 0.5f);
        tRt.anchoredPosition = new Vector2(0f, 80f);
        tRt.sizeDelta = new Vector2(760f, 100f);

        TextMeshProUGUI titleTmp = titleObj.AddComponent<TextMeshProUGUI>();
        titleTmp.text = "YOU ESCAPED!";
        titleTmp.fontSize = 68f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = new Color(1.0f, 0.62f, 0.16f, 1f);
        titleTmp.alignment = TextAlignmentOptions.Center;

        GameObject subObj = new GameObject("Subtitle", typeof(RectTransform));
        subObj.transform.SetParent(root.transform, false);
        RectTransform sRt = subObj.GetComponent<RectTransform>();
        sRt.anchorMin = new Vector2(0.5f, 0.5f);
        sRt.anchorMax = new Vector2(0.5f, 0.5f);
        sRt.anchoredPosition = new Vector2(0f, 5f);
        sRt.sizeDelta = new Vector2(680f, 44f);

        TextMeshProUGUI subTmp = subObj.AddComponent<TextMeshProUGUI>();
        subTmp.text = "You unlocked the Maze End Door with both cheese keys.";
        subTmp.fontSize = 24f;
        subTmp.color = new Color(0.88f, 0.88f, 0.88f, 1f);
        subTmp.alignment = TextAlignmentOptions.Center;

        CreateVictoryButton(root.transform, "RestartButton", "PLAY AGAIN", new Vector2(-130f, -85f), RestartLevel);
        CreateVictoryButton(root.transform, "MainMenuButton", "MAIN MENU", new Vector2(130f, -85f), GoToMainMenu);

        UIButtonAudio.AttachAllIn(canvas.transform);
    }

    private void CreateVictoryButton(Transform parent, string name, string label, Vector2 anchoredPos, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        btnObj.transform.SetParent(parent, false);
        RectTransform bRt = btnObj.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0.5f);
        bRt.anchorMax = new Vector2(0.5f, 0.5f);
        bRt.anchoredPosition = anchoredPos;
        bRt.sizeDelta = new Vector2(220f, 56f);

        btnObj.GetComponent<Image>().color = new Color(0.20f, 0.20f, 0.22f, 1f);
        Outline outl = btnObj.GetComponent<Outline>();
        outl.effectColor = new Color(1.0f, 0.62f, 0.16f, 1f);
        outl.effectDistance = new Vector2(2f, -2f);

        btnObj.GetComponent<Button>().onClick.AddListener(onClick);

        GameObject lblObj = new GameObject("Label", typeof(RectTransform));
        lblObj.transform.SetParent(btnObj.transform, false);
        RectTransform lRt = lblObj.GetComponent<RectTransform>();
        lRt.anchorMin = Vector2.zero;
        lRt.anchorMax = Vector2.one;
        lRt.offsetMin = Vector2.zero;
        lRt.offsetMax = Vector2.zero;

        TextMeshProUGUI lblTmp = lblObj.AddComponent<TextMeshProUGUI>();
        lblTmp.text = label;
        lblTmp.fontSize = 22f;
        lblTmp.fontStyle = FontStyles.Bold;
        lblTmp.color = Color.white;
        lblTmp.alignment = TextAlignmentOptions.Center;
    }
}
