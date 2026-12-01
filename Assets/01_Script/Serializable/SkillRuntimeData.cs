using UnityEngine;
/// <summary>
/// Menyimpan data runtime skill (purchased, level, cooldown) untuk tiap skillId.
/// SkillDataSO tetap dipakai sebagai config statis; nilai di sini yang berubah saat gameplay.
/// </summary>
[System.Serializable]
public class SkillRuntimeData
{
    public SkillDataSO skilldata;
    public string skillId;

    public int CurrentLevel { get; private set; }
    public bool IsPurchased { get; private set; }
    public float RemainingCooldown;
    public float TotalCooldown { get; private set; }

    public bool isOnCooldown => RemainingCooldown > 0f;

    public SkillRuntimeData(SkillDataSO data)
    {
        InitializeFromDefault(data);
    }

    public static string GetSkillId(SkillDataSO data)
    {
        if (data == null) return string.Empty;
        if (!string.IsNullOrWhiteSpace(data.skillId)) return data.skillId;
        return data.name;
    }

    public void InitializeFromDefault(SkillDataSO data)
    {
        skilldata = data;
        skillId = GetSkillId(data);

        int maxLevel = data != null ? Mathf.Max(1, data.maxLevel) : 1;
        CurrentLevel = data != null ? Mathf.Clamp(data.currentLevel, 1, maxLevel) : 1;
        IsPurchased = data != null && !data.locked;
        RemainingCooldown = 0f;
        TotalCooldown = data != null ? Mathf.Max(0f, data.cooldown) : 0f;
    }

    public void ApplySaved(int level, bool purchased, float remainingCooldown, float totalCooldown)
    {
        int maxLevel = skilldata != null ? Mathf.Max(1, skilldata.maxLevel) : Mathf.Max(1, CurrentLevel);
        CurrentLevel = Mathf.Clamp(level, 1, maxLevel);
        IsPurchased = purchased;

        float fallbackTotal = skilldata != null ? Mathf.Max(0f, skilldata.cooldown) : 0f;
        TotalCooldown = totalCooldown > 0f ? totalCooldown : fallbackTotal;
        RemainingCooldown = Mathf.Clamp(remainingCooldown, 0f, TotalCooldown);
    }

    public void Purchase()
    {
        IsPurchased = true;
    }

    public bool LevelUp()
    {
        if (skilldata == null || CurrentLevel >= Mathf.Max(1, skilldata.maxLevel)) return false;
        CurrentLevel++;
        return true;
    }

    public void UpdateCooldown(float deltaTime)
    {
        if (RemainingCooldown <= 0f) return;

        RemainingCooldown -= deltaTime;
        if (RemainingCooldown <= 0f) RemainingCooldown = 0f;
    }

    public void StartCooldown(float duration)
    {
        TotalCooldown = Mathf.Max(0f, duration);
        RemainingCooldown = TotalCooldown;
    }
}