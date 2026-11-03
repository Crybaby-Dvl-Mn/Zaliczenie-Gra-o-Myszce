using UnityEngine;

public class CameraRig : MonoBehaviour
{
    [Header("Referencje")]
    public Transform player;
    public Transform cameraSprintAnchor;
    public Renderer[] fadeRenderers;
    public Camera cam;

    [Header("Parametry TPS (chod)")]
    public float tpsDistance = 4f;
    public float tpsHeight = 1.5f;
    public float mouseSensitivity = 3f;

    [Header("Unikanie scian (TPS)")]
    [Tooltip("Warstwy, ktore blokuja kamere (sciany, obiekty)")]
    public LayerMask collisionMask = ~0;
    [Tooltip("Promien SphereCast - im wiekszy, tym wczesniej kamera sie przybliza")]
    public float cameraCollisionRadius = 0.2f;
    [Tooltip("Minimalna odleglosc kamery od gracza, gdy jest sciana")]
    public float minCameraDistance = 0.5f;
    [Tooltip("Margines od sciany - kamera zatrzyma sie troche przed nia")]
    public float collisionMargin = 0.1f;

    [Header("FOV")]
    public float fovTPS = 50f;
    public float fovFPS = 40f;
    public float fovLerpSpeed = 5f;

    [Header("Przejscie TPS -> FPS")]
    public float transitionSpeed = 5f;
    public float transitionDelay = 0.5f;
    public float anchorArriveThreshold = 0.1f;

    [Header("Zanikanie gracza (Warcraft-Style Transparency)")]
    [Tooltip("Dystans od gracza, ponizej ktorego postac zaczyna robic sie przezroczysta")]
    public float fadeStartDistance = 1.3f;
    [Tooltip("Dystans od gracza, ponizej ktorego postac jest calkowicie niewidoczna")]
    public float fadeEndDistance = 0.35f;
    [Tooltip("Krzywa zanikania przezroczystosci (0 = niewidoczny, 1 = w pelni widoczny)")]
    public AnimationCurve fadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Anchor FPS - relatywny do wysokosci collidera")]
    public float anchorHeightRatio = 0.8f;
    public float anchorHeightOffset = 0f;

    [Header("Head Bob")]
    public bool bobOnlyWhenSprinting = true;
    public float bobFrequency = 2.2f;
    public float bobVerticalAmplitude = 0.08f;
    public float bobHorizontalAmplitude = 0.05f;
    public float bobBlendSpeed = 6f;

    [Header("Tryb wspinaczki")]
    public float climbLookLimit = 45f;
    public float climbTransitionSpeed = 15f;

    public float CurrentYaw => currentYaw;
    public bool IsFPSReady { get; private set; }

    private float currentYaw;
    private float currentPitch = 20f;
    private float transitionTimer;
    private bool isInSprintView;
    private bool isCrouching;
    private Material[] fadeMaterials;

    private float bobTimer;
    private float bobBlend;
    private Vector3 bobOffset;

    private PlayerController playerController;
    private CharacterController characterController;

    private bool isClimbing;
    private float climbStartYaw;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (player != null)
        {
            playerController = player.GetComponent<PlayerController>();
            characterController = player.GetComponent<CharacterController>();
        }

        if (cam == null)
            cam = GetComponent<Camera>();
        if (cam == null)
            cam = Camera.main;

        if (cam != null)
            cam.fieldOfView = fovTPS;

        bool needsRenderers = fadeRenderers == null || fadeRenderers.Length == 0;
        if (!needsRenderers)
        {
            bool hasValid = false;
            foreach (var r in fadeRenderers)
            {
                if (r != null) { hasValid = true; break; }
            }
            if (!hasValid) needsRenderers = true;
        }

        if (needsRenderers && player != null)
            fadeRenderers = player.GetComponentsInChildren<Renderer>();

