using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Controls the in-game Settings panel opened from the HUD pause button.
/// PlayerUI owns this component and connects it through Initialize.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject _settingsPanel;
    [SerializeField] private Button _pausedButton;
    [SerializeField] private PlayerUI _playerUI;

    private float _previousTimeScale = 1f;
    private bool _isInitialized;

    public bool IsOpen => SettingsPanel != null && SettingsPanel.activeInHierarchy;

    private PlayerUI UI => _playerUI != null ? _playerUI : PlayerUI.Instance;

    /// <summary>
    /// Resolves the settings panel from the persistent SettingsManager first so
    /// the reference stays valid when this scene's duplicate manager is destroyed.
    /// </summary>
    private GameObject SettingsPanel
    {
        get
        {
            SettingsManager manager = SettingsManager.Instance;
            if (manager != null && manager.SettingsPanel != null)
                return manager.SettingsPanel;

            return _settingsPanel;
        }
    }

    private void OnDestroy()
    {
        if (_isInitialized)
        {
            if (_pausedButton != null) _pausedButton.onClick.RemoveListener(OpenSettings);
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

        _isInitialized = true;
    }

    public void OpenFromKeyboard()
    {
        if (IsOpen || SettingsPanel == null) return;
        if (_playerUI != null && (_playerUI.IsUIInputActive || _playerUI.IsAnyRolePanelOpen()))
            return;
    
        OpenSettings();
    }

    /// <summary>
    /// Opens the Settings panel and switches input to UI mode.
    /// </summary>
    public void OpenSettings()
    {
        GameObject panel = SettingsPanel;
        if (panel == null)
        {
            Debug.LogWarning("[PauseMenuUI] Settings panel could not be resolved.", this);
            return;
        }

        if (panel.activeInHierarchy) return;

        _previousTimeScale = Time.timeScale == 0f ? 1f : Time.timeScale;
        Time.timeScale = 0f;

        // The panel can live under a canvas that started inactive in this scene.
        Canvas canvas = SettingsManager.Instance?.SettingsCanvas;
        if (canvas != null && !canvas.gameObject.activeSelf)
            canvas.gameObject.SetActive(true);

        // SettingsUI.OnEnable refreshes values and focuses its first button.
        if (!panel.activeSelf) panel.SetActive(true);
        UI?.SetInputMode(true);
    }

    /// <summary>
    /// Closes the Settings panel and resumes gameplay.
    /// </summary>
    public void CloseSettings()
    {
        SettingsManager.Instance?.SaveAllSettings();

        GameObject panel = SettingsPanel;
        if (panel != null && panel.activeSelf)
            panel.SetActive(false);

        ResumeGame();
    }

    /// <summary>
    /// Resumes gameplay after SettingsUI closes the panel through its Back button.
    /// </summary>
    public void OnSettingsClosed()
    {
        ResumeGame();
    }

    private void ResumeGame()
    {
        Time.timeScale = 1f;
        UI?.SetInputMode(false);

        if (_pausedButton != null)
            UI?.SetSelectedObject(_pausedButton);
        else
            EventSystem.current?.SetSelectedGameObject(null);
    }
}