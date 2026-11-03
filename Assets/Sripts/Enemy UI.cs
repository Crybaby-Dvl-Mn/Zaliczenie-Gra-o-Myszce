using UnityEngine;
using TMPro;

public class EnemyUI : MonoBehaviour
{
    [Header("Referencje")]
    public EnemyStalker enemy;
    [Tooltip("Komponent Tekstu TextMeshPro na UI")]
    public TextMeshProUGUI messageText;

    [Header("Komunikaty i Kolory dla Stanów")]
    [Tooltip("Czy pokazywaæ tekst, gdy kot po prostu patroluje? (w horrorze lepiej daæ False)")]
    public bool showPatrolText = false;
    public string patrolMessage = "Kot patroluje w pobli¿u...";
    public Color patrolColor = new Color(1f, 1f, 1f, 0.4f);

    public string investigateMessage = "Kot nas³uchuje dŸwiêku...";
    public Color investigateColor = new Color(1f, 0.7f, 0f, 1f); // Pomarañczowy

    public string chaseWindupMessage = "Kot namierza Ÿród³o ha³asu!";
    public Color chaseWindupColor = new Color(1f, 0.4f, 0f, 1f); // Ciemny pomarañcz

    public string chaseMessage = "UCIEKAJ! Kot ciê goni!";
    public Color chaseColor = new Color(1f, 0f, 0f, 1f); // Czerwony

    public string searchMessage = "Kot przeszukuje okolice...";
    public Color searchColor = new Color(0.8f, 0.6f, 0f, 1f);

    public string blockedByZoneMessage = "Kot czeka przy wejœciu do nory...";
    public Color blockedByZoneColor = new Color(0.4f, 0.7f, 1f, 1f); // Niebieskawy (bezpieczna strefa)

    [Header("Ustawienia animacji")]
    public float fadeSpeed = 5f;

    private CanvasGroup canvasGroup;

    void Start()
    {
        if (enemy == null)
            enemy = FindFirstObjectByType<EnemyStalker>();

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.alpha = 0f;
    }

    void Update()
    {
        if (enemy == null || messageText == null) return;

        string targetText = null;
        Color targetColor = Color.white;
        float targetAlpha = 1f;

        // Sprawdzamy aktualny stan kota z EnemyStalker.cs
        switch (enemy.CurrentState)
        {
            case EnemyStalker.State.Patrol:
                if (showPatrolText)
                {
                    targetText = patrolMessage;
                    targetColor = patrolColor;
                }
                else
                {
                    targetAlpha = 0f; // Ukryj UI podczas spokojnego patrolu
                }
                break;

            case EnemyStalker.State.Investigate:
                targetText = investigateMessage;
                targetColor = investigateColor;
                break;

            case EnemyStalker.State.ChaseWindup:
                targetText = chaseWindupMessage;
                targetColor = chaseWindupColor;
                break;

            case EnemyStalker.State.Chase:
                targetText = chaseMessage;
                targetColor = chaseColor;
                break;

            case EnemyStalker.State.Search:
                targetText = searchMessage;
                targetColor = searchColor;
                break;

            case EnemyStalker.State.BlockedByZone:
                targetText = blockedByZoneMessage;
                targetColor = blockedByZoneColor;
                break;
        }

        // P³ynne pokazywanie / ukrywanie tekstu na ekranie
        if (targetText != null && targetAlpha > 0f && !string.IsNullOrEmpty(targetText))
        {
            messageText.text = targetText;
            messageText.color = targetColor;
            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, 1f, fadeSpeed * Time.deltaTime);
        }
        else
        {
            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, 0f, fadeSpeed * Time.deltaTime);
        }
    }
}