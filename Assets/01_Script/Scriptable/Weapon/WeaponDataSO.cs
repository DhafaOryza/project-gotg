using UnityEngine;

public enum WeaponType
{
    Melee,
    Ranged
}

[CreateAssetMenu(fileName = "NewWeaponData", menuName = "Data/Weapon/Weapon Data")]
public class WeaponDataSO : ScriptableObject
{
    public const int SkillSlotCount = 4;

    public bool isLocked = true;

    [Header("Weapon")]
    public WeaponType weaponType; 
    public string weaponId;
    public string displayName;
    [TextArea] public string description;
    [Min(0)] public int baseDamage = 20;
    public Sprite icon;

    [Header("Skills")]
    [Tooltip("The four skills granted by this weapon, in input-slot order.")]
    public WeaponSkillDataSO[] skills = new WeaponSkillDataSO[SkillSlotCount];

    [Header("Weapon Animation Type")]
    [Min(1)] public int weaponVariant;
    public string WeaponName;

    // [Header("Weapon Dashing Configs")]
    // public float range;

    public bool HasFourSkills
    {
        get
        {
            if (skills == null || skills.Length != SkillSlotCount) return false;
            for (int i = 0; i < skills.Length; i++)
                if (skills[i] == null) return false;
            return true;
        }
    }

    public bool HasCompatibleSkills
    {
        get
        {
            if (!HasFourSkills) return false;
            for (int i = 0; i < skills.Length; i++)
            {
                bool isRangeSkill = skills[i] is WeaponSkillRangeDataSO;
                if ((weaponType == WeaponType.Ranged) != isRangeSkill) return false;
            }
            return true;
        }
    }

    private void OnValidate()
    {
        if (skills == null || skills.Length != SkillSlotCount)
        {
            var fixedSkills = new WeaponSkillDataSO[SkillSlotCount];
            if (skills != null)
                System.Array.Copy(skills, fixedSkills, Mathf.Min(skills.Length, fixedSkills.Length));
            skills = fixedSkills;
        }

        if (baseDamage < 0) baseDamage = 0;
        weaponVariant = Mathf.Max(1, weaponVariant);
        if (string.IsNullOrWhiteSpace(weaponId)) weaponId = name;
    }
}
