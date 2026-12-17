using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Eksperymentalna mechanika rzutu kamykiem-wabikiem:
/// - Q przełącza tryb celowania FPS
/// - Przytrzymanie LPM ładuje siłę rzutu i rysuje trajektorię z kropeczek 3D
/// - Puszczenie LPM rzuca kamyk, który po uderzeniu zwabia kota.
/// </summary>
public class PebbleThrowController : MonoBehaviour
{
    [Header("Parametry rzutu")]
    public KeyCode aimToggleKey = KeyCode.Q;
    public float minThrowSpeed = 8.0f;
    public float maxThrowSpeed = 18.5f;
    public float maxChargeTime = 1.1f;
    public float upwardThrowAngle = 24f;

    [Header("Trajektoria (kropeczki)")]
    public int trajectoryDotCount = 18;
    public float trajectoryTimeStep = 0.065f;

    [Header("Audio")]
    public AudioClip pebbleImpactClip;

    private CameraRig cameraRig;
    private Camera mainCam;
    private Transform player;
    private PlayerController playerController;
    private ClimbController climbController;
    private MinecraftInventoryUI inventoryUI;
    private PlayerHealth playerHealth;

    private bool isAiming = false;
    private bool isChargingThrow = false;
    private float chargeProgress = 0.25f;

    private readonly List<GameObject> trajectoryDots = new List<GameObject>();
    private Material dotMaterial;
    private Material pebbleMaterial;

    private GameObject hintPanel;
    private TextMeshProUGUI hintText;

    private void Start()
    {
        ResolveReferences();
        BuildTrajectoryDots();
        BuildHintUI();

#if UNITY_EDITOR
        if (pebbleImpactClip == null)
            pebbleImpactClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/impactPlate_heavy_000.ogg");
#endif
    }

    private void ResolveReferences()
    {
        if (cameraRig == null) cameraRig = FindFirstObjectByType<CameraRig>();
        if (mainCam == null) mainCam = (cameraRig != null && cameraRig.cam != null) ? cameraRig.cam : Camera.main;
        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        if (player == null && playerController != null) player = playerController.transform;
        if (climbController == null && player != null) climbController = player.GetComponent<ClimbController>();
        if (inventoryUI == null) inventoryUI = FindFirstObjectByType<MinecraftInventoryUI>();
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
    }

    private void Update()
    {
        if (!GameSettings.ExperimentalPebblesEnabled || Time.timeScale <= 0.01f)
        {
            if (isAiming) CancelAiming();
            return;
        }

        ResolveReferences();
        if (player == null || mainCam == null || inventoryUI == null) return;

        bool blocked = (playerHealth != null && playerHealth.IsDead)
            || inventoryUI.IsOpen
            || (climbController != null && climbController.IsClimbing)
            || (playerController != null && playerController.IsSniffing);

        if (blocked)
        {
            if (isAiming) CancelAiming();
            return;
        }

        if (Input.GetKeyDown(aimToggleKey))
        {
            if (!isAiming)
            {
                if (inventoryUI.GetPebbleCount() > 0)
                {
                    EnterAiming();
                }
                else
                {
                    PlayerMonologueUI.Show("I don't have any pebbles...", 2.0f);
                }
            }
            else
            {
                CancelAiming();
            }
        }

        if (!isAiming) return;

        // Anuluj prawym przyciskiem myszy
        if (Input.GetMouseButtonDown(1))
        {
            CancelAiming();
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            isChargingThrow = true;
            chargeProgress = 0.15f;
        }

        if (isChargingThrow && Input.GetMouseButton(0))
        {
            chargeProgress = Mathf.Clamp01(chargeProgress + Time.deltaTime / Mathf.Max(0.1f, maxChargeTime));
        }

        UpdateTrajectoryDots();

        if (isChargingThrow && Input.GetMouseButtonUp(0))
        {
            ThrowPebble();
        }
    }

    private void EnterAiming()
    {
        isAiming = true;
        isChargingThrow = false;
        chargeProgress = 0.25f;
        if (cameraRig != null) cameraRig.ForcePebbleFPS = true;
        if (hintPanel != null) hintPanel.SetActive(true);
    }

    private void CancelAiming()
    {
        isAiming = false;
        isChargingThrow = false;
        if (cameraRig != null) cameraRig.ForcePebbleFPS = false;
        if (hintPanel != null) hintPanel.SetActive(false);
        SetDotsActive(false);
    }

    private Vector3 GetThrowStartPosition()
    {
        return mainCam.transform.position
            + mainCam.transform.forward * 0.55f
            + Vector3.down * 0.34f
            + mainCam.transform.right * 0.15f;
    }

    private Vector3 GetThrowVelocity()
    {
        float speed = Mathf.Lerp(minThrowSpeed, maxThrowSpeed, chargeProgress);
        Quaternion tiltUp = Quaternion.AngleAxis(-upwardThrowAngle, mainCam.transform.right);
        Vector3 dir = (tiltUp * mainCam.transform.forward).normalized;
        return dir * speed;
    }

