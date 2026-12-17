using System;
using UnityEngine;

/// <summary>
/// Duze dwuskrzydlowe drewniane drzwi wyjsciowe w MazeEndRoom.
/// - Kompatybilne z URP (Universal Render Pipeline/Lit oraz Unlit).
/// - Posiadaja efekt lsnienia (shine) oraz dwie okragle dziury na serki (zielony i zolty).
/// - Po wlozeniu obu serkow oba skrzydla otwieraja sie obrotowo na zawiasach w strone gracza.
/// </summary>
public class MazeEndDoor : MonoBehaviour
{
    [Header("Interakcja")]
    public float interactRange = 4.8f;
    public string interactPrompt = "Press E to open End Door";

    [Header("Efekt lsnienia (biala fala)")]
    public float gleamInterval = 2.6f;
    public float gleamDuration = 0.8f;

    [Header("Otwieranie drzwi (zawiasy w strone gracza)")]
    public float openSwingAngle = 95f;
    public float openSpeed = 1.6f;

    public bool IsGreenSlotFilled => greenFilled;
    public bool IsYellowSlotFilled => yellowFilled;
    public bool IsUnlocked => isUnlocked;

    public event Action OnDoorUnlocked;
    public event Action OnExitEntered;

    private bool greenFilled = false;
    private bool yellowFilled = false;
    private bool isUnlocked = false;
    private bool victoryTriggered = false;

    private Transform leftHinge;
    private Transform rightHinge;
    private float openProgress = 0f;

    private GameObject greenCheeseVisual;
    private GameObject yellowCheeseVisual;
    private GameObject exitGlowPortal;
    private BoxCollider interactCollider;
    private BoxCollider exitTriggerCollider;

    private Material[] shineMaterials;
    private Color[] baseColors;
    private float gleamTimer = 0f;

    private void Awake()
    {
        BuildDoorStructureIfMissing();
    }

