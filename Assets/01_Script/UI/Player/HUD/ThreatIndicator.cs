using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Off-screen indicator untuk granary yang sedang diserang.
/// Muncul hanya saat: granary kena damage dalam jeda tertentu, player berada di luar
/// alertRadius, dan granary tidak terlihat di layar.
/// </summary>
public class ThreatIndicator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform rootRect;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image warningImage;
    [SerializeField] private Image arrowImage;

    [Header("Sprites (opsional, fallback dibuat otomatis)")]
    [SerializeField] private Sprite warningSprite;
    [SerializeField] private Sprite arrowSprite;

    [Header("Detection")]
    [Tooltip("Indikator muncul jika jarak player-granary lebih besar dari nilai ini.")]
    [SerializeField] private float alertRadius = 10f;
    [Tooltip("Granary dianggap 'sedang diserang' selama beberapa detik setelah damage terakhir.")]
    [SerializeField] private float threatDuration = 3f;
    [SerializeField] private float targetHeightOffset = 1.5f;
    [SerializeField] private float onScreenMargin = 0.04f;

    [Header("Layout")]
    [SerializeField] private float edgePadding = 80f;
    [SerializeField] private Vector2 warningSize = new Vector2(110f, 110f);
    [SerializeField] private Vector2 arrowSize = new Vector2(34f, 34f);
    [SerializeField] private float arrowOffset = 62f;
    [SerializeField] private float followSmoothness = 14f;

    [Header("Animation")]
    [SerializeField] private float fadeSpeed = 6f;
    [SerializeField] private float pulseSpeed = 7f;
    [SerializeField] private float pulseScale = 0.10f;
    [SerializeField] private float pulseAlphaAmount = 0.12f;

    private RectTransform _markerRect;
    private PlayerBaseEntity _player;
    private GranaryBase _granary;
    private Camera _cachedCamera;
    private float _lastDamageTime = -1000f;

    private void Awake()
    {
        EnsureVisuals();
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    /// <summary>
    /// Bind indicator ke player dan granary saat ini. Aman dipanggil ulang.
    /// </summary>
    public void Initialize(PlayerBaseEntity player, GranaryBase granary)
    {
        Unsubscribe();

        _player = player;
        _granary = granary;
        _lastDamageTime = -1000f;

        if (_granary != null)
        {
            _granary.OnDamaged += HandleGranaryDamaged;
            _granary.OnDied += HandleGranaryDied;
            _granary.OnHealthChanged += HandleGranaryHealthChanged;
        }

        EnsureVisuals();
        HideImmediate();
    }

    private void LateUpdate()
    {
        if (canvasGroup == null || warningImage == null || arrowImage == null || _markerRect == null)
            return;

        bool shouldShow = TryGetTargetPosition(out Vector2 edgePosition, out float arrowAngle);

        if (shouldShow)
            ApplyPosition(edgePosition, arrowAngle);

        UpdateVisualState(shouldShow);
    }

    private bool TryGetTargetPosition(out Vector2 edgePosition, out float arrowAngle)
    {
        edgePosition = Vector2.zero;
        arrowAngle = 0f;

        if (_player == null || _granary == null || _granary.IsDestroy)
            return false;

        var gameManager = GameManager.Instance;
        if (gameManager == null || gameManager.gameState != GameState.Combat)
            return false;

        if (Time.time - _lastDamageTime > threatDuration)
            return false;

        // Sama seperti GranaryBase: game bergerak di bidang 2D, sumbu Z diabaikan.
        Vector2 diff = (Vector2)_player.transform.position - (Vector2)_granary.transform.position;
        if (diff.sqrMagnitude <= alertRadius * alertRadius)
            return false;

        Camera camera = ResolveCamera();
        if (camera == null)
            return false;

        Vector3 viewport = camera.WorldToViewportPoint(
            _granary.transform.position + Vector3.up * targetHeightOffset);

        // Masih terlihat di layar: cukup tanda world-space di granary.
        if (viewport.z > 0f &&
            viewport.x > onScreenMargin && viewport.x < 1f - onScreenMargin &&
            viewport.y > onScreenMargin && viewport.y < 1f - onScreenMargin)
        {
            return false;
        }

        Rect rect = rootRect.rect;
        Vector2 direction = new Vector2(
            (viewport.x - 0.5f) * rect.width,
            (viewport.y - 0.5f) * rect.height);

        // WorldToViewportPoint membalik x/y untuk objek di belakang kamera.
        if (viewport.z < 0f)
            direction = -direction;

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.right;

        float halfWidth = Mathf.Max(1f, rect.width * 0.5f - edgePadding);
        float halfHeight = Mathf.Max(1f, rect.height * 0.5f - edgePadding);

        float scale = Mathf.Min(
            halfWidth / Mathf.Max(Mathf.Abs(direction.x), 0.0001f),
            halfHeight / Mathf.Max(Mathf.Abs(direction.y), 0.0001f));

        edgePosition = new Vector2(
            Mathf.Clamp(direction.x * scale, -halfWidth, halfWidth),
            Mathf.Clamp(direction.y * scale, -halfHeight, halfHeight));

        arrowAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        return true;
    }

    private void ApplyPosition(Vector2 edgePosition, float arrowAngle)
    {
        float t = 1f - Mathf.Exp(-followSmoothness * Time.deltaTime);

        _markerRect.anchoredPosition = Vector2.Lerp(_markerRect.anchoredPosition, edgePosition, t);

        // Panah menghadap granary, tapi sprite warning tetap tegak.
        RectTransform arrowRect = arrowImage.rectTransform;
        arrowRect.localRotation = Quaternion.Euler(0f, 0f, arrowAngle);

        Vector2 outward = new Vector2(
            Mathf.Cos(arrowAngle * Mathf.Deg2Rad),
            Mathf.Sin(arrowAngle * Mathf.Deg2Rad)).normalized * arrowOffset;
        arrowRect.anchoredPosition = Vector2.Lerp(arrowRect.anchoredPosition, outward, t);
    }

    private void UpdateVisualState(bool shouldShow)
    {
        float wave = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
        float scale = 1f + (wave - 0.5f) * 2f * pulseScale;
        float targetAlpha = shouldShow ? 1f - pulseAlphaAmount + wave * pulseAlphaAmount : 0f;

        warningImage.rectTransform.localScale = Vector3.one * scale;
        canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
    }

    private void HideImmediate()
    {
        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
    }

    private Camera ResolveCamera()
    {
        if (_cachedCamera == null)
            _cachedCamera = Camera.main;

        return _cachedCamera;
    }

    private void HandleGranaryDamaged(int amount)
    {
        _lastDamageTime = Time.time;
    }

    private void HandleGranaryDied()
    {
        _lastDamageTime = -1000f;
        HideImmediate();
    }

    private void HandleGranaryHealthChanged(int current, int max)
    {
        // Reset/repair membuat granary dianggap aman lagi.
        if (current >= max)
            _lastDamageTime = -1000f;
    }

    private void Unsubscribe()
    {
        if (_granary == null)
            return;

        _granary.OnDamaged -= HandleGranaryDamaged;
        _granary.OnDied -= HandleGranaryDied;
        _granary.OnHealthChanged -= HandleGranaryHealthChanged;
    }

    private void EnsureVisuals()
    {
        if (rootRect == null)
        {
            var root = new GameObject("ThreatIndicator", typeof(RectTransform), typeof(CanvasGroup));
            root.transform.SetParent(transform, false);

            rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            rootRect.SetAsLastSibling();
        }

        if (canvasGroup == null)
            canvasGroup = rootRect.GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = rootRect.gameObject.AddComponent<CanvasGroup>();

        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        if (_markerRect == null)
        {
            var marker = new GameObject("Marker", typeof(RectTransform));
            marker.transform.SetParent(rootRect, false);

            _markerRect = marker.GetComponent<RectTransform>();
            _markerRect.anchorMin = new Vector2(0.5f, 0.5f);
            _markerRect.anchorMax = new Vector2(0.5f, 0.5f);
            _markerRect.sizeDelta = Vector2.zero;
            _markerRect.anchoredPosition = Vector2.zero;
        }

        if (warningImage == null)
            warningImage = CreateImage("WarningSprite", _markerRect, warningSize, Vector2.zero);

        if (warningSprite == null)
            warningSprite = Resources.Load<Sprite>("UI/ThreatWarning");

        if (warningSprite == null)
            warningSprite = CreateFallbackWarningSprite();

        warningImage.sprite = warningSprite;
        warningImage.preserveAspect = true;
        warningImage.rectTransform.localRotation = Quaternion.identity;

        if (arrowImage == null)
            arrowImage = CreateImage("Arrow", _markerRect, arrowSize, Vector2.right * arrowOffset);

        if (arrowSprite == null)
            arrowSprite = CreateArrowSprite();

        arrowImage.sprite = arrowSprite;
        arrowImage.preserveAspect = false;
    }

    private static Image CreateImage(string name, RectTransform parent, Vector2 size, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);

        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static Sprite CreateArrowSprite()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ThreatIndicatorArrow",
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float halfWidth = (size - 6 - x) * 0.55f;
                bool inside = x >= 6 && x <= size - 6 && Mathf.Abs(y - (size - 1) * 0.5f) <= halfWidth;
                pixels[y * size + x] = inside ? Color.white : Color.clear;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateFallbackWarningSprite()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ThreatIndicatorWarningFallback",
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                bool insideCircle = distance <= 28f;
                bool bar = x >= 29 && x <= 34 && y >= 15 && y <= 39;
                bool dot = x >= 29 && x <= 34 && y >= 8 && y <= 12;

                Color color = Color.clear;
                if (insideCircle)
                    color = new Color(1f, 0.72f, 0.1f, 1f);
                if (bar || dot)
                    color = Color.white;

                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
