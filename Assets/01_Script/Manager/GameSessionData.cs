using System.Collections.Generic;
using UnityEngine;

public class GameSessionData : MonoBehaviour
{
    public static GameSessionData Instance { get; private set; }

    public ShopSessionData ShopSession { get; } = new ShopSessionData();
    public List<EnemyDataSO> enemies = new List<EnemyDataSO>();
    public List<WeaponDataSO> weapons = new List<WeaponDataSO>();
    public List<ItemDataSO> items = new List<ItemDataSO>();
    public List<NightWaveDataSO> nightwaves = new List<NightWaveDataSO>();
    public Registry registryData;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        GetDataRegistry();
    }

    public static GameSessionData GetOrCreate()
    {
        if (Instance != null) return Instance;

        GameSessionData existing = FindAnyObjectByType<GameSessionData>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject sessionObject = new GameObject("GameSessionData [Auto]");
        return sessionObject.AddComponent<GameSessionData>();
    }

    private void GetDataRegistry()
    {
        registryData = Resources.Load<Registry>("Registry");
        if (registryData == null) return;

        enemies = registryData.Enemies;
        weapons = registryData.Weapons;
        items = registryData.Items;
        nightwaves = registryData.NightWaves;
    }
}
