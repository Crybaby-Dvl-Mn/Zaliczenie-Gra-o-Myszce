using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Prędkości – CHÓD (domyślne)")]
    public float walkForward = 3f;
    public float walkBackward = 1.8f;
    public float walkStrafe = 2.2f;

    [Header("Prędkości – BIEG (Shift)")]
    public float sprintForward = 6f;
    public float sprintBackward = 3.5f;
    public float sprintStrafe = 4.5f;

    [Header("Prędkości – KUCANIE (Ctrl)")]
    public float crouchForward = 1.8f;
    public float crouchBackward = 1.2f;
    public float crouchStrafe = 1.5f;

    [Header("Płynność ruchu")]
    public float acceleration = 8f;
    public float rotationSpeed = 10f;

    [Header("Automatyczny obrót do kamery")]
    [Tooltip("Kąt różnicy między przodem gracza a kamerą, po przekroczeniu którego postać obraca się do kamery")]
    public float autoTurnAngleThreshold = 60f;
    [Tooltip("Szybkość automatycznego obrotu do kamery")]
    public float autoTurnSpeed = 6f;

    [Header("Start sprintu")]
    public float sprintSpinUpTime = 0.5f;

    [Header("Stamina (Eksperymentalna)")]
    public float maxStamina = 100f;
    public float staminaDrainRate = 28.5f;
    public float staminaRegenRate = 22.5f;
    public float staminaRegenDelay = 1.0f;
    public float slideStaminaCost = 20f;
    [Range(0f, 1f)]
    public float exhaustionRecoveryThreshold = 0.25f;

    [Header("Wślizg (Sprint -> Kucanie)")]
    [Tooltip("Czas trwania wślizgu i wytracania pędu (s)")]
    public float slideDuration = 0.75f;
    [Tooltip("Początkowa prędkość impulsu wślizgu")]
    public float slideInitialSpeed = 7.2f;
    [Tooltip("Minimalna prędkość pozioma wymagana do rozpoczęcia wślizgu")]
    public float minSlideTriggerSpeed = 3.6f;
    [Tooltip("Wpływ sterowania WASD podczas wślizgu (0 = brak, 1 = pełny)")]
    [Range(0f, 1f)]
    public float slideSteerFactor = 0.25f;
    [Tooltip("Minimalny odstęp czasu między kolejnymi wślizgami")]
    public float slideCooldown = 0.6f;

    [Header("Wysokości CharacterControllera")]
    public float sprintHeight = 1.7f;
    public float crouchHeight = 1.2f;
    public float heightChangeSpeed = 10f;

    [Header("Wymuszone kucanie (brak miejsca na wstanie)")]
    public LayerMask ceilingMask = ~0;
    public float ceilingCheckMargin = 0.1f;

    [Header("Debug")]
    public bool debugLogs = false;

    [Header("Referencje")]
    public Transform cameraTransform;
    public CameraRig cameraRig;

    private CharacterController controller;
    private Vector3 currentVelocity;
    private bool isSprinting;
    private bool isCrouching;
    private float sprintSpinUpTimer;

    private float standHeight;
    private Vector3 standCenter;

    private bool forcedCrouch;
    private bool isAutoTurningToCamera;
    private bool isSniffing;
    private bool isSliding;
    private float slideTimer;
    private float slideCooldownTimer;
    private Vector3 slideDirection;

    // Odrzut i szok po ataku kota
    private Vector3 knockbackVelocity;
    private float shockTimer;
    private float shockDurationTotal = 1.3f;
    private float shockMinSpeedMultiplier = 0.48f;

    private float currentStamina = 100f;
    private float staminaRegenTimer = 0f;
    private bool isExhausted = false;

    public bool IsSprintActive => isSprinting;
    public bool IsCrouching => isCrouching; // TYLKO isCrouching, bez forcedCrouch
    public bool IsSniffing => isSniffing;
    public bool IsSliding => isSliding;
    public float CurrentStamina => currentStamina;
    public float MaxStamina => maxStamina;
    public float StaminaNormalized => maxStamina > 0f ? Mathf.Clamp01(currentStamina / maxStamina) : 1f;
    public bool IsExhausted => isExhausted;

    public void ApplyHitImpact(Vector3 attackerPos, float horizSpeed = 7.5f, float upSpeed = 3.2f, float shockDuration = 1.3f)
    {
        Vector3 away = transform.position - attackerPos;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f)
            away = -transform.forward;
        away.Normalize();

        knockbackVelocity = away * horizSpeed;
        currentVelocity.y = Mathf.Max(currentVelocity.y, upSpeed);
        shockDurationTotal = Mathf.Max(0.1f, shockDuration);
        shockTimer = shockDurationTotal;

        isSprinting = false;
        isSliding = false;
        slideTimer = 0f;
    }

    public void SetSniffing(bool sniffing)
    {
        isSniffing = sniffing;
        if (sniffing)
        {
            isSprinting = false;
            isSliding = false;
            slideTimer = 0f;
            sprintSpinUpTimer = 0f;
            currentVelocity.x = 0f;
            currentVelocity.z = 0f;
        }
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (cameraRig == null && cameraTransform != null)
            cameraRig = cameraTransform.GetComponent<CameraRig>();

        if (cameraRig == null)
            cameraRig = FindFirstObjectByType<CameraRig>();

        standHeight = controller.height;
        standCenter = controller.center;
        currentStamina = maxStamina;

        if (GetComponent<StaminaBarUI>() == null && FindFirstObjectByType<StaminaBarUI>() == null)
        {
            gameObject.AddComponent<StaminaBarUI>();
        }
        if (GetComponent<WatcherEyesController>() == null && FindFirstObjectByType<WatcherEyesController>() == null)
        {
            gameObject.AddComponent<WatcherEyesController>();
        }
    }

    void Update()
    {
        if (isSniffing)
        {
            // Podczas wachania gracz nie moze sie ruszac ani sprintowac, utrzymujemy tylko grawitacje
            if (!controller.isGrounded)
                currentVelocity.y += Physics.gravity.y * Time.deltaTime;
            else
                currentVelocity.y = -1f;

            currentVelocity.x = 0f;
            currentVelocity.z = 0f;
            controller.Move(currentVelocity * Time.deltaTime);
            return;
        }

        if (slideCooldownTimer > 0f)
            slideCooldownTimer -= Time.deltaTime;
        if (shockTimer > 0f)
            shockTimer -= Time.deltaTime;
        if (knockbackVelocity.sqrMagnitude > 0.001f)
            knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, 11f * Time.deltaTime);
        else
            knockbackVelocity = Vector3.zero;

        HandleMovement();
        HandleSprintState();
        HandleStamina();
        HandleCrouchState();
        HandleForcedCrouch();
        HandleHeight();
    }

    void HandleMovement()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        float yaw = cameraRig != null ? cameraRig.CurrentYaw : 0f;
        Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 forward = yawRot * Vector3.forward;
        Vector3 right = yawRot * Vector3.right;

        float sprintProgress = 0f;
        if (isSprinting)
        {
            if (sprintSpinUpTimer > 0f)
                sprintProgress = 1f - (sprintSpinUpTimer / sprintSpinUpTime);
            else
                sprintProgress = 1f;
        }

        float forwardSpeed, backwardSpeed, strafeSpeed;

        if (isCrouching || forcedCrouch)
        {
            forwardSpeed = crouchForward;
            backwardSpeed = crouchBackward;
            strafeSpeed = crouchStrafe;
        }
        else if (isSprinting)
        {
            forwardSpeed = Mathf.Lerp(walkForward, sprintForward, sprintProgress);
            backwardSpeed = Mathf.Lerp(walkBackward, sprintBackward, sprintProgress);
            strafeSpeed = Mathf.Lerp(walkStrafe, sprintStrafe, sprintProgress);
        }
        else
        {
            forwardSpeed = walkForward;
            backwardSpeed = walkBackward;
            strafeSpeed = walkStrafe;
        }

        Vector3 moveDir = Vector3.zero;

        if (Mathf.Abs(v) > 0.01f)
        {
            float speedForV = v > 0f ? forwardSpeed : backwardSpeed;
            moveDir += forward * v * speedForV;
        }

        if (Mathf.Abs(h) > 0.01f)
        {
            moveDir += right * h * strafeSpeed;
        }

        if (isSliding)
        {
            slideTimer -= Time.deltaTime;
            if (slideTimer <= 0f)
            {
                isSliding = false;
            }
            else
            {
                float progress = 1f - Mathf.Clamp01(slideTimer / Mathf.Max(0.01f, slideDuration));
                float startSpeed = Mathf.Max(slideInitialSpeed, sprintForward);
                float currentSlideSpeed = Mathf.SmoothStep(startSpeed, crouchForward, progress);

                Vector3 steerInput = forward * v + right * h;
                if (steerInput.sqrMagnitude > 0.01f && slideSteerFactor > 0f)
                {
                    slideDirection = Vector3.Slerp(slideDirection, steerInput.normalized, slideSteerFactor * 3f * Time.deltaTime).normalized;
                }

                Vector3 slideVel = slideDirection * currentSlideSpeed;
                currentVelocity.x = slideVel.x;
                currentVelocity.z = slideVel.z;
            }
        }

        if (!isSliding)
        {
            float shockMul = shockTimer > 0f
                ? Mathf.Lerp(shockMinSpeedMultiplier, 1f, 1f - (shockTimer / Mathf.Max(0.1f, shockDurationTotal)))
                : 1f;

            Vector3 targetVel = moveDir.magnitude > 0.01f
                ? Vector3.ClampMagnitude(moveDir, Mathf.Max(forwardSpeed, strafeSpeed, backwardSpeed)) * shockMul
                : Vector3.zero;

            Vector3 horizontalVel = new Vector3(currentVelocity.x, 0f, currentVelocity.z);
            horizontalVel = Vector3.Lerp(horizontalVel, targetVel, acceleration * Time.deltaTime);
            currentVelocity.x = horizontalVel.x;
            currentVelocity.z = horizontalVel.z;
        }

        Vector3 lookDir = Vector3.zero;
        if (isCrouching || forcedCrouch)
        {
            // Podczas kucania model gracza zawsze obraca sie plynnie za kamera
            lookDir = forward;
            isAutoTurningToCamera = false;
        }
        else if (Mathf.Abs(h) > 0.01f || v > 0.01f)
        {
            lookDir = forward * Mathf.Max(v, 0f) + right * h;
            isAutoTurningToCamera = false;
        }
        else
        {
            // Gdy stoimy lub cofamy (S), sprawdzamy roznice kata wzgledem kamery
            float angleDiff = Vector3.Angle(transform.forward, forward);
            if (angleDiff >= autoTurnAngleThreshold)
            {
                isAutoTurningToCamera = true;
            }
            else if (angleDiff <= 2f)
            {
                isAutoTurningToCamera = false;
            }

            if (isAutoTurningToCamera)
            {
                Quaternion targetCamRot = Quaternion.LookRotation(forward);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetCamRot, autoTurnSpeed * Time.deltaTime);
            }
        }

        if (lookDir.magnitude > 0.1f)
        {
            Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        if (!controller.isGrounded)
            currentVelocity.y += Physics.gravity.y * Time.deltaTime;
        else if (currentVelocity.y < 0f)
            currentVelocity.y = -1f;

        controller.Move((currentVelocity + knockbackVelocity) * Time.deltaTime);
    }

    void HandleSprintState()
    {
        if (isCrouching || forcedCrouch)
        {
            isSprinting = false;
            sprintSpinUpTimer = 0f;
            return;
        }

        bool sprintHeld = Input.GetKey(KeyCode.LeftShift);
        bool hasMoveInput = Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.01f
                         || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.01f;

        bool wantSprint = sprintHeld && hasMoveInput;
        if (GameSettings.ExperimentalStaminaEnabled && (isExhausted || currentStamina <= 0.01f))
        {
            wantSprint = false;
        }

        if (wantSprint && !isSprinting)
        {
            isSprinting = true;
            sprintSpinUpTimer = sprintSpinUpTime;
        }
        else if (!wantSprint && isSprinting)
        {
            isSprinting = false;
            sprintSpinUpTimer = 0f;
        }

        if (sprintSpinUpTimer > 0f)
            sprintSpinUpTimer -= Time.deltaTime;
    }

    void HandleStamina()
    {
        if (!GameSettings.ExperimentalStaminaEnabled)
        {
            currentStamina = maxStamina;
            staminaRegenTimer = 0f;
            isExhausted = false;
            return;
        }

        if (isSprinting && !isSliding && !isCrouching && !forcedCrouch)
        {
            currentStamina = Mathf.Max(0f, currentStamina - staminaDrainRate * Time.deltaTime);
            staminaRegenTimer = staminaRegenDelay;

            if (currentStamina <= 0.01f)
            {
                currentStamina = 0f;
                isExhausted = true;
                isSprinting = false;
                sprintSpinUpTimer = 0f;
            }
        }
        else
        {
            if (staminaRegenTimer > 0f)
            {
                staminaRegenTimer -= Time.deltaTime;
            }
            else if (currentStamina < maxStamina)
            {
                currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * Time.deltaTime);
                if (isExhausted && StaminaNormalized >= exhaustionRecoveryThreshold)
                {
                    isExhausted = false;
                }
            }
        }
    }

    void HandleCrouchState()
    {
        bool crouchHeld = Input.GetKey(KeyCode.LeftControl);

        if (forcedCrouch)
        {
            if (crouchHeld && !isCrouching)
                isCrouching = true;
            return;
        }

        if (crouchHeld && !isCrouching)
        {
            Vector3 horizVel = new Vector3(currentVelocity.x, 0f, currentVelocity.z);
            if ((isSprinting || horizVel.magnitude >= minSlideTriggerSpeed)
                && slideCooldownTimer <= 0f
                && horizVel.sqrMagnitude > 0.01f)
            {
                isSliding = true;
                slideTimer = slideDuration;
                slideCooldownTimer = slideCooldown;
                slideDirection = horizVel.normalized;

                if (GameSettings.ExperimentalStaminaEnabled)
                {
                    currentStamina = Mathf.Max(0f, currentStamina - slideStaminaCost);
                    staminaRegenTimer = staminaRegenDelay;
                    if (currentStamina <= 0.01f)
                    {
                        currentStamina = 0f;
                        isExhausted = true;
                    }
                }
                float boostSpeed = Mathf.Max(slideInitialSpeed, horizVel.magnitude * 1.15f);
                currentVelocity.x = slideDirection.x * boostSpeed;
                currentVelocity.z = slideDirection.z * boostSpeed;
            }

            isCrouching = true;
            isSprinting = false;
            sprintSpinUpTimer = 0f;
        }
        else if (!crouchHeld && isCrouching)
        {
            isCrouching = false;
            isSliding = false;
            slideTimer = 0f;
        }
    }

    void HandleForcedCrouch()
    {
        if (!isCrouching && !forcedCrouch) return;

        bool hasSpace = CanStandUp();

        if (hasSpace)
        {
            if (!Input.GetKey(KeyCode.LeftControl))
            {
                forcedCrouch = false;
                isCrouching = false;
                isSliding = false;
                slideTimer = 0f;
            }
        }
        else
        {
            forcedCrouch = true;
            isCrouching = true;
        }
    }

    bool CanStandUp()
    {
        float radius = controller.radius * 0.95f;
        Vector3 bottom = transform.position + Vector3.up * (radius + 0.01f);
        Vector3 top = transform.position + Vector3.up * (standHeight - radius - ceilingCheckMargin);

        bool blocked = Physics.CheckCapsule(bottom, top, radius, ceilingMask, QueryTriggerInteraction.Ignore);

        if (debugLogs)
            Debug.Log($"[Player] CanStandUp: bottom={bottom}, top={top}, radius={radius}, blocked={blocked}");

        return !blocked;
    }

    void HandleHeight()
    {
        float desiredHeight;

        if (isCrouching || forcedCrouch)
            desiredHeight = crouchHeight;
        else if (isSprinting)
            desiredHeight = sprintHeight;
        else
            desiredHeight = standHeight;

        float newHeight = Mathf.Lerp(controller.height, desiredHeight, heightChangeSpeed * Time.deltaTime);
        controller.height = newHeight;

        if (Mathf.Approximately(desiredHeight, standHeight))
            controller.center = Vector3.Lerp(controller.center, standCenter, heightChangeSpeed * Time.deltaTime);
        else
            controller.center = new Vector3(0f, newHeight * 0.5f, 0f);

        if (debugLogs)
            Debug.Log($"[Player] height: {controller.height:F2} | isSprint: {isSprinting} | isCrouch: {isCrouching} | forced: {forcedCrouch} | desired: {desiredHeight:F2}");
    }
}
