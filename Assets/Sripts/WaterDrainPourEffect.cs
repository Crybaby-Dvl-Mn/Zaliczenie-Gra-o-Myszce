using UnityEngine;

/// <summary>
/// Efekt powoli lejacej sie wody z kratki na scianie do kratki sciekowej (Drain) na srodku pokoju.
/// Automatycznie wyszukuje lita sciane (Raycast), zeby nie wisiec w otworze drzwiowym,
/// oraz usypia czasteczki z daleka od gracza dla zachowania wysokiej wydajnosci.
/// </summary>
public class WaterDrainPourEffect : MonoBehaviour
{
    private Transform player;
    private Transform drainPulsePool;
    private ParticleSystem pourPs;
    private ParticleSystem baseSplashPs;
    private ParticleSystem flowToDrainPs;
    private ParticleSystem drainTricklePs;
    private float pulsePhaseOffset;

    private static Material waterDropMaterial;
    private static Texture2D softDropTexture;
    private static Texture2D organicPuddleTexture;
    private static Material grateIronMat;
    private static Material puddleTrailMat;

    private void Start()
    {
        GameObject pObj = GameObject.FindGameObjectWithTag("Player");
        if (pObj != null) player = pObj.transform;
        pulsePhaseOffset = Random.Range(0f, 10f);

        HideLegacyCylinderPuddles();
        SetupWallGrateAndPour();
        SetupCenterDrainTrickle();
    }

