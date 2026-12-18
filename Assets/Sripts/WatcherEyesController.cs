using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Eksperymentalny efekt klimatu horroru:
/// Co 15-30 sekund w mroku (8-14 m od gracza) pojawia sie para czerwonych slepi z czasteczek.
/// Slepie obserwuja gracza, lekko mrugaja i znikaja po podejsciu blizej (&lt; 5.5 m) lub po kilku sekundach.
/// </summary>
public class WatcherEyesController : MonoBehaviour
{
    [Header("Czestotliwosc i dystans")]
    public float minSpawnInterval = 15f;
    public float maxSpawnInterval = 30f;
    public float minSpawnDistance = 8.5f;
    public float maxSpawnDistance = 13.8f;
    public float disappearDistance = 5.5f;
    public float minVisibleDuration = 4.5f;
    public float maxVisibleDuration = 7.5f;
    public float eyeHeight = 1.64f;
    public float eyeSpacing = 0.13f;

    private Transform player;
    private PlayerHealth playerHealth;
    private List<ForbiddenZone> forbiddenZones = new List<ForbiddenZone>();

    private GameObject eyesRoot;
    private GameObject figureRoot;
    private ParticleSystem leftEyePs;
    private ParticleSystem rightEyePs;
    private ParticleSystem burstPs;
    private Material eyeMaterial;
    private Material figureMaterial;
    private Material burstMaterial;
    private Texture2D softEyeTex;

    private bool isVisible = false;
    private float nextSpawnTimer = 12f;
    private float visibleTimer = 0f;
    private float nextBlinkTimer = 0f;
    private float blinkCloseTimer = 0f;
    private float fadeOutTimer = 0f;
    private bool isFadingOut = false;

    private void Start()
    {
        player = transform;
        playerHealth = GetComponent<PlayerHealth>();
        forbiddenZones.AddRange(FindObjectsByType<ForbiddenZone>(FindObjectsSortMode.None));
        nextSpawnTimer = Random.Range(10f, 20f);
        BuildEyesRig();
        SetEyesEmitting(false, 0f);
    }

    private void BuildEyesRig()
    {
        eyesRoot = new GameObject("WatcherEyes_Particles");
        BuildHumanoidFigure();
        leftEyePs = CreateEyeParticleSystem("LeftEye", new Vector3(-eyeSpacing * 0.5f, 0f, 0.14f));
        rightEyePs = CreateEyeParticleSystem("RightEye", new Vector3(eyeSpacing * 0.5f, 0f, 0.14f));
        burstPs = CreateBurstParticleSystem();
        eyesRoot.SetActive(false);
    }

