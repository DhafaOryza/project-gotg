using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewRegistryData", menuName = "System/Registry/New Registry")]
public class Registry : ScriptableObject
{
    [Header("Enemies")]
    public List<EnemyDataSO> Enemies = new List<EnemyDataSO>();

    [Header("Weapons")]
    public List<WeaponDataSO> Weapons = new List<WeaponDataSO>();

    [Header("Items")]
    public List<ItemDataSO> Items = new List<ItemDataSO>();

    [Header("Waves")]
    public List<NightWaveDataSO> NightWaves = new List<NightWaveDataSO>();
}
