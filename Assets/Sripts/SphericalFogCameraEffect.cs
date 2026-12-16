using UnityEngine;

/// <summary>
/// Post-process nakladajacy sferyczna mgle 3D wokol pozycji gracza.
/// Atrybut [ImageEffectOpaque] sprawia, ze efekt wykonuje sie PRZED obiektami przezroczystymi
/// (np. particlami woni serka), dzieki czemu won pozostaje dobrze widoczna ponad mgla.
/// </summary>
[RequireComponent(typeof(Camera))]
public class SphericalFogCameraEffect : MonoBehaviour
{
    public Transform playerTransform;
    public float playerHeightOffset = 1.0f;
    public Color fogColor = new Color(0.01f, 0.012f, 0.016f, 1f);
    public float fogStartDistance = 2.5f;
    public float fogEndDistance = 10f;
    [Range(0f, 1f)]
    public float maxFogDensity = 0.99f;
    public bool fogEnabled = true;

    private Camera cam;
    private Material fogMaterial;
    private readonly Vector3[] frustumCorners = new Vector3[4];

    private static readonly int PlayerCenterPosId = Shader.PropertyToID("_PlayerCenterPos");
    private static readonly int FogColorId = Shader.PropertyToID("_FogColor");
    private static readonly int FogStartId = Shader.PropertyToID("_FogStart");
    private static readonly int FogEndId = Shader.PropertyToID("_FogEnd");
    private static readonly int MaxFogDensityId = Shader.PropertyToID("_MaxFogDensity");
    private static readonly int CornerBLId = Shader.PropertyToID("_CornerBL");
    private static readonly int CornerTLId = Shader.PropertyToID("_CornerTL");
    private static readonly int CornerTRId = Shader.PropertyToID("_CornerTR");
    private static readonly int CornerBRId = Shader.PropertyToID("_CornerBR");

    private void OnEnable()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            cam.depthTextureMode |= DepthTextureMode.Depth;
        }
        EnsureMaterial();
        ResolvePlayerIfNeeded();
    }

    private void OnDisable()
    {
        if (fogMaterial != null)
        {
            Destroy(fogMaterial);
            fogMaterial = null;
        }
    }

    private void EnsureMaterial()
    {
        if (fogMaterial != null) return;

        Shader shader = Shader.Find("Hidden/SphericalFogPostProcess");
        if (shader != null && shader.isSupported)
        {
            fogMaterial = new Material(shader);
            fogMaterial.hideFlags = HideFlags.HideAndDontSave;
        }
    }

    private void ResolvePlayerIfNeeded()
    {
        if (playerTransform != null) return;

        PlayerController pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            playerTransform = pc.transform;
            return;
        }

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    [ImageEffectOpaque]
    private void OnRenderImage(RenderTexture src, RenderTexture dest)
    {
        if (!fogEnabled)
        {
            Graphics.Blit(src, dest);
            return;
        }

        if (cam == null) cam = GetComponent<Camera>();
        if (cam != null && (cam.depthTextureMode & DepthTextureMode.Depth) == 0)
        {
            cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        EnsureMaterial();
        if (fogMaterial == null || cam == null)
        {
            Graphics.Blit(src, dest);
            return;
        }

        ResolvePlayerIfNeeded();

        Vector3 centerPos = playerTransform != null
            ? playerTransform.position + Vector3.up * playerHeightOffset
            : cam.transform.position;

        cam.CalculateFrustumCorners(
            new Rect(0f, 0f, 1f, 1f),
            cam.farClipPlane,
            Camera.MonoOrStereoscopicEye.Mono,
            frustumCorners);

        Transform camT = cam.transform;
        Vector3 cornerBL = camT.TransformVector(frustumCorners[0]);
        Vector3 cornerTL = camT.TransformVector(frustumCorners[1]);
        Vector3 cornerTR = camT.TransformVector(frustumCorners[2]);
        Vector3 cornerBR = camT.TransformVector(frustumCorners[3]);

        fogMaterial.SetVector(PlayerCenterPosId, centerPos);
        fogMaterial.SetColor(FogColorId, fogColor);
        fogMaterial.SetFloat(FogStartId, fogStartDistance);
        fogMaterial.SetFloat(FogEndId, Mathf.Max(fogStartDistance + 1f, fogEndDistance));
        fogMaterial.SetFloat(MaxFogDensityId, maxFogDensity);

        fogMaterial.SetVector(CornerBLId, cornerBL);
        fogMaterial.SetVector(CornerTLId, cornerTL);
        fogMaterial.SetVector(CornerTRId, cornerTR);
        fogMaterial.SetVector(CornerBRId, cornerBR);

        Graphics.Blit(src, dest, fogMaterial);
    }
}
