using UnityEngine;

[System.Serializable]
public class SkillRuntimeData
{
    public WeaponSkillDataSO skillData;
    public float RemainingCooldown { get; private set; }
    public bool isOnCooldown => RemainingCooldown > 0f;

    public SkillRuntimeData(WeaponSkillDataSO data)
    {
        skillData = data;
    }

    public void UpdateCooldown(float deltaTime)
    {
        if (RemainingCooldown <= 0f) return;
        RemainingCooldown = Mathf.Max(0f, RemainingCooldown - deltaTime);
    }

    public void StartCooldown(float duration)
    {
        RemainingCooldown = Mathf.Max(0f, duration);
    }
}
