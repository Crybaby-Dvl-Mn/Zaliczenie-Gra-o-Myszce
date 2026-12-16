using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// Zarzadza liczba serkow-kluczy na poziomie oraz aktualizuje licznik na HUD (Cheese_Info).
/// Posiada przygotowana funkcje UnlockExit(), gotowa do podpiecia pod przyszle wyjscie.
/// </summary>
public class CheeseManager : MonoBehaviour
{
    [Header("Stan zebranych serkow")]
    [SerializeField] private int collectedCount = 0;
    [SerializeField] private int totalCount = 0;
    [SerializeField] private bool exitUnlocked = false;

    [Header("UI (opcjonalne - szuka obiektu Cheese_Info)")]
    public TextMeshProUGUI cheeseInfoText;

    private HashSet<CheeseKey> registeredCheeses = new HashSet<CheeseKey>();

    public int CollectedCount => collectedCount;
    public int TotalCount => totalCount;
    public bool IsExitUnlocked => exitUnlocked;

    private void Start()
    {
        FindCheeseInfoUI();
        UpdateUI();
    }

    public void ResetCounts()
    {
        collectedCount = 0;
        totalCount = 0;
        exitUnlocked = false;
        registeredCheeses.Clear();
        UpdateUI();
    }

    public void RegisterCheese(CheeseKey cheese)
    {
        if (cheese == null || registeredCheeses.Contains(cheese)) return;
        registeredCheeses.Add(cheese);
        totalCount = registeredCheeses.Count;
        UpdateUI();
    }

    public void CollectCheese(CheeseKey cheese)
    {
        collectedCount++;
        UpdateUI();

        MinecraftInventoryUI inv = FindFirstObjectByType<MinecraftInventoryUI>();
        if (inv != null)
        {
            inv.AddCheese(cheese);
        }

        Debug.Log($"[CheeseManager] Zebrano serek! ({collectedCount}/{totalCount})");

        if (totalCount > 0 && collectedCount >= totalCount)
        {
            UnlockExit();
        }
    }

    /// <summary>
    /// Funkcja przygotowana do odblokowania wyjscia po zebraniu wszystkich serkow.
    /// Na razie niepodpieta pod konkretny obiekt drzwi - gotowa do rozbudowy.
    /// </summary>
    public void UnlockExit()
    {
        if (exitUnlocked) return;
        exitUnlocked = true;
        Debug.Log("[CheeseManager] Wszystkie serki zebrane! Funkcja UnlockExit() zostala wywolana.");
    }

    private void FindCheeseInfoUI()
    {
        if (cheeseInfoText != null) return;

        GameObject infoObj = GameObject.Find("Cheese_Info");
        if (infoObj != null)
        {
            cheeseInfoText = infoObj.GetComponentInChildren<TextMeshProUGUI>();
        }
    }

    private void UpdateUI()
    {
        FindCheeseInfoUI();
        if (cheeseInfoText != null)
        {
            cheeseInfoText.text = $"Serki: {collectedCount}/{totalCount}";
        }
    }
}
