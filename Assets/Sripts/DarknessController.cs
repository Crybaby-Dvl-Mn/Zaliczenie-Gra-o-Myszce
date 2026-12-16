using UnityEngine;

/// <summary>
/// Kontroler ciemnosci ograniczajacy pole widzenia gracza wokol jego pozycji
/// za pomoca sferycznej mgly 3D (lub fallbacku Linear Fog) oraz przyciemnienia tla/swiatla sceny.
/// Klawisz P w trybie Play przelacza ciemnosc (tryb debugowania).
/// </summary>
public class DarknessController : MonoBehaviour
{
    [Header("Wlacz / Wylacz")]
    [Tooltip("Czy ciemnosc jest aktualnie aktywna")]
    public bool enableDarkness = true;
    [Tooltip("Klawisz do szybkiego wlaczania/wylaczania mgly w trakcie testow")]
    public KeyCode debugToggleKey = KeyCode.P;
    [Tooltip("Uzywa sferycznego post-processu (wylaczone = klimatyczna mgla Unity ExponentialSquared)")]
    public bool useSphericalFog = false;

    [Header("Zasieg widzenia (w metrach)")]
    [Tooltip("Gestosc wbudowanej mgly ExponentialSquared (im wieksza, tym blizej ciemnosc)")]
    [Range(0.02f, 0.4f)]
    public float exponentialFogDensity = 0.08f;
    [Tooltip("Od ilu metrow od gracza zaczyna pojawiac sie mgla (tryb sferyczny)")]
    public float fogStartDistance = 2.5f;
    [Tooltip("Na ilu metrach widocznosc osiaga maksymalna gestosc mgly (oraz zasieg pochodni/ognisk)")]
    public float fogEndDistance = 18f;
    [Tooltip("Maksymalne zaciemnienie w oddali (tryb sferyczny)")]
    [Range(0.5f, 1f)]
    public float maxFogDensity = 0.99f;
    [Tooltip("Wysokosc srodka sfery mgly wzgledem pozycji gracza (tryb sferyczny)")]
    public float playerFogCenterOffset = 1.0f;
    public Color fogColor = new Color(0.012f, 0.012f, 0.012f, 1f);

    [Header("Oswietlenie sceny w ciemnosci")]
    [Tooltip("Docelowa jasnosc swiatla kierunkowego (slonca), gdy ciemnosc jest wlaczona")]
    [Range(0f, 1f)]
    public float darkDirectionalLightIntensity = 0.25f;
    public Color darkAmbientColor = new Color(0.055f, 0.055f, 0.055f, 1f);

    private Camera targetCamera;
    private SphericalFogCameraEffect sphericalFogEffect;
    private Transform playerTransform;
    private Light directionalLight;

    // Zapamietane ustawienia oryginalne do trybu debug (klawisz P)
    private bool originalFog;
    private FogMode originalFogMode;
    private Color originalFogColor;
    private float originalFogStart;
    private float originalFogEnd;
    private Color originalAmbientColor;
    private UnityEngine.Rendering.AmbientMode originalAmbientMode;
    private CameraClearFlags originalClearFlags;
    private Color originalBgColor;
    private float originalLightIntensity = 1f;
    private bool cachedOriginals = false;

    private void Start()
    {
        CacheOriginals();
        ApplyDarkness(enableDarkness);
    }

    private void Update()
    {
        if (Input.GetKeyDown(debugToggleKey))
        {
            enableDarkness = !enableDarkness;
            ApplyDarkness(enableDarkness);
            Debug.Log($"[DarknessController] Ciemnosc / mgla (klawisz {debugToggleKey}): {(enableDarkness ? "WLACZONA" : "WYLACZONA")}");
        }

        if (enableDarkness && !useSphericalFog)
        {
            RenderSettings.fogDensity = exponentialFogDensity;
            RenderSettings.fogColor = fogColor;
        }
        else if (enableDarkness && useSphericalFog && sphericalFogEffect != null)
        {
            sphericalFogEffect.fogColor = fogColor;
            sphericalFogEffect.fogStartDistance = fogStartDistance;
            sphericalFogEffect.fogEndDistance = Mathf.Max(fogStartDistance + 1f, fogEndDistance);
            sphericalFogEffect.maxFogDensity = maxFogDensity;
            sphericalFogEffect.playerHeightOffset = playerFogCenterOffset;
            if (playerTransform != null)
            {
                sphericalFogEffect.playerTransform = playerTransform;
            }
        }
    }

