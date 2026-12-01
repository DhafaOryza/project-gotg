using System;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Stores lightweight game progress in a JSON file and persists between scenes.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    private const string SaveFileName = "save.json";
    private const string SaveFolderName = "Saves";
    private const string DefaultSceneName = "Gameplay";

    private SaveData _data;
    private string _savePath;

    public bool HasSave => _data != null && _data.HasStartedGame;
    public string LastScene => _data?.LastScene;
    public string SavedAt => _data?.SavedAt;
    public string SavePath => _savePath;

    [Serializable]
    private class SaveData
    {
        [SerializeField] private bool _hasStartedGame;
        [SerializeField] private string _lastScene;
        [SerializeField] private string _savedAt;

        public bool HasStartedGame => _hasStartedGame;
        public string LastScene => _lastScene;
        public string SavedAt => _savedAt;

        public void MarkStarted(string sceneName)
        {
            _hasStartedGame = true;
            _lastScene = sceneName;
            _savedAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        }

        public void Reset()
        {
            _hasStartedGame = false;
            _lastScene = string.Empty;
            _savedAt = string.Empty;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        _savePath = Path.Combine(Application.persistentDataPath, SaveFolderName, SaveFileName);
        DontDestroyOnLoad(gameObject);
        Load();
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    /// <summary>
    /// Marks that the player entered gameplay from the Start button.
    /// </summary>
    public void MarkGameStarted(string sceneName = DefaultSceneName)
    {
        if (_data == null) _data = new SaveData();

        _data.MarkStarted(sceneName);
        Save();
    }

    /// <summary>
    /// Removes the save file so Continue becomes unavailable again.
    /// </summary>
    public void ClearSave()
    {
        if (File.Exists(_savePath)) File.Delete(_savePath);

        if (_data == null) _data = new SaveData();
        else _data.Reset();
    }

    /// <summary>
    /// Writes the current save data to disk.
    /// </summary>
    public void Save()
    {
        if (_data == null || string.IsNullOrWhiteSpace(_savePath)) return;

        Directory.CreateDirectory(Path.GetDirectoryName(_savePath));
        File.WriteAllText(_savePath, JsonUtility.ToJson(_data, true));
    }

    /// <summary>
    /// Reads the save data from disk and creates an empty save when none exists.
    /// </summary>
    public void Load()
    {
        if (string.IsNullOrWhiteSpace(_savePath)) return;

        if (!File.Exists(_savePath))
        {
            _data = new SaveData();
            return;
        }

        try
        {
            _data = JsonUtility.FromJson<SaveData>(File.ReadAllText(_savePath));
            if (_data == null) _data = new SaveData();
        }
        catch (Exception exception)
        {
            _data = new SaveData();
            Debug.LogWarning($"[SaveManager] Failed to load save file: {exception.Message}");
        }
    }
}
