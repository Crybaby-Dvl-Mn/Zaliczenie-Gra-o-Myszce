using System;
using UnityEngine;

/// <summary>
/// Notatka na scianie (prefab do rozkladania na mapie oraz spawnowana w pokojach specjalnych).
/// - Biala kartka z czarnymi liniami, ciemnym konturem oraz okresowa biala fala lsnienia (shine).
/// - Po zerwaniu klawiszem E automatycznie trafia do zakladki Notebook w ekwipunku.
/// </summary>
public class WallNote : MonoBehaviour
{
    [Header("Tresc notatki")]
    [Tooltip("Opcjonalne unikalne ID (jesli puste, generuje sie z tytulu i pozycji)")]
    public string noteId = "";

    public string noteTitle = "Torn Note";

    [TextArea(4, 12)]
    public string noteContent = "Someone scribbled a warning on this page...";

    [Header("Pochodzenie i interakcja")]
    public RoomTag sourceRoomTag = RoomTag.Normal;
    public float interactRange = 3.5f;
    public string interactPrompt = "Press E to take note";

    [Header("Efekt lsnienia (biala fala)")]
    public float gleamInterval = 2.8f;
    public float gleamDuration = 0.75f;

    private bool isCollected = false;
    private MeshRenderer paperRenderer;
    private Material paperMaterial;
    private static Texture2D sharedPaperTexture;
    private Color basePaperColor = new Color(0.97f, 0.97f, 0.97f, 1f);
    private float gleamTimer = 0f;

    public bool IsCollected => isCollected;

    private void Awake()
    {
        EnsureColliderAndVisual();
    }

    private void Start()
    {
        SetupVisualEffects();

        NotebookManager manager = FindFirstObjectByType<NotebookManager>();
        if (manager != null)
        {
            manager.RegisterWorldNote(this);
        }
    }

