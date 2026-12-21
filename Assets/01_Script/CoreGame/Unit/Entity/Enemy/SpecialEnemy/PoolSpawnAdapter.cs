using UnityEngine;

public class PoolSpawnAdapter : MonoBehaviour, IPoolSpawn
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