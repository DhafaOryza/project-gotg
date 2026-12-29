using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeaponUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _weaponName;
    [SerializeField] private Image _weaponIcon;
    [SerializeField] private Button _equipButton;
    [SerializeField] private TextMeshProUGUI _equipedText;

    private event Action OnEquipWeapon;
    private event Action OnChangeWeapon;

    private WeaponDataSO weaponData;

    private void OnEnable()
    {
        if (_equipButton == null)
            _equipButton = GetComponent<Button>();

        if (_equipButton != null)
            _equipButton.onClick.AddListener(OnEquipedWeapon);

        OnEquipWeapon += DrawWeaponUI;

        OnChangeWeapon += DrawWeaponUI;
    }

    private void OnDestroy()
    {
        if (_equipButton != null)
            _equipButton.onClick.RemoveListener(OnEquipedWeapon);

        OnEquipWeapon -= DrawWeaponUI;

        OnChangeWeapon -= DrawWeaponUI;
    }

    void OnValidate()
    {
        if (weaponData != null)
            DrawWeaponUI();
    }

    public void SetWeaponData(WeaponDataSO currentWeapon)
    {
        weaponData = currentWeapon;

        OnChangeWeapon?.Invoke();
    }

    private void DrawWeaponUI()
    {
        if (_weaponName != null)
            _weaponName.text = weaponData != null
                ? (!string.IsNullOrWhiteSpace(weaponData.displayName)
                    ? weaponData.displayName
                    : (!string.IsNullOrWhiteSpace(weaponData.WeaponName) ? weaponData.WeaponName : weaponData.name))
                : string.Empty;

        if (_weaponIcon != null)
        {
            _weaponIcon.sprite = weaponData != null ? weaponData.icon : null;
            _weaponIcon.enabled = weaponData != null && weaponData.icon != null;
        }

        PlayerBaseEntity player = GameManager.Instance?.levelSpawnerManager?.GetCurrentPlayer();
        bool isEquipped = weaponData != null && player != null && player.EquippedWeapon == weaponData;

        if (_equipedText != null)
            _equipedText.text = isEquipped ? "Equipped" : "Equip";

        if (_equipButton != null)
            _equipButton.interactable = weaponData != null && !isEquipped;
    }

    private void OnEquipedWeapon()
    {
        if (weaponData != null && _equipButton != null && _equipButton.interactable)
        {
            PlayerBaseEntity player = GameManager.Instance?.levelSpawnerManager?.GetCurrentPlayer();
            player.EquipWeapon(weaponData);
        }

        OnEquipWeapon?.Invoke();
    }
}
