using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Manages all game settings with logarithmic volume conversion
/// and PlayerPrefs persistence.
/// </summary>
public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance { get; private set; }

    [Header("UI")]
    [SerializeField] private Canvas _settingsCanvas;
    [SerializeField] private Button _mainMenuButton;
    [SerializeField] private Button _exitButton;
    [SerializeField] private GameObject _menuButtonSection;
    [SerializeField] private string _mainMenuSceneName = "MainMenu";

    [Header("Audio Mixer")]
    [SerializeField] private AudioMixer _audioMixer;
    [SerializeField] private string _musicVolumeParam = "MusicVolume";
    [SerializeField] private string _sfxVolumeParam = "SFXVolume";

    // PlayerPrefs keys
    private const string KeyMusic = "musicVolume";
    private const string KeySFX = "sfxVolume";
    private const string KeyFullscreen = "isFullscreen";
    private const string KeyShake = "cameraShake";

    // Default values
    private const float DefaultVolume = 1f;
    private const bool DefaultFullscreen = true;
    private const bool DefaultShake = true;

    // Keep the persistent settings UI above scene-local gameplay canvases.
    private const int SettingsSortingOrder = 100;

    // Current values
    public float MusicVolume { get; private set; }
    public float SFXVolume { get; private set; }
    public bool IsFullscreen { get; private set; }
    public bool ShakeEnabled { get; private set; }

    /// <summary>
    /// Canvas that hosts the persistent settings UI.
    /// Falls back to a child Canvas when the serialized reference is missing.
    /// </summary>
    public Canvas SettingsCanvas =>
        _settingsCanvas != null ? _settingsCanvas : GetComponentInChildren<Canvas>(true);

    /// <summary>
    /// Root GameObject of the persistent settings UI.
    /// Kept alive with this manager so every scene uses the same panel.
    /// </summary>
    public GameObject SettingsPanel
    {
        get
        {
            SettingsUI settingsUI = GetComponentInChildren<SettingsUI>(true);
            return settingsUI != null ? settingsUI.gameObject : null;
        }
    }

    /// <summary>
    /// Keeps the persistent settings UI above scene-local canvases.
    /// Overlay canvases with the same sorting order are drawn in creation order,
    /// so the canvas created in MainMenu ends up behind the Gameplay UI.
    /// </summary>
    public void BringSettingsToFront()
    {
        Canvas canvas = SettingsCanvas;
        if (canvas == null) return;

        canvas.overrideSorting = true;
        canvas.sortingOrder = SettingsSortingOrder;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BringSettingsToFront();

        if (_mainMenuButton != null) _mainMenuButton.onClick.AddListener(ExitToMainMenu);
        if (_exitButton != null) _exitButton.onClick.AddListener(AbortNight);
    }

    private void OnDestroy()
    {
        if (_mainMenuButton != null) _mainMenuButton.onClick.RemoveListener(ExitToMainMenu);
        if (_exitButton != null) _exitButton.onClick.RemoveListener(AbortNight);
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // Check if settings exist, otherwise initialize with defaults
        if (PlayerPrefs.HasKey(KeyMusic))
        {
            LoadSettings();
        }
        else
        {
            SetDefaultSettings();
        }
    }

    /// <summary>
    /// Shows the "Menu Button" section only while the settings panel is opened from gameplay.
    /// Inside gameplay, the Main Menu button is used during the day and the Exit button
    /// is used while a night is running.
    /// </summary>
    public void RefreshMenuButtonVisibility()
    {
        bool isMainMenu = SceneManager.GetActiveScene().name == _mainMenuSceneName;

        if (_menuButtonSection != null)
            _menuButtonSection.SetActive(!isMainMenu);

        if (isMainMenu) return;

        bool isNight = GameManager.Instance != null &&
                       GameManager.Instance.gameState == GameState.Combat;

        if (_exitButton != null)
            _exitButton.gameObject.SetActive(isNight);

        if (_mainMenuButton != null)
            _mainMenuButton.gameObject.SetActive(!isNight);
    }

    /// <summary>
    /// Closes the settings panel and aborts the running night.
    /// The player returns to the day phase of the same run instead of the MainMenu scene.
    /// </summary>
    public void AbortNight()
    {
        SaveAllSettings();

        GameObject panel = SettingsPanel;
        if (panel != null && panel.activeSelf)
            panel.SetActive(false);

        Time.timeScale = 1f;
        MainMenuUI.Instance?.OnSettingsClosed();
        PlayerUI.Instance?.PauseMenu?.OnSettingsClosed();

        GameManager.Instance?.AbortNight();
    }

    /// <summary>
    /// Saves the run and returns to the MainMenu scene.
    /// </summary>
    public void ExitToMainMenu()
    {
        SaveAllSettings();
        SaveDataCollector.CollectAndSave();

        GameObject panel = SettingsPanel;
        if (panel != null && panel.activeSelf)
            panel.SetActive(false);

        Time.timeScale = 1f;
        SceneManager.LoadScene(_mainMenuSceneName);
    }

    /// <summary>
    /// Loads all settings from PlayerPrefs and applies them.
    /// </summary>
    private void LoadSettings()
    {
        MusicVolume = PlayerPrefs.GetFloat(KeyMusic, DefaultVolume);
        SFXVolume = PlayerPrefs.GetFloat(KeySFX, DefaultVolume);
        IsFullscreen = PlayerPrefs.GetInt(KeyFullscreen, DefaultFullscreen ? 1 : 0) == 1;
        ShakeEnabled = PlayerPrefs.GetInt(KeyShake, DefaultShake ? 1 : 0) == 1;

        ApplyAllSettings();
    }

    /// <summary>
    /// Sets default values and saves them to PlayerPrefs.
    /// </summary>
    private void SetDefaultSettings()
    {
        MusicVolume = DefaultVolume;
        SFXVolume = DefaultVolume;
        IsFullscreen = DefaultFullscreen;
        ShakeEnabled = DefaultShake;

        SaveAllSettings();
        ApplyAllSettings();
    }

    /// <summary>
    /// Applies all current settings to their respective systems.
    /// </summary>
    private void ApplyAllSettings()
    {
        ApplyMusicVolume();
        ApplySFXVolume();
        ApplyFullscreen();
        ApplyShake();
    }

    /// <summary>
    /// Saves all current settings to PlayerPrefs.
    /// </summary>
    public void SaveAllSettings()
    {
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
        PlayerPrefs.SetFloat(KeySFX, SFXVolume);
        PlayerPrefs.SetInt(KeyFullscreen, IsFullscreen ? 1 : 0);
        PlayerPrefs.SetInt(KeyShake, ShakeEnabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    // ── Music Volume ──────────────────────────────────────────────────

    /// <summary>
    /// Sets music volume from slider (linear 0-1) and applies to AudioMixer (logarithmic).
    /// </summary>
    public void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        ApplyMusicVolume();
        PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
    }

    /// <summary>
    /// Applies current MusicVolume to AudioMixer using logarithmic conversion.
    /// </summary>
    private void ApplyMusicVolume()
    {
        if (_audioMixer == null) return;
        _audioMixer.SetFloat(_musicVolumeParam, LinearToLogarithmic(MusicVolume));
    }

    // ── SFX Volume ────────────────────────────────────────────────────

    /// <summary>
    /// Sets SFX volume from slider (linear 0-1) and applies to AudioMixer (logarithmic).
    /// </summary>
    public void SetSFXVolume(float value)
    {
        SFXVolume = Mathf.Clamp01(value);
        ApplySFXVolume();
        PlayerPrefs.SetFloat(KeySFX, SFXVolume);
    }

    /// <summary>
    /// Applies current SFXVolume to AudioMixer using logarithmic conversion.
    /// </summary>
    private void ApplySFXVolume()
    {
        if (_audioMixer == null) return;
        _audioMixer.SetFloat(_sfxVolumeParam, LinearToLogarithmic(SFXVolume));
    }

    // ── Fullscreen ────────────────────────────────────────────────────

    /// <summary>
    /// Sets fullscreen mode and saves to PlayerPrefs.
    /// </summary>
    public void SetFullscreen(bool fullscreen)
    {
        IsFullscreen = fullscreen;
        ApplyFullscreen();
        PlayerPrefs.SetInt(KeyFullscreen, IsFullscreen ? 1 : 0);
    }

    /// <summary>
    /// Applies current fullscreen setting to Screen.
    /// </summary>
    private void ApplyFullscreen()
    {
        Screen.fullScreenMode = IsFullscreen
            ? FullScreenMode.FullScreenWindow
            : FullScreenMode.Windowed;
    }

    // ── Camera Shake ──────────────────────────────────────────────────

    /// <summary>
    /// Sets camera shake enabled state and saves to PlayerPrefs.
    /// </summary>
    public void SetShake(bool enabled)
    {
        ShakeEnabled = enabled;
        ApplyShake();
        PlayerPrefs.SetInt(KeyShake, ShakeEnabled ? 1 : 0);
    }

    /// <summary>
    /// Applies current shake setting to CameraEffectsManager.
    /// </summary>
    private void ApplyShake()
    {
        if (CameraEffectsManager.Instance != null)
        {
            CameraEffectsManager.Instance.SetShakeEnabled(ShakeEnabled);
        }
    }

    // ── Conversion Helpers ────────────────────────────────────────────

    /// <summary>
    /// Converts linear volume (0-1) to logarithmic decibel value for AudioMixer.
    /// Returns -80 dB for values near zero (effectively silent).
    /// </summary>
    private static float LinearToLogarithmic(float linear)
    {
        // Prevent log(0) which would cause -Infinity
        if (linear <= 0.0001f)
        {
            return -80f;
        }

        return Mathf.Log10(linear) * 20f;
    }
}