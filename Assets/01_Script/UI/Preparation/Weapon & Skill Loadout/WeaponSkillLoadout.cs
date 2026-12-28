using System.Collections.Generic;
using UnityEngine;

public class WeaponSkillLoadout : MonoBehaviour
{
    [SerializeField] private Transform _weaponContainer;
    [SerializeField] private WeaponUI _weaponPrefab;

    private List<WeaponDataSO> unlockedWeapon = new List<WeaponDataSO>();

    void OnEnable()
    {
        
    }

    public void Initialize()
    {
        var weaponDatas = GameSessionData.GetOrCreate().weapons;
        foreach (WeaponDataSO weapon in weaponDatas)
        {
            if (weapon.isLocked == false)
            {
                unlockedWeapon.Add(weapon);
            }
        }

        DrawUnlockedWeapon();
    }

    private void DrawUnlockedWeapon()
    {
        if (unlockedWeapon.Count >= 0)
        {
            // Clear Container
            foreach (GameObject weaponUI in _weaponContainer)
            {
                Destroy(weaponUI);
            }

            // Spawn New UI
            for (int i = 0; i < unlockedWeapon.Count; i++)
            {
                Instantiate(_weaponPrefab, _weaponContainer);
                // Initiate Weapon UI
                
            }
        }
    }
}
