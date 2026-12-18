using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

/// <summary>
/// Ekwipunek w stylu Minecrafta (siatka slotow bez craftingu), otwierany klawiszem I.
/// - Obsluguje przenoszenie serkow miedzy slotami (kliknij aby podniesc/polozyc oraz przeciagnij i upusc).
/// - Po najechaniu pokazuje angielski opis zalezny od pokoju (np. "Cheese" / "Cheese from the green room").
/// </summary>
public class MinecraftInventoryUI : MonoBehaviour
{
    [Header("Ustawienia ekwipunku")]
    public KeyCode toggleKey = KeyCode.I;
    public int columns = 4;
    public int rows = 3;
    public float slotSize = 92f;
    public float slotSpacing = 8f;

    [Header("Kolory tla slotow (Demon's Souls)")]
    public Color emptySlotColor = new Color(0.08f, 0.075f, 0.07f, 0.94f);
    public Color keyRoom1SlotColor = new Color(0.16f, 0.36f, 0.18f, 0.96f);
    public Color keyRoom2SlotColor = new Color(0.50f, 0.38f, 0.12f, 0.96f);

    private enum SlotItemKind
    {
        Cheese,
        Pebble
    }

    private class SlotItemData
    {
        public SlotItemKind kind = SlotItemKind.Cheese;
        public RoomTag sourceRoomTag;
        public string title;
        public string description;
        public int count = 1;
    }

    private class InventorySlot
    {
        public Image bgImage;
        public Image iconImage;
        public TextMeshProUGUI countText;
        public SlotItemData item;
        public bool IsOccupied => item != null;
    }

    [Header("Animacja wyskakiwania z ikonki")]
    public float openAnimDuration = 0.24f;
    public Vector2 iconOffsetFromBottomCenter = new Vector2(172f, 18f);

    private CameraRig cameraRig;
    private RectTransform canvasRect;
    private GameObject inventoryPanel;
    private RectTransform inventoryPanelRect;
    private RectTransform iconButtonRect;
    private RectTransform tooltipRect;
    private TextMeshProUGUI tooltipLabel;

    // Stan animacji otwierania/zamykania
    private float animProgress = 0f;
    private float iconBounceTimer = 0f;

    // Ikona przedmiotu trzymana aktualnie na kursorze myszy
    private RectTransform heldIconRect;
    private Image heldIconImg;
    private SlotItemData heldItem = null;
    private int heldOriginSlot = -1;

    private List<InventorySlot> slots = new List<InventorySlot>();
    private Sprite cheeseIconSprite;
    private Sprite pebbleIconSprite;
    private bool isOpen = false;
    private int hoveredSlotIndex = -1;

    // Zakladka Notatnika
    private bool isNotebookTab = false;
    private int currentNoteIndex = 0;
    private GameObject slotsContainer;
    private GameObject notebookContainer;
    private Image inventoryTabBg;
    private Image notebookTabBg;
    private TextMeshProUGUI inventoryTabLabel;
    private TextMeshProUGUI notebookTabLabel;
    private TextMeshProUGUI noteTitleText;
    private TextMeshProUGUI noteSourceText;
    private TextMeshProUGUI noteContentText;
    private TextMeshProUGUI notePageCounterText;
    private Button prevNoteButton;
    private Button nextNoteButton;
    private NotebookManager notebookManager;

    // Panel gniazd koncowych drzwi (MazeEndDoor)
    private MazeEndDoor activeEndDoor = null;
    private GameObject endDoorPanel;
    private Image greenDoorSocketBg;
    private Image greenDoorSocketIcon;
    private Image yellowDoorSocketBg;
    private Image yellowDoorSocketIcon;
    private TextMeshProUGUI endDoorHintText;
    private float autoCloseEndDoorTimer = -1f;

    public bool IsOpen => isOpen;

    private void Start()
    {
        cameraRig = FindFirstObjectByType<CameraRig>();
        cheeseIconSprite = CreateCheeseWedgeSprite();
        pebbleIconSprite = CreatePebbleSprite();
        EnsureNotebookManager();
        BuildInventoryUI();
        SwitchTab(false);
        RefreshNotebookUI();
        animProgress = 0f;
        isOpen = false;
        if (inventoryPanel != null) inventoryPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (notebookManager != null)
        {
            notebookManager.OnNoteCollected -= HandleNoteCollected;
            notebookManager.OnNotesReset -= HandleNotesReset;
        }
    }

    private void EnsureNotebookManager()
    {
        if (notebookManager != null) return;
        notebookManager = FindFirstObjectByType<NotebookManager>();
        if (notebookManager == null)
        {
            notebookManager = gameObject.AddComponent<NotebookManager>();
        }
        notebookManager.OnNoteCollected -= HandleNoteCollected;
        notebookManager.OnNoteCollected += HandleNoteCollected;
        notebookManager.OnNotesReset -= HandleNotesReset;
        notebookManager.OnNotesReset += HandleNotesReset;
    }

    private void HandleNoteCollected(NotebookManager.CollectedNoteData _)
    {
        if (notebookManager != null && notebookManager.CollectedCount > 0)
        {
            currentNoteIndex = notebookManager.CollectedCount - 1;
        }
        iconBounceTimer = 0.24f;
        RefreshNotebookUI();
    }

    private void HandleNotesReset()
    {
        currentNoteIndex = 0;
        RefreshNotebookUI();
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            SetInventoryOpen(!isOpen);
        }
        else if (isOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            SetInventoryOpen(false);
        }

        UpdateOpenCloseAnimation();

        if (autoCloseEndDoorTimer > 0f)
        {
            autoCloseEndDoorTimer -= Time.unscaledDeltaTime;
            if (autoCloseEndDoorTimer <= 0f)
            {
                autoCloseEndDoorTimer = -1f;
                SetInventoryOpen(false);
            }
        }

