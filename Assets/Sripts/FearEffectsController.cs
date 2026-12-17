using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Zarzadza efektem strachu gracza (czarna winieta + screen shake), gdy kot jest blisko lub podczas poscigu.
/// - W trakcie Chase/ChaseWindup utrzymuje pelny efekt z lekkim pulsowaniem.
/// - Po zgubieniu poscigu powoli zanika (~3 sekundy).
/// </summary>
public class FearEffectsController : MonoBehaviour
{
    [Header("Zasieg i szybkosc zanikania")]
    public float fearStartDistance = 20f;
    public float fullFearDistance = 4.5f;
    public float fadeInSpeed = 3.5f;
    public float fadeOutSpeed = 0.34f;
    [Range(0f, 1f)] public float proximityMaxFearWithoutChase = 0.50f;

    [Header("Czarna winieta")]
    [Range(0f, 1f)] public float maxVignetteAlpha = 0.86f;
    public float pulseSpeed = 6.5f;
    public float pulseAmount = 0.12f;

    private CameraRig cameraRig;
    private Transform player;
    private PlayerHealth playerHealth;
    private EnemyStalker[] enemies;

    private Image vignetteImage;
    private GameObject vignetteObj;
    private float currentFear = 0f;

    private void Start()
    {
        BuildVignetteUI();
    }

    private void Update()
    {
        if (cameraRig == null) cameraRig = FindFirstObjectByType<CameraRig>();

        if (Time.timeScale <= 0.01f)
        {
            if (cameraRig != null) cameraRig.FearShakeIntensity = 0f;
            if (vignetteObj != null && vignetteObj.activeSelf) vignetteObj.SetActive(false);
            return;
        }

        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();

        bool isDead = playerHealth != null && playerHealth.IsDead;
        float targetFear = isDead ? 0f : ComputeTargetFear();

        float speed = isDead ? 2.5f : (targetFear > currentFear ? fadeInSpeed : fadeOutSpeed);
        currentFear = Mathf.MoveTowards(currentFear, targetFear, speed * Time.deltaTime);

        if (cameraRig != null)
        {
            cameraRig.FearShakeIntensity = isDead ? 0f : currentFear;
        }

        UpdateVignetteVisual();
    }

    private float ComputeTargetFear()
    {
        if (player == null) return 0f;

        if (enemies == null || enemies.Length == 0)
        {
            enemies = FindObjectsByType<EnemyStalker>(FindObjectsSortMode.None);
        }

        float bestFear = 0f;
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyStalker cat = enemies[i];
            if (cat == null) continue;

            if (cat.CurrentState == EnemyStalker.State.Chase || cat.CurrentState == EnemyStalker.State.ChaseWindup)
            {
                return 1.0f;
            }

            float dist = Vector3.Distance(player.position, cat.transform.position);
            if (dist <= fearStartDistance)
            {
                // Gdy kot czai sie za sciana i nie goni -> brak efektu (jumpscare po wyjsciu zza rogu!)
                if (!HasClearLineOfSight(cat.transform))
                    continue;

                float proximity = Mathf.InverseLerp(fearStartDistance, fullFearDistance, dist);
                bestFear = Mathf.Max(bestFear, proximity * proximityMaxFearWithoutChase);
            }
        }

        return bestFear;
    }

    private bool HasClearLineOfSight(Transform cat)
    {
        if (player == null || cat == null) return false;

        Vector3 origin = player.position + Vector3.up * 1.1f;
        Vector3 target = cat.position + Vector3.up * 0.9f;
        Vector3 dir = target - origin;
        float dist = dir.magnitude;
        if (dist <= 0.1f) return true;

        RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (col.transform == player || col.transform.IsChildOf(player)) continue;
            if (col.transform == cat || col.transform.IsChildOf(cat)) continue;
            return false;
        }

        return true;
    }

    private void UpdateVignetteVisual()
    {
        if (vignetteImage == null || vignetteObj == null) return;

        if (currentFear <= 0.005f)
        {
            if (vignetteObj.activeSelf) vignetteObj.SetActive(false);
            return;
        }

        if (!vignetteObj.activeSelf) vignetteObj.SetActive(true);

        float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount * currentFear;
        float alpha = Mathf.Clamp01(currentFear * maxVignetteAlpha * pulse);
        vignetteImage.color = new Color(0f, 0f, 0f, alpha);
    }

    private void BuildVignetteUI()
    {
        if (vignetteImage != null) return;

        GameObject canvasObj = new GameObject("FearVignetteCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObj.transform.SetParent(transform, false);
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25; // Nad obrazem gry, ale pod ekwipunkiem/pauza

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        vignetteObj = new GameObject("BlackFearVignette", typeof(RectTransform), typeof(Image));
        vignetteObj.transform.SetParent(canvas.transform, false);
        RectTransform rt = vignetteObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        vignetteImage = vignetteObj.GetComponent<Image>();
        vignetteImage.sprite = CreateVignetteSprite(256);
        vignetteImage.color = new Color(0f, 0f, 0f, 0f);
        vignetteImage.raycastTarget = false;
        vignetteObj.SetActive(false);
    }

    private Sprite CreateVignetteSprite(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float ny = (y - half) / half;
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                // Srodek czysty (0..0.42), krawedzie ciemne (0.42..1.25)
                float edge = Mathf.InverseLerp(0.42f, 1.22f, r);
                float alpha = edge * edge;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
