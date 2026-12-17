using UnityEngine;

/// <summary>
/// Serek-klucz generowany nad piedestalem w KeyRoomach.
/// - Lekko pochylony i obracajacy sie wokol siebie.
/// - Posiada czarny kontur (outline) oraz okresowa biala fale lsniacego blysku.
/// </summary>
public class CheeseKey : MonoBehaviour
{
    [Header("Ustawienia interakcji")]
    [Tooltip("Maksymalna odleglosc od gracza, z ktorej mozna podniesc serek")]
    public float interactRange = 3.5f;

    [Tooltip("Komunikat wyswietlany po nacelowaniu na serek")]
    public string interactPrompt = "Kliknij E aby podniesc";

    [Header("Pochodzenie (do ekwipunku)")]
    public RoomTag sourceRoomTag = RoomTag.KeyRoom1;
    public string displayName = "Serek-klucz";

    [Header("Animacja obrotu i pochylenia")]
    public float rotateSpeed = 75f;
    public float tiltAngle = 22f;
    public float bobAmplitude = 0.06f;
    public float bobSpeed = 2.5f;

    [Header("Efekt lsnienia (biala fala)")]
    [Tooltip("Co ile sekund przez serek przechodzi biala fala blysku")]
    public float gleamInterval = 3.0f;
    [Tooltip("Czas trwania jednego blysku w sekundach")]
    public float gleamDuration = 0.75f;

    private Vector3 startLocalPos;
    private Vector3 baseLocalScale;
    private bool isCollected = false;

    private MeshRenderer cheeseRenderer;
    private Material cheeseMaterial;
    private Color baseColor = new Color(1.0f, 0.85f, 0.15f, 1f);
    private float gleamTimer = 0f;

    public bool IsCollected => isCollected;

    private void Start()
    {
        startLocalPos = transform.localPosition;
        baseLocalScale = transform.localScale;

        // Lekkie pochylenie serka, zeby bylo wyraznie widac jego obrot nad piedestalem
        transform.localRotation = Quaternion.Euler(tiltAngle, 0f, tiltAngle * 0.5f);

        SetupVisualEffects();

        CheeseManager manager = FindFirstObjectByType<CheeseManager>();
        if (manager != null)
        {
            manager.RegisterCheese(this);
        }
    }

    private void SetupVisualEffects()
    {
        cheeseRenderer = GetComponent<MeshRenderer>();
        if (cheeseRenderer != null)
        {
            cheeseMaterial = cheeseRenderer.material;
            if (cheeseMaterial.HasProperty("_BaseColor"))
                baseColor = cheeseMaterial.GetColor("_BaseColor");
            else if (cheeseMaterial.HasProperty("_Color"))
                baseColor = cheeseMaterial.GetColor("_Color");

            cheeseMaterial.EnableKeyword("_EMISSION");
        }

        // Czarny kontur (outline) za serkiem
        if (transform.Find("CheeseOutline") == null)
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                GameObject outlineObj = new GameObject("CheeseOutline", typeof(MeshFilter), typeof(MeshRenderer));
                outlineObj.transform.SetParent(transform, false);
                outlineObj.transform.localScale = Vector3.one * 1.12f;

                outlineObj.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                MeshRenderer outMr = outlineObj.GetComponent<MeshRenderer>();

                Shader outlineShader = Shader.Find("Custom/CheeseOutline");
                if (outlineShader == null) outlineShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (outlineShader == null) outlineShader = Shader.Find("Unlit/Color");

                Material outMat = new Material(outlineShader);
                if (outMat.HasProperty("_OutlineColor")) outMat.SetColor("_OutlineColor", Color.black);
                if (outMat.HasProperty("_BaseColor")) outMat.SetColor("_BaseColor", Color.black);
                if (outMat.HasProperty("_Color")) outMat.SetColor("_Color", Color.black);
                outMr.sharedMaterial = outMat;
                outMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }

    private void Update()
    {
        if (isCollected) return;

        // Obrot wokol pionowej osi swiata (przy zachowaniu pochylenia)
        transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
        float yOffset = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        transform.localPosition = startLocalPos + new Vector3(0f, yOffset, 0f);

        UpdateGleamPulse();
    }

    private void UpdateGleamPulse()
    {
        if (cheeseMaterial == null) return;

        gleamTimer += Time.deltaTime;
        if (gleamTimer >= gleamInterval)
        {
            gleamTimer = 0f;
        }

        float gleamFactor = 0f;
        if (gleamTimer <= gleamDuration)
        {
            float t = gleamTimer / Mathf.Max(0.05f, gleamDuration);
            // Plynna fala 0 -> 1 -> 0
            gleamFactor = Mathf.Sin(t * Mathf.PI);
        }

        // Biala fala lsnienia na materiale + subtelny puls skali
        Color pulsedColor = Color.Lerp(baseColor, Color.white, gleamFactor * 0.75f);
        if (cheeseMaterial.HasProperty("_BaseColor"))
            cheeseMaterial.SetColor("_BaseColor", pulsedColor);
        if (cheeseMaterial.HasProperty("_Color"))
            cheeseMaterial.SetColor("_Color", pulsedColor);

        if (cheeseMaterial.HasProperty("_EmissionColor"))
            cheeseMaterial.SetColor("_EmissionColor", Color.white * (gleamFactor * 1.4f));

        transform.localScale = baseLocalScale * (1f + gleamFactor * 0.08f);
    }

    /// <summary>
    /// Podnosi serek i zglasza to do CheeseManagera.
    /// </summary>
    public void Collect()
    {
        if (isCollected) return;
        isCollected = true;

        CheeseManager manager = FindFirstObjectByType<CheeseManager>();
        if (manager != null)
        {
            manager.CollectCheese(this);
        }

        UIButtonAudio.Instance.PlayCheesePickup();

        string cheeseLine;
        switch (sourceRoomTag)
        {
            case RoomTag.KeyRoom1:
                cheeseLine = "I've collected the green cheese...  [I]";
                break;
            case RoomTag.KeyRoom2:
                cheeseLine = "I've collected the yellow cheese...  [I]";
                break;
            default:
                cheeseLine = "I've collected a cheese...  [I]";
                break;
        }
        PlayerMonologueUI.Show(cheeseLine, 3.0f);

        Destroy(gameObject);
    }
}
