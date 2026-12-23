using UnityEngine;

/// <summary>
/// Legacy adapter; kept for scene/prefab compatibility. Scout spawning now uses LevelSpawnerManager.
/// </summary>
public class PoolSpawnAdapter : MonoBehaviour
{
    [SerializeField] PoolManager pool;

    void Awake()
    {
        if (pool == null)
            pool = GetComponent<PoolManager>();
    }

    public GameObject Spawn(PoolIdSO poolId, Vector3 position, Quaternion rotation)
    {
        return pool != null ? pool.Spawn(poolId, position, rotation) : null;
    }
}