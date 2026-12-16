using UnityEngine;

/// <summary>
/// Czerwone swiatlo przed kotem w stylu Dead by Daylight ("Red Stain")
/// oraz dwoje swiecacych czerwonych oczu, ktore zapalaja sie dopiero podczas poscigu.
/// </summary>
public class EnemyRedStain : MonoBehaviour
{
    [Header("Kolor i zasieg Red Stain (Spot Light)")]
    public Color stainColor = new Color(1f, 0.06f, 0.04f, 1f);
    public float spotRange = 14f;
    [Range(25f, 90f)]
    public float spotAngle = 70f;
    [Tooltip("Pochylenie stozka swiatla w dol na podloge przed kotem")]
    public float downwardTiltAngle = 30f;

    [Header("Pozycja oczu i swiatla (w ukladzie lokalnym modelu)")]
    public Vector3 eyesLocalCenter = new Vector3(0f, 0.62f, 0.44f);
    public float eyeHorizontalSpacing = 0.16f;
    public float eyeScale = 0.14f;

    [Header("Nasilenie Red Stain wg stanu AI")]
    public float patrolLightIntensity = 24f;
    public float investigateLightIntensity = 36f;
    public float chaseLightIntensity = 65f;
    public float stunnedLightIntensity = 6f;

    [Header("Swiecenie oczu (tylko w poscigu)")]
    public float chaseEyeIntensity = 4.0f;

    private EnemyStalker stalker;
    private EnemyAttack enemyAttack;
    private Light redSpotLight;
    private Material eyeMaterial;
    private MeshRenderer[] eyeRenderers = new MeshRenderer[2];
    private float currentLightIntensity;
    private float currentEyeIntensity;

    private void Start()
    {
        stalker = GetComponent<EnemyStalker>();
        enemyAttack = GetComponent<EnemyAttack>();

        SetupRedStainObjects();
        currentLightIntensity = patrolLightIntensity;
        currentEyeIntensity = 0f;
    }

    private void SetupRedStainObjects()
    {
        // 1. Stozek czerwonego swiatla ("Red Stain" rzucany na podloge przed kotem)
        Transform existingSpot = transform.Find("RedStain_SpotLight");
        if (existingSpot == null)
        {
            GameObject spotObj = new GameObject("RedStain_SpotLight", typeof(Light));
            spotObj.transform.SetParent(transform, false);
            spotObj.transform.localPosition = eyesLocalCenter + new Vector3(0f, -0.05f, 0.1f);
            spotObj.transform.localRotation = Quaternion.Euler(downwardTiltAngle, 0f, 0f);
            redSpotLight = spotObj.GetComponent<Light>();
        }
        else
        {
            redSpotLight = existingSpot.GetComponent<Light>();
        }

        if (redSpotLight != null)
        {
            redSpotLight.type = LightType.Spot;
            redSpotLight.color = stainColor;
            redSpotLight.range = spotRange;
            redSpotLight.spotAngle = spotAngle;
            redSpotLight.shadows = LightShadows.None;
            redSpotLight.intensity = patrolLightIntensity;
        }

        // 2. Dwoje swiecacych czerwonych oczu (domyslnie wylaczone - zapalaja sie w Chase / ChaseWindup)
        Shader eyeShader = Shader.Find("Custom/TorchFlame");
        if (eyeShader == null) eyeShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (eyeShader == null) eyeShader = Shader.Find("Unlit/Color");

        eyeMaterial = new Material(eyeShader);
        if (eyeMaterial.HasProperty("_Color")) eyeMaterial.SetColor("_Color", stainColor);
        if (eyeMaterial.HasProperty("_BaseColor")) eyeMaterial.SetColor("_BaseColor", stainColor);
        if (eyeMaterial.HasProperty("_Intensity")) eyeMaterial.SetFloat("_Intensity", 0f);

        eyeRenderers[0] = CreateEye("EnemyEye_Left", new Vector3(-eyeHorizontalSpacing, 0f, 0f));
        eyeRenderers[1] = CreateEye("EnemyEye_Right", new Vector3(eyeHorizontalSpacing, 0f, 0f));
    }

    private MeshRenderer CreateEye(string eyeName, Vector3 sideOffset)
    {
        Transform existing = transform.Find(eyeName);
        if (existing != null) return existing.GetComponent<MeshRenderer>();

        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.name = eyeName;
        eye.transform.SetParent(transform, false);
        eye.transform.localPosition = eyesLocalCenter + sideOffset;
        eye.transform.localScale = Vector3.one * eyeScale;

        Collider col = eye.GetComponent<Collider>();
        if (col != null) Destroy(col);

        MeshRenderer mr = eye.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = eyeMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.enabled = false;
        }
        return mr;
    }

    private void Update()
    {
        float targetLight = patrolLightIntensity;
        float targetEye = 0f;
        bool inChase = false;

        if (enemyAttack != null && enemyAttack.IsStunned)
        {
            targetLight = stunnedLightIntensity;
            targetEye = 0f;
        }
        else if (stalker != null)
        {
            switch (stalker.CurrentState)
            {
                case EnemyStalker.State.Chase:
                case EnemyStalker.State.ChaseWindup:
                    targetLight = chaseLightIntensity;
                    targetEye = chaseEyeIntensity;
                    inChase = true;
                    break;
                case EnemyStalker.State.Investigate:
                case EnemyStalker.State.Search:
                    targetLight = investigateLightIntensity;
                    targetEye = 0f;
                    break;
            }
        }

        currentLightIntensity = Mathf.Lerp(currentLightIntensity, targetLight, 6f * Time.deltaTime);
        currentEyeIntensity = Mathf.Lerp(currentEyeIntensity, targetEye, 8f * Time.deltaTime);

        float pulse = inChase ? (1f + Mathf.Sin(Time.time * 8f) * 0.2f) : 1f;

        if (redSpotLight != null)
        {
            redSpotLight.intensity = currentLightIntensity * pulse;
        }

        bool eyesVisible = currentEyeIntensity > 0.05f;
        for (int i = 0; i < eyeRenderers.Length; i++)
        {
            if (eyeRenderers[i] != null && eyeRenderers[i].enabled != eyesVisible)
            {
                eyeRenderers[i].enabled = eyesVisible;
            }
        }

        if (eyesVisible && eyeMaterial != null && eyeMaterial.HasProperty("_Intensity"))
        {
            eyeMaterial.SetFloat("_Intensity", currentEyeIntensity * pulse);
        }
    }
}
