using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Obsluguje efekty otrzymania obrazen od kota:
/// - Kierunkowe slady pazurow na ekranie (lewa / prawa / przod / tyl)
/// - Czerwona winieta zdrowia (stala przy 2/3 i 1/3 zycia + blysk przy ciosie)
/// - Niskie krwawienie 3D na graczu (nie zaslania widoku) oraz plamy krwi na podlodze przez ~4.5s.
/// </summary>
public class PlayerDamageEffectsUI : MonoBehaviour
{
    [Header("Czas krwawienia i plam na podlodze")]
    public float bleedDuration = 4.5f;
    public float bloodPoolInterval = 0.32f;
    public int maxBloodPools = 25;

    [Header("Czerwona winieta zdrowia")]
    public float twoLivesVignetteAlpha = 0.22f;
    public float oneLifeVignetteAlpha = 0.44f;

    private PlayerHealth playerHealth;
    private Transform player;
    private Camera mainCam;

    private Image healthVignetteImg;
    private Image clawScratchImg;
    private RectTransform clawScratchRt;

    private float hitFlashAlpha = 0f;
    private float targetHealthAlpha = 0f;
    private float currentHealthAlpha = 0f;
    private float clawAlpha = 0f;
    private int currentLives = 3;

    // Krwawienie 3D (nisko przy ziemi)
    private ParticleSystem bloodParticles;
    private float bleedTimer = 0f;
    private float nextPoolTimer = 0f;
    private readonly Queue<GameObject> bloodPools = new Queue<GameObject>();
    private Material bloodPoolMaterial;
    private Texture2D softBloodTex;

