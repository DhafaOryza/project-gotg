using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Stores the selected weapon and its four fixed skill slots.</summary>
public class SkillsManager : MonoBehaviour
{
    [SerializeField] private WeaponDataSO selectedWeapon;
    
    public WeaponDataSO SelectedWeapon => selectedWeapon;

    private PlayerBaseEntity currentPlayer;

    void OnValidate()
    {
        
    }
}
