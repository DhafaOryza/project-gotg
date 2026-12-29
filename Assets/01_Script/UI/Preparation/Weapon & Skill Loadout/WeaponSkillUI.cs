using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponSkillUI : MonoBehaviour
{
    [SerializeField] private Image _skillIcon;
    [SerializeField] private TextMeshProUGUI _skillName;
    [SerializeField] private TextMeshProUGUI _skillCooldown;
    [SerializeField] private KeySignMappingUI _keySign;

    public void OnChangeSkill(WeaponSkillDataSO skill)
    {
        gameObject.SetActive(skill != null);
        if (skill == null)
            return;

        if (_skillIcon != null)
        {
            _skillIcon.sprite = skill.icon;
            _skillIcon.enabled = skill.icon != null;
        }

        if (_skillName != null)
            _skillName.text = !string.IsNullOrWhiteSpace(skill.skillId) ? skill.skillId : skill.name;

        if (_skillCooldown != null)
            _skillCooldown.text = $"{skill.cooldown:0.##}s";
    }

    public void SetKeySkill(int slot)
    {
        var playerController = GameManager.Instance?.playerController;

        _keySign.UpdateMapping(
            playerController.IsUsingController,
            playerController.GetSkillKeyCode(slot)
            );
    }
}