    private void Update()
    {
        if (!isUnlocked)
        {
            UpdateShineEffect();
        }
        else if (openProgress < 1f)
        {
            openProgress = Mathf.MoveTowards(openProgress, 1f, openSpeed * Time.deltaTime);
            float eased = 1f - Mathf.Pow(1f - openProgress, 3f);

            // Lewe skrzydlo obraca sie o -angle, prawe o +angle -> oba otwieraja sie w strone gracza (+Z)
            if (leftHinge != null)
            {
                leftHinge.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0f, -openSwingAngle, 0f), eased);
            }
            if (rightHinge != null)
            {
                rightHinge.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(0f, openSwingAngle, 0f), eased);
            }
        }
    }

    public void Interact()
    {
        if (isUnlocked) return;

        MinecraftInventoryUI inv = FindFirstObjectByType<MinecraftInventoryUI>();
        if (inv != null)
        {
            inv.OpenForEndDoor(this);
        }
    }

    public bool TryInsertCheese(RoomTag cheeseTag)
    {
        if (isUnlocked) return false;

        if (cheeseTag == RoomTag.KeyRoom1 && !greenFilled)
        {
            greenFilled = true;
            if (greenCheeseVisual != null) greenCheeseVisual.SetActive(true);
            UIButtonAudio.Instance.PlayDoorCheeseInsert();
            CheckUnlock();
            return true;
        }

        if (cheeseTag == RoomTag.KeyRoom2 && !yellowFilled)
        {
            yellowFilled = true;
            if (yellowCheeseVisual != null) yellowCheeseVisual.SetActive(true);
            UIButtonAudio.Instance.PlayDoorCheeseInsert();
            CheckUnlock();
            return true;
        }

        return false;
    }

    private void CheckUnlock()
    {
        if (greenFilled && yellowFilled && !isUnlocked)
        {
            isUnlocked = true;
            if (interactCollider != null) interactCollider.enabled = false;
            if (exitGlowPortal != null) exitGlowPortal.SetActive(true);
            if (exitTriggerCollider != null) exitTriggerCollider.enabled = true;
            OnDoorUnlocked?.Invoke();
        }
    }

    private void UpdateShineEffect()
    {
        if (shineMaterials == null || shineMaterials.Length == 0) return;

        gleamTimer += Time.deltaTime;
        if (gleamTimer >= gleamInterval) gleamTimer -= gleamInterval;

        float strength = 0f;
        if (gleamTimer <= gleamDuration && gleamDuration > 0.001f)
        {
            strength = Mathf.Sin((gleamTimer / gleamDuration) * Mathf.PI);
        }

        for (int i = 0; i < shineMaterials.Length; i++)
        {
            if (shineMaterials[i] == null) continue;
            Color baseGlow = baseColors[i] * 0.12f;
            Color flash = Color.Lerp(baseGlow, new Color(1.0f, 0.72f, 0.25f, 1f) * 1.35f, strength);
            if (shineMaterials[i].HasProperty("_EmissionColor"))
            {
                shineMaterials[i].SetColor("_EmissionColor", flash);
            }
        }
    }

    public void NotifyExitTriggered()
    {
        if (!isUnlocked || victoryTriggered) return;
        victoryTriggered = true;
        OnExitEntered?.Invoke();

        MazeVictoryUI victoryUI = FindFirstObjectByType<MazeVictoryUI>();
        if (victoryUI == null)
        {
            GameObject vObj = new GameObject("MazeVictoryUI");
            victoryUI = vObj.AddComponent<MazeVictoryUI>();
        }
        victoryUI.ShowVictory();
    }

    private void BuildDoorStructureIfMissing()
    {
        if (leftHinge != null) return;

        // Glowny collider interakcji na ramie drzwi
        interactCollider = GetComponent<BoxCollider>();
        if (interactCollider == null)
        {
            interactCollider = gameObject.AddComponent<BoxCollider>();
            interactCollider.isTrigger = true;
            interactCollider.center = new Vector3(0f, 2.0f, 0.55f);
            interactCollider.size = new Vector3(4.6f, 4.1f, 1.6f);
        }

        Material frameMat = CreateLitMat(new Color(0.24f, 0.14f, 0.07f, 1f), 0.25f);
        Material leafMatLeft = CreateLitMat(new Color(0.42f, 0.25f, 0.11f, 1f), 0.30f);
        Material leafMatRight = new Material(leafMatLeft);
        leafMatLeft.EnableKeyword("_EMISSION");
        leafMatRight.EnableKeyword("_EMISSION");

        shineMaterials = new[] { leafMatLeft, leafMatRight };
        baseColors = new[] { new Color(0.42f, 0.25f, 0.11f, 1f), new Color(0.42f, 0.25f, 0.11f, 1f) };

        // Duza rama zewnetrzna portalu (szer. ~4.96m, wys. ~4.44m)
        CreateBox(transform, "FrameLeft", new Vector3(-2.30f, 2.15f, 0.48f), new Vector3(0.36f, 4.30f, 0.96f), frameMat, keepCollider: true);
        CreateBox(transform, "FrameRight", new Vector3(2.30f, 2.15f, 0.48f), new Vector3(0.36f, 4.30f, 0.96f), frameMat, keepCollider: true);
        CreateBox(transform, "FrameTop", new Vector3(0f, 4.25f, 0.48f), new Vector3(4.96f, 0.38f, 0.96f), frameMat, keepCollider: true);

        // Zawiasy po lewej i prawej stronie portalu (obrot w strone gracza)
        GameObject leftHingeObj = new GameObject("LeftDoorHinge");
        leftHingeObj.transform.SetParent(transform, false);
        leftHingeObj.transform.localPosition = new Vector3(-2.12f, 2.02f, 0.72f);
        leftHinge = leftHingeObj.transform;

        GameObject rightHingeObj = new GameObject("RightDoorHinge");
        rightHingeObj.transform.SetParent(transform, false);
        rightHingeObj.transform.localPosition = new Vector3(2.12f, 2.02f, 0.72f);
        rightHinge = rightHingeObj.transform;

        // Lewe i prawe skrzydlo drewnianych drzwi
        GameObject leftLeafObj = CreateBox(leftHinge, "DoorLeaf_Left", new Vector3(1.055f, 0f, 0f), new Vector3(2.09f, 4.0f, 0.24f), leafMatLeft, keepCollider: true);
        GameObject rightLeafObj = CreateBox(rightHinge, "DoorLeaf_Right", new Vector3(-1.055f, 0f, 0f), new Vector3(2.09f, 4.0f, 0.24f), leafMatRight, keepCollider: true);

        // Dwie okragle dziury na serki (lewa = zielony KeyRoom1, prawa = zolty KeyRoom2)
        greenCheeseVisual = CreateCheeseSocket(leftLeafObj.transform, "Socket_Green", new Vector3(0.22f, -0.05f, 0.55f),
            new Vector3(2.09f, 4.0f, 0.24f), new Color(0.28f, 0.78f, 0.32f, 1f));
        yellowCheeseVisual = CreateCheeseSocket(rightLeafObj.transform, "Socket_Yellow", new Vector3(-0.22f, -0.05f, 0.55f),
            new Vector3(2.09f, 4.0f, 0.24f), new Color(0.95f, 0.82f, 0.18f, 1f));

        // Swietlista strefa wyjscia za drzwiami (w portalu)
        exitGlowPortal = new GameObject("ExitGlowPortal");
        exitGlowPortal.transform.SetParent(transform, false);
        exitGlowPortal.transform.localPosition = new Vector3(0f, 2.0f, 0.18f);

        GameObject glowPlane = GameObject.CreatePrimitive(PrimitiveType.Cube);
        glowPlane.name = "GlowBackdrop";
        glowPlane.transform.SetParent(exitGlowPortal.transform, false);
        glowPlane.transform.localScale = new Vector3(4.15f, 3.95f, 0.08f);
        DestroyImmediate(glowPlane.GetComponent<Collider>());
        glowPlane.GetComponent<MeshRenderer>().sharedMaterial = CreateUnlitMat(new Color(1.0f, 0.88f, 0.55f, 1f));

        Light portalLight = exitGlowPortal.AddComponent<Light>();
        portalLight.type = LightType.Point;
        portalLight.color = new Color(1.0f, 0.78f, 0.35f, 1f);
        portalLight.intensity = 4.0f;
        portalLight.range = 9f;

        exitGlowPortal.SetActive(false);

        // Trigger wyjscia w portalu za otwartymi drzwiami
        GameObject triggerObj = new GameObject("MazeExitTrigger");
        triggerObj.transform.SetParent(transform, false);
        triggerObj.transform.localPosition = new Vector3(0f, 1.8f, 0.40f);
        exitTriggerCollider = triggerObj.AddComponent<BoxCollider>();
        exitTriggerCollider.isTrigger = true;
        exitTriggerCollider.size = new Vector3(3.8f, 3.6f, 0.65f);
        exitTriggerCollider.enabled = false;

        MazeEndExitTrigger triggerComp = triggerObj.AddComponent<MazeEndExitTrigger>();
        triggerComp.ownerDoor = this;
    }

    private GameObject CreateCheeseSocket(Transform leafParent, string socketName, Vector3 localPos, Vector3 parentScale, Color ringColor)
    {
        GameObject socketRoot = new GameObject(socketName);
        socketRoot.transform.SetParent(leafParent, false);
        socketRoot.transform.localPosition = localPos;
        socketRoot.transform.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);

        // Zewnetrzny kolorowy pierscien
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "Ring";
        ring.transform.SetParent(socketRoot.transform, false);
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.transform.localScale = new Vector3(0.82f, 0.045f, 0.82f);
        DestroyImmediate(ring.GetComponent<Collider>());
        Material ringMat = CreateLitMat(ringColor, 0.5f);
        ringMat.EnableKeyword("_EMISSION");
        ringMat.SetColor("_EmissionColor", ringColor * 0.4f);
        ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

        // Ciemna dziura w srodku
        GameObject hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hole.name = "DarkHole";
        hole.transform.SetParent(socketRoot.transform, false);
        hole.transform.localPosition = new Vector3(0f, 0f, 0.025f);
        hole.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        hole.transform.localScale = new Vector3(0.64f, 0.055f, 0.64f);
        DestroyImmediate(hole.GetComponent<Collider>());
        hole.GetComponent<MeshRenderer>().sharedMaterial = CreateLitMat(new Color(0.03f, 0.03f, 0.03f, 1f), 0f);

        // Wlozony serek 3D (ukryty do czasu wlozenia w UI)
        GameObject cheeseModel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cheeseModel.name = "InsertedCheese";
        cheeseModel.transform.SetParent(socketRoot.transform, false);
        cheeseModel.transform.localPosition = new Vector3(0f, 0f, 0.09f);
        cheeseModel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        cheeseModel.transform.localScale = new Vector3(0.56f, 0.09f, 0.56f);
        DestroyImmediate(cheeseModel.GetComponent<Collider>());
        Material cheeseMat = CreateLitMat(new Color(1.0f, 0.85f, 0.16f, 1f), 0.35f);
        cheeseMat.EnableKeyword("_EMISSION");
        cheeseMat.SetColor("_EmissionColor", ringColor * 0.35f);
        cheeseModel.GetComponent<MeshRenderer>().sharedMaterial = cheeseMat;
        cheeseModel.SetActive(false);

        return cheeseModel;
    }

    private GameObject CreateBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPos;
        box.transform.localScale = localScale;
        if (!keepCollider)
        {
            DestroyImmediate(box.GetComponent<Collider>());
        }
        box.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return box;
    }

    private Material CreateLitMat(Color color, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        return mat;
    }

    private Material CreateUnlitMat(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        return mat;
    }
}

/// <summary>
/// Pomocniczy trigger wyjscia za otwartymi drzwiami MazeEndDoor.
/// </summary>
public class MazeEndExitTrigger : MonoBehaviour
{
    public MazeEndDoor ownerDoor;

    private void OnTriggerEnter(Collider other)
    {
        if (ownerDoor == null || other == null) return;
        if (other.CompareTag("Player") || other.GetComponent<PlayerController>() != null || other.GetComponentInParent<PlayerController>() != null)
        {
            ownerDoor.NotifyExitTriggered();
        }
    }
}
