using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SkillNodeSlot : MonoBehaviour
{
    [SerializeField] private Image _iconImage;
    [SerializeField] private TextMeshProUGUI _nameText;
    [SerializeField] private TextMeshProUGUI _descriptionText;
    [SerializeField] private TextMeshProUGUI _costText;
    [SerializeField] private Button _slotButton;
    [SerializeField] private GameObject _lockOverlayObject;

    private SkillDataSO _skillData;
    private System.Action<SkillDataSO, SkillNodeSlot> _onSelectedCallback;

    public SkillDataSO SkillData => _skillData;

    /// <summary>
    /// Sets up the skill slot UI components and visual state.
    /// </summary>
    public void SetupSlot(SkillDataSO skillData, System.Action<SkillDataSO, SkillNodeSlot> onSelected)
    {
        _skillData = skillData;
        _onSelectedCallback = onSelected;

        if (_iconImage != null)
            _iconImage.sprite = skillData.icon;

        if (_nameText != null)
            _nameText.text = skillData.displayName;

        if (_descriptionText != null)
            _descriptionText.text = skillData.description;

        if (_costText != null)
            _costText.text = $"{skillData.price}";

        UpdateLockVisual(!IsPurchased(skillData));
        RefreshButtonState();

        if (_slotButton != null)
        {
            _slotButton.onClick.RemoveAllListeners();
            _slotButton.onClick.AddListener(() => _onSelectedCallback?.Invoke(_skillData, this));
        }
    }

    /// <summary>
    /// Refreshes the button interactability and purchased overlay based on current state.
    /// Call this after a purchase or currency change.
    /// </summary>
    public void Refresh()
    {
        if (_skillData == null) return;

        UpdateLockVisual(!IsPurchased(_skillData));
        RefreshButtonState();
    }

    /// <summary>Shows or hides the lock overlay (visible while the skill is not bought yet).</summary>
    public void UpdateLockVisual(bool locked)
    {
        if (_lockOverlayObject != null)
            _lockOverlayObject.SetActive(locked);
    }

    private void RefreshButtonState()
    {
        if (_slotButton == null || _skillData == null) return;

        // Selecting a slot only shows its details; affordability is handled by the buy button.
        _slotButton.interactable = true;
    }

private bool IsPurchased(SkillDataSO skill)
    {
        if (skill == null) return false;

        var session = GameSessionData.Instance;
        if (session == null) return !skill.locked;

        var runtime = session.GetSkillRuntime(skill);
        return runtime != null ? runtime.IsPurchased : !skill.locked;
    }

}