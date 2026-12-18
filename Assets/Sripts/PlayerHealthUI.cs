using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Nowoczesny, 3-segmentowy pasek zdrowia na srodku u dolu ekranu.
/// Zastepuje stary obiekt Healthbar z GameHUD i reaguje na utrate zyc w PlayerHealth.
/// </summary>
public class PlayerHealthUI : MonoBehaviour
{
    [Header("Referencje (opcjonalne)")]
    public PlayerHealth playerHealth;

    [Header("Wyglad segmentow")]
    public Vector2 barSize = new Vector2(320f, 22f);
    public float bottomOffset = 26f;
    public Color activeSegmentColor = new Color(0.64f, 0.07f, 0.08f, 1f);
    public Color lowHealthColor = new Color(0.86f, 0.05f, 0.05f, 1f);
    public Color emptySegmentColor = new Color(0.08f, 0.07f, 0.065f, 0.94f);

    private List<Image> segments = new List<Image>();
    private float[] flashTimers;
    private int lastKnownLives = -1;

    private void Start()
    {
        if (playerHealth == null)
            playerHealth = FindFirstObjectByType<PlayerHealth>();

        HideLegacyHealthbar();
        BuildHealthbarUI();

        if (playerHealth != null)
        {
            playerHealth.OnLivesChanged += HandleLivesChanged;
            HandleLivesChanged(playerHealth.CurrentLives, playerHealth.maxLives);
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
            playerHealth.OnLivesChanged -= HandleLivesChanged;
    }

    private void HideLegacyHealthbar()
    {
        if (playerHealth != null && playerHealth.healthBarObject != null)
        {
            playerHealth.healthBarObject.SetActive(false);
        }

        GameObject oldBar = GameObject.Find("Healthbar");
        if (oldBar != null)
        {
            oldBar.SetActive(false);
        }
    }

    private void BuildHealthbarUI()
    {
        int count = playerHealth != null ? Mathf.Max(1, playerHealth.maxLives) : 3;
        flashTimers = new float[count];

        GameObject canvasObj = new GameObject("PlayerHealthCanvas", typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Zewnetrzna ciemna ramka na dole na srodku
        GameObject frameObj = new GameObject("SegmentedHealthbar", typeof(RectTransform), typeof(Image), typeof(Outline));
        frameObj.transform.SetParent(canvas.transform, false);
        RectTransform frameRt = frameObj.GetComponent<RectTransform>();
        frameRt.anchorMin = new Vector2(0.5f, 0f);
        frameRt.anchorMax = new Vector2(0.5f, 0f);
        frameRt.pivot = new Vector2(0.5f, 0f);
        frameRt.anchoredPosition = new Vector2(0f, bottomOffset);
        frameRt.sizeDelta = barSize;

        Image frameBg = frameObj.GetComponent<Image>();
        frameBg.color = new Color(0.04f, 0.035f, 0.03f, 0.95f);
        frameBg.raycastTarget = false;

        Outline frameOut = frameObj.GetComponent<Outline>();
        frameOut.effectColor = new Color(0.60f, 0.49f, 0.29f, 0.95f);
        frameOut.effectDistance = new Vector2(1.5f, -1.5f);

        // Kontener 3 segmentow
        GameObject rowObj = new GameObject("SegmentsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowObj.transform.SetParent(frameObj.transform, false);
        RectTransform rowRt = rowObj.GetComponent<RectTransform>();
        rowRt.anchorMin = Vector2.zero;
        rowRt.anchorMax = Vector2.one;
        rowRt.offsetMin = new Vector2(6f, 6f);
        rowRt.offsetMax = new Vector2(-6f, -6f);

        HorizontalLayoutGroup hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        segments.Clear();
        for (int i = 0; i < count; i++)
        {
            GameObject segObj = new GameObject($"HealthSegment_{i}", typeof(RectTransform), typeof(Image), typeof(Outline));
            segObj.transform.SetParent(rowObj.transform, false);

            Image segImg = segObj.GetComponent<Image>();
            segImg.color = activeSegmentColor;
            segImg.raycastTarget = false;

            Outline segOut = segObj.GetComponent<Outline>();
            segOut.effectColor = new Color(0f, 0f, 0f, 0.7f);
            segOut.effectDistance = new Vector2(1f, -1f);

            segments.Add(segImg);
        }
    }

    private void HandleLivesChanged(int currentLives, int maxLives)
    {
        if (lastKnownLives > currentLives && currentLives >= 0 && currentLives < segments.Count)
        {
            // Bialy blysk na utraconym segmencie
            flashTimers[currentLives] = 0.25f;
        }
        lastKnownLives = currentLives;

        Color fullColor = (currentLives == 1) ? lowHealthColor : activeSegmentColor;

        for (int i = 0; i < segments.Count; i++)
        {
            if (segments[i] == null) continue;
            bool alive = i < currentLives;
            if (flashTimers != null && i < flashTimers.Length && flashTimers[i] > 0f) continue;

            segments[i].color = alive ? fullColor : emptySegmentColor;
        }
    }

    private void Update()
    {
        if (flashTimers == null) return;

        for (int i = 0; i < flashTimers.Length; i++)
        {
            if (flashTimers[i] > 0f)
            {
                flashTimers[i] -= Time.unscaledDeltaTime;
                if (i < segments.Count && segments[i] != null)
                {
                    float t = Mathf.Clamp01(flashTimers[i] / 0.25f);
                    segments[i].color = Color.Lerp(emptySegmentColor, Color.white, t);
                }
            }
        }
    }
}
