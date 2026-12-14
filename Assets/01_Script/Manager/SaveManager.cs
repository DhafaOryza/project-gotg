using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Stores game progress in a JSON file and persists between scenes.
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

    public int GameState => _data?.GameState ?? 0;
    public int NightIndex => _data?.NightIndex ?? 0;
    public int WaveIndex => _data?.WaveIndex ?? 0;

    public int Money => _data?.Money ?? 0;
    public int PlayerHealth => _data?.PlayerHealth ?? 0;
    public int PlayerLevel => _data?.PlayerLevel ?? 1;
    public IReadOnlyList<float> PlayerPosition => _data?.PlayerPosition ?? Array.Empty<float>();

    public IReadOnlyList<string> SkillIds => _data?.SkillIds ?? Array.Empty<string>();
    public IReadOnlyList<int> SkillLevels => _data?.SkillLevels ?? Array.Empty<int>();
    public IReadOnlyList<bool> SkillPurchased => _data?.SkillPurchased ?? Array.Empty<bool>();
    public IReadOnlyList<float> SkillCooldownRemaining => _data?.SkillCooldownRemaining ?? Array.Empty<float>();
    public IReadOnlyList<float> SkillCooldownTotal => _data?.SkillCooldownTotal ?? Array.Empty<float>();
    public IReadOnlyList<string> EquippedSkillIds => _data?.EquippedSkillIds ?? Array.Empty<string>();

    public IReadOnlyList<string> ItemIds => _data?.ItemIds ?? Array.Empty<string>();
    public IReadOnlyList<int> ItemStock => _data?.ItemStock ?? Array.Empty<int>();
    public IReadOnlyList<string> EquippedItemIds => _data?.EquippedItemIds ?? Array.Empty<string>();

    public IReadOnlyList<string> ActiveQuestIds => _data?.ActiveQuestIds ?? Array.Empty<string>();
    public int GranaryHealth => _data?.GranaryHealth ?? 0;

    [Serializable]
    private class SaveData
    {
        [SerializeField] private bool _hasStartedGame;
        [SerializeField] private string _lastScene;
        [SerializeField] private string _savedAt;

        [SerializeField] private int _gameState;
        [SerializeField] private int _nightIndex;
        [SerializeField] private int _waveIndex;

        [SerializeField] private int _money;
        [SerializeField] private int _playerHealth;
        [SerializeField] private int _playerLevel;
        [SerializeField] private float[] _playerPosition;

        [SerializeField] private string[] _skillIds;
        [SerializeField] private int[] _skillLevels;
        [SerializeField] private bool[] _skillPurchased;
        [SerializeField] private float[] _skillCooldownRemaining;
        [SerializeField] private float[] _skillCooldownTotal;
        [SerializeField] private string[] _equippedSkillIds;

        [SerializeField] private string[] _itemIds;
        [SerializeField] private int[] _itemStock;
        [SerializeField] private string[] _equippedItemIds;

        [SerializeField] private string[] _activeQuestIds;
        [SerializeField] private int _granaryHealth;

        public bool HasStartedGame => _hasStartedGame;
        public string LastScene => _lastScene;
        public string SavedAt => _savedAt;

        public int GameState => _gameState;
        public int NightIndex => _nightIndex;
        public int WaveIndex => _waveIndex;

        public int Money => _money;
        public int PlayerHealth => _playerHealth;
        public int PlayerLevel => _playerLevel;
        public float[] PlayerPosition => _playerPosition;

        public string[] SkillIds => _skillIds;
        public int[] SkillLevels => _skillLevels;
        public bool[] SkillPurchased => _skillPurchased;
        public float[] SkillCooldownRemaining => _skillCooldownRemaining;
        public float[] SkillCooldownTotal => _skillCooldownTotal;
        public string[] EquippedSkillIds => _equippedSkillIds;

        public string[] ItemIds => _itemIds;
        public int[] ItemStock => _itemStock;
        public string[] EquippedItemIds => _equippedItemIds;

        public string[] ActiveQuestIds => _activeQuestIds;
        public int GranaryHealth => _granaryHealth;

        public void MarkStarted(string sceneName)
        {
            _hasStartedGame = true;
            _lastScene = sceneName;
            _savedAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            Normalize();
        }

        public void SetLastScene(string sceneName)
        {
            _lastScene = sceneName;
        }

        public void Touch()
        {
            _savedAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        }

        public void SetProgress(int gameState, int nightIndex, int waveIndex)
        {
            _gameState = gameState;
            _nightIndex = nightIndex;
            _waveIndex = waveIndex;
        }

        public void SetPlayer(int health, int level, IReadOnlyList<float> position)
        {
            _playerHealth = health;
            _playerLevel = level;
            _playerPosition = ToArray(position);
        }

        public void SetEconomy(int money)
        {
            _money = money;
        }

        public void SetSkills(
            IReadOnlyList<string> ids,
            IReadOnlyList<int> levels,
            IReadOnlyList<bool> purchased,
            IReadOnlyList<string> equippedIds)
        {
            SetSkills(ids, levels, purchased, null, null, equippedIds);
        }

        public void SetSkills(
            IReadOnlyList<string> ids,
            IReadOnlyList<int> levels,
            IReadOnlyList<bool> purchased,
            IReadOnlyList<float> cooldownRemaining,
            IReadOnlyList<float> cooldownTotal,
            IReadOnlyList<string> equippedIds)
        {
            _skillIds = ToArray(ids);
            _skillLevels = ToArray(levels, _skillIds.Length);
            _skillPurchased = ToArray(purchased, _skillIds.Length);
            _skillCooldownRemaining = ToArray(cooldownRemaining, _skillIds.Length);
            _skillCooldownTotal = ToArray(cooldownTotal, _skillIds.Length);
            _equippedSkillIds = ToArray(equippedIds);
        }

        public void SetItems(
            IReadOnlyList<string> ids,
            IReadOnlyList<int> stock,
            IReadOnlyList<string> equippedIds)
        {
            _itemIds = ToArray(ids);
            _itemStock = ToArray(stock, _itemIds.Length);
            _equippedItemIds = ToArray(equippedIds);
        }

        public void SetQuests(IReadOnlyList<string> ids)
        {
            _activeQuestIds = ToArray(ids);
        }

        public void SetGranary(int health)
        {
            _granaryHealth = health;
        }

        public void Normalize()
        {
            if (_lastScene == null) _lastScene = string.Empty;
            if (_savedAt == null) _savedAt = string.Empty;
            if (_playerPosition == null) _playerPosition = Array.Empty<float>();

            if (_skillIds == null) _skillIds = Array.Empty<string>();
            if (_skillLevels == null) _skillLevels = Array.Empty<int>();
            if (_skillPurchased == null) _skillPurchased = Array.Empty<bool>();
            if (_skillCooldownRemaining == null) _skillCooldownRemaining = Array.Empty<float>();
            if (_skillCooldownTotal == null) _skillCooldownTotal = Array.Empty<float>();
            if (_equippedSkillIds == null) _equippedSkillIds = Array.Empty<string>();

            if (_itemIds == null) _itemIds = Array.Empty<string>();
            if (_itemStock == null) _itemStock = Array.Empty<int>();
            if (_equippedItemIds == null) _equippedItemIds = Array.Empty<string>();

            if (_activeQuestIds == null) _activeQuestIds = Array.Empty<string>();
        }

        public void Reset()
        {
            _hasStartedGame = false;
            _lastScene = string.Empty;
            _savedAt = string.Empty;

            _gameState = 0;
            _nightIndex = 0;
            _waveIndex = 0;

            _money = 0;
            _playerHealth = 0;
            _playerLevel = 1;
            _playerPosition = Array.Empty<float>();

            _skillIds = Array.Empty<string>();
            _skillLevels = Array.Empty<int>();
            _skillPurchased = Array.Empty<bool>();
            _skillCooldownRemaining = Array.Empty<float>();
            _skillCooldownTotal = Array.Empty<float>();
            _equippedSkillIds = Array.Empty<string>();

            _itemIds = Array.Empty<string>();
            _itemStock = Array.Empty<int>();
            _equippedItemIds = Array.Empty<string>();

            _activeQuestIds = Array.Empty<string>();
            _granaryHealth = 0;
        }

        private static string[] ToArray(IReadOnlyList<string> source)
        {
            if (source == null) return Array.Empty<string>();

            var result = new string[source.Count];
            for (var i = 0; i < source.Count; i++) result[i] = source[i];
            return result;
        }

        private static int[] ToArray(IReadOnlyList<int> source, int length)
        {
            var result = new int[length];
            if (source == null) return result;

            var count = Math.Min(source.Count, length);
            for (var i = 0; i < count; i++) result[i] = source[i];
            return result;
        }

        private static float[] ToArray(IReadOnlyList<float> source)
        {
            return ToArray(source, source != null ? source.Count : 0);
        }

private static float[] ToArray(IReadOnlyList<float> source, int length)
        {
            var result = new float[length];
            if (source == null) return result;

            var count = Math.Min(source.Count, length);
            for (var i = 0; i < count; i++) result[i] = source[i];
            return result;
        }

        private static bool[] ToArray(IReadOnlyList<bool> source, int length)
        {
            var result = new bool[length];
            if (source == null) return result;

            var count = Math.Min(source.Count, length);
            for (var i = 0; i < count; i++) result[i] = source[i];
            return result;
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
        ApplySkillStateToRuntime();
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    /// <summary>
    /// Start button: reset all progress and put skill runtime back to SO baseline defaults.
    /// </summary>
    public void MarkGameStarted(string sceneName = DefaultSceneName)
    {
        EnsureData().Reset();
        EnsureData().MarkStarted(sceneName);
        GameSessionData.GetOrCreate().ShopSession.Reset();
        ApplySkillStateToRuntime(true);
        Save();
    }

    public void SetLastScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName)) return;
        EnsureData().SetLastScene(sceneName);
    }

    public void SetProgress(int gameState, int nightIndex, int waveIndex)
    {
        EnsureData().SetProgress(gameState, nightIndex, waveIndex);
    }

    public void SetPlayer(int health, int level, IReadOnlyList<float> position)
    {
        EnsureData().SetPlayer(health, level, position);
    }

    public void SetEconomy(int money)
    {
        EnsureData().SetEconomy(money);
    }

    /// <summary>Backward-compatible signature. Cooldown arrays become empty.</summary>
    public void SetSkills(
        IReadOnlyList<string> ids,
        IReadOnlyList<int> levels,
        IReadOnlyList<bool> purchased,
        IReadOnlyList<string> equippedIds)
    {
        EnsureData().SetSkills(ids, levels, purchased, equippedIds);
    }

    public void SetSkills(
        IReadOnlyList<string> ids,
        IReadOnlyList<int> levels,
        IReadOnlyList<bool> purchased,
        IReadOnlyList<float> cooldownRemaining,
        IReadOnlyList<float> cooldownTotal,
        IReadOnlyList<string> equippedIds)
    {
        EnsureData().SetSkills(ids, levels, purchased, cooldownRemaining, cooldownTotal, equippedIds);
    }

    public void SetItems(
        IReadOnlyList<string> ids,
        IReadOnlyList<int> stock,
        IReadOnlyList<string> equippedIds)
    {
        EnsureData().SetItems(ids, stock, equippedIds);
    }

    public void SetQuests(IReadOnlyList<string> ids)
    {
        EnsureData().SetQuests(ids);
    }

    public void SetGranary(int health)
    {
        EnsureData().SetGranary(health);
    }

    /// <summary>Removes the save file and resets runtime skill state to baseline.</summary>
    public void ClearSave()
    {
        if (File.Exists(_savePath)) File.Delete(_savePath);

        if (_data == null) _data = new SaveData();
        else _data.Reset();

        ApplySkillStateToRuntime(true);
    }

    /// <summary>
    /// Applies the loaded save data to GameSessionData runtime skill states.
    /// Called automatically after Load(); pass useDefaults=true for a new game.
    /// </summary>
    public void ApplySkillStateToRuntime(bool useDefaults = false)
    {
        var session = GameSessionData.GetOrCreate();
        if (session == null) return;

        bool hasSkillSave = HasSave && SkillIds != null && SkillIds.Count > 0;
        if (useDefaults || !hasSkillSave)
        {
            session.ResetSkillStatesToDefault();
            return;
        }

        session.ApplySavedSkillState(
            SkillIds,
            SkillLevels,
            SkillPurchased,
            SkillCooldownRemaining,
            SkillCooldownTotal);
    }

    public void Save()
    {
        if (_data == null || !_data.HasStartedGame || string.IsNullOrWhiteSpace(_savePath)) return;

        _data.Touch();
        _data.Normalize();
        Directory.CreateDirectory(Path.GetDirectoryName(_savePath));
        File.WriteAllText(_savePath, JsonUtility.ToJson(_data, true));
    }

    public void Load()
    {
        if (string.IsNullOrWhiteSpace(_savePath)) return;

        if (!File.Exists(_savePath))
        {
            _data = new SaveData();
            _data.Normalize();
            return;
        }

        try
        {
            _data = JsonUtility.FromJson<SaveData>(File.ReadAllText(_savePath));
            if (_data == null) _data = new SaveData();
            _data.Normalize();
        }
        catch (Exception exception)
        {
            _data = new SaveData();
            _data.Normalize();
            Debug.LogWarning($"[SaveManager] Failed to load save file: {exception.Message}");
        }
    }

    private SaveData EnsureData()
    {
        if (_data == null)
        {
            _data = new SaveData();
            _data.Normalize();
        }

        return _data;
    }
}
