using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class LoadManager : MonoBehaviour
{
    private const string LoadManagerResourcePath = "[LoadManager]";

    public static LoadManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private CanvasGroup _loadingCanvasGroup;
    [SerializeField] private Image _loadingBarSlider;

    [SerializeField, Min(0f)] private float _fadeDuration = 0.35f;

    private bool _isLoading;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (_loadingCanvasGroup == null)
            _loadingCanvasGroup = GetComponentInChildren<CanvasGroup>(true);

        if (_loadingBarSlider == null)
        {
            Transform sliderTransform = transform.Find("Canvas/Load Bar/Load Bar Slider");
            if (sliderTransform != null)
                _loadingBarSlider = sliderTransform.GetComponent<Image>();
        }

        if (_loadingCanvasGroup != null)
        {
            _loadingCanvasGroup.alpha = 0f;
            _loadingCanvasGroup.interactable = false;
            _loadingCanvasGroup.blocksRaycasts = false;
        }

        if (_loadingBarSlider != null)
            _loadingBarSlider.fillAmount = 0f;
    }

    public static void LoadScene(string sceneName)
    {
        LoadScene(sceneName, null);
    }

    public static void LoadScene(string sceneName, LoadManager loadingScreenPrefab)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("[LoadManager] Cannot load a scene with an empty name.");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[LoadManager] Scene '{sceneName}' is not available in the build.");
            return;
        }

        LoadManager manager = Instance;
        if (manager == null)
        {
            manager = CreateInstance(loadingScreenPrefab);
            if (manager == null) return;
        }

        manager.BeginLoading(sceneName);
    }

    private static LoadManager CreateInstance(LoadManager loadingScreenPrefab)
    {
        if (loadingScreenPrefab != null)
            return Instantiate(loadingScreenPrefab);

        GameObject prefab = Resources.Load<GameObject>(LoadManagerResourcePath);
        if (prefab == null)
        {
            Debug.LogError(
                $"[LoadManager] Prefab '{LoadManagerResourcePath}' was not found in Resources.");
            return null;
        }

        GameObject instance = Instantiate(prefab);
        LoadManager manager = instance.GetComponent<LoadManager>();
        if (manager != null) return manager;

        Debug.LogError(
            $"[LoadManager] Prefab '{LoadManagerResourcePath}' does not contain a LoadManager component.");
        Destroy(instance);
        return null;
    }

    private void BeginLoading(string sceneName)
    {
        if (_isLoading)
        {
            Debug.LogWarning("[LoadManager] A scene load is already in progress.");
            return;
        }

        if (_loadingCanvasGroup == null || _loadingBarSlider == null)
        {
            Debug.LogError("[LoadManager] Loading screen references are missing.");
            _isLoading = false;
            return;
        }

        _isLoading = true;
        DontDestroyOnLoad(gameObject);
        _loadingCanvasGroup.blocksRaycasts = true;
        _loadingBarSlider.fillAmount = 0f;
        StartCoroutine(LoadSceneRoutine(sceneName));
    }

    private IEnumerator LoadSceneRoutine(string sceneName)
    {
        yield return StartCoroutine(FadeCanvasGroup(1f));

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
        {
            Debug.LogError($"[LoadManager] Failed to start loading scene '{sceneName}'.");
            yield return StartCoroutine(FadeCanvasGroup(0f));
            ResetLoadingScreen();
            yield break;
        }

        operation.allowSceneActivation = false;
        while (operation.progress < 0.9f)
        {
            _loadingBarSlider.fillAmount = Mathf.Clamp01(operation.progress / 0.9f);
            yield return null;
        }

        _loadingBarSlider.fillAmount = 1f;
        operation.allowSceneActivation = true;

        yield return new WaitForSeconds(0.5f); 

        while (!operation.isDone)
            yield return null;

        yield return StartCoroutine(FadeCanvasGroup(0f));
        ResetLoadingScreen();
    }

    private IEnumerator FadeCanvasGroup(float targetAlpha)
    {
        float startAlpha = _loadingCanvasGroup.alpha;
        float duration = Mathf.Max(0f, _fadeDuration);
        if (duration == 0f)
        {
            _loadingCanvasGroup.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _loadingCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            yield return null;
        }

        _loadingCanvasGroup.alpha = targetAlpha;
    }

    private void ResetLoadingScreen()
    {
        _loadingCanvasGroup.alpha = 0f;
        _loadingCanvasGroup.interactable = false;
        _loadingCanvasGroup.blocksRaycasts = false;
        _loadingBarSlider.fillAmount = 0f;
        _isLoading = false;
    }
}
