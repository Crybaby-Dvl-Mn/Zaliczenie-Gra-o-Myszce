using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Pochodnia scienna i ognisko z efektem migotania, ogniem z partikli, iskrami, dymem oraz przestrzennym dzwiekiem 3D.
/// Plomien przebija sie przez mgle na +2m dalej niz zasieg DarknessControllera.
/// </summary>
public class WallTorch : MonoBehaviour
{
    [Header("Referencje (opcjonalne)")]
    public Light torchLight;
    public Renderer flameRenderer;

    [Header("Zasieg pojawiania sie wzgledem mgly")]
    [Tooltip("Ile metrow dalej niz granica mgly widac plomien pochodni")]
    public float extraDistanceBeyondFog = 2.0f;
    [Tooltip("Zapasowy dystans pojawiania sie, jesli brak DarknessControllera")]
    public float fallbackAppearDistance = 17f;
    [Tooltip("Dystans, na ktorym pochodnia swieci pelna moca")]
    public float fullBrightnessDistance = 10f;

    [Header("Parametry swiatla i migotania")]
    public float baseIntensity = 22f;
    public float lightRange = 16f;
    public Color flameColor = new Color(1.0f, 0.58f, 0.18f, 1f);
    public float flickerSpeed = 6.5f;
    public float flickerAmount = 0.22f;

    [Header("Efekty czasteczkowe (Ogien, Iskry, Dym)")]
    public bool enableParticleFlame = true;
    public bool enableSmoke = true;

    [Header("Dzwiek ognia 3D (Campfire / Torch)")]
    public AudioClip fireAudioClip;
    [Range(0f, 1f)] public float campfireAudioVolume = 0.55f;
    [Range(0f, 1f)] public float torchAudioVolume = 0.16f;
    public float campfireAudioMaxDistance = 19f;
    public float torchAudioMaxDistance = 10f;

    private Transform player;
    private DarknessController darknessController;
    private Material flameMaterial;

    private ParticleSystem flameParticles;
    private ParticleSystem emberParticles;
    private ParticleSystem smokeParticles;
    private float baseFlameRate = 18f;
    private float baseEmberRate = 7f;
    private float baseSmokeRate = 5f;

    private AudioSource fireAudioSource;
    private bool isCampfireSource = false;

    private static Material sharedSmokeMaterial;
    private static Material sharedFlameMaterial;
    private static Texture2D sharedSoftTexture;

    private float randomOffset;
    private float currentFlameFactor = 0f;
    private float currentLightFactor = 0f;

    private void Start()
    {
        randomOffset = Random.Range(0f, 100f);
        darknessController = FindFirstObjectByType<DarknessController>();

        if (torchLight == null)
            torchLight = GetComponentInChildren<Light>();

        if (torchLight != null)
        {
            torchLight.type = LightType.Point;
            torchLight.color = flameColor;
            torchLight.range = lightRange;
            torchLight.shadows = LightShadows.None;
            torchLight.intensity = 0f;
            torchLight.enabled = false;
        }

        isCampfireSource = (flameRenderer != null && flameRenderer.name.Contains("Campfire")) || baseIntensity >= 30f;

        if (flameRenderer != null)
        {
            // Zostawiamy malutka kulke w srodku jako rozzarzony rdzen ognia
            if (enableParticleFlame)
            {
                flameRenderer.transform.localScale *= 0.35f;
            }

            Shader flameShader = Shader.Find("Custom/TorchFlame");
            if (flameShader != null)
            {
                flameMaterial = new Material(flameShader);
                flameMaterial.SetColor("_Color", flameColor);
                flameRenderer.sharedMaterial = flameMaterial;
            }
            else
            {
                flameMaterial = flameRenderer.material;
                flameMaterial.EnableKeyword("_EMISSION");
            }
        }

        GameObject pObj = GameObject.FindGameObjectWithTag("Player");
        if (pObj != null) player = pObj.transform;

#if UNITY_EDITOR
        AutoLoadAudioInEditorIfMissing();
#endif

        if (enableParticleFlame)
        {
            SetupFlameParticles();
            if (isCampfireSource)
            {
                SetupEmberParticles();
            }
        }

        if (enableSmoke)
        {
            SetupSmokeParticles();
        }

        SetupFireAudio();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.01f)
        {
            if (fireAudioSource != null && fireAudioSource.isPlaying)
                fireAudioSource.Pause();
            return;
        }