    private static Shader FindUrpLitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    private static Shader FindUrpUnlitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");
        if (s == null) s = FindUrpLitShader();
        return s;
    }

    private static Material CreateSafeMaterial(Shader shader, Color color, float smoothness = 0.15f)
    {
        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        return mat;
    }

    private static Texture2D GetSharedPaperTexture()
    {
        if (sharedPaperTexture != null) return sharedPaperTexture;
        const int sz = 128;
        sharedPaperTexture = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float nx = x / (float)sz;
                float ny = y / (float)sz;
                float grain = Mathf.PerlinNoise(nx * 18f, ny * 18f) * 0.14f + Mathf.PerlinNoise(nx * 45f, ny * 45f) * 0.06f;
                float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));
                float edgeDarken = Mathf.Lerp(0.76f, 1.0f, Mathf.Clamp01(edgeDist * 8f));
                float v = Mathf.Clamp01((0.88f + grain - 0.08f) * edgeDarken);
                sharedPaperTexture.SetPixel(x, y, new Color(v, v * 0.96f, v * 0.88f, 1f));
            }
        }
        sharedPaperTexture.Apply();
        return sharedPaperTexture;
    }

    /// <summary>
    /// Buduje biala kartke z czarnymi liniami i czarnym tlem/konturem (kompatybilna z URP).
    /// </summary>
    public void EnsureColliderAndVisual()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null)
        {
            col = gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(1.1f, 1.1f, 4.0f);
            col.isTrigger = true;
        }

        if (GetComponent<MeshFilter>() == null)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            MeshFilter tempMf = quad.GetComponent<MeshFilter>();
            MeshFilter mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = tempMf.sharedMesh;
            DestroyImmediate(quad);
        }

        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr == null)
        {
            mr = gameObject.AddComponent<MeshRenderer>();
        }

        Shader litShader = FindUrpLitShader();
        if (mr.sharedMaterial == null || mr.sharedMaterial.shader == null || mr.sharedMaterial.shader.name == "Standard")
        {
            mr.sharedMaterial = CreateSafeMaterial(litShader, basePaperColor, 0.2f);
        }

        if (transform.localScale == Vector3.one)
        {
            transform.localScale = new Vector3(0.46f, 0.58f, 0.025f);
        }

        // Czarne linie tekstu na przedniej stronie kartki (w strone +Z obiektu)
        Transform existingLines = transform.Find("NoteTextLines");
        if (existingLines != null)
        {
            // Jesli stare linie mialy zepsuty shader Standard -> odswiez materialy
            Material inkMat = CreateSafeMaterial(FindUrpUnlitShader(), Color.black, 0f);
            MeshRenderer[] lineRenderers = existingLines.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < lineRenderers.Length; i++)
            {
                if (lineRenderers[i] != null) lineRenderers[i].sharedMaterial = inkMat;
            }
        }
        else
        {
            GameObject linesRoot = new GameObject("NoteTextLines");
            linesRoot.transform.SetParent(transform, false);

            Material inkMat = CreateSafeMaterial(FindUrpUnlitShader(), Color.black, 0f);

            float[] lineWidths = { 0.72f, 0.76f, 0.58f, 0.72f, 0.48f };
            for (int i = 0; i < lineWidths.Length; i++)
            {
                GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = $"Line_{i}";
                line.transform.SetParent(linesRoot.transform, false);
                line.transform.localPosition = new Vector3(-0.04f, 0.24f - i * 0.12f, 0.55f);
                line.transform.localScale = new Vector3(lineWidths[i], 0.048f, 0.08f);

                Collider lc = line.GetComponent<Collider>();
                if (lc != null) DestroyImmediate(lc);

                MeshRenderer lmr = line.GetComponent<MeshRenderer>();
                if (lmr != null)
                {
                    lmr.sharedMaterial = inkMat;
                    lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }
    }

    private void SetupVisualEffects()
    {
        paperRenderer = GetComponent<MeshRenderer>();
        if (paperRenderer != null)
        {
            paperMaterial = paperRenderer.material;
            if (paperMaterial.shader == null || paperMaterial.shader.name == "Standard")
            {
                paperMaterial.shader = FindUrpLitShader();
            }

            paperMaterial.color = basePaperColor;
            if (paperMaterial.HasProperty("_BaseColor"))
                paperMaterial.SetColor("_BaseColor", basePaperColor);

            Texture2D paperTex = GetSharedPaperTexture();
            paperMaterial.mainTexture = paperTex;
            if (paperMaterial.HasProperty("_BaseMap"))
                paperMaterial.SetTexture("_BaseMap", paperTex);

            paperMaterial.EnableKeyword("_EMISSION");
        }

        // Czarny kontur / tlo za kartka
        Transform existingOutline = transform.Find("NoteOutline");
        if (existingOutline != null)
        {
            MeshRenderer outMr = existingOutline.GetComponent<MeshRenderer>();
            if (outMr != null)
            {
                outMr.sharedMaterial = CreateSafeMaterial(FindUrpUnlitShader(), Color.black, 0f);
            }
        }
        else
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                GameObject outlineObj = new GameObject("NoteOutline");
                outlineObj.transform.SetParent(transform, false);
                outlineObj.transform.localPosition = new Vector3(0f, 0f, -0.35f);
                outlineObj.transform.localRotation = Quaternion.identity;
                outlineObj.transform.localScale = new Vector3(1.16f, 1.13f, 1.15f);

                MeshFilter outMf = outlineObj.AddComponent<MeshFilter>();
                outMf.sharedMesh = mf.sharedMesh;

                MeshRenderer outMr = outlineObj.AddComponent<MeshRenderer>();
                outMr.sharedMaterial = CreateSafeMaterial(FindUrpUnlitShader(), Color.black, 0f);
                outMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                outMr.receiveShadows = false;
            }
        }

        gleamTimer = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, gleamInterval));
    }

    private void Update()
    {
        if (isCollected) return;
        UpdateGleamEffect();
    }

    private void UpdateGleamEffect()
    {
        if (paperMaterial == null) return;

        gleamTimer += Time.deltaTime;
        if (gleamTimer >= gleamInterval)
        {
            gleamTimer -= gleamInterval;
        }

        float emissionStrength = 0f;
        if (gleamTimer <= gleamDuration && gleamDuration > 0.001f)
        {
            float normalized = gleamTimer / gleamDuration;
            emissionStrength = Mathf.Sin(normalized * Mathf.PI);
        }

        Color baseGlow = basePaperColor * 0.14f;
        Color flashColor = Color.Lerp(baseGlow, Color.white * 1.4f, emissionStrength);

        if (paperMaterial.HasProperty("_EmissionColor"))
        {
            paperMaterial.SetColor("_EmissionColor", flashColor);
        }
    }

    public string GetResolvedId()
    {
        if (!string.IsNullOrEmpty(noteId)) return noteId;
        Vector3 p = transform.position;
        return $"{noteTitle}_{Mathf.RoundToInt(p.x * 10f)}_{Mathf.RoundToInt(p.z * 10f)}";
    }

    public void Collect()
    {
        if (isCollected) return;
        isCollected = true;

        NotebookManager manager = FindFirstObjectByType<NotebookManager>();
        if (manager == null)
        {
            GameObject mgrObj = new GameObject("NotebookManager");
            manager = mgrObj.AddComponent<NotebookManager>();
        }

        manager.CollectNote(this);
        UIButtonAudio.Instance.PlayDrawKnife();
        PlayerMonologueUI.Show("I've collected a note...  [I]", 3.0f);
        gameObject.SetActive(false);
    }
}
