using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Notifikasi transisi wave gaya Plants vs Zombies.
/// Muncul slide-in + fade-in dengan teks:
///   - "Wave (n) dimulai!"   saat wave baru dimulai
///   - "Wave (n) selesai" / "Complete" saat wave selesai dan semua musuh wave itu dikalahkan.
/// Dikontrol oleh PlayerUI saat pergantian wave.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class WaveTransitionUI : MonoBehaviour
{
    [Header("Text")]
    [SerializeField] private TextMeshProUGUI waveText;

    [Header("Background / Panel")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private RectTransform panelRect;

    [Header("Animation")]
    [SerializeField, Min(0f)] private float slideDuration = 0.4f;
    [SerializeField, Min(0f)] private float fadeDuration = 0.3f;
    [SerializeField, Min(0f)] private float holdDuration = 1.5f;

    [Header("Teks")]
    [SerializeField] private string startedFormat = "Wave {0} dimulai!";
    [SerializeField] private string completedFormat = "Wave {0} selesai";
    [SerializeField] private string completedSuffix = "Complete";

    [Header("Slide (nilai positif = geser dari bawah ke atas)")]
    [SerializeField, Min(0f)] private float slideDistance = 120f;

    private CanvasGroup canvasGroup;
    private Vector2 startAnchoredPos;
    private Coroutine showRoutine;
    private bool isInitialized;

    private void Awake()
    {
        Initialize();
        HideImmediate();
    }

    private void OnEnable()
    {
        // Pastikan mulai dalam keadaan tersembunyi saat diaktifkan.
        HideImmediate();
    }

    private void OnDisable()
    {
        if (showRoutine != null)
        {
            StopCoroutine(showRoutine);
            showRoutine = null;
        }
    }

    public void Initialize()
    {
        if (isInitialized) return;

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (panelRect == null)
        {
            // Struktur umum: WaveTransitionUI (root) -> Panel (child)
            Transform panel = transform.Find("Panel");
            panelRect = panel != null ? panel.GetComponent<RectTransform>() : GetComponent<RectTransform>();
        }

        if (waveText == null)
            waveText = GetComponentInChildren<TextMeshProUGUI>(true);

        if (panelRect != null)
            startAnchoredPos = panelRect.anchoredPosition;

        isInitialized = true;
    }

    public void ShowWaveStarted(int waveIndex)
    {
        ShowNotification(string.Format(startedFormat, waveIndex));
    }

    public void ShowWaveCompleted(int waveIndex)
    {
        ShowNotification(string.Format(completedFormat, waveIndex) + "  " + completedSuffix);
    }

    public void ShowNotification(string text)
    {
        Initialize();

        if (waveText != null)
            waveText.text = text;

        if (!gameObject.activeInHierarchy)
            gameObject.SetActive(true);

        if (showRoutine != null)
            StopCoroutine(showRoutine);

        showRoutine = StartCoroutine(ShowRoutine());
    }

    private void HideImmediate()
    {
        Initialize();

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (panelRect != null)
            panelRect.anchoredPosition = startAnchoredPos + new Vector2(0f, -slideDistance);
    }

    private IEnumerator ShowRoutine()
    {
        // Posisi awal di bawah (slide-in).
        if (panelRect != null)
            panelRect.anchoredPosition = startAnchoredPos + new Vector2(0f, -slideDistance);

        // Slide-up + fade-in bersamaan.
        float elapsed = 0f;
        float slideFadeDuration = Mathf.Max(slideDuration, fadeDuration);

        while (elapsed < slideFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / slideFadeDuration);

            if (panelRect != null && slideDuration > 0f)
            {
                float slideT = Mathf.Clamp01(elapsed / slideDuration);
                panelRect.anchoredPosition = Vector2.LerpUnclamped(
                    startAnchoredPos + new Vector2(0f, -slideDistance),
                    startAnchoredPos,
                    slideT);
            }

            if (canvasGroup != null && fadeDuration > 0f)
            {
                float fadeT = Mathf.Clamp01(elapsed / fadeDuration);
                canvasGroup.alpha = fadeT;
            }

            yield return null;
        }

        // Pastikan akhir animasi masuk pas.
        if (panelRect != null)
            panelRect.anchoredPosition = startAnchoredPos;
        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        // Tahan tampilan sebentar.
        yield return new WaitForSecondsRealtime(holdDuration);

        // Fade-out.
        elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            if (canvasGroup != null)
                canvasGroup.alpha = 1f - t;
            yield return null;
        }

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        showRoutine = null;
    }
}
