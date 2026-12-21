using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Goblin spesial. Menyerang player dan selalu mengutamakan player sebagai target.
/// Jumlah, jeda, radius, dan pool minion dibaca dari EnemyDataSO.
/// Jeda akhir = scoutSummonInterval * skillCooldownMultiplier.
/// Gelombang baru hanya keluar kalau batch sebelumnya sudah habis.
/// </summary>
public class ScoutGoblin : EnemySpecialBaseEntity
{
    readonly List<EnemyBaseEntity> _batch = new List<EnemyBaseEntity>(10);
    readonly Dictionary<EnemyBaseEntity, Action> _onDied = new Dictionary<EnemyBaseEntity, Action>();

    IPoolSpawn _pool;
    float _timer;
    float _nextPoolSearch;
    bool _warned;
    bool _warnedType;

    public override bool CanAttackPlayer => true;
    public override bool PrioritizePlayer => true;

    EnemyDataSO Data => entityData as EnemyDataSO;

    internal override void TickSpawn()
    {
        if (IsDead) return;

        PruneBatch();

        EnemyDataSO data = Data;
        if (data == null)
        {
            WarnOnce($"[{name}] entityData harus EnemyDataSO.");
            return;
        }

        if (data.enemyType != EnemyType.Scout && !_warnedType)
        {
            _warnedType = true;
            Debug.LogError($"[{name}] EnemyDataSO bukan tipe Scout. Summon tetap memakai angka di asset itu.");
        }

        float interval = data.scoutSummonInterval * Mathf.Max(0f, data.skillCooldownMultiplier);
        _timer += Time.deltaTime;
        if (_timer < interval) return;
        if (_batch.Count > 0) return;

        if (!SpawnBatch(data)) return;

        // After spawning minions, set the preferred target so the AI can
        // move toward the player or Granary in subsequent frames.
        TickTargeting();

        _timer = 0f;
    }

    protected override void PerformAttack()
    {
        // The scout attacks the player or Granary directly instead of only
        // summoning minions. Minion spawn still happens periodically via
        // TickSpawn; this is the direct attack once in range.
        DealDamageToTarget();
    }

    void PruneBatch()
    {
        for (int i = _batch.Count - 1; i >= 0; i--)
        {
            EnemyBaseEntity goblin = _batch[i];
            if (goblin == null || goblin.IsDead || !goblin.gameObject.activeInHierarchy)
                Forget(goblin);
        }
    }

    bool SpawnBatch(EnemyDataSO data)
    {
        if (data.scoutSummonCount <= 0)
            return false;

        if (data.scoutSummonPoolId == null)
        {
            WarnOnce($"[{name}] scoutSummonPoolId kosong.");
            return false;
        }

        IPoolSpawn pool = FindPool();
        if (pool == null)
        {
            WarnOnce($"[{name}] Tidak ada IPoolSpawn di scene. Pool manager harus mengimplementasinya.");
            return false;
        }

        int count = data.scoutSummonCount;
        int spawned = 0;
        bool calledPool = false;

        for (int i = 0; i < count; i++)
        {
            Vector3 pos = SpawnPosition(i, count, data.scoutSummonRadius);
            GameObject body = pool.Spawn(data.scoutSummonPoolId, pos, transform.rotation);
            calledPool = true;
            if (body == null) continue;

            EnemyBaseEntity goblin = body.GetComponent<EnemyBaseEntity>();
            if (goblin == null)
                goblin = body.GetComponentInChildren<EnemyBaseEntity>();

            if (goblin == null)
            {
                WarnOnce($"[{name}] Hasil pool tidak punya EnemyBaseEntity.");
                continue;
            }

            if (goblin.GetComponent<EnemySpecialBaseEntity>() != null)
            {
                WarnOnce($"[{name}] Pool scout memunculkan musuh spesial, bukan minion biasa.");
                continue;
            }

            Remember(goblin);
            spawned++;
        }

        return spawned > 0 || calledPool;
    }

    Vector3 SpawnPosition(int index, int count, float radius)
    {
        if (count <= 1 || radius <= 0f)
            return transform.position;

        float t = index / (float)(count - 1);
        float x = Mathf.Lerp(-radius, radius, t);
        return transform.position + new Vector3(x, 0f, 0f);
    }

    void Remember(EnemyBaseEntity goblin)
    {
        if (_onDied.ContainsKey(goblin))
            return;

        _batch.Add(goblin);
        Action handler = () => Forget(goblin);
        _onDied.Add(goblin, handler);
        goblin.OnDied += handler;
    }

    void Forget(EnemyBaseEntity goblin)
    {
        _batch.Remove(goblin);

        if (goblin != null && _onDied.TryGetValue(goblin, out Action handler))
            goblin.OnDied -= handler;

        _onDied.Remove(goblin);
    }

    IPoolSpawn FindPool()
    {
        if (_pool is UnityEngine.Object unityObject && unityObject == null)
            _pool = null;

        if (_pool != null)
            return _pool;

        if (Time.time < _nextPoolSearch)
            return null;

        _nextPoolSearch = Time.time + 1f;

        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IPoolSpawn pool)
            {
                _pool = pool;
                return _pool;
            }
        }

        return null;
    }

    void WarnOnce(string message)
    {
        if (_warned) return;

        _warned = true;
        Debug.LogError(message);
    }
}

public interface IPoolSpawn
{
    GameObject Spawn(PoolIdSO poolId, Vector3 position, Quaternion rotation);
}