        if (player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) player = pObj.transform;
            if (player == null) return;
        }

        if (darknessController == null)
            darknessController = FindFirstObjectByType<DarknessController>();

        float fogEnd = (darknessController != null && darknessController.enableDarkness)
            ? darknessController.fogEndDistance
            : (fallbackAppearDistance - extraDistanceBeyondFog);

        float flameAppearDist = fogEnd + extraDistanceBeyondFog;
        float dist = Vector3.Distance(transform.position, player.position);

        // Gdy ciemnosc jest wylaczona klawiszem P, pochodnie swieca normalnie
        bool darknessOff = darknessController != null && !darknessController.enableDarkness;

        // Optymalizacja: pochodnie daleko poza zasiegiem mgly usypiaja czasteczki i swiatlo bez PerlinNoise
        if (!darknessOff && dist > flameAppearDist + 6f)
        {
            currentFlameFactor = 0f;
            currentLightFactor = 0f;
            if (torchLight != null && torchLight.enabled) torchLight.enabled = false;
            if (flameRenderer != null && flameRenderer.enabled) flameRenderer.enabled = false;
            PauseParticles(flameParticles);
            PauseParticles(emberParticles);
            PauseParticles(smokeParticles);
            if (fireAudioSource != null && fireAudioSource.isPlaying) fireAudioSource.Pause();
            return;
        }
        float targetFlame = darknessOff ? 1f : Mathf.InverseLerp(flameAppearDist, fullBrightnessDistance, dist);
        float targetLight = darknessOff ? 1f : Mathf.InverseLerp(fogEnd + 1f, fullBrightnessDistance, dist);

        currentFlameFactor = Mathf.Lerp(currentFlameFactor, targetFlame, 6f * Time.deltaTime);
        currentLightFactor = Mathf.Lerp(currentLightFactor, targetLight, 6f * Time.deltaTime);

        float noise = Mathf.PerlinNoise(randomOffset, Time.time * flickerSpeed);
        float flicker = 1f + (noise - 0.5f) * 2f * flickerAmount;

        // Swiatlo PointLight
        if (torchLight != null)
        {
            if (currentLightFactor <= 0.01f)
            {
                if (torchLight.enabled) torchLight.enabled = false;
            }
            else
            {
                if (!torchLight.enabled) torchLight.enabled = true;
                torchLight.intensity = baseIntensity * currentLightFactor * flicker;
            }
        }

        // Malutki rdzen plomienia
        if (flameRenderer != null)
        {
            if (currentFlameFactor <= 0.01f)
            {
                if (flameRenderer.enabled) flameRenderer.enabled = false;
            }
            else
            {
                if (!flameRenderer.enabled) flameRenderer.enabled = true;
                if (flameMaterial != null)
                {
                    if (flameMaterial.HasProperty("_Intensity"))
                    {
                        Color c = flameColor;
                        c.a = Mathf.Clamp01(currentFlameFactor * 1.3f);
                        flameMaterial.SetColor("_Color", c);
                        flameMaterial.SetFloat("_Intensity", 1.8f * flicker);
                    }
                    else if (flameMaterial.HasProperty("_EmissionColor"))
                    {
                        flameMaterial.SetColor("_EmissionColor", flameColor * (2.4f * currentFlameFactor * flicker));
                    }
                }
            }
        }

        // Partikle ognia, iskier i dymu zsynchronizowane z widocznoscia w mgle
        bool particlesVisible = currentFlameFactor > 0.02f;
        UpdateParticleEmission(flameParticles, baseFlameRate, particlesVisible);
        UpdateParticleEmission(emberParticles, baseEmberRate, particlesVisible);
        UpdateParticleEmission(smokeParticles, baseSmokeRate, particlesVisible);

        // Emiter dzwieku ognia 3D (pochodnie cichsze niz ognisko)
        if (fireAudioSource != null && fireAudioClip != null)
        {
            float maxDist = isCampfireSource ? campfireAudioMaxDistance : torchAudioMaxDistance;
            if (dist <= maxDist + 1f)
            {
                if (!fireAudioSource.isPlaying)
                {
                    fireAudioSource.clip = fireAudioClip;
                    fireAudioSource.Play();
                }
                fireAudioSource.volume = isCampfireSource ? campfireAudioVolume : torchAudioVolume;
            }
            else if (fireAudioSource.isPlaying)
            {
                fireAudioSource.Pause();
            }
        }
    }

    private void UpdateParticleEmission(ParticleSystem ps, float baseRate, bool active)
    {
        if (ps == null) return;
        if (active && ps.isPaused)
            ps.Play();
        var emission = ps.emission;
        emission.enabled = active;
        if (active)
        {
            emission.rateOverTime = baseRate * currentFlameFactor;
        }
    }

    private static void PauseParticles(ParticleSystem ps)
    {
        if (ps != null && ps.isPlaying)
            ps.Pause();
    }

    private Vector3 GetFlameOriginPosition()
    {
        if (flameRenderer != null) return flameRenderer.transform.position;
        return transform.position + Vector3.up * (isCampfireSource ? 0.40f : 0.45f);
    }

    private void SetupFlameParticles()
    {
        if (transform.Find("FlameParticles") != null)
        {
            flameParticles = transform.Find("FlameParticles").GetComponent<ParticleSystem>();
            return;
        }

        GameObject flameObj = new GameObject("FlameParticles");
        flameObj.transform.SetParent(transform, false);
        flameObj.transform.position = GetFlameOriginPosition();
        flameObj.transform.rotation = Quaternion.LookRotation(Vector3.up);

        flameParticles = flameObj.AddComponent<ParticleSystem>();
        var main = flameParticles.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = isCampfireSource ? new ParticleSystem.MinMaxCurve(0.50f, 0.85f) : new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
        main.startSpeed = isCampfireSource ? new ParticleSystem.MinMaxCurve(0.55f, 1.05f) : new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSize = isCampfireSource ? new ParticleSystem.MinMaxCurve(0.42f, 0.72f) : new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = Color.white;
        main.gravityModifier = -0.12f;
        main.maxParticles = isCampfireSource ? 40 : 24;

        baseFlameRate = isCampfireSource ? 26f : 16f;
        var emission = flameParticles.emission;
        emission.rateOverTime = baseFlameRate;

        var shape = flameParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = isCampfireSource ? 12f : 8f;
        shape.radius = isCampfireSource ? 0.22f : 0.05f;

        var colLife = flameParticles.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.94f, 0.55f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.52f, 0.10f), 0.45f),
                new GradientColorKey(new Color(0.85f, 0.14f, 0.02f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.95f, 0.18f),
                new GradientAlphaKey(0.60f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = flameParticles.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.7f),
            new Keyframe(0.35f, 1.0f),
            new Keyframe(1f, 0.15f)
        ));

        ParticleSystemRenderer psr = flameObj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetSharedFlameMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.maxParticleSize = 0.35f;
            psr.sortingFudge = 2.0f;
        }
    }

    private void SetupEmberParticles()
    {
        if (transform.Find("EmberParticles") != null)
        {
            emberParticles = transform.Find("EmberParticles").GetComponent<ParticleSystem>();
            return;
        }

        GameObject emberObj = new GameObject("EmberParticles");
        emberObj.transform.SetParent(transform, false);
        emberObj.transform.position = GetFlameOriginPosition() + Vector3.up * 0.10f;
        emberObj.transform.rotation = Quaternion.LookRotation(Vector3.up);

        emberParticles = emberObj.AddComponent<ParticleSystem>();
        var main = emberParticles.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.065f);
        main.startColor = new Color(1.0f, 0.68f, 0.18f, 1f);
        main.gravityModifier = -0.05f;
        main.maxParticles = 20;

        baseEmberRate = 7f;
        var emission = emberParticles.emission;
        emission.rateOverTime = baseEmberRate;

        var shape = emberParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.25f;

        var noise = emberParticles.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 1.2f;

        var colLife = emberParticles.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.85f, 0.35f), 0f),
                new GradientColorKey(new Color(1.0f, 0.32f, 0.05f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.8f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        ParticleSystemRenderer psr = emberObj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetSharedFlameMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }
    }

    private void SetupSmokeParticles()
    {
        if (transform.Find("SmokeParticles") != null)
        {
            smokeParticles = transform.Find("SmokeParticles").GetComponent<ParticleSystem>();
            return;
        }

        GameObject smokeObj = new GameObject("SmokeParticles");
        smokeObj.transform.SetParent(transform, false);
        smokeObj.transform.position = GetFlameOriginPosition() + Vector3.up * (isCampfireSource ? 0.38f : 0.18f);
        smokeObj.transform.rotation = Quaternion.LookRotation(Vector3.up);

        smokeParticles = smokeObj.AddComponent<ParticleSystem>();
        var main = smokeParticles.main;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = isCampfireSource ? new ParticleSystem.MinMaxCurve(1.9f, 2.7f) : new ParticleSystem.MinMaxCurve(1.3f, 1.9f);
        main.startSpeed = isCampfireSource ? new ParticleSystem.MinMaxCurve(0.45f, 0.78f) : new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
        main.startSize = isCampfireSource ? new ParticleSystem.MinMaxCurve(0.42f, 0.82f) : new ParticleSystem.MinMaxCurve(0.16f, 0.32f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.55f, 0.55f, 0.58f, isCampfireSource ? 0.24f : 0.20f);
        main.gravityModifier = -0.04f;
        main.maxParticles = isCampfireSource ? 28 : 16;

        baseSmokeRate = isCampfireSource ? 6.5f : 4.2f;
        var emission = smokeParticles.emission;
        emission.rateOverTime = baseSmokeRate;

        var shape = smokeParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = isCampfireSource ? 18f : 12f;
        shape.radius = isCampfireSource ? 0.24f : 0.07f;

        var colorOverLifetime = smokeParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(0.45f, 0.44f, 0.46f), 0f),
                new GradientColorKey(new Color(0.65f, 0.65f, 0.68f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.18f),
                new GradientAlphaKey(0.65f, 0.60f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeOverLifetime = smokeParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.5f, 1.15f),
            new Keyframe(1f, 1.75f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        ParticleSystemRenderer psr = smokeObj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetSharedSmokeMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.maxParticleSize = 0.45f;
            psr.sortingFudge = 2.5f;
        }
    }

    private void SetupFireAudio()
    {
        if (fireAudioClip == null) return;

        fireAudioSource = gameObject.AddComponent<AudioSource>();
        fireAudioSource.clip = fireAudioClip;
        fireAudioSource.loop = true;
        fireAudioSource.playOnAwake = false;
        fireAudioSource.spatialBlend = 1.0f;
        fireAudioSource.rolloffMode = AudioRolloffMode.Linear;
        fireAudioSource.minDistance = isCampfireSource ? 2.5f : 1.2f;
        fireAudioSource.maxDistance = isCampfireSource ? campfireAudioMaxDistance : torchAudioMaxDistance;
        fireAudioSource.volume = isCampfireSource ? campfireAudioVolume : torchAudioVolume;
        fireAudioSource.pitch = isCampfireSource ? 1.0f : Random.Range(1.06f, 1.18f);

        if (fireAudioClip.length > 1f)
        {
            fireAudioSource.time = Random.Range(0f, fireAudioClip.length * 0.8f);
        }
    }

    private static Texture2D GetSharedSoftTexture()
    {
        if (sharedSoftTexture != null) return sharedSoftTexture;

        const int texSize = 64;
        sharedSoftTexture = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false);
        float center = (texSize - 1) * 0.5f;
        for (int y = 0; y < texSize; y++)
        {
            for (int x = 0; x < texSize; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = alpha * alpha * (3f - 2f * alpha);
                sharedSoftTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        sharedSoftTexture.Apply();
        return sharedSoftTexture;
    }

    private static Material GetSharedSmokeMaterial()
    {
        if (sharedSmokeMaterial != null) return sharedSmokeMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");

        sharedSmokeMaterial = new Material(shader);
        Texture2D tex = GetSharedSoftTexture();
        sharedSmokeMaterial.mainTexture = tex;
        sharedSmokeMaterial.SetOverrideTag("RenderType", "Transparent");
        sharedSmokeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (sharedSmokeMaterial.HasProperty("_BaseMap"))
            sharedSmokeMaterial.SetTexture("_BaseMap", tex);
        if (sharedSmokeMaterial.HasProperty("_Surface"))
            sharedSmokeMaterial.SetFloat("_Surface", 1f);
        if (sharedSmokeMaterial.HasProperty("_Blend"))
            sharedSmokeMaterial.SetFloat("_Blend", 0f);
        if (sharedSmokeMaterial.HasProperty("_SrcBlend"))
            sharedSmokeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (sharedSmokeMaterial.HasProperty("_DstBlend"))
            sharedSmokeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (sharedSmokeMaterial.HasProperty("_ZWrite"))
            sharedSmokeMaterial.SetInt("_ZWrite", 0);
        if (sharedSmokeMaterial.HasProperty("_ZTest"))
            sharedSmokeMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);

        sharedSmokeMaterial.renderQueue = 3000;
        return sharedSmokeMaterial;
    }

    private static Material GetSharedFlameMaterial()
    {
        if (sharedFlameMaterial != null) return sharedFlameMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Additive");

        sharedFlameMaterial = new Material(shader);
        Texture2D tex = GetSharedSoftTexture();
        sharedFlameMaterial.mainTexture = tex;
        sharedFlameMaterial.SetOverrideTag("RenderType", "Transparent");
        sharedFlameMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (sharedFlameMaterial.HasProperty("_BaseMap"))
            sharedFlameMaterial.SetTexture("_BaseMap", tex);
        if (sharedFlameMaterial.HasProperty("_Surface"))
            sharedFlameMaterial.SetFloat("_Surface", 1f);
        if (sharedFlameMaterial.HasProperty("_Blend"))
            sharedFlameMaterial.SetFloat("_Blend", 2f); // Additive w URP
        if (sharedFlameMaterial.HasProperty("_SrcBlend"))
            sharedFlameMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (sharedFlameMaterial.HasProperty("_DstBlend"))
            sharedFlameMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        if (sharedFlameMaterial.HasProperty("_ZWrite"))
            sharedFlameMaterial.SetInt("_ZWrite", 0);
        if (sharedFlameMaterial.HasProperty("_ZTest"))
            sharedFlameMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);

        sharedFlameMaterial.renderQueue = 3001;
        return sharedFlameMaterial;
    }

#if UNITY_EDITOR
    public void AutoLoadAudioInEditorIfMissing()
    {
        if (fireAudioClip == null)
        {
            fireAudioClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/679007__cagankaya__campfire-24-bit-441-khz.wav");
        }
    }
#endif
}