    private void HideLegacyCylinderPuddles()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child != null && child.name.StartsWith("WaterPuddle_"))
            {
                child.gameObject.SetActive(false);
            }
        }
    }

    private void SetupWallGrateAndPour()
    {
        // Sprawdzamy najpierw sciane -Z (tam skad splywa kaluza), a potem pozostale sciany (omijajac drzwi na srodku)
        Vector3[] localOrigins =
        {
            new Vector3(0f, 1.15f, -5.0f),
            new Vector3(-3.8f, 1.15f, -5.0f),
            new Vector3(3.8f, 1.15f, -5.0f),
            new Vector3(-3.8f, 1.15f, 5.0f),
            new Vector3(-5.0f, 1.15f, -3.8f),
            new Vector3(5.0f, 1.15f, 3.8f)
        };
        Vector3[] localDirs =
        {
            Vector3.back,
            Vector3.back,
            Vector3.back,
            Vector3.forward,
            Vector3.left,
            Vector3.right
        };

        for (int i = 0; i < localOrigins.Length; i++)
        {
            Vector3 worldOrigin = transform.TransformPoint(localOrigins[i]);
            Vector3 worldDir = transform.TransformDirection(localDirs[i]).normalized;

            if (Physics.Raycast(worldOrigin, worldDir, out RaycastHit hit, 5.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= 3.8f && hit.collider != null && !hit.collider.CompareTag("Player"))
                {
                    BuildGrateAtWall(hit.point, -worldDir);
                    return;
                }
            }
        }
    }

    private void BuildGrateAtWall(Vector3 wallHitWorldPos, Vector3 inwardWorldDir)
    {
        GameObject grateRoot = new GameObject("WallWaterGrate");
        grateRoot.transform.SetParent(transform, false);
        grateRoot.transform.position = wallHitWorldPos + inwardWorldDir * 0.04f;
        grateRoot.transform.rotation = Quaternion.LookRotation(inwardWorldDir);

        Material ironMat = GetGrateIronMaterial();

        // Ramka kratki na scianie
        CreateGratePart(grateRoot.transform, "Frame_Top", new Vector3(0f, 0.24f, 0f), new Vector3(0.68f, 0.07f, 0.08f), ironMat);
        CreateGratePart(grateRoot.transform, "Frame_Bot", new Vector3(0f, -0.24f, 0f), new Vector3(0.68f, 0.07f, 0.08f), ironMat);
        CreateGratePart(grateRoot.transform, "Frame_L", new Vector3(-0.31f, 0f, 0f), new Vector3(0.07f, 0.54f, 0.08f), ironMat);
        CreateGratePart(grateRoot.transform, "Frame_R", new Vector3(0.31f, 0f, 0f), new Vector3(0.07f, 0.54f, 0.08f), ironMat);

        for (int b = -2; b <= 2; b++)
        {
            CreateGratePart(grateRoot.transform, $"Bar_{b + 2}", new Vector3(b * 0.11f, 0f, 0.01f), new Vector3(0.035f, 0.44f, 0.05f), ironMat);
        }

        // Strumien wody lejacy sie z kratki (rozciagniete strugi zamiast kropek)
        GameObject pourObj = new GameObject("PourStreamParticles");
        pourObj.transform.SetParent(grateRoot.transform, false);
        pourObj.transform.localPosition = new Vector3(0f, -0.05f, 0.08f);
        pourObj.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);

        pourPs = pourObj.AddComponent<ParticleSystem>();
        var main = pourPs.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.64f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.15f, 1.50f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
        main.gravityModifier = 0.78f;
        main.maxParticles = 80;
        main.loop = true;

        var em = pourPs.emission;
        em.rateOverTime = 56f;

        var shape = pourPs.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.36f, 0.06f, 0.03f);

        ConfigureWaterColorOverLifetime(pourPs, 0.74f);
        ConfigureWaterSizeOverLifetime(pourPs, 0.9f, 1.0f, 0.45f);
        ParticleSystemRenderer pourPsr = pourObj.GetComponent<ParticleSystemRenderer>();
        ConfigureWaterRenderer(pourPsr, 0.24f);
        if (pourPsr != null)
        {
            pourPsr.renderMode = ParticleSystemRenderMode.Stretch;
            pourPsr.velocityScale = 0.36f;
            pourPsr.lengthScale = 2.4f;
        }

        // Miejsce uderzenia wody o podloge pod kratka
        Vector3 splashWorldPos = new Vector3(wallHitWorldPos.x, 0.03f, wallHitWorldPos.z) + inwardWorldDir * 0.65f;
        GameObject splashObj = new GameObject("BaseSplashParticles");
        splashObj.transform.SetParent(grateRoot.transform, false);
        splashObj.transform.position = splashWorldPos;
        splashObj.transform.rotation = Quaternion.LookRotation(Vector3.up);

        baseSplashPs = splashObj.AddComponent<ParticleSystem>();
        var sMain = baseSplashPs.main;
        sMain.simulationSpace = ParticleSystemSimulationSpace.World;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.35f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
        sMain.maxParticles = 30;
        sMain.loop = true;

        var sEm = baseSplashPs.emission;
        sEm.rateOverTime = 16f;

        var sShape = baseSplashPs.shape;
        sShape.shapeType = ParticleSystemShapeType.Circle;
        sShape.radius = 0.24f;

        ConfigureWaterColorOverLifetime(baseSplashPs, 0.58f);
        ConfigureWaterSizeOverLifetime(baseSplashPs, 0.45f, 1.25f, 0.2f);
        ConfigureWaterRenderer(splashObj.GetComponent<ParticleSystemRenderer>(), 0.28f);

        // Pas wody na podlodze i czasteczki plynace bezposrednio od kratki do srodkowego draina
        Vector3 drainWorldCenter = transform.position + Vector3.up * 0.022f;
        Vector3 toDrain = drainWorldCenter - splashWorldPos;
        toDrain.y = 0f;
        float flowDist = toDrain.magnitude;
        if (flowDist > 0.5f)
        {
            Vector3 flowDir = toDrain / flowDist;
            Quaternion flowRot = Quaternion.LookRotation(flowDir, Vector3.up);

            // Polyskliwa, miekko zakonczona struga wody na podlodze laczaca kratke ze srodkowym drainem
            CreateOrganicPuddleQuad("WallToDrainWaterStrip",
                (splashWorldPos + drainWorldCenter) * 0.5f + Vector3.up * 0.004f,
                flowRot * Quaternion.Euler(90f, 0f, 0f),
                new Vector3(1.85f, flowDist + 1.2f, 1f));

            // Dwie nieregularne kaluze pod sama kratka scienna
            CreateOrganicPuddleQuad("WallBaseOrganicPuddle_A",
                splashWorldPos + Vector3.up * 0.006f,
                Quaternion.Euler(90f, 22f, 0f),
                new Vector3(2.4f, 2.1f, 1f));
            CreateOrganicPuddleQuad("WallBaseOrganicPuddle_B",
                splashWorldPos + flowDir * 1.4f + Vector3.up * 0.005f,
                Quaternion.Euler(90f, -35f, 0f),
                new Vector3(2.0f, 2.3f, 1f));

            // Czasteczki piany/nurtu sunace po podlodze od kratki prosto do draina
            GameObject flowObj = new GameObject("FlowToDrainParticles");
            flowObj.transform.SetParent(transform, false);
            flowObj.transform.position = splashWorldPos + Vector3.up * 0.015f;
            flowObj.transform.rotation = flowRot;

            flowToDrainPs = flowObj.AddComponent<ParticleSystem>();
            float flowSpeed = 1.65f;
            var fMain = flowToDrainPs.main;
            fMain.simulationSpace = ParticleSystemSimulationSpace.World;
            fMain.startLifetime = flowDist / flowSpeed;
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(flowSpeed * 0.9f, flowSpeed * 1.1f);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            fMain.maxParticles = 45;
            fMain.loop = true;

            var fEm = flowToDrainPs.emission;
            fEm.rateOverTime = 12f;

            var fShape = flowToDrainPs.shape;
            fShape.shapeType = ParticleSystemShapeType.Box;
            fShape.scale = new Vector3(0.50f, 0.02f, 0.10f);

            ConfigureWaterColorOverLifetime(flowToDrainPs, 0.44f);
            ConfigureWaterSizeOverLifetime(flowToDrainPs, 0.5f, 1.15f, 0.3f);
            ParticleSystemRenderer flowPsr = flowObj.GetComponent<ParticleSystemRenderer>();
            ConfigureWaterRenderer(flowPsr, 0.26f);
            if (flowPsr != null)
            {
                flowPsr.renderMode = ParticleSystemRenderMode.Stretch;
                flowPsr.velocityScale = 0.28f;
                flowPsr.lengthScale = 1.8f;
            }
        }
    }

    private void CreateOrganicPuddleQuad(string puddleName, Vector3 worldPos, Quaternion worldRot, Vector3 localScale)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = puddleName;
        quad.transform.SetParent(transform, false);
        quad.transform.position = worldPos;
        quad.transform.rotation = worldRot;
        quad.transform.localScale = localScale;
        Collider qc = quad.GetComponent<Collider>();
        if (qc != null) Destroy(qc);
        MeshRenderer qmr = quad.GetComponent<MeshRenderer>();
        if (qmr != null)
        {
            qmr.sharedMaterial = GetPuddleTrailMaterial();
            qmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void SetupCenterDrainTrickle()
    {
        // Pulsujaca, miekka tafla wody na samym drainie (efekt lekko zapchanego odplywu)
        GameObject poolObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        poolObj.name = "CloggedDrainPulsePool";
        poolObj.transform.SetParent(transform, false);
        poolObj.transform.localPosition = new Vector3(0f, 0.044f, 0f);
        poolObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        poolObj.transform.localScale = new Vector3(2.35f, 2.35f, 1f);
        Collider pc = poolObj.GetComponent<Collider>();
        if (pc != null) Destroy(pc);
        MeshRenderer pmr = poolObj.GetComponent<MeshRenderer>();
        if (pmr != null)
        {
            pmr.sharedMaterial = GetPuddleTrailMaterial();
            pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        drainPulsePool = poolObj.transform;

        GameObject drainObj = new GameObject("CenterDrainTrickle");
        drainObj.transform.SetParent(transform, false);
        drainObj.transform.localPosition = new Vector3(0f, 0.055f, 0f);
        drainObj.transform.rotation = Quaternion.LookRotation(Vector3.up);

        drainTricklePs = drainObj.AddComponent<ParticleSystem>();
        var main = drainTricklePs.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
        main.maxParticles = 24;
        main.loop = true;

        var em = drainTricklePs.emission;
        em.rateOverTime = 12f;

        var shape = drainTricklePs.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.52f;

        ConfigureWaterColorOverLifetime(drainTricklePs, 0.44f);
        ConfigureWaterSizeOverLifetime(drainTricklePs, 0.4f, 1.35f, 0.1f);
        ConfigureWaterRenderer(drainObj.GetComponent<ParticleSystemRenderer>(), 0.24f);
    }

    private void Update()
    {
        if (player == null) return;
        float dist = Vector3.Distance(transform.position, player.position);
        bool active = dist <= 22f;

        if (active && drainPulsePool != null)
        {
            float t = Time.time + pulsePhaseOffset;
            float wave = Mathf.Sin(t * 2.3f) * 0.7f + Mathf.Sin(t * 5.1f) * 0.3f;
            float yPos = 0.044f + wave * 0.014f;
            float radius = 2.35f + wave * 0.25f;
            drainPulsePool.localPosition = new Vector3(0f, yPos, 0f);
            drainPulsePool.localScale = new Vector3(radius, radius, 1f);
        }

        SetParticleActive(pourPs, active);
        SetParticleActive(baseSplashPs, active);
        SetParticleActive(flowToDrainPs, active);
        SetParticleActive(drainTricklePs, active);
    }

    private static void SetParticleActive(ParticleSystem ps, bool active)
    {
        if (ps == null) return;
        if (active && ps.isPaused) ps.Play();
        else if (!active && ps.isPlaying) ps.Pause();
    }

    private static void CreateGratePart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;
        Collider col = obj.GetComponent<Collider>();
        if (col != null) Destroy(col);
        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
    }

    private static void ConfigureWaterSizeOverLifetime(ParticleSystem ps, float startScale, float midScale, float endScale)
    {
        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, startScale),
            new Keyframe(0.4f, midScale),
            new Keyframe(1f, endScale)
        ));
    }

    private static void ConfigureWaterColorOverLifetime(ParticleSystem ps, float maxAlpha)
    {
        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.36f, 0.62f, 0.64f), 0f),
                new GradientColorKey(new Color(0.18f, 0.36f, 0.38f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(maxAlpha, 0.25f),
                new GradientAlphaKey(maxAlpha * 0.7f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);
    }

    private static void ConfigureWaterRenderer(ParticleSystemRenderer psr, float maxParticleSize)
    {
        if (psr == null) return;
        psr.sharedMaterial = GetWaterDropMaterial();
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.maxParticleSize = maxParticleSize;
    }

    private static Material GetWaterDropMaterial()
    {
        if (waterDropMaterial != null) return waterDropMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");

        waterDropMaterial = new Material(shader);
        Texture2D tex = GetSoftDropTexture();
        waterDropMaterial.mainTexture = tex;
        waterDropMaterial.SetOverrideTag("RenderType", "Transparent");
        waterDropMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (waterDropMaterial.HasProperty("_BaseMap")) waterDropMaterial.SetTexture("_BaseMap", tex);
        if (waterDropMaterial.HasProperty("_Surface")) waterDropMaterial.SetFloat("_Surface", 1f);
        if (waterDropMaterial.HasProperty("_Blend")) waterDropMaterial.SetFloat("_Blend", 0f);
        if (waterDropMaterial.HasProperty("_SrcBlend")) waterDropMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (waterDropMaterial.HasProperty("_DstBlend")) waterDropMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (waterDropMaterial.HasProperty("_ZWrite")) waterDropMaterial.SetInt("_ZWrite", 0);
        if (waterDropMaterial.HasProperty("_ZTest")) waterDropMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
        waterDropMaterial.renderQueue = 3001;
        return waterDropMaterial;
    }

    private static Texture2D GetSoftDropTexture()
    {
        if (softDropTexture != null) return softDropTexture;
        const int sz = 32;
        softDropTexture = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                softDropTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        softDropTexture.Apply();
        return softDropTexture;
    }

    private static Material GetPuddleTrailMaterial()
    {
        if (puddleTrailMat != null) return puddleTrailMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        puddleTrailMat = new Material(shader);
        Texture2D puddleTex = GetOrganicPuddleTexture();
        Color col = new Color(0.08f, 0.21f, 0.23f, 0.85f);
        puddleTrailMat.mainTexture = puddleTex;
        puddleTrailMat.color = col;
        if (puddleTrailMat.HasProperty("_BaseMap")) puddleTrailMat.SetTexture("_BaseMap", puddleTex);
        if (puddleTrailMat.HasProperty("_BaseColor")) puddleTrailMat.SetColor("_BaseColor", col);
        if (puddleTrailMat.HasProperty("_Smoothness")) puddleTrailMat.SetFloat("_Smoothness", 0.94f);
        if (puddleTrailMat.HasProperty("_Surface")) puddleTrailMat.SetFloat("_Surface", 1f);
        if (puddleTrailMat.HasProperty("_SrcBlend")) puddleTrailMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (puddleTrailMat.HasProperty("_DstBlend")) puddleTrailMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (puddleTrailMat.HasProperty("_ZWrite")) puddleTrailMat.SetInt("_ZWrite", 0);
        puddleTrailMat.SetOverrideTag("RenderType", "Transparent");
        puddleTrailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        puddleTrailMat.renderQueue = 3000;
        return puddleTrailMat;
    }

    private static Texture2D GetOrganicPuddleTexture()
    {
        if (organicPuddleTexture != null) return organicPuddleTexture;
        const int sz = 128;
        organicPuddleTexture = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        organicPuddleTexture.wrapMode = TextureWrapMode.Clamp;
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float angle = Mathf.Atan2(dy, dx);
                float wobble = 0.78f
                    + 0.10f * Mathf.Sin(angle * 3f + 0.5f)
                    + 0.06f * Mathf.Cos(angle * 5f - 1.1f)
                    + 0.04f * Mathf.Sin(angle * 7f + 2.0f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy) / wobble;
                float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.45f, 1.0f, dist));
                organicPuddleTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        organicPuddleTexture.Apply();
        return organicPuddleTexture;
    }

    private static Material GetGrateIronMaterial()
    {
        if (grateIronMat != null) return grateIronMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        grateIronMat = new Material(shader);
        Color col = new Color(0.11f, 0.11f, 0.13f, 1f);
        grateIronMat.color = col;
        if (grateIronMat.HasProperty("_BaseColor")) grateIronMat.SetColor("_BaseColor", col);
        return grateIronMat;
    }
}
