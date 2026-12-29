using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PreparePanel : MonoBehaviour
{
    [Header("References")]
    [Header("Weapon Loadout Panel")]
    [SerializeField] private WeaponSkillLoadout _weaponSkillLoadout;

    [Header("Item Loadout Panel")]
    [SerializeField] private ItemLoadout _itemLoadoutPanel;

    [Header("Button")]
    [SerializeField] private Button btnBack;
    [SerializeField] private Button btnWeaponTab;
    [SerializeField] private Button btnItemTab;

    private void OnEnable()
    {
        Initialize();
        InitializeButton();
    }

    private void OnDisable()
    {
        DeinitializeButton();
    }

    public void Initialize()
    {
        ActivateWeaponSkill();
    }

    private void InitializeButton()
    {
        btnBack.onClick.AddListener(DeactivateSelf);
        btnWeaponTab.onClick.AddListener(ActivateWeaponSkill);
        btnItemTab.onClick.AddListener(ActivateItemsLoadout);
    }

    private void DeinitializeButton()
    {
        btnBack.onClick.RemoveListener(DeactivateSelf);
        btnWeaponTab.onClick.RemoveListener(ActivateWeaponSkill);
        btnItemTab.onClick.RemoveListener(ActivateItemsLoadout);
    }

    #region Public API

    public void ActivateSelf() => gameObject.SetActive(true);

    public void DeactivateSelf() => gameObject.SetActive(false);

    public void ActivateWeaponSkill()
    {
        if (_weaponSkillLoadout != null)
            _weaponSkillLoadout.gameObject.SetActive(true);

        DeactivateItemsLoadout();
    }

    public void DeactivateWeaponSkill()
    {
        if (_weaponSkillLoadout != null)
            _weaponSkillLoadout.gameObject.SetActive(false);
    }

    public void ActivateItemsLoadout()
    {
        if (_itemLoadoutPanel != null)
            _itemLoadoutPanel.gameObject.SetActive(true);

        DeactivateWeaponSkill();
    }

    public void DeactivateItemsLoadout()
    {
        if (_itemLoadoutPanel != null)
            _itemLoadoutPanel.gameObject.SetActive(false);
    }

    #endregion
}