    private void Start()
    {
        BuildUI();
        ResolveReferences();
        SetupBloodParticles();
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnLivesChanged -= HandleLivesChanged;
            playerHealth.OnPlayerHitFrom -= HandlePlayerHitFrom;
        }
    }

    private void ResolveReferences()
    {
        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.OnLivesChanged -= HandleLivesChanged;
                playerHealth.OnLivesChanged += HandleLivesChanged;
                playerHealth.OnPlayerHitFrom -= HandlePlayerHitFrom;
                playerHealth.OnPlayerHitFrom += HandlePlayerHitFrom;
                HandleLivesChanged(playerHealth.CurrentLives, playerHealth.maxLives);
            }
        }

        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        if (mainCam == null)
        {
            CameraRig rig = FindFirstObjectByType<CameraRig>();
            mainCam = (rig != null && rig.cam != null) ? rig.cam : Camera.main;
        }
    }

    private void HandleLivesChanged(int lives, int maxLives)
    {
        currentLives = lives;
        if (lives >= maxLives)
        {
            targetHealthAlpha = 0f;
        }
        else if (lives == 2)
        {
            targetHealthAlpha = twoLivesVignetteAlpha;
        }
        else if (lives == 1)
        {
            targetHealthAlpha = oneLifeVignetteAlpha;
        }
        else
        {
            targetHealthAlpha = 0.55f;
        }
    }

    private void HandlePlayerHitFrom(Vector3 attackerPos)
    {
        hitFlashAlpha = 0.55f;
        bleedTimer = bleedDuration;
        nextPoolTimer = 0.05f;
        ShowDirectionalClawScratch(attackerPos);
    }

    private void Update()
    {
        if (playerHealth == null || player == null)
        {
            ResolveReferences();
        }

        if (Time.timeScale <= 0.01f)
        {
            UpdateBloodParticles(false);
            return;
        }

        // 1. Czerwona winieta zdrowia + blysk trafienia
        if (hitFlashAlpha > 0f)
        {
            hitFlashAlpha = Mathf.MoveTowards(hitFlashAlpha, 0f, 1.15f * Time.deltaTime);
        }

        currentHealthAlpha = Mathf.MoveTowards(currentHealthAlpha, targetHealthAlpha, 2.0f * Time.deltaTime);
        float pulse = (currentLives == 1) ? (Mathf.Sin(Time.time * 4.5f) * 0.07f) : 0f;
        float totalRedAlpha = Mathf.Clamp01(currentHealthAlpha + pulse + hitFlashAlpha);

        if (healthVignetteImg != null)
        {
            if (totalRedAlpha <= 0.005f)
            {
                if (healthVignetteImg.gameObject.activeSelf) healthVignetteImg.gameObject.SetActive(false);
            }
            else
            {
                if (!healthVignetteImg.gameObject.activeSelf) healthVignetteImg.gameObject.SetActive(true);
                healthVignetteImg.color = new Color(0.62f, 0.03f, 0.03f, totalRedAlpha);
            }
        }

        // 2. Zanikanie sladu pazura na ekranie
        if (clawScratchImg != null)
        {
            if (clawAlpha > 0f)
            {
                clawAlpha = Mathf.MoveTowards(clawAlpha, 0f, 0.80f * Time.deltaTime);
                if (clawAlpha <= 0.005f)
                {
                    clawScratchImg.gameObject.SetActive(false);
                }
                else
                {
                    clawScratchImg.color = new Color(0.85f, 0.06f, 0.06f, clawAlpha);
                }
            }
        }

        // 3. Krwawienie 3D (nisko przy ziemi) i plamy na podlodze przez bleedDuration
        bool isBleeding = bleedTimer > 0f && player != null;
        if (isBleeding)
        {
            bleedTimer -= Time.deltaTime;
            if (bloodParticles != null)
            {
                // Nisko przy podlodze/brzuchu myszy, zeby nigdy nie zaslanialo kamery FPS!
                bloodParticles.transform.position = player.position + Vector3.up * 0.42f;
            }

            nextPoolTimer -= Time.deltaTime;
            if (nextPoolTimer <= 0f)
            {
                nextPoolTimer = bloodPoolInterval;
                SpawnBloodPoolUnderPlayer();
            }
        }
        UpdateBloodParticles(isBleeding);
    }

    private void ShowDirectionalClawScratch(Vector3 attackerPos)
    {
        if (clawScratchImg == null || clawScratchRt == null) return;

        ResolveReferences();
        float angle = 0f;
        if (mainCam != null && player != null)
        {
            Vector3 camFwd = mainCam.transform.forward;
            camFwd.y = 0f;
            Vector3 toAttacker = attackerPos - player.position;
            toAttacker.y = 0f;
            if (camFwd.sqrMagnitude > 0.001f && toAttacker.sqrMagnitude > 0.001f)
            {
                angle = Vector3.SignedAngle(camFwd.normalized, toAttacker.normalized, Vector3.up);
            }
        }

        Vector2 pos;
        float zRot;
        Vector3 scale = Vector3.one;

        if (angle > 45f && angle < 135f)
        {
            // Atak z prawej strony
            pos = new Vector2(460f, 10f);
            zRot = -18f;
        }
        else if (angle < -45f && angle > -135f)
        {
            // Atak z lewej strony
            pos = new Vector2(-460f, 10f);
            zRot = 18f;
            scale = new Vector3(-1f, 1f, 1f);
        }
        else if (Mathf.Abs(angle) >= 135f)
        {
            // Atak z tylu
            pos = new Vector2(Random.Range(-140f, 140f), -250f);
            zRot = 72f;
        }
        else
        {
            // Atak z przodu -> lekko z boku, zeby nie zaslaniac srodka pola widzenia
            float side = Random.value > 0.5f ? 1f : -1f;
            pos = new Vector2(side * 240f, 60f);
            zRot = side * -12f;
            scale = new Vector3(side, 1f, 1f);
        }

        clawScratchRt.anchoredPosition = pos;
        clawScratchRt.localRotation = Quaternion.Euler(0f, 0f, zRot);
        clawScratchRt.localScale = scale;

        clawAlpha = 0.92f;
        clawScratchImg.color = new Color(0.85f, 0.06f, 0.06f, clawAlpha);
        clawScratchImg.gameObject.SetActive(true);
    }

    private void UpdateBloodParticles(bool active)
    {
        if (bloodParticles == null) return;
        var emission = bloodParticles.emission;
        emission.enabled = active;
    }

    private void SpawnBloodPoolUnderPlayer()
    {
        if (player == null) return;

        Vector3 rayStart = player.position + Vector3.up * 0.55f;
        if (!Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            return;

        if (hit.collider != null && (hit.collider.transform == player || hit.collider.transform.IsChildOf(player)))
            return;

        GameObject pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pool.name = "BloodPool";
        DestroyImmediate(pool.GetComponent<Collider>());

        float radius = Random.Range(0.24f, 0.44f);
        pool.transform.position = hit.point + Vector3.up * 0.012f;
        pool.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        pool.transform.localScale = new Vector3(radius, 0.004f, radius * Random.Range(0.75f, 1.25f));

        MeshRenderer mr = pool.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = GetBloodPoolMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        bloodPools.Enqueue(pool);
        while (bloodPools.Count > maxBloodPools)
        {
            GameObject oldest = bloodPools.Dequeue();
            if (oldest != null) Destroy(oldest);
        }
    }

    private Material GetBloodPoolMaterial()
    {
        if (bloodPoolMaterial != null) return bloodPoolMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        bloodPoolMaterial = new Material(shader);
        Color bloodCol = new Color(0.36f, 0.015f, 0.015f, 1f);
        bloodPoolMaterial.color = bloodCol;
        if (bloodPoolMaterial.HasProperty("_BaseColor")) bloodPoolMaterial.SetColor("_BaseColor", bloodCol);
        if (bloodPoolMaterial.HasProperty("_Smoothness")) bloodPoolMaterial.SetFloat("_Smoothness", 0.72f);
        if (bloodPoolMaterial.HasProperty("_Glossiness")) bloodPoolMaterial.SetFloat("_Glossiness", 0.72f);
        return bloodPoolMaterial;
    }

    private void SetupBloodParticles()
    {
        if (bloodParticles != null) return;

        GameObject psObj = new GameObject("PlayerBloodParticles");
        psObj.transform.SetParent(transform, false);
        if (player != null) psObj.transform.position = player.position + Vector3.up * 0.42f;
        psObj.transform.rotation = Quaternion.LookRotation(Vector3.down);

        bloodParticles = psObj.AddComponent<ParticleSystem>();
        var main = bloodParticles.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.50f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
        main.startColor = new Color(0.58f, 0.02f, 0.02f, 0.95f);
        main.gravityModifier = 1.4f;
        main.maxParticles = 45;

        var emission = bloodParticles.emission;
        emission.rateOverTime = 24f;
        emission.enabled = false;

        var shape = bloodParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.14f;

        ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Particles/Standard Unlit");
            Material mat = new Material(s);
            Texture2D tex = GetSoftBloodTex();
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private Texture2D GetSoftBloodTex()
    {
        if (softBloodTex != null) return softBloodTex;
        const int sz = 32;
        softBloodTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                float a = Mathf.Clamp01(1f - d);
                softBloodTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }
        softBloodTex.Apply();
        return softBloodTex;
    }

    private void BuildUI()
    {
        if (healthVignetteImg != null) return;

        GameObject canvasObj = new GameObject("PlayerDamageCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 26;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        // Czerwona winieta zdrowia
        GameObject vigObj = new GameObject("HealthRedVignette", typeof(RectTransform), typeof(Image));
        vigObj.transform.SetParent(canvas.transform, false);
        RectTransform vRt = vigObj.GetComponent<RectTransform>();
        vRt.anchorMin = Vector2.zero;
        vRt.anchorMax = Vector2.one;
        vRt.offsetMin = Vector2.zero;
        vRt.offsetMax = Vector2.zero;

        healthVignetteImg = vigObj.GetComponent<Image>();
        healthVignetteImg.sprite = CreateVignetteSprite(256);
        healthVignetteImg.color = new Color(0.62f, 0.03f, 0.03f, 0f);
        healthVignetteImg.raycastTarget = false;
        vigObj.SetActive(false);

        // Slad 3 pazurow kota
        GameObject clawObj = new GameObject("CatClawScratch", typeof(RectTransform), typeof(Image));
        clawObj.transform.SetParent(canvas.transform, false);
        clawScratchRt = clawObj.GetComponent<RectTransform>();
        clawScratchRt.anchorMin = new Vector2(0.5f, 0.5f);
        clawScratchRt.anchorMax = new Vector2(0.5f, 0.5f);
        clawScratchRt.sizeDelta = new Vector2(540f, 540f);

        clawScratchImg = clawObj.GetComponent<Image>();
        clawScratchImg.sprite = CreateClawScratchSprite(256);
        clawScratchImg.color = new Color(0.85f, 0.06f, 0.06f, 0f);
        clawScratchImg.raycastTarget = false;
        clawObj.SetActive(false);
    }

    private Sprite CreateVignetteSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float ny = (y - half) / half;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float edge = Mathf.InverseLerp(0.45f, 1.25f, r);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private Sprite CreateClawScratchSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];

        // 3 rownolegle ukosne ciecia pazura kota
        float[] offsets = { -0.22f, 0.0f, 0.22f };
        float[] lengths = { 0.68f, 0.82f, 0.64f };

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;

                // Obrot o ~35 stopni
                float u = nx * 0.82f + ny * 0.57f;
                float v = -nx * 0.57f + ny * 0.82f;

                float alpha = 0f;
                for (int c = 0; c < 3; c++)
                {
                    float distFromLine = Mathf.Abs(u - offsets[c]);
                    float tAlong = Mathf.Abs(v) / lengths[c];
                    if (tAlong < 1f)
                    {
                        float halfWidth = Mathf.Lerp(0.036f, 0.004f, tAlong * tAlong);
                        float lineAlpha = Mathf.Clamp01(1f - (distFromLine / halfWidth));
                        lineAlpha *= Mathf.Clamp01(1f - tAlong);
                        alpha = Mathf.Max(alpha, lineAlpha);
                    }
                }

                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
