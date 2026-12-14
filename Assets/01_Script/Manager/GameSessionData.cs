using System;
using System.Collections.Generic;
using UnityEngine;

public class GameSessionData : MonoBehaviour
{
    public static GameSessionData Instance { get; set; }

    /// <summary>Sisa stok shop yang bertahan sampai hari berganti.</summary>
    public ShopSessionData ShopSession { get; } = new ShopSessionData();

    [Header("Data Whole Game")]
    public List<EnemyDataSO> enemies = new List<EnemyDataSO>();
    public List<SkillDataSO> skills = new List<SkillDataSO>();
    public List<ItemDataSO> items = new List<ItemDataSO>();
    public List<NightWaveDataSO> nightwaves = new List<NightWaveDataSO>();

    [Header("Registry Data")]
    public Registry registryData;

    private readonly Dictionary<string, SkillRuntimeData> skillRuntimeById =
        new Dictionary<string, SkillRuntimeData>();

    public bool IsSkillRuntimeInitialized { get; private set; }

    /// <summary>Raised when a skill's runtime progression changes (purchase/level).</summary>
    public event Action<SkillDataSO> OnSkillRuntimeChanged;

    /// <summary>Raised after the whole runtime state is reset/reapplied.</summary>
    public event Action OnSkillRuntimesRebuilt;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        GetDataRegistry();
        ResetSkillStatesToDefault();
    }

    public static GameSessionData GetOrCreate()
    {
        if (Instance != null) return Instance;

        var existing = UnityEngine.Object.FindAnyObjectByType<GameSessionData>();
        if (existing != null)
        {
            if (Instance == null) Instance = existing;
            return existing;
        }

        var go = new GameObject("GameSessionData [Auto]");
        var gsd = go.AddComponent<GameSessionData>();

        return gsd;
    }

    private void GetDataRegistry()
    {
        var data = Resources.Load<Registry>("Registry");
        if (data == null)
        {
            return;
        }

        registryData = data;

        enemies = data.Enemies;
        skills = data.Skills;
        items = data.Items;
        nightwaves = data.NightWaves;
    }

    #region Skill runtime state

    public void ResetSkillStatesToDefault()
    {
        skillRuntimeById.Clear();

        if (skills != null)
        {
            foreach (var skill in skills)
            {
                if (skill == null) continue;

                string id = SkillRuntimeData.GetSkillId(skill);
                if (string.IsNullOrWhiteSpace(id)) continue;

                skillRuntimeById[id] = new SkillRuntimeData(skill);
            }
        }

        IsSkillRuntimeInitialized = true;
        OnSkillRuntimesRebuilt?.Invoke();
    }

    public void ApplySavedSkillState(
        IReadOnlyList<string> ids,
        IReadOnlyList<int> levels,
        IReadOnlyList<bool> purchased,
        IReadOnlyList<float> cooldownRemaining,
        IReadOnlyList<float> cooldownTotal)
    {
        if (ids == null || ids.Count == 0)
        {
            ResetSkillStatesToDefault();
            return;
        }

        if (!IsSkillRuntimeInitialized) ResetSkillStatesToDefault();

        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            if (string.IsNullOrWhiteSpace(id)) continue;

            SkillRuntimeData runtime;
            if (!skillRuntimeById.TryGetValue(id, out runtime) || runtime == null) continue;

            runtime.ApplySaved(
                GetAt(levels, i, runtime.CurrentLevel),
                GetAt(purchased, i, runtime.IsPurchased),
                GetAt(cooldownRemaining, i, 0f),
                GetAt(cooldownTotal, i, 0f));
        }

        OnSkillRuntimesRebuilt?.Invoke();
    }

    public SkillRuntimeData GetSkillRuntime(SkillDataSO skill)
    {
        return GetSkillRuntime(SkillRuntimeData.GetSkillId(skill));
    }

    public SkillRuntimeData GetSkillRuntime(string skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId)) return null;

        SkillRuntimeData runtime;
        return skillRuntimeById.TryGetValue(skillId, out runtime) ? runtime : null;
    }

    public bool IsSkillPurchased(SkillDataSO skill)
    {
        var runtime = GetSkillRuntime(skill);
        if (runtime != null) return runtime.IsPurchased;
        return skill != null && !skill.locked;
    }

    public int GetSkillLevel(SkillDataSO skill)
    {
        var runtime = GetSkillRuntime(skill);
        if (runtime != null) return runtime.CurrentLevel;
        return skill != null ? Mathf.Clamp(skill.currentLevel, 1, Mathf.Max(1, skill.maxLevel)) : 1;
    }

    public float GetSkillCooldownRemaining(SkillDataSO skill)
    {
        var runtime = GetSkillRuntime(skill);
        if (runtime != null) return runtime.RemainingCooldown;
        return skill != null ? 0f : 0f;
    }

    public float GetSkillCooldownTotal(SkillDataSO skill)
    {
        var runtime = GetSkillRuntime(skill);
        if (runtime != null) return runtime.TotalCooldown;
        return skill != null ? Mathf.Max(0f, skill.cooldown) : 0f;
    }

    public bool Purchase(string skillId)
    {
        var runtime = GetSkillRuntime(skillId);
        if (runtime == null || runtime.IsPurchased) return false;

        runtime.Purchase();
        NotifyRuntimeChanged(runtime);
        SaveDataCollector.CollectAndSave();
        return true;
    }

    public bool LevelUpSkill(string skillId)
    {
        var runtime = GetSkillRuntime(skillId);
        if (runtime == null || !runtime.LevelUp()) return false;

        NotifyRuntimeChanged(runtime);
        SaveDataCollector.CollectAndSave();
        return true;
    }

    public void StartSkillCooldown(string skillId, float duration)
    {
        var runtime = GetSkillRuntime(skillId);
        if (runtime == null) return;

        runtime.StartCooldown(duration);
    }

    public void UpdateAllCooldowns(float deltaTime)
    {
        foreach (var pair in skillRuntimeById)
        {
            if (pair.Value != null) pair.Value.UpdateCooldown(deltaTime);
        }
    }

private void NotifyRuntimeChanged(SkillRuntimeData runtime)
    {
        if (runtime == null) return;

        OnSkillRuntimeChanged?.Invoke(runtime.skilldata);
        if (runtime.IsPurchased) SkillDataSO.NotifyPurchased(runtime.skilldata);
    }

    private static T GetAt<T>(IReadOnlyList<T> source, int index, T fallback)
    {
        if (source == null || index < 0 || index >= source.Count) return fallback;
        return source[index];
    }

    #endregion


void Update()
    {
        UpdateAllCooldowns(Time.deltaTime);
    }
}