    private void UpdateTrajectoryDots()
    {
        Vector3 startPos = GetThrowStartPosition();
        Vector3 vel = GetThrowVelocity();
        Vector3 gravity = Physics.gravity;

        Vector3 prevPos = startPos;
        bool hitWallOrFloor = false;

        for (int i = 0; i < trajectoryDots.Count; i++)
        {
            GameObject dot = trajectoryDots[i];
            if (dot == null) continue;

            if (hitWallOrFloor)
            {
                dot.SetActive(false);
                continue;
            }

            float t = (i + 1) * trajectoryTimeStep;
            Vector3 nextPos = startPos + vel * t + 0.5f * gravity * (t * t);

            Vector3 seg = nextPos - prevPos;
            float segDist = seg.magnitude;
            if (segDist > 0.005f && Physics.Raycast(prevPos, seg / segDist, out RaycastHit hit, segDist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && (hit.collider.transform == player || hit.collider.transform.IsChildOf(player)))
                {
                    dot.transform.position = nextPos;
                    dot.transform.localScale = Vector3.one * Mathf.Lerp(0.055f, 0.032f, i / (float)trajectoryDots.Count);
                    dot.SetActive(Vector3.Distance(mainCam.transform.position, nextPos) > 0.75f);
                }
                else
                {
                    dot.transform.position = hit.point + hit.normal * 0.05f;
                    dot.transform.localScale = Vector3.one * 0.11f; // Wieksza kropka w miejscu upadku
                    dot.SetActive(true);
                    hitWallOrFloor = true;
                }
            }
            else
            {
                dot.transform.position = nextPos;
                dot.transform.localScale = Vector3.one * Mathf.Lerp(0.055f, 0.032f, i / (float)trajectoryDots.Count);
                dot.SetActive(Vector3.Distance(mainCam.transform.position, nextPos) > 0.75f);
            }

            prevPos = nextPos;
        }
    }

    private void ThrowPebble()
    {
        if (!inventoryUI.ConsumeOnePebble())
        {
            CancelAiming();
            return;
        }

        Vector3 spawnPos = GetThrowStartPosition();
        Vector3 vel = GetThrowVelocity();

        GameObject pebbleObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pebbleObj.name = "ThrownPebble";
        pebbleObj.transform.position = spawnPos;
        pebbleObj.transform.localScale = new Vector3(0.16f, 0.12f, 0.15f);

        MeshRenderer mr = pebbleObj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sharedMaterial = GetPebbleMaterial();

        SphereCollider sc = pebbleObj.GetComponent<SphereCollider>();
        if (sc != null) sc.radius = 0.55f;

        if (player != null)
        {
            Collider playerCol = player.GetComponent<Collider>();
            if (playerCol != null && sc != null)
                Physics.IgnoreCollision(sc, playerCol, true);
        }

        Rigidbody rb = pebbleObj.AddComponent<Rigidbody>();
        rb.mass = 0.35f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = vel;

        ThrownPebble tp = pebbleObj.AddComponent<ThrownPebble>();
        tp.Initialize(player, pebbleImpactClip);

        CancelAiming();
    }

    private void SetDotsActive(bool active)
    {
        for (int i = 0; i < trajectoryDots.Count; i++)
        {
            if (trajectoryDots[i] != null) trajectoryDots[i].SetActive(active);
        }
    }

    private void BuildTrajectoryDots()
    {
        if (trajectoryDots.Count > 0) return;

        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");

        dotMaterial = new Material(s);
        Color dotCol = new Color(1.0f, 0.88f, 0.45f, 1f);
        dotMaterial.color = dotCol;
        if (dotMaterial.HasProperty("_BaseColor")) dotMaterial.SetColor("_BaseColor", dotCol);

        for (int i = 0; i < trajectoryDotCount; i++)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = $"TrajectoryDot_{i}";
            DestroyImmediate(dot.GetComponent<Collider>());
            MeshRenderer mr = dot.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = dotMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            dot.SetActive(false);
            trajectoryDots.Add(dot);
        }
    }

    private Material GetPebbleMaterial()
    {
        if (pebbleMaterial != null) return pebbleMaterial;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        pebbleMaterial = new Material(lit);
        Color c = new Color(0.45f, 0.44f, 0.42f, 1f);
        pebbleMaterial.color = c;
        if (pebbleMaterial.HasProperty("_BaseColor")) pebbleMaterial.SetColor("_BaseColor", c);
        return pebbleMaterial;
    }

    private void BuildHintUI()
    {
        if (hintPanel != null) return;

        GameObject canvasObj = new GameObject("PebbleAimHintCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        hintPanel = new GameObject("PebbleHint", typeof(RectTransform));
        hintPanel.transform.SetParent(canvas.transform, false);
        RectTransform rt = hintPanel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 108f);
        rt.sizeDelta = new Vector2(680f, 36f);

        hintText = hintPanel.AddComponent<TextMeshProUGUI>();
        hintText.text = "[HOLD LMB] Charge & Throw Pebble   |   [Q / RMB] Cancel";
        hintText.fontSize = 18f;
        hintText.fontStyle = FontStyles.Bold;
        hintText.color = new Color(0.95f, 0.88f, 0.65f, 1f);
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.raycastTarget = false;

        Outline outl = hintPanel.AddComponent<Outline>();
        outl.effectColor = Color.black;
        outl.effectDistance = new Vector2(1.5f, -1.5f);

        hintPanel.SetActive(false);
    }
}