        if (fadeCurve == null || fadeCurve.length < 2)
            fadeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        if (fadeRenderers != null && fadeRenderers.Length > 0)
        {
            fadeMaterials = new Material[fadeRenderers.Length];
            for (int i = 0; i < fadeRenderers.Length; i++)
            {
                if (fadeRenderers[i] != null)
                {
                    fadeMaterials[i] = fadeRenderers[i].material;
                    SetMaterialTransparent(fadeMaterials[i]);
                }
            }
        }
    }

    void LateUpdate()
    {
        if (isClimbing)
        {
            HandleClimbLook();
            HandleClimbPosition();
            HandleFOV();
            HandleFade();
            return;
        }

        HandleMouseLook();
        HandleCameraPosition();
        HandleHeadBob();
        HandleFade();
        HandleFOV();
    }

    void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        currentYaw += mouseX;

        if (isInSprintView || isCrouching)
        {
            currentPitch = 0f;
        }
        else
        {
            currentPitch -= mouseY;
            currentPitch = Mathf.Clamp(currentPitch, -50f, 50f);
        }
    }

    void HandleCameraPosition()
    {
        bool shouldSprintView = playerController != null && playerController.IsSprintActive;
        isCrouching = playerController != null && playerController.IsCrouching;

        if (shouldSprintView && !isCrouching && !isInSprintView)
        {
            transitionTimer += Time.deltaTime;
            if (transitionTimer >= transitionDelay)
                isInSprintView = true;
        }
        else if (!shouldSprintView || isCrouching)
        {
            transitionTimer = 0f;
            isInSprintView = false;
        }

        bool useFPS = isInSprintView || isCrouching;

        if (useFPS)
        {
            Vector3 anchorPos = GetAnchorPosition();
            transform.position = Vector3.Lerp(transform.position, anchorPos, transitionSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, currentYaw, 0f);

            IsFPSReady = Vector3.Distance(transform.position, anchorPos) <= anchorArriveThreshold;
        }
        else
        {
            // TPS z unikaniem scian
            Quaternion orbitRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 offset = orbitRot * new Vector3(0f, 0f, -tpsDistance);

            // Punkt zaczepienia: nad graczem (np. klatka piersiowa/glowa)
            Vector3 pivot = player != null ? player.position + Vector3.up * tpsHeight : transform.position;

            // Docelowa pozycja kamery (bez kolizji)
            Vector3 desiredPos = pivot + offset;

            // Sprawdz, czy miedzy pivotem a desiredPos jest sciana
            Vector3 dir = (desiredPos - pivot).normalized;
            float dist = Vector3.Distance(pivot, desiredPos);

            Vector3 finalPos = desiredPos;

            // SphereCast - wykrywa sciany po drodze
            if (Physics.SphereCast(pivot, cameraCollisionRadius, dir, out RaycastHit hit, dist, collisionMask, QueryTriggerInteraction.Ignore))
            {
                // Kamera zatrzymuje sie przed sciana
                float safeDist = Mathf.Max(hit.distance - collisionMargin, minCameraDistance);
                finalPos = pivot + dir * safeDist;
            }

            // Plynne przyblizanie do finalPos
            transform.position = Vector3.Lerp(transform.position, finalPos, transitionSpeed * 2f * Time.deltaTime);

            // Rotacja: patrz na pivot
            Quaternion lookRot = Quaternion.LookRotation(pivot - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 10f * Time.deltaTime);

            IsFPSReady = false;
        }
    }

    Vector3 GetAnchorPosition()
    {
        if (cameraSprintAnchor == null)
            return player != null ? player.position + Vector3.up * 1.5f : transform.position;

        if (characterController == null)
            return cameraSprintAnchor.position;

        Vector3 basePos = cameraSprintAnchor.position;
        float newY = player.position.y + (characterController.height * anchorHeightRatio) + anchorHeightOffset;

        return new Vector3(basePos.x, newY, basePos.z);
    }

    void HandleFOV()
    {
        if (cam == null) return;

        float targetFov = (isInSprintView || isCrouching) ? fovFPS : fovTPS;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, fovLerpSpeed * Time.deltaTime);
    }

    public void EnterClimbMode(Vector3 climbDirection)
    {
        isClimbing = true;
        climbStartYaw = currentYaw;
    }

    public void ExitClimbMode()
    {
        isClimbing = false;
    }

    void HandleClimbLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        currentYaw += mouseX;
        currentPitch -= mouseY;

        float yawDelta = Mathf.DeltaAngle(climbStartYaw, currentYaw);
        yawDelta = Mathf.Clamp(yawDelta, -climbLookLimit, climbLookLimit);
        currentYaw = climbStartYaw + yawDelta;

        currentPitch = Mathf.Clamp(currentPitch, -40f, 70f);
    }

    void HandleClimbPosition()
    {
        Vector3 anchorPos = GetAnchorPosition();
        transform.position = Vector3.Lerp(transform.position, anchorPos, climbTransitionSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
        IsFPSReady = true;
    }

    void HandleHeadBob()
    {
        if (playerController == null) return;

        if (isCrouching)
        {
            bobBlend = 0f;
            bobOffset = Vector3.zero;
            return;
        }

        float horizontalSpeed = 0f;
        if (characterController != null)
        {
            horizontalSpeed = new Vector3(characterController.velocity.x, 0f, characterController.velocity.z).magnitude;
        }

        bool bobActive = bobOnlyWhenSprinting
            ? playerController.IsSprintActive
            : horizontalSpeed > 0.5f;

        if (!bobActive)
        {
            bobBlend = 0f;
            bobOffset = Vector3.zero;
            return;
        }

        bobBlend = Mathf.Lerp(bobBlend, 1f, bobBlendSpeed * Time.deltaTime);

        float speedFactor = Mathf.Clamp01(horizontalSpeed / 6f);
        bobTimer += Time.deltaTime * bobFrequency * Mathf.PI * 2f * (0.7f + 0.6f * speedFactor);

        float vertical = Mathf.Sin(bobTimer * 2f) * bobVerticalAmplitude;
        float horizontal = Mathf.Sin(bobTimer) * bobHorizontalAmplitude;

        Vector3 camRight = transform.right;
        Vector3 camUp = transform.up;

        bobOffset = (camUp * vertical + camRight * horizontal) * bobBlend;

        transform.position += bobOffset;
    }

    void HandleFade()
    {
        if (fadeRenderers == null || fadeRenderers.Length == 0) return;

        // Licz dystans kamery do pivota gracza (klatka piersiowa / glowa)
        Vector3 pivot = player != null ? player.position + Vector3.up * tpsHeight : transform.position;
        float currentDist = Vector3.Distance(transform.position - bobOffset, pivot);

        float alpha = 1f;

        if (isClimbing)
        {
            alpha = 0f;
        }
        else if (currentDist <= fadeEndDistance)
        {
            alpha = 0f;
        }
        else if (currentDist >= fadeStartDistance)
        {
            // Powyzej fadeStartDistance gracz jest ZAWSZE w 100% widoczny i solidny
            alpha = 1f;
        }
        else
        {
            // Plynne przejscie miedzy fadeEndDistance (0) a fadeStartDistance (1)
            float t = Mathf.InverseLerp(fadeEndDistance, fadeStartDistance, currentDist);

            // Zabezpieczenie przed odwrocona krzywa z inspektora (gdzie time 1 mial wartosc 0)
            if (fadeCurve != null && fadeCurve.length >= 2 && fadeCurve.Evaluate(1f) > 0.5f)
                alpha = fadeCurve.Evaluate(t);
            else
                alpha = Mathf.SmoothStep(0f, 1f, t);

            alpha = Mathf.Clamp01(alpha);
        }

        bool renderersVisible = alpha > 0.01f;

        for (int i = 0; i < fadeRenderers.Length; i++)
        {
            if (fadeRenderers[i] == null) continue;

            // Wylacz renderer, gdy jest calkowicie niewidoczny, aby uniknac przenikania wnetrza modelu do kamery
            fadeRenderers[i].enabled = renderersVisible;

            if (renderersVisible && fadeMaterials != null && i < fadeMaterials.Length && fadeMaterials[i] != null)
            {
                ApplyAlpha(fadeMaterials[i], alpha);
            }
        }
    }

    void ApplyAlpha(Material mat, float alpha)
    {
        if (mat == null) return;

        // URP Lit / Simple Lit / Unlit
        if (mat.HasProperty("_BaseColor"))
        {
            Color c = mat.GetColor("_BaseColor");
            c.a = alpha;
            mat.SetColor("_BaseColor", c);
        }

        // Standard / Built-in / Legacy
        if (mat.HasProperty("_Color"))
        {
            Color c = mat.GetColor("_Color");
            c.a = alpha;
            mat.SetColor("_Color", c);
        }
    }

    void SetMaterialTransparent(Material mat)
    {
        if (mat == null) return;

        // 1. Universal Render Pipeline (URP)
        if (mat.HasProperty("_Surface"))
            mat.SetFloat("_Surface", 1f); // 0 = Opaque, 1 = Transparent

        if (mat.HasProperty("_Blend"))
            mat.SetFloat("_Blend", 0f); // 0 = Alpha blend

        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");

        // 2. Standard / Built-in Pipeline
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        if (mat.HasProperty("_Mode"))
            mat.SetFloat("_Mode", 2f); // Fade mode
    }
}


