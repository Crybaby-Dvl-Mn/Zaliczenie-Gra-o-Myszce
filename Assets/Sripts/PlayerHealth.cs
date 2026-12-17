using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    [Header("Zdrowie i Życia")]
    [Tooltip("Maksymalna liczba żyć (trafień) gracza – np. 3")]
    public int maxLives = 3;
    private int currentLives;

    [Header("Referencje UI")]
    [Tooltip("Przeciągnij tutaj cały obiekt paska zdrowia z Hierarchy")]
    public GameObject healthBarObject;
    private Image healthFillImage;

    [Header("Debug")]
    public bool debugLogs = true;

    public int CurrentLives => currentLives;
    public bool IsDead => currentLives <= 0;
    public event System.Action<int, int> OnLivesChanged;
    public event System.Action OnPlayerDied;
    public event System.Action<Vector3> OnPlayerHitFrom;

    void Start()
    {
        currentLives = maxLives;

        // Automatycznie pobiera komponent Image z przypisanego obiektu
        if (healthBarObject != null)
        {
            healthFillImage = healthBarObject.GetComponent<Image>();
        }

        if (healthFillImage == null && debugLogs)
        {
            Debug.LogWarning("[PlayerHealth] Nie znaleziono komponentu Image na przypisanym obiekcie paska zdrowia!");
        }

        UpdateHealthUI();
        OnLivesChanged?.Invoke(currentLives, maxLives);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead) return;
        LoseLife();
    }

    public void TakeDamage(float amount, Vector3 attackerPosition)
    {
        if (IsDead) return;
        LoseLife();
        OnPlayerHitFrom?.Invoke(attackerPosition);
    }

    public void LoseLife()
    {
        if (currentLives <= 0) return;

        currentLives--;
        if (currentLives < 0) currentLives = 0;

        UIButtonAudio.Instance.PlayPlayerSqueal();

        if (debugLogs)
            Debug.Log($"[PlayerHealth] Otrzymano trafienie! Pozostałe życia: {currentLives}/{maxLives}");

        UpdateHealthUI();
        OnLivesChanged?.Invoke(currentLives, maxLives);

        if (currentLives <= 0)
        {
            if (debugLogs) Debug.Log("[PlayerHealth] GRACZ NIE ŻYJE");
            OnPlayerDied?.Invoke();
        }
    }

    void UpdateHealthUI()
    {
        if (healthFillImage != null)
        {
            healthFillImage.fillAmount = (float)currentLives / maxLives;
        }
    }
}
