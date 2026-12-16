using UnityEngine;

/// <summary>
/// Pochodnia scienna z efektem migotania plomienia.
/// Plomien przebija sie przez mgle na +2m dalej niz zasieg DarknessControllera,
/// dzieki czemu widac delikatny zar w mroku, zanim wylonia sie sciany pokoju.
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

    private Transform player;
    private DarknessController darknessController;
    private Material flameMaterial;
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

        if (flameRenderer != null)
        {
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
    }

    private void Update()
    {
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

        // Plomien (przebija mgle na +2m)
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
                        flameMaterial.SetColor("_EmissionColor", flameColor * (2.2f * currentFlameFactor * flicker));
                    }
                }
            }
        }
    }
}
