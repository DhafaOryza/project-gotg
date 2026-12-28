using UnityEngine;

public enum PassiveTriggerType
{
    OnTakeDamage,
    OnKillEnemy,
    ConstantBuff
}

[CreateAssetMenu(fileName = "NewPassiveSkill", menuName = "Data/Passive/Passive Skill Data")]
public class SkillPassiveSO : ScriptableObject
{
    [Header("Passive")]
    public string skillId;
    public string displayName;
    [TextArea] public string description;
    public Sprite icon;

    [Header("Passive Configurations")]
    public PassiveTriggerType triggerType;
    public float triggerChance = 100f;
    public float duration = 5f;
    public int effectValue = 5;
}