    private ParticleSystem CreateBurstParticleSystem()
    {
        GameObject obj = new GameObject("ShadowBurstParticles");
        obj.transform.SetParent(eyesRoot.transform, false);
        obj.transform.localPosition = new Vector3(0f, -0.55f, 0f);

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.gravityModifier = -0.15f;
        main.maxParticles = 60;
        main.loop = false;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.02f, 0.02f, 0.025f), 0f),
                new GradientColorKey(new Color(0.01f, 0.01f, 0.015f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.75f, 0.45f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.7f),
            new Keyframe(0.3f, 1.15f),
            new Keyframe(1f, 0.2f)
        ));

        ParticleSystemRenderer psr = obj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetBurstMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.maxParticleSize = 0.45f;
        }

        return ps;
    }

    private Material GetBurstMaterial()
    {
        if (burstMaterial != null) return burstMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");

        burstMaterial = new Material(shader);
        Texture2D tex = GetSoftTexture();
        burstMaterial.mainTexture = tex;
        burstMaterial.SetOverrideTag("RenderType", "Transparent");
        burstMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (burstMaterial.HasProperty("_BaseMap")) burstMaterial.SetTexture("_BaseMap", tex);
        if (burstMaterial.HasProperty("_Surface")) burstMaterial.SetFloat("_Surface", 1f);
        if (burstMaterial.HasProperty("_Blend")) burstMaterial.SetFloat("_Blend", 0f);
        if (burstMaterial.HasProperty("_SrcBlend")) burstMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (burstMaterial.HasProperty("_DstBlend")) burstMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (burstMaterial.HasProperty("_ZWrite")) burstMaterial.SetInt("_ZWrite", 0);
        if (burstMaterial.HasProperty("_ZTest")) burstMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
        burstMaterial.renderQueue = 3000;
        return burstMaterial;
    }

    private void BuildHumanoidFigure()
    {
        figureRoot = new GameObject("ShadowFigure");
        figureRoot.transform.SetParent(eyesRoot.transform, false);
        // Oczy sa na wysokosci 0 w eyesRoot (czyli eyeHeight nad ziemia), wiec cialo idzie w dol od glowy
        Material mat = GetFigureMaterial();

        CreateFigurePart("Head", PrimitiveType.Sphere, new Vector3(0f, -0.02f, 0f), new Vector3(0.28f, 0.32f, 0.28f), Quaternion.identity, mat);
        CreateFigurePart("Torso", PrimitiveType.Cube, new Vector3(0f, -0.56f, 0f), new Vector3(0.44f, 0.72f, 0.22f), Quaternion.identity, mat);
        CreateFigurePart("LeftArm", PrimitiveType.Cube, new Vector3(-0.30f, -0.60f, 0f), new Vector3(0.13f, 0.66f, 0.13f), Quaternion.Euler(0f, 0f, -5f), mat);
        CreateFigurePart("RightArm", PrimitiveType.Cube, new Vector3(0.30f, -0.60f, 0f), new Vector3(0.13f, 0.66f, 0.13f), Quaternion.Euler(0f, 0f, 5f), mat);
        CreateFigurePart("LeftLeg", PrimitiveType.Cube, new Vector3(-0.12f, -1.28f, 0f), new Vector3(0.15f, 0.72f, 0.16f), Quaternion.identity, mat);
        CreateFigurePart("RightLeg", PrimitiveType.Cube, new Vector3(0.12f, -1.28f, 0f), new Vector3(0.15f, 0.72f, 0.16f), Quaternion.identity, mat);
    }

    private void CreateFigurePart(string partName, PrimitiveType type, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(figureRoot.transform, false);
        part.transform.localPosition = localPos;
        part.transform.localRotation = localRot;
        part.transform.localScale = localScale;

        Collider col = part.GetComponent<Collider>();
        if (col != null) Destroy(col);

        MeshRenderer mr = part.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    private Material GetFigureMaterial()
    {
        if (figureMaterial != null) return figureMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Standard");

        figureMaterial = new Material(shader);
        Color darkColor = new Color(0.01f, 0.01f, 0.015f, 0.92f);
        figureMaterial.color = darkColor;
        if (figureMaterial.HasProperty("_BaseColor")) figureMaterial.SetColor("_BaseColor", darkColor);
        if (figureMaterial.HasProperty("_Surface")) figureMaterial.SetFloat("_Surface", 1f);
        if (figureMaterial.HasProperty("_SrcBlend")) figureMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (figureMaterial.HasProperty("_DstBlend")) figureMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (figureMaterial.HasProperty("_ZWrite")) figureMaterial.SetInt("_ZWrite", 1);
        figureMaterial.SetOverrideTag("RenderType", "Transparent");
        figureMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        figureMaterial.renderQueue = 2999;
        return figureMaterial;
    }

    private ParticleSystem CreateEyeParticleSystem(string eyeName, Vector3 localOffset)
    {
        GameObject obj = new GameObject(eyeName);
        obj.transform.SetParent(eyesRoot.transform, false);
        obj.transform.localPosition = localOffset;

        ParticleSystem ps = obj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.40f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.11f);
        main.maxParticles = 16;
        main.loop = true;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 24f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.012f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.12f, 0.08f), 0f),
                new GradientColorKey(new Color(0.85f, 0.04f, 0.04f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.25f),
                new GradientAlphaKey(0.90f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        ParticleSystemRenderer psr = obj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetEyeMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.maxParticleSize = 0.15f;
        }

        return ps;
    }

    private Material GetEyeMaterial()
    {
        if (eyeMaterial != null) return eyeMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Additive");

        eyeMaterial = new Material(shader);
        Texture2D tex = GetSoftTexture();
        eyeMaterial.mainTexture = tex;
        eyeMaterial.SetOverrideTag("RenderType", "Transparent");
        eyeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (eyeMaterial.HasProperty("_BaseMap")) eyeMaterial.SetTexture("_BaseMap", tex);
        if (eyeMaterial.HasProperty("_Surface")) eyeMaterial.SetFloat("_Surface", 1f);
        if (eyeMaterial.HasProperty("_Blend")) eyeMaterial.SetFloat("_Blend", 2f);
        if (eyeMaterial.HasProperty("_SrcBlend")) eyeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (eyeMaterial.HasProperty("_DstBlend")) eyeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (eyeMaterial.HasProperty("_ZWrite")) eyeMaterial.SetInt("_ZWrite", 0);
        if (eyeMaterial.HasProperty("_ZTest")) eyeMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
        eyeMaterial.renderQueue = 3002;
        return eyeMaterial;
    }

    private Texture2D GetSoftTexture()
    {
        if (softEyeTex != null) return softEyeTex;
        const int sz = 32;
        softEyeTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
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
                softEyeTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        softEyeTex.Apply();
        return softEyeTex;
    }

    private void Update()
    {
        if (eyesRoot == null || player == null) return;

        if (!GameSettings.ExperimentalWatcherEyesEnabled || (playerHealth != null && playerHealth.IsDead))
        {
            if (isVisible || eyesRoot.activeSelf)
            {
                isVisible = false;
                isFadingOut = false;
                SetEyesEmitting(false, 0f);
                eyesRoot.SetActive(false);
            }
            return;
        }

        if (!isVisible)
        {
            if (isFadingOut)
            {
                fadeOutTimer -= Time.deltaTime;
                SetFigureAlpha(Mathf.Clamp01(fadeOutTimer / 0.55f) * 0.92f);
                if (fadeOutTimer <= 0f)
                {
                    isFadingOut = false;
                    eyesRoot.SetActive(false);
                }
                return;
            }

            nextSpawnTimer -= Time.deltaTime;
            if (nextSpawnTimer <= 0f)
            {
                TrySpawnEyes();
            }
            return;
        }

        // Obracaj slepia w strone gracza
        Vector3 toPlayer = player.position - eyesRoot.transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.01f)
        {
            eyesRoot.transform.rotation = Quaternion.LookRotation(toPlayer.normalized);
        }

        float dist = Vector3.Distance(player.position, eyesRoot.transform.position);
        visibleTimer -= Time.deltaTime;

        if (dist <= disappearDistance)
        {
            HideEyes(burst: true);
            return;
        }
        if (visibleTimer <= 0f)
        {
            HideEyes(burst: false);
            return;
        }

        // Krotkie mruganie podczas obserwacji
        if (blinkCloseTimer > 0f)
        {
            blinkCloseTimer -= Time.deltaTime;
            if (blinkCloseTimer <= 0f)
            {
                SetEyesEmitting(true, 24f);
                nextBlinkTimer = Random.Range(1.8f, 3.6f);
            }
        }
        else
        {
            nextBlinkTimer -= Time.deltaTime;
            if (nextBlinkTimer <= 0f)
            {
                blinkCloseTimer = 0.14f;
                SetEyesEmitting(false, 0f);
            }
        }
    }

    private void TrySpawnEyes()
    {
        Vector3 playerEyeOrigin = player.position + Vector3.up * 1.1f;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float dist = Random.Range(minSpawnDistance, maxSpawnDistance);
            Vector3 candidate = player.position + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                continue;

            float actualDist = Vector3.Distance(player.position, hit.position);
            if (actualDist < minSpawnDistance - 0.5f || actualDist > maxSpawnDistance + 1f)
                continue;

            if (IsInForbiddenZone(hit.position))
                continue;

            Vector3 eyePos = hit.position + Vector3.up * eyeHeight;
            if (Physics.Linecast(playerEyeOrigin, eyePos, out RaycastHit blockHit, ~0, QueryTriggerInteraction.Ignore))
            {
                if (blockHit.collider != null &&
                    blockHit.collider.transform != player &&
                    !blockHit.collider.transform.IsChildOf(player))
                {
                    continue;
                }
            }

            eyesRoot.transform.position = eyePos;
            Vector3 look = player.position - eyePos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                eyesRoot.transform.rotation = Quaternion.LookRotation(look.normalized);

            eyesRoot.SetActive(true);
            if (figureRoot != null) figureRoot.SetActive(true);
            SetFigureAlpha(0.92f);
            SetEyesEmitting(true, 24f);
            isVisible = true;
            isFadingOut = false;
            visibleTimer = Random.Range(minVisibleDuration, maxVisibleDuration);
            nextBlinkTimer = Random.Range(1.2f, 2.8f);
            blinkCloseTimer = 0f;
            return;
        }

        // Jesli nie znaleziono dobrego miejsca w tej probie, sprobuj za chwile
        nextSpawnTimer = 3.5f;
    }

    private void HideEyes(bool burst)
    {
        isVisible = false;
        isFadingOut = true;
        SetEyesEmitting(false, 0f);

        if (burst)
        {
            if (figureRoot != null) figureRoot.SetActive(false);
            if (burstPs != null) burstPs.Emit(45);
            fadeOutTimer = 1.0f;
        }
        else
        {
            fadeOutTimer = 0.55f;
        }

        nextSpawnTimer = Random.Range(minSpawnInterval, maxSpawnInterval);
    }

    private void SetFigureAlpha(float alpha)
    {
        if (figureMaterial == null) return;
        Color c = new Color(0.01f, 0.01f, 0.015f, alpha);
        figureMaterial.color = c;
        if (figureMaterial.HasProperty("_BaseColor")) figureMaterial.SetColor("_BaseColor", c);
    }

    private void SetEyesEmitting(bool active, float rate)
    {
        ApplyEmission(leftEyePs, active, rate);
        ApplyEmission(rightEyePs, active, rate);
    }

    private static void ApplyEmission(ParticleSystem ps, bool active, float rate)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.enabled = active;
        if (active) em.rateOverTime = rate;
    }

    private bool IsInForbiddenZone(Vector3 pos)
    {
        for (int i = 0; i < forbiddenZones.Count; i++)
        {
            if (forbiddenZones[i] != null && forbiddenZones[i].ContainsPoint(pos))
                return true;
        }
        return false;
    }
}
