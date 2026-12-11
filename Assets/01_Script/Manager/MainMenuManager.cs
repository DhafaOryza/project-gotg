using UnityEngine;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private Button _continueButton;
    [SerializeField] private Button _startButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _creditButton;
    [SerializeField] private Button _quitButton;

    [Header("Scenes")]
    [SerializeField] private string _gameSceneName = "Gameplay";
    [SerializeField] private string _creditsSceneName = "Credits";

    private void Awake()
    {
        Initialize();
    }

    private void Start()
    {
        RefreshContinueButton();
    }

    private void OnDestroy()
    {
        if (_continueButton != null) _continueButton.onClick.RemoveListener(OnContinueClicked);
        if (_startButton != null) _startButton.onClick.RemoveListener(OnStartClicked);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OnSettingsClicked);
        if (_creditButton != null) _creditButton.onClick.RemoveListener(OnCreditClicked);
        if (_quitButton != null) _quitButton.onClick.RemoveListener(OnQuitClicked);
    }

    public void Initialize()
    {
        if (_continueButton != null)
        {
            _continueButton.onClick.RemoveListener(OnContinueClicked);
            _continueButton.onClick.AddListener(OnContinueClicked);
        }

        if (_startButton != null)
        {
            _startButton.onClick.RemoveListener(OnStartClicked);
            _startButton.onClick.AddListener(OnStartClicked);
        }

        if (_settingsButton != null)
        {
            _settingsButton.onClick.RemoveListener(OnSettingsClicked);
            _settingsButton.onClick.AddListener(OnSettingsClicked);
        }

        if (_creditButton != null)
        {
            _creditButton.onClick.RemoveListener(OnCreditClicked);
            _creditButton.onClick.AddListener(OnCreditClicked);
        }

        if (_quitButton != null)
        {
            _quitButton.onClick.RemoveListener(OnQuitClicked);
            _quitButton.onClick.AddListener(OnQuitClicked);
        }
    }

    private void RefreshContinueButton()
    {
        bool hasSave = SaveManager.Instance != null && SaveManager.Instance.HasSave;
        if (_continueButton != null)
            _continueButton.gameObject.SetActive(hasSave);
    }

    private void OnContinueClicked()
    {
        string sceneName = SaveManager.Instance?.LastScene;
        if (string.IsNullOrWhiteSpace(sceneName))
            sceneName = _gameSceneName;

        LoadManager.LoadScene(sceneName);
    }

    private void OnStartClicked()
    {
        SaveManager.Instance?.MarkGameStarted(_gameSceneName);
        LoadManager.LoadScene(_gameSceneName);
    }

    private void OnSettingsClicked()
    {
        SettingsManager settingsManager = SettingsManager.Instance;
        if (settingsManager == null) return;

        settingsManager.BringSettingsToFront();
        settingsManager.OpenSettings();
    }

    private void OnCreditClicked()
    {
        LoadManager.LoadScene(_creditsSceneName);
    }

    private void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}