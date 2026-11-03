using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    [Header("Zdrowie i ¯ycia")]
    [Tooltip("Maksymalna liczba ¿yæ (trafieñ) gracza – np. 3")]
    public int maxLives = 3;
    private int currentLives;

    [Header("Referencje UI")]
    [Tooltip("Przeci¹gnij tutaj ca³y obiekt paska zdrowia z Hierarchy")]
    public GameObject healthBarObject;
    private Image healthFillImage;

    [Header("Debug")]
    public bool debugLogs = true;

    public bool IsDead => currentLives <= 0;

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
    }

    public void TakeDamage(float amount)
    {
        if (IsDead) return;
        LoseLife();
    }

    public void LoseLife()
    {
        if (currentLives <= 0) return;

        currentLives--;
        if (currentLives < 0) currentLives = 0;

        if (debugLogs)
            Debug.Log($"[PlayerHealth] Otrzymano trafienie! Pozosta³e ¿ycia: {currentLives}/{maxLives}");

        UpdateHealthUI();

        if (currentLives <= 0)
        {
            if (debugLogs) Debug.Log("[PlayerHealth] GRACZ NIE ¯YJE");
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