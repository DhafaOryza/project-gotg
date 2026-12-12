using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Singleton that owns the persistent BGM and SFX audio sources.
/// Lives on the root "Managers" GameObject in the first loaded scene
/// and survives scene changes via DontDestroyOnLoad.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("BGM Source")]
    [SerializeField] private AudioSource _bgmSource;

    [Header("SFX Source")]
    [SerializeField] private AudioSource _sfxSource;

    [Header("MainMenu BGM")]
    [SerializeField] private AudioClip _mainMenuBgmClip;

    [Header("Gameplay BGM")]
    [SerializeField] private AudioClip[] _dayBgmClips;
    [SerializeField] private AudioClip[] _nightBgmClips;

    [Header("Credit BGM")]
    [SerializeField] private AudioClip _creditBgmClip;

    [Header("Fade Settings")]
    [SerializeField] private float _fadeDuration = 1.5f;

    private Coroutine _fadeCoroutine;

    private const string MainMenuSceneName = "MainMenu";
    private const string GameplaySceneName = "Gameplay";
    private const string CreditsSceneName = "Credits";

    /// <summary>
    /// Returns true while the background music is actively playing.
    /// </summary>
    public bool IsBgmPlaying => _bgmSource != null && _bgmSource.isPlaying;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        PlayBgmForScene(SceneManager.GetActiveScene().name);
    }

    #region BGM Functions

    /// <summary>
    /// Plays the BGM assigned to the active scene.
    /// </summary>
    public void PlayBgmForCurrentScene()
    {
        PlayBgmForScene(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayBgmForScene(scene.name);
    }

    private void PlayBgmForScene(string sceneName)
    {
        switch (sceneName)
        {
            case MainMenuSceneName:
                PlayMainMenuBgm();
                break;

            case GameplaySceneName:
                PlayDayBgm();
                break;

            case CreditsSceneName:
                PlayCreditBgm();
                break;

            default:
                Debug.LogWarning($"[AudioManager] No BGM mapping for scene '{sceneName}'.");
                break;
        }
    }

    /// <summary>
    /// Plays the MainMenu BGM.
    /// </summary>
    public void PlayMainMenuBgm()
    {
        if (_mainMenuBgmClip == null)
        {
            Debug.LogWarning("[AudioManager] MainMenu BGM clip is not assigned.");
            return;
        }

        TransitionToClip(_mainMenuBgmClip);
    }

    /// <summary>
    /// Plays the Credits BGM.
    /// </summary>
    public void PlayCreditBgm()
    {
        if (_creditBgmClip == null)
        {
            Debug.LogWarning("[AudioManager] Credits BGM clip is not assigned.");
            return;
        }

        TransitionToClip(_creditBgmClip);
    }

    /// <summary>
    /// Plays a random track from the day playlist with a fade transition.
    /// </summary>
    public void PlayDayBgm()
    {
        PlayBgmFrom(_dayBgmClips);
    }

    /// <summary>
    /// Plays a random track from the night playlist with a fade transition.
    /// </summary>
    public void PlayNightBgm()
    {
        PlayBgmFrom(_nightBgmClips);
    }

    private void PlayBgmFrom(AudioClip[] clips)
    {
        AudioClip newClip = GetRandomClip(clips);
        if (newClip != null)
        {
            TransitionToClip(newClip);
        }
    }

    private static AudioClip GetRandomClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }

    private void TransitionToClip(AudioClip newClip)
    {
        if (_bgmSource == null || newClip == null) return;

        if (_fadeCoroutine != null)
        {
            StopCoroutine(_fadeCoroutine);
        }

        _fadeCoroutine = StartCoroutine(FadeTrackRoutine(newClip));
    }

    private IEnumerator FadeTrackRoutine(AudioClip newClip)
    {
        const float targetVolume = 1f;

        if (_bgmSource.isPlaying)
        {
            float startVolume = _bgmSource.volume;
            float timer = 0f;

            while (timer < _fadeDuration)
            {
                timer += Time.deltaTime;
                _bgmSource.volume = Mathf.Lerp(startVolume, 0f, timer / _fadeDuration);
                yield return null;
            }

            _bgmSource.Stop();
        }

        _bgmSource.clip = newClip;
        _bgmSource.loop = true;
        _bgmSource.Play();

        float fadeTimer = 0f;

        while (fadeTimer < _fadeDuration)
        {
            fadeTimer += Time.deltaTime;
            _bgmSource.volume = Mathf.Lerp(0f, targetVolume, fadeTimer / _fadeDuration);
            yield return null;
        }

        _bgmSource.volume = targetVolume;
        _fadeCoroutine = null;
    }

    #endregion

    #region SFX Functions

    /// <summary>
    /// Plays a non-positional SFX through the configured SFX source.
    /// </summary>
    public void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (clip == null)
        {
            Debug.LogWarning("[AudioManager] SFX clip is not assigned.");
            return;
        }

        if (_sfxSource == null)
        {
            Debug.LogError("[AudioManager] SFX source is not assigned.", this);
            return;
        }

        _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    /// <summary>
    /// Plays a positional SFX through the same AudioMixerGroup as the SFX source.
    /// </summary>
    public void PlaySfxAtPoint(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip == null)
        {
            Debug.LogWarning("[AudioManager] SFX clip is not assigned.");
            return;
        }

        if (_sfxSource == null)
        {
            Debug.LogError("[AudioManager] SFX source is not assigned.", this);
            return;
        }

        GameObject sfxObject = new GameObject($"SFX_{clip.name}");
        sfxObject.transform.position = position;

        AudioSource source = sfxObject.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = _sfxSource.outputAudioMixerGroup;
        source.spatialBlend = 1f;
        source.PlayOneShot(clip, Mathf.Clamp01(volume));

        Destroy(sfxObject, clip.length + 0.1f);
    }

    #endregion
}