        if (isOpen)
        {
            if (heldItem != null && heldIconRect != null)
            {
                heldIconRect.position = Input.mousePosition;
            }

            if (heldItem == null && hoveredSlotIndex >= 0 && tooltipRect != null && tooltipRect.gameObject.activeSelf)
            {
                tooltipRect.position = Input.mousePosition + new Vector3(16f, -16f, 0f);
            }
        }
    }

    private void UpdateOpenCloseAnimation()
    {
        // Puls ikonki przy kliknieciu
        if (iconBounceTimer > 0f && iconButtonRect != null)
        {
            iconBounceTimer -= Time.unscaledDeltaTime;
            float bt = Mathf.Clamp01(iconBounceTimer / 0.18f);
            float bounce = 1f + Mathf.Sin(bt * Mathf.PI) * 0.22f;
            iconButtonRect.localScale = new Vector3(bounce, bounce, 1f);
            if (iconBounceTimer <= 0f) iconButtonRect.localScale = Vector3.one;
        }

        if (inventoryPanel == null || inventoryPanelRect == null) return;

        float target = isOpen ? 1f : 0f;
        if (!Mathf.Approximately(animProgress, target))
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, openAnimDuration);
            animProgress = Mathf.MoveTowards(animProgress, target, step);

            // EaseOutBack przy otwieraniu, plynny EaseIn przy zamykaniu
            float eased = isOpen ? EaseOutBack(animProgress) : (animProgress * animProgress);
            float scale = Mathf.Max(0.01f, eased);
            inventoryPanelRect.localScale = new Vector3(scale, scale, 1f);

            // Pozycja poczatkowa (od ikonki na dole obok healthbara) -> srodek ekranu (0, 0)
            Vector2 startPos = GetIconLocalPosInCanvas();
            inventoryPanelRect.anchoredPosition = Vector2.LerpUnclamped(startPos, Vector2.zero, eased);

            if (!isOpen && animProgress <= 0.001f)
            {
                inventoryPanel.SetActive(false);
            }
        }
    }

    private Vector2 GetIconLocalPosInCanvas()
    {
        if (iconButtonRect != null && canvasRect != null)
        {
            return new Vector2(iconOffsetFromBottomCenter.x, -canvasRect.rect.height * 0.5f + iconOffsetFromBottomCenter.y + 24f);
        }
        return new Vector2(172f, -450f);
    }

    private float EaseOutBack(float t)
    {
        float c1 = 1.70158f;
        float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    public void OpenForEndDoor(MazeEndDoor door)
    {
        if (door == null) return;
        activeEndDoor = door;
        autoCloseEndDoorTimer = -1f;
        SwitchTab(false);
        RefreshEndDoorPanel();
        SetInventoryOpen(true);
    }

    public void SetInventoryOpen(bool open)
    {
        bool stateChanged = isOpen != open;
        isOpen = open;
        iconBounceTimer = 0.18f;

        if (stateChanged)
        {
            if (isOpen)
                UIButtonAudio.Instance.PlayBeltOpen();
            else
                UIButtonAudio.Instance.PlayBeltClose();
        }

        if (!isOpen && heldItem != null)
        {
            ReturnHeldItemToOrigin();
        }

        if (isOpen && inventoryPanel != null)
        {
            inventoryPanel.SetActive(true);
            UpdateEndDoorLayout();
        }

        if (!isOpen)
        {
            hoveredSlotIndex = -1;
            activeEndDoor = null;
            autoCloseEndDoorTimer = -1f;
            if (endDoorPanel != null) endDoorPanel.SetActive(false);
            if (tooltipRect != null) tooltipRect.gameObject.SetActive(false);
            if (heldIconRect != null) heldIconRect.gameObject.SetActive(false);
        }

        if (cameraRig == null) cameraRig = FindFirstObjectByType<CameraRig>();
        if (cameraRig != null)
            cameraRig.IsInventoryOpen = isOpen;

        Cursor.lockState = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isOpen;
    }

    /// <summary>
    /// Dodaje zebrany serek do pierwszego wolnego slotu z odpowiednim kolorem tla i opisem po angielsku.
    /// </summary>
    public void AddCheese(CheeseKey cheese)
    {
        if (cheese == null) return;

        SlotItemData data = CreateItemDataForCheese(cheese);

        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsOccupied)
            {
                SetSlotItem(i, data);
                return;
            }
        }
    }

    public void AddPebble()
    {
        // Jesli gracz ma juz kamyczki, stackujemy je w tym samym slocie
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsOccupied && slots[i].item.kind == SlotItemKind.Pebble)
            {
                slots[i].item.count++;
                SetSlotItem(i, slots[i].item);
                return;
            }
        }

        SlotItemData data = new SlotItemData
        {
            kind = SlotItemKind.Pebble,
            sourceRoomTag = RoomTag.Normal,
            title = "Pebble",
            description = "Throwing decoy pebble\nPress Q to aim, hold LMB to throw",
            count = 1
        };

        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsOccupied)
            {
                SetSlotItem(i, data);
                return;
            }
        }
    }

    public int GetPebbleCount()
    {
        int total = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsOccupied && slots[i].item.kind == SlotItemKind.Pebble)
                total += slots[i].item.count;
        }
        if (heldItem != null && heldItem.kind == SlotItemKind.Pebble)
            total += heldItem.count;
        return total;
    }

    public bool ConsumeOnePebble()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsOccupied && slots[i].item.kind == SlotItemKind.Pebble)
            {
                slots[i].item.count--;
                if (slots[i].item.count <= 0)
                    SetSlotItem(i, null);
                else
                    SetSlotItem(i, slots[i].item);
                return true;
            }
        }
        return false;
    }

    private SlotItemData CreateItemDataForCheese(CheeseKey cheese)
    {
        string desc;
        switch (cheese.sourceRoomTag)
        {
            case RoomTag.KeyRoom1:
                desc = "Cheese from the green room";
                break;
            case RoomTag.KeyRoom2:
                desc = "Cheese from the yellow room";
                break;
            default:
                desc = "Cheese from the maze";
                break;
        }

        return new SlotItemData
        {
            sourceRoomTag = cheese.sourceRoomTag,
            title = "Cheese",
            description = desc
        };
    }

    private void SetSlotItem(int index, SlotItemData data)
    {
        if (index < 0 || index >= slots.Count) return;

        slots[index].item = data;
        if (data != null)
        {
            if (data.kind == SlotItemKind.Pebble)
            {
                slots[index].bgImage.color = new Color(0.28f, 0.27f, 0.26f, 1f);
                slots[index].iconImage.sprite = pebbleIconSprite;
            }
            else
            {
                slots[index].bgImage.color = GetSlotColorForTag(data.sourceRoomTag);
                slots[index].iconImage.sprite = cheeseIconSprite;
            }
            slots[index].iconImage.color = Color.white;
            slots[index].iconImage.enabled = true;

            if (slots[index].countText != null)
            {
                bool showCount = data.count > 1;
                slots[index].countText.gameObject.SetActive(showCount);
                if (showCount) slots[index].countText.text = $"x{data.count}";
            }
        }
        else
        {
            slots[index].bgImage.color = emptySlotColor;
            slots[index].iconImage.enabled = false;
            if (slots[index].countText != null) slots[index].countText.gameObject.SetActive(false);
        }
    }

    public void ResetInventory()
    {
        heldItem = null;
        heldOriginSlot = -1;
        for (int i = 0; i < slots.Count; i++)
        {
            SetSlotItem(i, null);
        }
        currentNoteIndex = 0;
        SwitchTab(false);
        SetInventoryOpen(false);
    }

    private Color GetSlotColorForTag(RoomTag tag)
    {
        switch (tag)
        {
            case RoomTag.KeyRoom1: return keyRoom1SlotColor;
            case RoomTag.KeyRoom2: return keyRoom2SlotColor;
            default: return new Color(0.75f, 0.75f, 0.35f, 1f);
        }
    }

    // =========================================================================
    // PRZENOSZENIE SERKOW (KLIKNIJ-I-POLOZ ORAZ PRZECIAGNIJ-I-UPUSC)
    // =========================================================================
    public void OnSlotPointerClick(int index, BaseEventData eventData)
    {
        if (index < 0 || index >= slots.Count) return;
        PointerEventData ped = eventData as PointerEventData;
        if (ped != null && ped.button != PointerEventData.InputButton.Left) return;

        if (heldItem == null)
        {
            // Podnies serek ze slotu na kursor
            if (slots[index].IsOccupied)
            {
                PickUpFromSlot(index);
            }
        }
        else
        {
            // Poloz serek na docelowy slot (lub zamien miejscami)
            PlaceOrSwapAtSlot(index);
        }
    }

    public void OnSlotBeginDrag(int index, BaseEventData eventData)
    {
        if (index < 0 || index >= slots.Count) return;
        if (heldItem == null && slots[index].IsOccupied)
        {
            PickUpFromSlot(index);
        }
    }

    public void OnSlotDrop(int index, BaseEventData eventData)
    {
        if (index < 0 || index >= slots.Count) return;
        if (heldItem != null)
        {
            PlaceOrSwapAtSlot(index);
        }
    }

    private void PickUpFromSlot(int index)
    {
        heldItem = slots[index].item;
        heldOriginSlot = index;
        SetSlotItem(index, null);

        if (heldIconRect != null && heldIconImg != null)
        {
            heldIconImg.sprite = (heldItem != null && heldItem.kind == SlotItemKind.Pebble) ? pebbleIconSprite : cheeseIconSprite;
            heldIconRect.gameObject.SetActive(true);
            heldIconRect.SetAsLastSibling();
            heldIconRect.position = Input.mousePosition;
        }

        if (tooltipRect != null) tooltipRect.gameObject.SetActive(false);
    }

    private void PlaceOrSwapAtSlot(int targetIndex)
    {
        SlotItemData existing = slots[targetIndex].item;
        SetSlotItem(targetIndex, heldItem);

        if (existing != null)
        {
            // Jesli docelowy slot byl zajety -> wez tamten przedmiot na kursor
            heldItem = existing;
            heldOriginSlot = targetIndex;
        }
        else
        {
            heldItem = null;
            heldOriginSlot = -1;
            if (heldIconRect != null) heldIconRect.gameObject.SetActive(false);
            RefreshTooltipForSlot(targetIndex);
        }
    }

    private void ReturnHeldItemToOrigin()
    {
        if (heldItem == null) return;

        if (heldOriginSlot >= 0 && heldOriginSlot < slots.Count && !slots[heldOriginSlot].IsOccupied)
        {
            SetSlotItem(heldOriginSlot, heldItem);
        }
        else
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].IsOccupied)
                {
                    SetSlotItem(i, heldItem);
                    break;
                }
            }
        }

        heldItem = null;
        heldOriginSlot = -1;
        if (heldIconRect != null) heldIconRect.gameObject.SetActive(false);
    }

    public void OnSlotPointerEnter(int index)
    {
        hoveredSlotIndex = index;
        RefreshTooltipForSlot(index);
    }

    public void OnSlotPointerExit(int index)
    {
        if (hoveredSlotIndex == index)
        {
            hoveredSlotIndex = -1;
            if (tooltipRect != null) tooltipRect.gameObject.SetActive(false);
        }
    }

    private void RefreshTooltipForSlot(int index)
    {
        if (heldItem != null)
        {
            if (tooltipRect != null) tooltipRect.gameObject.SetActive(false);
            return;
        }

        if (index >= 0 && index < slots.Count && slots[index].IsOccupied && tooltipRect != null && tooltipLabel != null)
        {
            SlotItemData item = slots[index].item;
            tooltipLabel.text = $"<b>{item.title}</b>\n<color=#AAAAAA>{item.description}</color>";
            tooltipRect.gameObject.SetActive(true);
            tooltipRect.SetAsLastSibling();
        }
    }

    // =========================================================================
    // BUDOWANIE UI EKWIPUNKU W STYLU MINECRAFTA
    // =========================================================================
    private void BuildInventoryUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        GameObject canvasObj = new GameObject("InventoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasRect = canvas.GetComponent<RectTransform>();

        // Ikonka ekwipunku obok paska zdrowia na dole po prawej (z animacja wyskakiwania)
        BuildInventoryIconButton(canvas.transform);

        float gridW = columns * slotSize + (columns - 1) * slotSpacing;
        float gridH = rows * slotSize + (rows - 1) * slotSpacing;
        float pad = 26f;
        float headerH = 56f;
        float panelW = Mathf.Max(gridW + pad * 2f, 650f);
        float panelH = Mathf.Max(gridH + pad * 2f + headerH, 470f);

        // Zewnetrzne okno w stylu Minecrafta (#C6C6C6 z ciemna obwodka)
        inventoryPanel = new GameObject("MinecraftInventoryPanel", typeof(RectTransform), typeof(Image), typeof(Outline));
        inventoryPanel.transform.SetParent(canvas.transform, false);
        inventoryPanelRect = inventoryPanel.GetComponent<RectTransform>();
        inventoryPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
        inventoryPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
        inventoryPanelRect.sizeDelta = new Vector2(panelW, panelH);
        inventoryPanelRect.anchoredPosition = GetIconLocalPosInCanvas();
        inventoryPanelRect.localScale = Vector3.zero;

        Image panelBg = inventoryPanel.GetComponent<Image>();
        panelBg.color = new Color(0.035f, 0.032f, 0.028f, 0.94f);

        Outline panelOut = inventoryPanel.GetComponent<Outline>();
        panelOut.effectColor = new Color(0.45f, 0.38f, 0.30f, 0.95f);
        panelOut.effectDistance = new Vector2(1.5f, -1.5f);

        // Wewnetrzna cienka ramka w stylu Demon's Souls Equipment
        GameObject invInner = new GameObject("InnerTrim", typeof(RectTransform), typeof(Image), typeof(Outline));
        invInner.transform.SetParent(inventoryPanel.transform, false);
        RectTransform invInRt = invInner.GetComponent<RectTransform>();
        invInRt.anchorMin = Vector2.zero; invInRt.anchorMax = Vector2.one;
        invInRt.offsetMin = new Vector2(6f, 6f); invInRt.offsetMax = new Vector2(-6f, -6f);
        Image invInImg = invInner.GetComponent<Image>();
        invInImg.color = Color.clear;
        invInImg.raycastTarget = false;
        Outline invInOut = invInner.GetComponent<Outline>();
        invInOut.effectColor = new Color(0.45f, 0.38f, 0.30f, 0.40f);
        invInOut.effectDistance = new Vector2(1f, -1f);

        // Pasek zakladek u gory okna: [ Inventory ] [ Notebook (0) ]
        BuildTabBar(inventoryPanel.transform, panelW);

        // Kontener GridLayoutGroup (Inventory)
        GameObject gridObj = new GameObject("SlotsGrid", typeof(RectTransform), typeof(GridLayoutGroup));
        slotsContainer = gridObj;
        gridObj.transform.SetParent(inventoryPanel.transform, false);
        RectTransform gridRt = gridObj.GetComponent<RectTransform>();
        gridRt.anchorMin = new Vector2(0.5f, 0.5f);
        gridRt.anchorMax = new Vector2(0.5f, 0.5f);
        gridRt.pivot = new Vector2(0.5f, 0.5f);
        gridRt.anchoredPosition = new Vector2(0f, -headerH * 0.4f);
        gridRt.sizeDelta = new Vector2(gridW, gridH);

        GridLayoutGroup glg = gridObj.GetComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(slotSize, slotSize);
        glg.spacing = new Vector2(slotSpacing, slotSpacing);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = columns;

        int totalSlots = columns * rows;
        slots.Clear();

        for (int i = 0; i < totalSlots; i++)
        {
            int slotIndex = i;
            GameObject slotObj = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(Outline));
            slotObj.transform.SetParent(gridObj.transform, false);

            Image bg = slotObj.GetComponent<Image>();
            bg.color = emptySlotColor;

            Outline slotOut = slotObj.GetComponent<Outline>();
            slotOut.effectColor = new Color(0.32f, 0.28f, 0.24f, 0.95f);
            slotOut.effectDistance = new Vector2(1.2f, -1.2f);

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(slotObj.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.12f, 0.12f);
            iconRt.anchorMax = new Vector2(0.88f, 0.88f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;

            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.enabled = false;
            iconImg.raycastTarget = false;

            GameObject countObj = new GameObject("Count", typeof(RectTransform));
            countObj.transform.SetParent(slotObj.transform, false);
            RectTransform cRt = countObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.4f, 0f);
            cRt.anchorMax = new Vector2(0.95f, 0.35f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            TextMeshProUGUI countTmp = countObj.AddComponent<TextMeshProUGUI>();
            countTmp.fontSize = 16f;
            countTmp.fontStyle = FontStyles.Bold;
            countTmp.color = Color.white;
            countTmp.alignment = TextAlignmentOptions.BottomRight;
            countTmp.raycastTarget = false;
            countObj.SetActive(false);

            // Zdarzenia myszy: najechanie, klikniecie, przeciagniecie i upuszczenie
            EventTrigger et = slotObj.AddComponent<EventTrigger>();

            AddEventTrigger(et, EventTriggerType.PointerEnter, _ => OnSlotPointerEnter(slotIndex));
            AddEventTrigger(et, EventTriggerType.PointerExit, _ => OnSlotPointerExit(slotIndex));
            AddEventTrigger(et, EventTriggerType.PointerClick, data => OnSlotPointerClick(slotIndex, data));
            AddEventTrigger(et, EventTriggerType.BeginDrag, data => OnSlotBeginDrag(slotIndex, data));
            AddEventTrigger(et, EventTriggerType.Drop, data => OnSlotDrop(slotIndex, data));

            slots.Add(new InventorySlot
            {
                bgImage = bg,
                iconImage = iconImg,
                countText = countTmp,
                item = null
            });
        }

        // Kontener zakladki Notebook (ukryty domyslnie)
        BuildNotebookPanel(inventoryPanel.transform, panelW, panelH, pad, headerH);
        BuildEndDoorPanel(inventoryPanel.transform, headerH);

        // Ikona podazajaca za kursorem podczas przenoszenia (raycastTarget = false, zeby nie blokowac slotow!)
        GameObject heldObj = new GameObject("HeldItemIcon", typeof(RectTransform), typeof(Image));
        heldObj.transform.SetParent(canvas.transform, false);
        heldIconRect = heldObj.GetComponent<RectTransform>();
        heldIconRect.sizeDelta = new Vector2(slotSize * 0.8f, slotSize * 0.8f);
        heldIconImg = heldObj.GetComponent<Image>();
        heldIconImg.raycastTarget = false;
        heldObj.SetActive(false);

        // Tooltip po najechaniu na serek
        GameObject ttObj = new GameObject("Tooltip", typeof(RectTransform), typeof(Image), typeof(Outline));
        ttObj.transform.SetParent(canvas.transform, false);
        tooltipRect = ttObj.GetComponent<RectTransform>();
        tooltipRect.pivot = new Vector2(0f, 1f);
        tooltipRect.sizeDelta = new Vector2(250f, 56f);

        Image ttBg = ttObj.GetComponent<Image>();
        ttBg.color = new Color(0.035f, 0.032f, 0.028f, 0.96f);
        ttBg.raycastTarget = false;

        Outline ttOut = ttObj.GetComponent<Outline>();
        ttOut.effectColor = new Color(0.56f, 0.46f, 0.28f, 0.95f);
        ttOut.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject ttTextObj = new GameObject("Text", typeof(RectTransform));
        ttTextObj.transform.SetParent(ttObj.transform, false);
        RectTransform ttTextRt = ttTextObj.GetComponent<RectTransform>();
        ttTextRt.anchorMin = Vector2.zero;
        ttTextRt.anchorMax = Vector2.one;
        ttTextRt.offsetMin = new Vector2(10f, 6f);
        ttTextRt.offsetMax = new Vector2(-10f, -6f);

        tooltipLabel = ttTextObj.AddComponent<TextMeshProUGUI>();
        tooltipLabel.fontSize = 14f;
        tooltipLabel.color = Color.white;
        tooltipLabel.alignment = TextAlignmentOptions.MidlineLeft;
        tooltipLabel.raycastTarget = false;

        ttObj.SetActive(false);

        UIButtonAudio.AttachAllIn(canvas.transform);
        DisableDefaultClickAudio(iconButtonRect);
        DisableDefaultClickAudio(inventoryTabBg != null ? inventoryTabBg.transform : null);
        DisableDefaultClickAudio(notebookTabBg != null ? notebookTabBg.transform : null);
        DisableDefaultClickAudio(prevNoteButton != null ? prevNoteButton.transform : null);
        DisableDefaultClickAudio(nextNoteButton != null ? nextNoteButton.transform : null);
    }

    private void DisableDefaultClickAudio(Transform btnTransform)
    {
        if (btnTransform == null) return;
        UIButtonSoundHook hook = btnTransform.GetComponent<UIButtonSoundHook>();
        if (hook != null) hook.playClickSound = false;
    }

    private void BuildTabBar(Transform parent, float panelW)
    {
        float tabW = (panelW - 44f) * 0.5f;
        float tabH = 38f;

        CreateTabButton(parent, "Tab_Inventory", "INVENTORY [I]", new Vector2(-tabW * 0.5f - 5f, -10f), tabW, tabH,
            out inventoryTabBg, out inventoryTabLabel, () => SwitchTab(false, playAudio: true));

        CreateTabButton(parent, "Tab_Notebook", "NOTEBOOK (0)", new Vector2(tabW * 0.5f + 5f, -10f), tabW, tabH,
            out notebookTabBg, out notebookTabLabel, () => SwitchTab(true, playAudio: true));
    }

    private void CreateTabButton(
        Transform parent,
        string objName,
        string labelText,
        Vector2 anchoredPos,
        float width,
        float height,
        out Image bgImage,
        out TextMeshProUGUI labelTmp,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject tabObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        tabObj.transform.SetParent(parent, false);
        RectTransform rt = tabObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(width, height);

        bgImage = tabObj.GetComponent<Image>();
        bgImage.color = new Color(0.58f, 0.58f, 0.58f, 1f);

        Outline outline = tabObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.20f, 0.20f, 0.20f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = tabObj.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        GameObject txtObj = new GameObject("Label", typeof(RectTransform));
        txtObj.transform.SetParent(tabObj.transform, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        labelTmp = txtObj.AddComponent<TextMeshProUGUI>();
        labelTmp.text = labelText;
        labelTmp.fontSize = 18f;
        labelTmp.fontStyle = FontStyles.Bold;
        labelTmp.color = new Color(0.92f, 0.85f, 0.68f, 1f);
        labelTmp.alignment = TextAlignmentOptions.Center;
        labelTmp.raycastTarget = false;
    }

    private void BuildNotebookPanel(Transform parent, float panelW, float panelH, float pad, float headerH)
    {
        notebookContainer = new GameObject("NotebookContainer", typeof(RectTransform));
        notebookContainer.transform.SetParent(parent, false);
        RectTransform rootRt = notebookContainer.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = new Vector2(pad * 0.8f, pad * 0.65f);
        rootRt.offsetMax = new Vector2(-pad * 0.8f, -(headerH + 8f));

        // 1. Skorzanana okladka ksiegi pod spodem
        GameObject coverObj = new GameObject("BookLeatherCover", typeof(RectTransform), typeof(Image), typeof(Outline));
        coverObj.transform.SetParent(notebookContainer.transform, false);
        RectTransform coverRt = coverObj.GetComponent<RectTransform>();
        coverRt.anchorMin = Vector2.zero;
        coverRt.anchorMax = Vector2.one;
        coverRt.offsetMin = new Vector2(0f, 48f);
        coverRt.offsetMax = Vector2.zero;

        Image coverImg = coverObj.GetComponent<Image>();
        coverImg.color = new Color(0.28f, 0.15f, 0.08f, 1f);
        coverImg.raycastTarget = false;

        Outline coverOut = coverObj.GetComponent<Outline>();
        coverOut.effectColor = new Color(0.10f, 0.05f, 0.02f, 1f);
        coverOut.effectDistance = new Vector2(3f, -3f);

        // Czerwona wstazka-zakladka wystajaca z dolu grzbietu
        GameObject ribbonObj = new GameObject("BookmarkRibbon", typeof(RectTransform), typeof(Image));
        ribbonObj.transform.SetParent(coverObj.transform, false);
        RectTransform ribbonRt = ribbonObj.GetComponent<RectTransform>();
        ribbonRt.anchorMin = new Vector2(0.5f, 0f);
        ribbonRt.anchorMax = new Vector2(0.5f, 0f);
        ribbonRt.pivot = new Vector2(0.5f, 1f);
        ribbonRt.anchoredPosition = new Vector2(0f, 4f);
        ribbonRt.sizeDelta = new Vector2(18f, 22f);
        Image ribbonImg = ribbonObj.GetComponent<Image>();
        ribbonImg.color = new Color(0.72f, 0.14f, 0.14f, 1f);
        ribbonImg.raycastTarget = false;

        // 2. Lewa strona ksiegi (tytul, zrodlo, ozdobna ramka)
        GameObject leftPageObj = new GameObject("LeftPage", typeof(RectTransform), typeof(Image), typeof(Outline));
        leftPageObj.transform.SetParent(coverObj.transform, false);
        RectTransform leftRt = leftPageObj.GetComponent<RectTransform>();
        leftRt.anchorMin = new Vector2(0f, 0f);
        leftRt.anchorMax = new Vector2(0.5f, 1f);
        leftRt.offsetMin = new Vector2(12f, 12f);
        leftRt.offsetMax = new Vector2(-3f, -12f);

        Image leftBg = leftPageObj.GetComponent<Image>();
        leftBg.color = new Color(0.93f, 0.87f, 0.71f, 1f);

        Outline leftOut = leftPageObj.GetComponent<Outline>();
        leftOut.effectColor = new Color(0.45f, 0.35f, 0.22f, 1f);
        leftOut.effectDistance = new Vector2(1.5f, -1.5f);

        // Wewnetrzna ramka ozdobna na lewej stronie
        GameObject headerTagObj = new GameObject("BookHeaderTag", typeof(RectTransform));
        headerTagObj.transform.SetParent(leftPageObj.transform, false);
        RectTransform htRt = headerTagObj.GetComponent<RectTransform>();
        htRt.anchorMin = new Vector2(0f, 1f);
        htRt.anchorMax = new Vector2(1f, 1f);
        htRt.pivot = new Vector2(0.5f, 1f);
        htRt.anchoredPosition = new Vector2(0f, -18f);
        htRt.sizeDelta = new Vector2(-32f, 24f);

        TextMeshProUGUI htTmp = headerTagObj.AddComponent<TextMeshProUGUI>();
        htTmp.text = "FIELD NOTEBOOK";
        htTmp.fontSize = 13f;
        htTmp.fontStyle = FontStyles.Bold;
        htTmp.color = new Color(0.46f, 0.36f, 0.24f, 0.85f);
        htTmp.alignment = TextAlignmentOptions.Center;
        htTmp.raycastTarget = false;

        // Cienka linia oddzielajaca naglowek
        GameObject dividerObj = new GameObject("TitleDivider", typeof(RectTransform), typeof(Image));
        dividerObj.transform.SetParent(leftPageObj.transform, false);
        RectTransform divRt = dividerObj.GetComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0.12f, 1f);
        divRt.anchorMax = new Vector2(0.88f, 1f);
        divRt.pivot = new Vector2(0.5f, 1f);
        divRt.anchoredPosition = new Vector2(0f, -46f);
        divRt.sizeDelta = new Vector2(0f, 2f);
        dividerObj.GetComponent<Image>().color = new Color(0.52f, 0.38f, 0.22f, 0.55f);

        // Tytul notatki na lewej stronie
        GameObject nTitleObj = new GameObject("NoteTitle", typeof(RectTransform));
        nTitleObj.transform.SetParent(leftPageObj.transform, false);
        RectTransform nTitleRt = nTitleObj.GetComponent<RectTransform>();
        nTitleRt.anchorMin = new Vector2(0f, 0.45f);
        nTitleRt.anchorMax = new Vector2(1f, 0.82f);
        nTitleRt.offsetMin = new Vector2(18f, 0f);
        nTitleRt.offsetMax = new Vector2(-18f, 0f);

        noteTitleText = nTitleObj.AddComponent<TextMeshProUGUI>();
        noteTitleText.fontSize = 23f;
        noteTitleText.fontStyle = FontStyles.Bold;
        noteTitleText.color = new Color(0.18f, 0.11f, 0.06f, 1f);
        noteTitleText.alignment = TextAlignmentOptions.Center;
        noteTitleText.textWrappingMode = TextWrappingModes.Normal;
        noteTitleText.raycastTarget = false;

        // Zrodlo notatki pod tytulem na lewej stronie
        GameObject nSrcObj = new GameObject("NoteSource", typeof(RectTransform));
        nSrcObj.transform.SetParent(leftPageObj.transform, false);
        RectTransform nSrcRt = nSrcObj.GetComponent<RectTransform>();
        nSrcRt.anchorMin = new Vector2(0f, 0.18f);
        nSrcRt.anchorMax = new Vector2(1f, 0.42f);
        nSrcRt.offsetMin = new Vector2(18f, 0f);
        nSrcRt.offsetMax = new Vector2(-18f, 0f);

        noteSourceText = nSrcObj.AddComponent<TextMeshProUGUI>();
        noteSourceText.fontSize = 15f;
        noteSourceText.fontStyle = FontStyles.Italic;
        noteSourceText.color = new Color(0.42f, 0.30f, 0.18f, 1f);
        noteSourceText.alignment = TextAlignmentOptions.Top;
        noteSourceText.raycastTarget = false;

        // 3. Prawa strona ksiegi (linie + tresc notatki)
        GameObject rightPageObj = new GameObject("RightPage", typeof(RectTransform), typeof(Image), typeof(Outline));
        rightPageObj.transform.SetParent(coverObj.transform, false);
        RectTransform rightRt = rightPageObj.GetComponent<RectTransform>();
        rightRt.anchorMin = new Vector2(0.5f, 0f);
        rightRt.anchorMax = new Vector2(1f, 1f);
        rightRt.offsetMin = new Vector2(3f, 12f);
        rightRt.offsetMax = new Vector2(-12f, -12f);

        Image rightBg = rightPageObj.GetComponent<Image>();
        rightBg.color = new Color(0.95f, 0.90f, 0.75f, 1f);

        Outline rightOut = rightPageObj.GetComponent<Outline>();
        rightOut.effectColor = new Color(0.45f, 0.35f, 0.22f, 1f);
        rightOut.effectDistance = new Vector2(1.5f, -1.5f);

        // Subtelne linie papieru na prawej stronie
        for (int l = 0; l < 8; l++)
        {
            GameObject lineObj = new GameObject($"PaperLine_{l}", typeof(RectTransform), typeof(Image));
            lineObj.transform.SetParent(rightPageObj.transform, false);
            RectTransform lRt = lineObj.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0.08f, 1f);
            lRt.anchorMax = new Vector2(0.92f, 1f);
            lRt.pivot = new Vector2(0.5f, 1f);
            lRt.anchoredPosition = new Vector2(0f, -46f - l * 34f);
            lRt.sizeDelta = new Vector2(0f, 1.5f);
            Image lImg = lineObj.GetComponent<Image>();
            lImg.color = new Color(0.45f, 0.36f, 0.24f, 0.16f);
            lImg.raycastTarget = false;
        }

        // Tresc notatki na prawej stronie
        GameObject nBodyObj = new GameObject("NoteBody", typeof(RectTransform));
        nBodyObj.transform.SetParent(rightPageObj.transform, false);
        RectTransform nBodyRt = nBodyObj.GetComponent<RectTransform>();
        nBodyRt.anchorMin = Vector2.zero;
        nBodyRt.anchorMax = Vector2.one;
        nBodyRt.offsetMin = new Vector2(22f, 20f);
        nBodyRt.offsetMax = new Vector2(-18f, -26f);

        noteContentText = nBodyObj.AddComponent<TextMeshProUGUI>();
        noteContentText.fontSize = 17f;
        noteContentText.color = new Color(0.20f, 0.15f, 0.10f, 1f);
        noteContentText.alignment = TextAlignmentOptions.TopLeft;
        noteContentText.textWrappingMode = TextWrappingModes.Normal;
        noteContentText.raycastTarget = false;

        // 4. Srodkowy grzbiet ksiegi (cien na laczeniu obu stron)
        GameObject spineObj = new GameObject("BookSpineShadow", typeof(RectTransform), typeof(Image));
        spineObj.transform.SetParent(coverObj.transform, false);
        RectTransform spineRt = spineObj.GetComponent<RectTransform>();
        spineRt.anchorMin = new Vector2(0.5f, 0f);
        spineRt.anchorMax = new Vector2(0.5f, 1f);
        spineRt.offsetMin = new Vector2(-8f, 12f);
        spineRt.offsetMax = new Vector2(8f, -12f);
        Image spineImg = spineObj.GetComponent<Image>();
        spineImg.color = new Color(0.18f, 0.10f, 0.05f, 0.42f);
        spineImg.raycastTarget = false;

        // 5. Pasek nawigacji ze strzalkami <  1 / 3  > pod ksiega
        CreateNavArrowButton(notebookContainer.transform, "PrevNoteButton", "<", new Vector2(0f, 0f), out prevNoteButton, PrevNotePage);
        CreateNavArrowButton(notebookContainer.transform, "NextNoteButton", ">", new Vector2(1f, 0f), out nextNoteButton, NextNotePage);

        GameObject counterObj = new GameObject("PageCounter", typeof(RectTransform));
        counterObj.transform.SetParent(notebookContainer.transform, false);
        RectTransform counterRt = counterObj.GetComponent<RectTransform>();
        counterRt.anchorMin = new Vector2(0.5f, 0f);
        counterRt.anchorMax = new Vector2(0.5f, 0f);
        counterRt.pivot = new Vector2(0.5f, 0f);
        counterRt.anchoredPosition = new Vector2(0f, 4f);
        counterRt.sizeDelta = new Vector2(160f, 36f);

        notePageCounterText = counterObj.AddComponent<TextMeshProUGUI>();
        notePageCounterText.fontSize = 18f;
        notePageCounterText.fontStyle = FontStyles.Bold;
        notePageCounterText.color = new Color(0.92f, 0.85f, 0.68f, 1f);
        notePageCounterText.alignment = TextAlignmentOptions.Center;
        notePageCounterText.raycastTarget = false;

        notebookContainer.SetActive(false);
    }

    private void CreateNavArrowButton(
        Transform parent,
        string name,
        string arrowText,
        Vector2 anchorPivotX,
        out Button button,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        btnObj.transform.SetParent(parent, false);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(anchorPivotX.x, 0f);
        rt.anchorMax = new Vector2(anchorPivotX.x, 0f);
        rt.pivot = new Vector2(anchorPivotX.x, 0f);
        rt.anchoredPosition = new Vector2(0f, 2f);
        rt.sizeDelta = new Vector2(64f, 34f);

        Image img = btnObj.GetComponent<Image>();
        img.color = new Color(0.45f, 0.45f, 0.45f, 1f);

        Outline outline = btnObj.GetComponent<Outline>();
        outline.effectColor = new Color(0.15f, 0.15f, 0.15f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);

        button = btnObj.GetComponent<Button>();
        button.onClick.AddListener(onClick);

        GameObject txtObj = new GameObject("Arrow", typeof(RectTransform));
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        tmp.text = arrowText;
        tmp.fontSize = 20f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }

    public void SwitchTab(bool showNotebook, bool playAudio = false)
    {
        bool tabChanged = isNotebookTab != showNotebook;
        isNotebookTab = showNotebook;
        if (playAudio && tabChanged)
        {
            if (showNotebook)
                UIButtonAudio.Instance.PlayBookOpen();
            else
                UIButtonAudio.Instance.PlayBookClose();
        }
        if (showNotebook)
        {
            ReturnHeldItemToOrigin();
            hoveredSlotIndex = -1;
            if (tooltipRect != null) tooltipRect.gameObject.SetActive(false);
        }

        if (slotsContainer != null) slotsContainer.SetActive(!showNotebook);
        if (notebookContainer != null) notebookContainer.SetActive(showNotebook);

        Color activeBg = new Color(0.28f, 0.22f, 0.17f, 1f);
        Color inactiveBg = new Color(0.14f, 0.12f, 0.11f, 1f);

        if (inventoryTabBg != null) inventoryTabBg.color = showNotebook ? inactiveBg : activeBg;
        if (notebookTabBg != null) notebookTabBg.color = showNotebook ? activeBg : inactiveBg;

        UpdateEndDoorLayout();
        RefreshNotebookUI();
    }

    private void BuildEndDoorPanel(Transform parent, float headerH)
    {
        endDoorPanel = new GameObject("EndDoorSocketsPanel", typeof(RectTransform), typeof(Image), typeof(Outline));
        endDoorPanel.transform.SetParent(parent, false);
        RectTransform rt = endDoorPanel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(195f, -headerH * 0.4f);
        rt.sizeDelta = new Vector2(182f, 292f);

        Image bg = endDoorPanel.GetComponent<Image>();
        bg.color = new Color(0.24f, 0.16f, 0.10f, 0.95f);

        Outline outline = endDoorPanel.GetComponent<Outline>();
        outline.effectColor = new Color(0.10f, 0.06f, 0.03f, 1f);
        outline.effectDistance = new Vector2(2f, -2f);

        GameObject titleObj = new GameObject("EndDoorTitle", typeof(RectTransform));
        titleObj.transform.SetParent(endDoorPanel.transform, false);
        RectTransform tRt = titleObj.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0f, 1f);
        tRt.anchorMax = new Vector2(1f, 1f);
        tRt.pivot = new Vector2(0.5f, 1f);
        tRt.anchoredPosition = new Vector2(0f, -8f);
        tRt.sizeDelta = new Vector2(-12f, 44f);

        endDoorHintText = titleObj.AddComponent<TextMeshProUGUI>();
        endDoorHintText.text = "END DOOR\nPlace Cheese";
        endDoorHintText.fontSize = 14f;
        endDoorHintText.fontStyle = FontStyles.Bold;
        endDoorHintText.color = new Color(1.0f, 0.85f, 0.45f, 1f);
        endDoorHintText.alignment = TextAlignmentOptions.Center;
        endDoorHintText.raycastTarget = false;

        CreateEndDoorSocketUI(endDoorPanel.transform, "Socket_Green", "GREEN KEY", new Vector2(0f, 34f),
            keyRoom1SlotColor, RoomTag.KeyRoom1, out greenDoorSocketBg, out greenDoorSocketIcon);

        CreateEndDoorSocketUI(endDoorPanel.transform, "Socket_Yellow", "YELLOW KEY", new Vector2(0f, -82f),
            keyRoom2SlotColor, RoomTag.KeyRoom2, out yellowDoorSocketBg, out yellowDoorSocketIcon);

        endDoorPanel.SetActive(false);
    }

    private void CreateEndDoorSocketUI(
        Transform parent,
        string name,
        string label,
        Vector2 pos,
        Color borderColor,
        RoomTag expectedTag,
        out Image bgImg,
        out Image iconImg)
    {
        GameObject socketObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        socketObj.transform.SetParent(parent, false);
        RectTransform rt = socketObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(88f, 88f);

        bgImg = socketObj.GetComponent<Image>();
        bgImg.color = new Color(0.14f, 0.14f, 0.14f, 1f);

        Outline outline = socketObj.GetComponent<Outline>();
        outline.effectColor = borderColor;
        outline.effectDistance = new Vector2(3f, -3f);

        GameObject iconObj = new GameObject("CheeseIcon", typeof(RectTransform), typeof(Image));
        iconObj.transform.SetParent(socketObj.transform, false);
        RectTransform iRt = iconObj.GetComponent<RectTransform>();
        iRt.anchorMin = new Vector2(0.14f, 0.14f);
        iRt.anchorMax = new Vector2(0.86f, 0.86f);
        iRt.offsetMin = Vector2.zero;
        iRt.offsetMax = Vector2.zero;

        iconImg = iconObj.GetComponent<Image>();
        iconImg.sprite = cheeseIconSprite;
        iconImg.enabled = false;
        iconImg.raycastTarget = false;

        GameObject lblObj = new GameObject("Label", typeof(RectTransform));
        lblObj.transform.SetParent(socketObj.transform, false);
        RectTransform lRt = lblObj.GetComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0.5f, 0f);
        lRt.anchorMax = new Vector2(0.5f, 0f);
        lRt.pivot = new Vector2(0.5f, 1f);
        lRt.anchoredPosition = new Vector2(0f, -5f);
        lRt.sizeDelta = new Vector2(140f, 20f);

        TextMeshProUGUI lblTmp = lblObj.AddComponent<TextMeshProUGUI>();
        lblTmp.text = label;
        lblTmp.fontSize = 11f;
        lblTmp.fontStyle = FontStyles.Bold;
        lblTmp.color = borderColor;
        lblTmp.alignment = TextAlignmentOptions.Center;
        lblTmp.raycastTarget = false;

        EventTrigger et = socketObj.AddComponent<EventTrigger>();
        AddEventTrigger(et, EventTriggerType.PointerClick, _ => OnEndDoorSocketInteract(expectedTag));
        AddEventTrigger(et, EventTriggerType.Drop, _ => OnEndDoorSocketInteract(expectedTag));
    }

    private void UpdateEndDoorLayout()
    {
        bool showDoorPanel = activeEndDoor != null && !isNotebookTab;
        if (endDoorPanel != null) endDoorPanel.SetActive(showDoorPanel);

        if (slotsContainer != null)
        {
            RectTransform gridRt = slotsContainer.GetComponent<RectTransform>();
            if (gridRt != null)
            {
                gridRt.anchoredPosition = showDoorPanel
                    ? new Vector2(-95f, -56f * 0.4f)
                    : new Vector2(0f, -56f * 0.4f);
            }
        }

        if (showDoorPanel) RefreshEndDoorPanel();
    }

    private void RefreshEndDoorPanel()
    {
        if (activeEndDoor == null) return;

        if (greenDoorSocketIcon != null) greenDoorSocketIcon.enabled = activeEndDoor.IsGreenSlotFilled;
        if (greenDoorSocketBg != null) greenDoorSocketBg.color = activeEndDoor.IsGreenSlotFilled ? keyRoom1SlotColor : new Color(0.14f, 0.14f, 0.14f, 1f);

        if (yellowDoorSocketIcon != null) yellowDoorSocketIcon.enabled = activeEndDoor.IsYellowSlotFilled;
        if (yellowDoorSocketBg != null) yellowDoorSocketBg.color = activeEndDoor.IsYellowSlotFilled ? keyRoom2SlotColor : new Color(0.14f, 0.14f, 0.14f, 1f);

        if (endDoorHintText != null)
        {
            endDoorHintText.text = activeEndDoor.IsUnlocked
                ? "DOOR\nUNLOCKED!"
                : "END DOOR\nPlace Cheese";
        }
    }

    private void OnEndDoorSocketInteract(RoomTag expectedTag)
    {
        if (activeEndDoor == null || heldItem == null) return;
        if (heldItem.kind != SlotItemKind.Cheese || heldItem.sourceRoomTag != expectedTag) return;

        if (activeEndDoor.TryInsertCheese(expectedTag))
        {
            heldItem = null;
            heldOriginSlot = -1;
            if (heldIconRect != null) heldIconRect.gameObject.SetActive(false);
            RefreshEndDoorPanel();

            if (activeEndDoor.IsUnlocked)
            {
                autoCloseEndDoorTimer = 0.55f;
            }
        }
    }

    private void PrevNotePage()
    {
        EnsureNotebookManager();
        if (notebookManager == null || notebookManager.CollectedCount <= 1) return;
        currentNoteIndex = (currentNoteIndex - 1 + notebookManager.CollectedCount) % notebookManager.CollectedCount;
        UIButtonAudio.Instance.PlayBookFlip();
        RefreshNotebookUI();
    }

    private void NextNotePage()
    {
        EnsureNotebookManager();
        if (notebookManager == null || notebookManager.CollectedCount <= 1) return;
        currentNoteIndex = (currentNoteIndex + 1) % notebookManager.CollectedCount;
        UIButtonAudio.Instance.PlayBookFlip();
        RefreshNotebookUI();
    }

    private void RefreshNotebookUI()
    {
        EnsureNotebookManager();
        int count = notebookManager != null ? notebookManager.CollectedCount : 0;

        if (notebookTabLabel != null)
        {
            notebookTabLabel.text = $"NOTEBOOK ({count})";
        }

        if (count == 0)
        {
            if (noteTitleText != null) noteTitleText.text = "Empty Notebook";
            if (noteSourceText != null) noteSourceText.text = "";
            if (noteContentText != null)
            {
                noteContentText.text = "No notes collected yet.\nLook for glowing notes on the walls and press E to tear them off.";
            }
            if (notePageCounterText != null) notePageCounterText.text = "0 / 0";
            if (prevNoteButton != null) prevNoteButton.interactable = false;
            if (nextNoteButton != null) nextNoteButton.interactable = false;
            return;
        }

        currentNoteIndex = Mathf.Clamp(currentNoteIndex, 0, count - 1);
        var note = notebookManager.CollectedNotes[currentNoteIndex];

        if (noteTitleText != null) noteTitleText.text = note.title;
        if (noteSourceText != null) noteSourceText.text = GetRoomLabelForNote(note.sourceRoomTag);
        if (noteContentText != null) noteContentText.text = note.content;
        if (notePageCounterText != null) notePageCounterText.text = $"{currentNoteIndex + 1} / {count}";

        bool canTurnPages = count > 1;
        if (prevNoteButton != null) prevNoteButton.interactable = canTurnPages;
        if (nextNoteButton != null) nextNoteButton.interactable = canTurnPages;
    }

    private string GetRoomLabelForNote(RoomTag tag)
    {
        switch (tag)
        {
            case RoomTag.KeyRoom1: return "Green Key Room";
            case RoomTag.KeyRoom2: return "Yellow Key Room";
            case RoomTag.SafeRoom: return "Safe Room";
            case RoomTag.PuzzleRoom: return "Puzzle Room";
            default: return "Maze Note";
        }
    }

    private void AddEventTrigger(EventTrigger et, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(callback);
        et.triggers.Add(entry);
    }

    private void BuildInventoryIconButton(Transform parent)
    {
        GameObject btnObj = new GameObject("InventoryIconButton", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        btnObj.transform.SetParent(parent, false);
        iconButtonRect = btnObj.GetComponent<RectTransform>();
        iconButtonRect.anchorMin = new Vector2(0.5f, 0f);
        iconButtonRect.anchorMax = new Vector2(0.5f, 0f);
        iconButtonRect.pivot = new Vector2(0.5f, 0f);
        iconButtonRect.anchoredPosition = iconOffsetFromBottomCenter;
        iconButtonRect.sizeDelta = new Vector2(48f, 48f);

        Image btnBg = btnObj.GetComponent<Image>();
        btnBg.color = new Color(0.04f, 0.035f, 0.03f, 0.95f);

        Outline btnOut = btnObj.GetComponent<Outline>();
        btnOut.effectColor = new Color(0.58f, 0.48f, 0.28f, 0.95f);
        btnOut.effectDistance = new Vector2(1.5f, -1.5f);

        Button btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(() => SetInventoryOpen(!isOpen));

        // Ikona plecaka/skrzynki
        GameObject bagObj = new GameObject("BagIcon", typeof(RectTransform), typeof(Image));
        bagObj.transform.SetParent(btnObj.transform, false);
        RectTransform bagRt = bagObj.GetComponent<RectTransform>();
        bagRt.anchorMin = new Vector2(0.16f, 0.20f);
        bagRt.anchorMax = new Vector2(0.84f, 0.88f);
        bagRt.offsetMin = Vector2.zero;
        bagRt.offsetMax = Vector2.zero;
        Image bagImg = bagObj.GetComponent<Image>();
        bagImg.sprite = CreateBackpackSprite();
        bagImg.raycastTarget = false;

        // Podpis [I] w rogu
        GameObject keyObj = new GameObject("KeyBadge", typeof(RectTransform));
        keyObj.transform.SetParent(btnObj.transform, false);
        RectTransform keyRt = keyObj.GetComponent<RectTransform>();
        keyRt.anchorMin = new Vector2(0f, 0f);
        keyRt.anchorMax = new Vector2(1f, 0.35f);
        keyRt.offsetMin = Vector2.zero;
        keyRt.offsetMax = Vector2.zero;

        TextMeshProUGUI keyTmp = keyObj.AddComponent<TextMeshProUGUI>();
        keyTmp.text = "[I]";
        keyTmp.fontSize = 12f;
        keyTmp.fontStyle = FontStyles.Bold;
        keyTmp.color = new Color(1f, 0.9f, 0.4f, 1f);
        keyTmp.alignment = TextAlignmentOptions.BottomRight;
        keyTmp.raycastTarget = false;
    }

    private Sprite CreateBackpackSprite()
    {
        int size = 24;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color[] pixels = new Color[size * size];

        Color wood = new Color(0.68f, 0.46f, 0.22f, 1f);
        Color darkWood = new Color(0.42f, 0.27f, 0.12f, 1f);
        Color latch = new Color(0.88f, 0.88f, 0.90f, 1f);
        Color border = new Color(0.10f, 0.07f, 0.04f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside = x >= 3 && x <= 20 && y >= 3 && y <= 19;
                if (!inside) { pixels[y * size + x] = Color.clear; continue; }

                bool isBorder = x == 3 || x == 20 || y == 3 || y == 19 || y == 12;
                bool isLatch = x >= 10 && x <= 13 && y >= 10 && y <= 13;

                if (isLatch) pixels[y * size + x] = latch;
                else if (isBorder) pixels[y * size + x] = border;
                else if (y > 12) pixels[y * size + x] = wood;
                else pixels[y * size + x] = darkWood;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private Sprite CreateCheeseWedgeSprite()
    {
        int size = 48;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color[] pixels = new Color[size * size];

        Color cheeseYellow = new Color(1.0f, 0.84f, 0.14f, 1f);
        Color cheeseDark = new Color(0.86f, 0.65f, 0.08f, 1f);
        Color outline = new Color(0.12f, 0.09f, 0.02f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (float)x / (size - 1);
                float ny = (float)y / (size - 1);

                float topEdge = 0.25f + nx * 0.55f;
                float bottomEdge = 0.18f;
                bool inside = nx >= 0.12f && nx <= 0.88f && ny >= bottomEdge && ny <= topEdge;

                if (!inside)
                {
                    pixels[y * size + x] = Color.clear;
                    continue;
                }

                bool isBorder = nx < 0.16f || nx > 0.84f || ny < bottomEdge + 0.04f || ny > topEdge - 0.04f;
                if (isBorder)
                {
                    pixels[y * size + x] = outline;
                    continue;
                }

                bool hole1 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.48f, 0.34f)) < 0.06f;
                bool hole2 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.70f, 0.45f)) < 0.075f;
                bool hole3 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.68f, 0.28f)) < 0.045f;

                pixels[y * size + x] = (hole1 || hole2 || hole3) ? cheeseDark : cheeseYellow;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private Sprite CreatePebbleSprite()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color[] pixels = new Color[size * size];

        Color stoneLight = new Color(0.68f, 0.67f, 0.64f, 1f);
        Color stoneDark = new Color(0.42f, 0.41f, 0.39f, 1f);
        Color outline = new Color(0.14f, 0.13f, 0.12f, 1f);

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt((nx / 0.72f) * (nx / 0.72f) + (ny / 0.55f) * (ny / 0.55f));
                if (dist > 1.0f)
                {
                    pixels[y * size + x] = Color.clear;
                }
                else if (dist > 0.86f)
                {
                    pixels[y * size + x] = outline;
                }
                else
                {
                    pixels[y * size + x] = (ny > -0.1f && nx < 0.2f) ? stoneLight : stoneDark;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
