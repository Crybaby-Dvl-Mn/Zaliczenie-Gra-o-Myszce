using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Pasek staminy po lewej stronie ekranu (eksperymentalna mechanika).
/// - Pojawia sie tylko podczas biegania / regeneracji staminy.
/// - Zanika plynnie po zaprzestaniu biegania i pelnym odnowieniu staminy.
/// </summary>
public class StaminaBarUI : MonoBehaviour
{
    private PlayerController playerController;
    private PlayerHealth playerHealth;

    private Canvas staminaCanvas;
    private CanvasGroup canvasGroup;
    private Image fillImage;
    private TextMeshProUGUI labelText;

    private float holdVisibleTimer = 0f;

    private static Sprite whiteSprite;
    private static readonly Color NormalFillColor = new Color(0.86f, 0.72f, 0.36f, 1f);
    private static readonly Color ExhaustedFillColor = new Color(0.82f, 0.22f, 0.18f, 1f);

    private static Sprite GetWhiteSprite()
    {
        if (whiteSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        return whiteSprite;
    }

    private void Start()
    {
        ResolveReferences();
        BuildUI();
    }

    private void ResolveReferences()
    {
        if (playerController == null) playerController = GetComponent<PlayerController>();
        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();

        if (playerHealth == null && playerController != null)
            playerHealth = playerController.GetComponent<PlayerHealth>();
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
    }

    private void BuildUI()
    {
        if (staminaCanvas != null) return;

        GameObject canvasObj = new GameObject("StaminaBarCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        staminaCanvas = canvasObj.GetComponent<Canvas>();
        staminaCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        staminaCanvas.sortingOrder = 60;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject root = new GameObject("StaminaRoot", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvasObj.transform, false);
        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 0.5f);
        rootRt.anchorMax = new Vector2(0f, 0.5f);
        rootRt.pivot = new Vector2(0f, 0.5f);
        rootRt.anchoredPosition = new Vector2(36f, -90f);
        rootRt.sizeDelta = new Vector2(190f, 38f);

        canvasGroup = root.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        // Napis STAMINA
        GameObject lblObj = new GameObject("StaminaLabel", typeof(RectTransform));
        lblObj.transform.SetParent(root.transform, false);
        RectTransform lblRt = lblObj.GetComponent<RectTransform>();
        lblRt.anchorMin = new Vector2(0f, 0.5f);
        lblRt.anchorMax = new Vector2(1f, 1f);
        lblRt.offsetMin = Vector2.zero;
        lblRt.offsetMax = Vector2.zero;

        labelText = lblObj.AddComponent<TextMeshProUGUI>();
        labelText.text = "STAMINA";
        labelText.fontSize = 13f;
        labelText.fontStyle = FontStyles.Bold;
        labelText.color = new Color(0.78f, 0.68f, 0.46f, 0.95f);
        labelText.alignment = TextAlignmentOptions.BottomLeft;
        labelText.raycastTarget = false;

        // Tlo paska w stylu katakumb
        GameObject bgObj = new GameObject("StaminaBarBg", typeof(RectTransform), typeof(Image), typeof(Outline));
        bgObj.transform.SetParent(root.transform, false);
        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0f);
        bgRt.anchorMax = new Vector2(1f, 0f);
        bgRt.pivot = new Vector2(0.5f, 0f);
        bgRt.anchoredPosition = Vector2.zero;
        bgRt.sizeDelta = new Vector2(0f, 14f);

        Image bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.06f, 0.05f, 0.05f, 0.92f);
        bgImg.raycastTarget = false;

        Outline outline = bgObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.34f, 0.18f, 0.95f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // Wypelnienie paska
        GameObject fillObj = new GameObject("StaminaBarFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(bgObj.transform, false);
        RectTransform fillRt = fillObj.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(2f, 2f);
        fillRt.offsetMax = new Vector2(-2f, -2f);

        fillImage = fillObj.GetComponent<Image>();
        fillImage.sprite = GetWhiteSprite();
        fillImage.color = NormalFillColor;
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.fillAmount = 1f;
        fillImage.raycastTarget = false;

        // Znacznik progu 25% (wyjscie ze zmeczenia)
        GameObject tickObj = new GameObject("ExhaustionTick", typeof(RectTransform), typeof(Image));
        tickObj.transform.SetParent(bgObj.transform, false);
        RectTransform tickRt = tickObj.GetComponent<RectTransform>();
        tickRt.anchorMin = new Vector2(0.25f, 0f);
        tickRt.anchorMax = new Vector2(0.25f, 1f);
        tickRt.pivot = new Vector2(0.5f, 0.5f);
        tickRt.sizeDelta = new Vector2(2f, 0f);
        Image tickImg = tickObj.GetComponent<Image>();
        tickImg.color = new Color(0.15f, 0.10f, 0.08f, 0.85f);
        tickImg.raycastTarget = false;
    }

    private void Update()
    {
        if (playerController == null) ResolveReferences();
        if (canvasGroup == null || fillImage == null || playerController == null) return;

        if (!GameSettings.ExperimentalStaminaEnabled || (playerHealth != null && playerHealth.IsDead))
        {
            canvasGroup.alpha = 0f;
            return;
        }

        float norm = playerController.StaminaNormalized;
        fillImage.fillAmount = norm;

        bool exhausted = playerController.IsExhausted;
        if (exhausted)
        {
            float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 10f);
            fillImage.color = ExhaustedFillColor * pulse;
            if (labelText != null)
            {
                labelText.text = "EXHAUSTED";
                labelText.color = ExhaustedFillColor;
            }
        }
        else
        {
            fillImage.color = NormalFillColor;
            if (labelText != null)
            {
                labelText.text = "STAMINA";
                labelText.color = new Color(0.78f, 0.68f, 0.46f, 0.95f);
            }
        }

        bool shouldShow = playerController.IsSprintActive || exhausted || norm < 0.995f;
        if (shouldShow)
        {
            holdVisibleTimer = 0.45f;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 1f, 10f * Time.deltaTime);
        }
        else
        {
            if (holdVisibleTimer > 0f)
            {
                holdVisibleTimer -= Time.deltaTime;
            }
            else
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 0f, 3.2f * Time.deltaTime);
            }
        }
    }
}
