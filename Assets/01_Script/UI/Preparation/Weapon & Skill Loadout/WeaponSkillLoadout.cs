using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponSkillLoadout : MonoBehaviour
{
    [Header("Components")]
    [SerializeField] private Transform _weaponContainer;
    [SerializeField] private WeaponUI _weaponUI;
    [SerializeField] private Transform _weaponSkillContainer;
    [SerializeField] private List<WeaponSkillUI> _weaponSkillUIs = new List<WeaponSkillUI>();
    [SerializeField] private TextMeshProUGUI _totalWeaponTxt;

    [Header("Select Button")]
    [SerializeField] private Button _previousButton;
    [SerializeField] private Button _nextButton;

    private event Action OnChangeWeapon;

    private readonly List<WeaponDataSO> unlockedWeapons = new List<WeaponDataSO>();
    private int selectedWeaponIndex = -1;

    private void OnEnable()
    {
        Initialize();
    }

    private void OnDisable()
    {
        Deinitialize();
    }

    public void Initialize()
    {
        CacheUIReferences();
        BindNavigationButtons();
        BindWeaponChangeEvent();
        LoadUnlockedWeapons();
        BindKeySkill();

        selectedWeaponIndex = unlockedWeapons.Count > 0 ? 0 : -1;
        StoreWeaponData();
    }

    public void Deinitialize()
    {
        if (_previousButton != null)
            _previousButton.onClick.RemoveListener(OnPreviousChange);

        if (_nextButton != null)
            _nextButton.onClick.RemoveListener(OnNextChange);

        OnChangeWeapon -= StoreWeaponData;
        OnChangeWeapon = null;

        unlockedWeapons.Clear();
        selectedWeaponIndex = -1;

        if (_weaponUI != null)
            _weaponUI.SetWeaponData(null);

        if (_weaponSkillUIs != null)
        {
            foreach (WeaponSkillUI skillUI in _weaponSkillUIs)
            {
                if (skillUI != null)
                    skillUI.OnChangeSkill(null);
            }
        }

        SetWeaponCount();
    }

    public void OnNextChange()
    {
        if (unlockedWeapons.Count <= 1)
            return;

        selectedWeaponIndex = (selectedWeaponIndex + 1) % unlockedWeapons.Count;

        OnChangeWeapon?.Invoke();
    }

    public void OnPreviousChange()
    {
        if (unlockedWeapons.Count <= 1)
            return;

        selectedWeaponIndex = (selectedWeaponIndex - 1 + unlockedWeapons.Count) % unlockedWeapons.Count;

        OnChangeWeapon?.Invoke();
    }

    private void StoreWeaponData()
    {
        WeaponDataSO weapon = selectedWeaponIndex >= 0 && selectedWeaponIndex < unlockedWeapons.Count
            ? unlockedWeapons[selectedWeaponIndex]
            : null;

        if (_weaponUI != null)
            _weaponUI.SetWeaponData(weapon);

        if (_weaponSkillUIs != null)
        {
            for (int i = 0; i < _weaponSkillUIs.Count; i++)
            {
                WeaponSkillUI skillUI = _weaponSkillUIs[i];
                if (skillUI == null)
                    continue;

                WeaponSkillDataSO skill = weapon != null &&
                    weapon.skills != null &&
                    i < weapon.skills.Length
                        ? weapon.skills[i]
                        : null;

                skillUI.OnChangeSkill(skill);
            }
        }

        SetWeaponCount();
    }

    private void SetWeaponCount()
    {
        if (_totalWeaponTxt != null)
            _totalWeaponTxt.text = $"{selectedWeaponIndex + 1}/{unlockedWeapons.Count}";
    }

    private void CacheUIReferences()
    {
        if (_weaponUI == null && _weaponContainer != null)
            _weaponUI = _weaponContainer.GetComponentInChildren<WeaponUI>(true);

        if (_weaponSkillUIs != null && _weaponSkillUIs.Count > 0)
            return;

        _weaponSkillUIs = new List<WeaponSkillUI>();
        if (_weaponSkillContainer == null)
            return;

        foreach (Transform child in _weaponSkillContainer)
        {
            WeaponSkillUI skillUI = child.GetComponent<WeaponSkillUI>();
            if (skillUI != null)
                _weaponSkillUIs.Add(skillUI);
        }
    }

    private void BindNavigationButtons()
    {
        if (_previousButton != null)
        {
            _previousButton.onClick.RemoveListener(OnPreviousChange);
            _previousButton.onClick.AddListener(OnPreviousChange);
        }

        if (_nextButton != null)
        {
            _nextButton.onClick.RemoveListener(OnNextChange);
            _nextButton.onClick.AddListener(OnNextChange);
        }
    }

    private void BindWeaponChangeEvent()
    {
        OnChangeWeapon -= StoreWeaponData;
        OnChangeWeapon += StoreWeaponData;
    }

    private void LoadUnlockedWeapons()
    {
        unlockedWeapons.Clear();

        List<WeaponDataSO> registeredWeapons = GameSessionData.Instance != null
            ? GameSessionData.Instance.weapons
            : null;

        if (registeredWeapons == null)
            return;

        foreach (WeaponDataSO weapon in registeredWeapons)
        {
            if (weapon != null && !weapon.isLocked)
                unlockedWeapons.Add(weapon);
        }
    }

    private void BindKeySkill()
    {
        for (int i = 0; i < _weaponSkillUIs.Count; i++)
        {
            _weaponSkillUIs[i].SetKeySkill(i);
        }
    }
}
