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

    [Header("Plynnosc kamery")]
    [Tooltip("Czas wygladzenia obrotu myszka (mniejsza wartosc = ostrzej, 0.04 = plynnie bez laga)")]
    public float lookSmoothTime = 0.04f;
    [Tooltip("Czas wygladzenia sledzenia pozycji gracza (eliminuje mikro-drgania przy kucaniu)")]
    public float pivotSmoothTime = 0.05f;
    [Tooltip("Szybkie chowanie kamery przy zblizeniu do sciany")]
    public float wallPullInTime = 0.04f;
    [Tooltip("Miekki, powolny powrot kamery po odejsciu od sciany lub spod przeszkody")]
    public float wallPullOutTime = 0.22f;
    [Tooltip("Czas plynnego przejscia miedzy widokiem TPS a FPS")]
    public float fpsTransitionSmoothTime = 0.20f;
    [Tooltip("Szybkosc wygladzenia obrotu kamery w TPS")]
    public float tpsRotationSmoothSpeed = 14f;

    [Header("Tryb wspinaczki")]
    public float climbLookLimit = 45f;
    public float climbTransitionSpeed = 15f;

    [Header("Screen Shake (Strach przed kotem)")]
    public float maxFearShakePos = 0.085f;
    public float maxFearShakeRoll = 1.6f;
    public float fearShakeFrequency = 22f;

    public float CurrentYaw => smoothedYaw;
    public bool IsFPSReady { get; private set; }
    public bool ForceSniffFPS { get; set; }
    public bool ForcePebbleFPS { get; set; }
    public bool IsInventoryOpen { get; set; }
    public float FearShakeIntensity { get; set; }
    public bool IsFPSMode => isInSprintView || isCrouching || isClimbing || ForceSniffFPS || ForcePebbleFPS;

    private float currentYaw;
    private float currentPitch = 20f;
    private float smoothedYaw;
    private float smoothedPitch = 20f;
    private float yawVelocity;
    private readonly RaycastHit[] camSphereCastBuffer = new RaycastHit[24];
    private bool isPlayerMaterialTransparent = false;
    private float pitchVelocity;

    private Vector3 smoothedPivotPos;
    private Vector3 pivotVelocity;
    private float currentCameraDist;
    private float cameraDistVelocity;
    private float fpsBlend;
    private float fpsBlendVelocity;
    private Vector3 tpsPositionVelocity;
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
        GameSettings.EnsureLoaded();
        mouseSensitivity = GameSettings.MouseSensitivity;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (player != null)
        {
            playerController = player.GetComponent<PlayerController>();
            characterController = player.GetComponent<CharacterController>();
            smoothedPivotPos = player.position + Vector3.up * tpsHeight;
        }
        currentCameraDist = tpsDistance;
        smoothedYaw = currentYaw;
        smoothedPitch = currentPitch;

        if (cam == null)
            cam = GetComponent<Camera>();
        if (cam == null)
            cam = Camera.main;

        if (cam != null)
        {
            cam.fieldOfView = fovTPS;
            cam.nearClipPlane = 0.06f;
        }

        if (FindFirstObjectByType<FearEffectsController>() == null)
        {
            gameObject.AddComponent<FearEffectsController>();
        }

        if (FindFirstObjectByType<PlayerDamageEffectsUI>() == null)
        {
            gameObject.AddComponent<PlayerDamageEffectsUI>();
        }

        if (FindFirstObjectByType<PebbleThrowController>() == null)
        {
            gameObject.AddComponent<PebbleThrowController>();
        }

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
                    SetMaterialOpaque(fadeMaterials[i]);
                }
            }
            isPlayerMaterialTransparent = false;
        }
    }

    void LateUpdate()
    {
        if (Time.deltaTime <= 0.00001f) return;

        if (float.IsNaN(smoothedYaw) || float.IsInfinity(smoothedYaw)) { smoothedYaw = currentYaw; yawVelocity = 0f; }
        if (float.IsNaN(smoothedPitch) || float.IsInfinity(smoothedPitch)) { smoothedPitch = currentPitch; pitchVelocity = 0f; }
        if (float.IsNaN(fpsBlend) || float.IsInfinity(fpsBlend)) { fpsBlend = 0f; fpsBlendVelocity = 0f; }
        if (float.IsNaN(currentCameraDist) || float.IsInfinity(currentCameraDist)) { currentCameraDist = tpsDistance; cameraDistVelocity = 0f; }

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
        ApplyFearScreenShake();
        HandleFade();
        HandleFOV();
    }

    void ApplyFearScreenShake()
    {
        if (IsInventoryOpen || FearShakeIntensity <= 0.005f) return;

        float t = Time.time * fearShakeFrequency;
        float strength = FearShakeIntensity * FearShakeIntensity;

        float nx = (Mathf.PerlinNoise(t, 11.3f) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(27.7f, t) - 0.5f) * 2f;
        float nr = (Mathf.PerlinNoise(t * 0.8f, 43.1f) - 0.5f) * 2f;

        Vector3 offset = (transform.right * nx + transform.up * ny) * (maxFearShakePos * strength);
        transform.position += offset;
        transform.rotation = transform.rotation * Quaternion.Euler(ny * maxFearShakeRoll * 0.5f * strength, 0f, nr * maxFearShakeRoll * strength);
    }

    void HandleMouseLook()
    {
        if (IsInventoryOpen) return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        currentYaw += mouseX;

        if (isInSprintView)
        {
            currentPitch = 0f;
        }
        else
        {
            currentPitch -= mouseY;
            currentPitch = Mathf.Clamp(currentPitch, -50f, 50f);
        }

        if (lookSmoothTime > 0.001f)
        {
            smoothedYaw = Mathf.SmoothDampAngle(smoothedYaw, currentYaw, ref yawVelocity, lookSmoothTime);
            smoothedPitch = Mathf.SmoothDamp(smoothedPitch, currentPitch, ref pitchVelocity, lookSmoothTime);
        }
        else
        {
            smoothedYaw = currentYaw;
            smoothedPitch = currentPitch;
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

        bool useFPS = isInSprintView || isCrouching || ForceSniffFPS || ForcePebbleFPS;
        fpsBlend = Mathf.SmoothDamp(fpsBlend, useFPS ? 1f : 0f, ref fpsBlendVelocity, fpsTransitionSmoothTime);

        // 1. Wyliczenie pozycji i rotacji TPS (z asymetrycznym unikaniem scian)
        Vector3 rawPivot = player != null ? player.position + Vector3.up * tpsHeight : transform.position;
        smoothedPivotPos = Vector3.SmoothDamp(smoothedPivotPos, rawPivot, ref pivotVelocity, pivotSmoothTime);

        Quaternion orbitRot = Quaternion.Euler(smoothedPitch, smoothedYaw, 0f);
        Vector3 dir = orbitRot * new Vector3(0f, 0f, -1f);

        float targetDist = tpsDistance;
        int hitCount = Physics.SphereCastNonAlloc(smoothedPivotPos, cameraCollisionRadius, dir, camSphereCastBuffer, tpsDistance, collisionMask, QueryTriggerInteraction.Ignore);
        float closestValidDist = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = camSphereCastBuffer[i].collider;
            if (col == null) continue;
            // Ignoruj samego gracza oraz przedmioty do podnoszenia (CheeseKey)
            if (player != null && (col.transform == player || col.transform.IsChildOf(player))) continue;
            if (col.GetComponent<CheeseKey>() != null || col.GetComponentInParent<CheeseKey>() != null) continue;

            if (camSphereCastBuffer[i].distance < closestValidDist)
            {
                closestValidDist = camSphereCastBuffer[i].distance;
            }
        }

        if (closestValidDist < float.MaxValue)
        {
            targetDist = Mathf.Clamp(closestValidDist - collisionMargin, minCameraDistance, tpsDistance);
        }

        // Szybkie chowanie przed sciana, ale powolny i miekki powrot po odejsciu od niej
        float distSmoothTime = (targetDist < currentCameraDist) ? wallPullInTime : wallPullOutTime;
        currentCameraDist = Mathf.SmoothDamp(currentCameraDist, targetDist, ref cameraDistVelocity, distSmoothTime);

        Vector3 tpsPos = smoothedPivotPos + dir * currentCameraDist;
        Vector3 lookTarget = smoothedPivotPos - tpsPos;
        Quaternion tpsRot = lookTarget.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(lookTarget)
            : orbitRot;

        // 2. Wyliczenie pozycji i rotacji FPS
        Vector3 fpsPos = GetAnchorPosition();
        float targetFpsPitch = (isCrouching || ForceSniffFPS || ForcePebbleFPS) ? smoothedPitch : 0f;
        Quaternion fpsRot = Quaternion.Euler(targetFpsPitch, smoothedYaw, 0f);

        // 3. Plynne mieszanie (Blend) miedzy TPS a FPS - brak skokow przy scianach i niskich framugach
        transform.position = Vector3.Lerp(tpsPos, fpsPos, fpsBlend);
        Quaternion desiredRot = Quaternion.Slerp(tpsRot, fpsRot, fpsBlend);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, tpsRotationSmoothSpeed * Time.deltaTime);

        IsFPSReady = useFPS && Vector3.Distance(transform.position, fpsPos) <= anchorArriveThreshold;
    }

    Vector3 GetAnchorPosition()
    {
        if (cameraSprintAnchor == null)
            return player != null ? player.position + Vector3.up * 1.5f : transform.position;

        if (characterController == null)
            return cameraSprintAnchor.position;

        Vector3 basePos = cameraSprintAnchor.position;
        float newY = player.position.y + (characterController.height * anchorHeightRatio) + anchorHeightOffset;

        Vector3 centerHeadPos = new Vector3(player.position.x, newY, player.position.z);
        Vector3 fpsPos = new Vector3(basePos.x, newY, basePos.z);

        const float fpsCollisionRadius = 0.16f;
        Vector3 toAnchor = fpsPos - centerHeadPos;
        float dist = toAnchor.magnitude;

        if (dist > 0.005f)
        {
            RaycastHit[] hits = Physics.SphereCastAll(
                centerHeadPos,
                fpsCollisionRadius,
                toAnchor / dist,
                dist,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            float closestDist = dist;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (IsIgnoredCameraCollider(col)) continue;
                if (hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                }
            }

            if (closestDist < dist)
            {
                fpsPos = centerHeadPos + (toAnchor / dist) * Mathf.Max(0f, closestDist - 0.03f);
            }
        }

        // Dodatkowe wypchniecie, jesli brzeg kapsuły FPS zahacza o filar lub sciane
        Collider[] overlaps = Physics.OverlapSphere(fpsPos, fpsCollisionRadius, collisionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlaps.Length; i++)
        {
            Collider col = overlaps[i];
            if (IsIgnoredCameraCollider(col)) continue;

            Vector3 closestPt = col.ClosestPoint(fpsPos);
            Vector3 push = fpsPos - closestPt;
            float pushMag = push.magnitude;
            if (pushMag > 0.0001f && pushMag < fpsCollisionRadius)
            {
                fpsPos += (push / pushMag) * (fpsCollisionRadius - pushMag);
            }
        }

        return fpsPos;
    }

    private bool IsIgnoredCameraCollider(Collider col)
    {
        if (col == null) return true;
        if (player != null && (col.transform == player || col.transform.IsChildOf(player))) return true;
        if (col.GetComponent<CheeseKey>() != null || col.GetComponentInParent<CheeseKey>() != null) return true;
        if (col.GetComponent<WallNote>() != null || col.GetComponentInParent<WallNote>() != null) return true;
        return false;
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

    /// <summary>
    /// Ustawia poczatkowy kat kamery (np. przy spawnie gracza w KeyRoom_1).
    /// </summary>
    public void SetYaw(float yaw)
    {
        currentYaw = yaw;
        smoothedYaw = yaw;
        yawVelocity = 0f;
        if (player != null)
        {
            smoothedPivotPos = player.position + Vector3.up * tpsHeight;
        }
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
        bool wantTransparent = alpha < 0.99f;

        if (fadeMaterials != null && wantTransparent != isPlayerMaterialTransparent)
        {
            isPlayerMaterialTransparent = wantTransparent;
            for (int i = 0; i < fadeMaterials.Length; i++)
            {
                if (fadeMaterials[i] == null) continue;
                if (wantTransparent)
                    SetMaterialTransparent(fadeMaterials[i]);
                else
                    SetMaterialOpaque(fadeMaterials[i]);
            }
        }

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

    void SetMaterialOpaque(Material mat)
    {
        if (mat == null) return;

        if (mat.HasProperty("_Surface"))
            mat.SetFloat("_Surface", 0f); // Opaque

        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHABLEND_ON");

        mat.SetOverrideTag("RenderType", "Opaque");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
        mat.SetInt("_ZWrite", 1);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
        if (mat.HasProperty("_Mode"))
            mat.SetFloat("_Mode", 0f);
    }
}


