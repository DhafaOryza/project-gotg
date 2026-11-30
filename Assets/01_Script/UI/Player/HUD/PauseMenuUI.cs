using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Controls the in-game Settings panel opened from the HUD pause button.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public static PauseMenuUI Instance { get; private set; }

    [Header("References")]
    [SerializeField] private GameObject _settingsPanel;
    [SerializeField] private Button _pausedButton;
    [SerializeField] private Button _exitButton;
    [SerializeField] private PlayerUI _playerUI;
    [SerializeField] private string _mainMenuSceneName = "MainMenu";

    private float _previousTimeScale = 1f;
    private bool _isInitialized;

    public bool IsOpen => _settingsPanel != null && _settingsPanel.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (_isInitialized)
        {
            if (_pausedButton != null) _pausedButton.onClick.RemoveListener(OpenSettings);
            if (_exitButton != null) _exitButton.onClick.RemoveListener(ExitToMainMenu);
        }

        if (IsOpen) Time.timeScale = _previousTimeScale;
    }

    /// <summary>
    /// Connects this pause menu to PlayerUI and binds the pause button in code.
    /// </summary>
    public void Initialize(PlayerUI playerUI)
    {
        if (_isInitialized) return;
    
        _playerUI = playerUI;
    
        if (_pausedButton == null) _pausedButton = GetComponent<Button>();
        if (_pausedButton == null)
        {
            Debug.LogError("[PauseMenuUI] Pause button is not assigned.", this);
            return;
        }
    
        _pausedButton.onClick.AddListener(OpenSettings);
        if (_exitButton != null) _exitButton.onClick.AddListener(ExitToMainMenu);
    
        _isInitialized = true;
    }

    /// <summary>
    /// Opens the Settings panel and switches input to UI mode.
    /// </summary>
    public void OpenSettings()
    {
        if (_settingsPanel == null)
        {
            Debug.LogWarning("[PauseMenuUI] Settings panel is not assigned.", this);
            return;
        }

        if (IsOpen) return;

        _previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        // SettingsUI.OnEnable refreshes values and focuses its first button.
        _settingsPanel.SetActive(true);
        _playerUI?.SetInputMode(true);
    }

    /// <summary>
    /// Closes the Settings panel and resumes gameplay.
    /// </summary>
    public void CloseSettings()
    {
        if (!IsOpen) return;

        SettingsData.Instance?.SaveAllSettings();
        _settingsPanel.SetActive(false);
        ResumeGame();
    }

    /// <summary>
    /// Resumes gameplay after SettingsUI closes the panel through its Back button.
    /// </summary>
    public void OnSettingsClosed()
    {
        ResumeGame();
    }

    /// <summary>
    /// Saves the run and returns to the MainMenu scene.
    /// </summary>
    public void ExitToMainMenu()
    {
        SettingsData.Instance?.SaveAllSettings();
        SaveManager.Instance?.Save();

        Time.timeScale = _previousTimeScale;
        SceneManager.LoadScene(_mainMenuSceneName);
    }

    private void ResumeGame()
    {
        Time.timeScale = _previousTimeScale;
        _playerUI?.SetInputMode(false);

        if (_pausedButton != null)
            _playerUI?.SetSelectedObject(_pausedButton);
        else
            EventSystem.current?.SetSelectedGameObject(null);
    }
}
