using UnityEngine;

/// <summary>
/// Kamyczek lezacy na podlodze w losowych pokojach (eksperymentalna mechanika wabika).
/// - Posiada czarny kontur oraz biala fale lsnienia (shine), jak serki i notatki.
/// - Podnosi sie klawiszem E do ekwipunku.
/// </summary>
public class PebblePickup : MonoBehaviour
{
    public float interactRange = 3.5f;
    public string interactPrompt = "Press E to pick up Pebble";

    [Header("Efekt lsnienia")]
    public float gleamInterval = 2.8f;
    public float gleamDuration = 0.75f;

    private bool isCollected = false;
    private MeshRenderer meshRenderer;
    private Material pebbleMat;
    private Color baseColor = new Color(0.55f, 0.54f, 0.50f, 1f);
    private Vector3 baseLocalScale;
    private float gleamTimer = 0f;

    public bool IsCollected => isCollected;

    private void Awake()
    {
        EnsureVisualAndCollider();
    }

    private void Start()
    {
        SetupVisualEffects();
    }

    public void EnsureVisualAndCollider()
    {
        SphereCollider col = GetComponent<SphereCollider>();
        if (col == null)
        {
            col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 2.8f; // W lokalnej skali ~0.26 daje wygodny promien celowania ~0.7m
        }

        if (GetComponent<MeshFilter>() == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            MeshFilter mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp);
        }

        if (GetComponent<MeshRenderer>() == null)
        {
            MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Material mat = new Material(lit);
            mat.color = baseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            mr.sharedMaterial = mat;
        }

        if (transform.localScale == Vector3.one)
        {
            transform.localScale = new Vector3(0.28f, 0.16f, 0.24f);
        }
    }

    private void SetupVisualEffects()
    {
        baseLocalScale = transform.localScale;
        meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            pebbleMat = meshRenderer.material;
            pebbleMat.EnableKeyword("_EMISSION");
        }

        if (transform.Find("PebbleOutline") == null)
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            Shader outlineShader = Shader.Find("Custom/InvertedOutline");
            if (mf != null && mf.sharedMesh != null && outlineShader != null)
            {
                GameObject outlineObj = new GameObject("PebbleOutline");
                outlineObj.transform.SetParent(transform, false);
                outlineObj.transform.localScale = Vector3.one;

                MeshFilter omf = outlineObj.AddComponent<MeshFilter>();
                omf.sharedMesh = mf.sharedMesh;

                MeshRenderer omr = outlineObj.AddComponent<MeshRenderer>();
                Material outMat = new Material(outlineShader);
                if (outMat.HasProperty("_OutlineColor")) outMat.SetColor("_OutlineColor", Color.black);
                if (outMat.HasProperty("_BaseColor")) outMat.SetColor("_BaseColor", Color.black);
                if (outMat.HasProperty("_Color")) outMat.SetColor("_Color", Color.black);
                if (outMat.HasProperty("_OutlineWidth")) outMat.SetFloat("_OutlineWidth", 0.06f);
                omr.sharedMaterial = outMat;
                omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                omr.receiveShadows = false;
            }
        }

        gleamTimer = Random.Range(0f, gleamInterval);
    }

    private void Update()
    {
        if (isCollected || pebbleMat == null) return;

        gleamTimer += Time.deltaTime;
        if (gleamTimer >= gleamInterval) gleamTimer -= gleamInterval;

        float strength = 0f;
        if (gleamTimer <= gleamDuration && gleamDuration > 0.001f)
        {
            strength = Mathf.Sin((gleamTimer / gleamDuration) * Mathf.PI);
        }

        Color pulsedColor = Color.Lerp(baseColor, Color.white, strength * 0.8f);
        if (pebbleMat.HasProperty("_BaseColor"))
            pebbleMat.SetColor("_BaseColor", pulsedColor);
        if (pebbleMat.HasProperty("_Color"))
            pebbleMat.SetColor("_Color", pulsedColor);
        if (pebbleMat.HasProperty("_EmissionColor"))
            pebbleMat.SetColor("_EmissionColor", Color.white * (strength * 1.5f + 0.08f));

        transform.localScale = baseLocalScale * (1f + strength * 0.10f);
    }

    public void Collect()
    {
        if (isCollected) return;
        isCollected = true;

        MinecraftInventoryUI inv = FindFirstObjectByType<MinecraftInventoryUI>();
        if (inv != null)
        {
            inv.AddPebble();
        }

        UIButtonAudio.Instance.PlayCheesePickup();
        PlayerMonologueUI.Show("I've found a pebble...  [Q]", 3.0f);
        gameObject.SetActive(false);
    }
}