    private void OnValidate()
    {
        if (Application.isPlaying && cachedOriginals)
        {
            ApplyDarkness(enableDarkness);
        }
    }

    private void OnDisable()
    {
        if (cachedOriginals)
        {
            ApplyDarkness(false);
        }
    }

    private void CacheOriginals()
    {
        if (cachedOriginals) return;

        originalFog = RenderSettings.fog;
        originalFogMode = RenderSettings.fogMode;
        originalFogColor = RenderSettings.fogColor;
        originalFogStart = RenderSettings.fogStartDistance;
        originalFogEnd = RenderSettings.fogEndDistance;
        originalAmbientMode = RenderSettings.ambientMode;
        originalAmbientColor = RenderSettings.ambientLight;

        CameraRig rig = FindFirstObjectByType<CameraRig>();
        targetCamera = (rig != null && rig.cam != null) ? rig.cam : Camera.main;
        if (rig != null && rig.player != null)
        {
            playerTransform = rig.player;
        }
        else
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;
        }

        if (targetCamera != null)
        {
            originalClearFlags = targetCamera.clearFlags;
            originalBgColor = targetCamera.backgroundColor;
            sphericalFogEffect = targetCamera.GetComponent<SphericalFogCameraEffect>();
            if (useSphericalFog && sphericalFogEffect == null)
            {
                sphericalFogEffect = targetCamera.gameObject.AddComponent<SphericalFogCameraEffect>();
            }
            if (sphericalFogEffect != null && !useSphericalFog)
            {
                sphericalFogEffect.enabled = false;
            }
        }

        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                directionalLight = lights[i];
                originalLightIntensity = directionalLight.intensity;
                break;
            }
        }

        cachedOriginals = true;
    }

    public void ApplyDarkness(bool active)
    {
        if (!cachedOriginals) CacheOriginals();

        if (active)
        {
            if (useSphericalFog && sphericalFogEffect != null)
            {
                RenderSettings.fog = false;
                sphericalFogEffect.enabled = true;
                sphericalFogEffect.fogEnabled = true;
                sphericalFogEffect.playerTransform = playerTransform;
                sphericalFogEffect.playerHeightOffset = playerFogCenterOffset;
                sphericalFogEffect.fogColor = fogColor;
                sphericalFogEffect.fogStartDistance = fogStartDistance;
                sphericalFogEffect.fogEndDistance = Mathf.Max(fogStartDistance + 1f, fogEndDistance);
                sphericalFogEffect.maxFogDensity = maxFogDensity;
            }
            else
            {
                if (sphericalFogEffect != null)
                {
                    sphericalFogEffect.fogEnabled = false;
                    sphericalFogEffect.enabled = false;
                }
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogDensity = exponentialFogDensity;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = darkAmbientColor;

            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = fogColor;
            }

            if (directionalLight != null)
            {
                directionalLight.intensity = darkDirectionalLightIntensity;
            }
        }
        else
        {
            if (sphericalFogEffect != null)
            {
                sphericalFogEffect.fogEnabled = false;
            }

            RenderSettings.fog = originalFog;
            RenderSettings.fogMode = originalFogMode;
            RenderSettings.fogColor = originalFogColor;
            RenderSettings.fogStartDistance = originalFogStart;
            RenderSettings.fogEndDistance = originalFogEnd;

            RenderSettings.ambientMode = originalAmbientMode;
            RenderSettings.ambientLight = originalAmbientColor;

            if (targetCamera != null)
            {
                targetCamera.clearFlags = originalClearFlags;
                targetCamera.backgroundColor = originalBgColor;
            }

            if (directionalLight != null)
            {
                directionalLight.intensity = originalLightIntensity;
            }
        }
    }
}
