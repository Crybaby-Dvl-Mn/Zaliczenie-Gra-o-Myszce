using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Wyswietla krotki monolog gracza nad paskiem zdrowia (np. po zebraniu notatki lub serka).
/// </summary>
public class PlayerMonologueUI : MonoBehaviour
{
    public float defaultDuration = 3.0f;
    public float bottomOffset = 92f;

    private CanvasGroup canvasGroup;
    private TextMeshProUGUI monologueText;
    private float timer = 0f;
    private float currentDuration = 3.0f;

    public static void Show(string message, float duration = 3.0f)
    {
        if (string.IsNullOrEmpty(message)) return;

        PlayerMonologueUI ui = FindFirstObjectByType<PlayerMonologueUI>();
        if (ui == null)
        {
            GameObject obj = new GameObject("PlayerMonologueUI");
            ui = obj.AddComponent<PlayerMonologueUI>();
        }

        ui.ShowLine(message, duration);
    }

    private void Awake()
    {
        BuildUI();
    }

    public void ShowLine(string message, float duration = -1f)
    {
        BuildUI();
        currentDuration = duration > 0f ? duration : defaultDuration;
        timer = currentDuration;

        if (monologueText != null)
        {
            monologueText.text = $"\"{message}\"";
        }

        if (canvasGroup != null)
        {
            canvasGroup.gameObject.SetActive(true);
            canvasGroup.alpha = 0f;
        }
    }

    private void Update()
    {
        if (timer <= 0f || canvasGroup == null) return;

        timer -= Time.deltaTime;

        float elapsed = currentDuration - timer;
        float alpha;
        if (elapsed < 0.25f)
        {
            alpha = Mathf.Clamp01(elapsed / 0.25f);
        }
        else if (timer < 0.6f)
        {
            alpha = Mathf.Clamp01(timer / 0.6f);
        }
        else
        {
            alpha = 1f;
        }

        canvasGroup.alpha = alpha;

        if (timer <= 0f)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.gameObject.SetActive(false);
        }
    }

    private void BuildUI()
    {
        if (canvasGroup != null) return;

        GameObject canvasObj = new GameObject("PlayerMonologueCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        GameObject panelObj = new GameObject("MonologuePanel", typeof(RectTransform), typeof(CanvasGroup));
        panelObj.transform.SetParent(canvas.transform, false);
        RectTransform rt = panelObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, bottomOffset);
        rt.sizeDelta = new Vector2(760f, 44f);

        canvasGroup = panelObj.GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        GameObject txtObj = new GameObject("Text", typeof(RectTransform));
        txtObj.transform.SetParent(panelObj.transform, false);
        RectTransform tRt = txtObj.GetComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = Vector2.one;
        tRt.offsetMin = Vector2.zero;
        tRt.offsetMax = Vector2.zero;

        monologueText = txtObj.AddComponent<TextMeshProUGUI>();
        monologueText.fontSize = 21f;
        monologueText.fontStyle = FontStyles.Italic;
        monologueText.color = new Color(0.92f, 0.85f, 0.68f, 1f);
        monologueText.alignment = TextAlignmentOptions.Center;
        monologueText.raycastTarget = false;

        Outline txtOut = txtObj.AddComponent<Outline>();
        txtOut.effectColor = new Color(0f, 0f, 0f, 0.92f);
        txtOut.effectDistance = new Vector2(1.5f, -1.5f);

        panelObj.SetActive(false);
    }
}
