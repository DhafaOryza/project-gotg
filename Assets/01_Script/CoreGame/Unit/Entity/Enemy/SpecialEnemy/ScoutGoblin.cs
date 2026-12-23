using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GoblinScout flow:
/// - Spawn from a side spawn point, then move toward Granary and keep a safe distance.
/// - At safe distance, spawn up to 3 regular goblins from the same-side spawn point.
/// - Wait while spawned minions are alive; once they move ahead, Scout advances again (keeping distance).
/// - When all 3 are dead, wait 10s then spawn 2 regular goblins (repeat).
/// </summary>
public class ScoutGoblin : EnemySpecialBaseEntity
{

    private readonly List<EnemyBaseEntity> _batch = new List<EnemyBaseEntity>(10);
    private readonly Dictionary<EnemyBaseEntity, Action> _onDied = new Dictionary<EnemyBaseEntity, Action>();

    private LevelSpawnerManager _spawner;
    private float _cooldownTimer;
    private float _nextSpawnerSearch;
    private bool _warnedPool;
    private bool _warnedType;
    private bool _hasSpawnedInitialBatch;
    private bool _spawnSideResolved;
    private bool _spawnedOnRightSide;
    private float _spawnX;

    public override bool CanAttackPlayer => false;
    public override bool CanAttackGranary => false;
    public override bool PrioritizePlayer => false;

    private EnemyDataSO Data => entityData as EnemyDataSO;

    protected override void Awake()
    {
        base.Awake();
        _spawnX = transform.position.x;
    }

    public override void OnSpawn()
    {
        base.OnSpawn();
        _spawnX = transform.position.x;
        _spawnSideResolved = false;
        _cooldownTimer = 0f;
        _hasSpawnedInitialBatch = false;
        _warnedPool = false;
        _warnedType = false;
        for (int i = _batch.Count - 1; i >= 0; i--)
            Forget(_batch[i]);
        _batch.Clear();
        _onDied.Clear();
    }

    public override void OnDespawn()
    {
        for (int i = _batch.Count - 1; i >= 0; i--)
            Forget(_batch[i]);
        _batch.Clear();
        _onDied.Clear();
        base.OnDespawn();
    }

    internal override void TickTargeting()
    {
        // Scout movement is driven by Granary position/flow logic, not preferred combat targets.
        if (IsDead) return;
    }

    internal override void TickSpawn()
    {
        if (IsDead) return;

        PruneBatch();
        ResolveSpawnSide();

        EnemyDataSO data = Data;
        if (data == null)
        {
            WarnOncePool($"[{name}] entityData harus EnemyDataSO.");
            return;
        }

        if (data.enemyType != EnemyType.Scout && !_warnedType)
        {
            _warnedType = true;
            Debug.LogError($"[{name}] EnemyDataSO bukan tipe Scout. Perilaku Scout tetap dijalankan.");
        }

        if (_batch.Count > 0) return;
        if (!IsAtSafeDistanceFromGranary()) return;

        if (_hasSpawnedInitialBatch)
        {
            _cooldownTimer -= Time.deltaTime;
            if (_cooldownTimer > 0f) return;
        }

        int count = _hasSpawnedInitialBatch
            ? (data != null ? data.scoutRepeatSummonCount : 2)
            : (data != null ? data.scoutInitialSummonCount : 3);
        if (count <= 0) return;

        if (!SpawnBatch(data, count)) return;

        _hasSpawnedInitialBatch = true;
        _cooldownTimer = data != null ? data.scoutRespawnCooldownSeconds : 10f;
    }

    protected override void MoveOrAttack()
    {
        Transform granary = ResolveGranaryTransform();
        if (granary == null)
        {
            StopMoving();
            return;
        }

        float moveSpeed = EnemyData != null ? EnemyData.moveSpeed : 2f;
        float granaryX = granary.position.x;
        float dxToGranary = granaryX - transform.position.x;
        float distToGranary = Mathf.Abs(dxToGranary);
        float dirToGranary = Mathf.Abs(dxToGranary) > 0.01f ? Mathf.Sign(dxToGranary) : (_spawnedOnRightSide ? -1f : 1f);

        // Keep a safe distance from Granary (never hug it).
        float safeDistance = GetSafeDistanceFromGranary();

        // Keep a safe distance from Granary (never hug it).
        if (distToGranary < safeDistance)
        {
            MoveHorizontal(-dirToGranary, moveSpeed);
            return;
        }

        // Wait at the safe distance until it is time/allowed to move with minions.
        if (_batch.Count > 0 && !MinionsAheadOfScout(granaryX))
        {
            StopMoving();
            FaceDirection(dirToGranary);
            return;
        }

        // Close in only until the safe distance is reached.
        if (distToGranary > safeDistance + 0.05f)
        {
            MoveHorizontal(dirToGranary, moveSpeed);
            return;
        }

        StopMoving();
        FaceDirection(dirToGranary);
    }

    protected override void FaceTarget()
    {
        Transform granary = ResolveGranaryTransform();
        if (granary == null) return;

        float dx = granary.position.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.01f) return;
        SetFacing(dx > 0f);
    }

    protected override void PerformAttack()
    {
        // Scout does not attack; it only summons minions via TickSpawn.
    }


    private float GetSafeDistanceFromGranary()
    {
        return Data != null ? Data.scoutSafeDistanceFromGranary : 4f;
    }
    private void MoveHorizontal(float dirX, float speed)
    {
        if (rb == null) return;
        Vector3 vel = rb.linearVelocity;
        rb.linearVelocity = new Vector3(dirX * speed, vel.y, vel.z);
        SetFacing(dirX > 0f);
    }

    private void FaceDirection(float dirX)
    {
        if (Mathf.Abs(dirX) < 0.01f) return;
        SetFacing(dirX > 0f);
    }

    private bool IsAtSafeDistanceFromGranary()
    {
        Transform granary = ResolveGranaryTransform();
        if (granary == null) return false;

        float dist = Mathf.Abs(granary.position.x - transform.position.x);
        float safeDistance = GetSafeDistanceFromGranary();
        return dist <= safeDistance + 0.15f && dist >= safeDistance - 0.5f;
    }

    private bool MinionsAheadOfScout(float granaryX)
    {
        PruneBatch();
        if (_batch.Count == 0) return false;

        float scoutDist = Mathf.Abs(granaryX - transform.position.x);
        for (int i = 0; i < _batch.Count; i++)
        {
            EnemyBaseEntity minion = _batch[i];
            if (minion == null || minion.IsDead || !minion.gameObject.activeInHierarchy) continue;

            float minionDist = Mathf.Abs(granaryX - minion.transform.position.x);
            // "Ahead of GoblinScout" = closer to Granary than the scout by a small margin.
            float aheadDistance = Data != null ? Data.scoutMinionAheadDistance : 0.75f;
            if (minionDist + aheadDistance < scoutDist)
                return true;
        }

        return false;
    }

    private Transform ResolveGranaryTransform()
    {
        GranaryBase granary = GameManager.Instance != null && GameManager.Instance.levelSpawnerManager != null
            ? GameManager.Instance.levelSpawnerManager.GetCurrentGranary()
            : null;
        if (granary != null) return granary.transform;

        granary = FindAnyObjectByType<GranaryBase>();
        return granary != null ? granary.transform : null;
    }

    private void ResolveSpawnSide()
    {
        if (_spawnSideResolved) return;

        Transform granary = ResolveGranaryTransform();
        if (granary != null)
        {
            float delta = _spawnX - granary.position.x;
            float fallback = Data != null ? Data.scoutSideResolveFallbackDistance : 0.1f;
            if (Mathf.Abs(delta) >= fallback)
            {
                _spawnedOnRightSide = delta > 0f;
                _spawnSideResolved = true;
                return;
            }
        }

        // Fallback: use facing/position relative to origin.
        _spawnedOnRightSide = _spawnX >= 0f;
        _spawnSideResolved = true;
    }

    private Transform GetSameSideSpawnPoint()
    {
        LevelSpawnerManager spawner = GetSpawner();
        if (spawner == null) return null;

        IReadOnlyList<Transform> points = spawner.GetEnemySpawnPositions();
        if (points == null || points.Count == 0) return null;

        Transform granary = ResolveGranaryTransform();
        float granaryX = granary != null ? granary.position.x : 0f;

        Transform best = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < points.Count; i++)
        {
            Transform point = points[i];
            if (point == null) continue;

            bool isRight = point.position.x >= granaryX;
            if (isRight != _spawnedOnRightSide) continue;

            float dist = Mathf.Abs(point.position.x - _spawnX);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = point;
            }
        }

        if (best != null) return best;

        // Fallback: nearest point on any side.
        for (int i = 0; i < points.Count; i++)
        {
            Transform point = points[i];
            if (point == null) continue;
            float dist = Mathf.Abs(point.position.x - _spawnX);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = point;
            }
        }

        return best;
    }

    private LevelSpawnerManager GetSpawner()
    {
        if (_spawner != null) return _spawner;
        if (Time.time < _nextSpawnerSearch) return _spawner;

        _nextSpawnerSearch = Time.time + 1f;
        _spawner = GameManager.Instance != null ? GameManager.Instance.levelSpawnerManager : null;
        if (_spawner == null)
            _spawner = FindAnyObjectByType<LevelSpawnerManager>();
        return _spawner;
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

    bool SpawnBatch(EnemyDataSO data, int count)
    {
        if (count <= 0)
            return false;

        if (data.scoutSummonPoolId == null)
        {
            WarnOncePool($"[{name}] scoutSummonPoolId kosong.");
            return false;
        }

        LevelSpawnerManager spawner = GetSpawner();
        if (spawner == null)
        {
            WarnOncePool($"[{name}] LevelSpawnerManager tidak ditemukan, tidak bisa spawn minion Scout.");
            return false;
        }

        Transform spawnPoint = GetSameSideSpawnPoint();
        Vector3 origin = spawnPoint != null ? spawnPoint.position : transform.position;

        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            Vector3 pos = SpawnPosition(origin, i, count, data.scoutSummonRadius);
            EnemyBaseEntity goblin = spawner.SpawnEnemyByIdAtPosition(data.scoutSummonPoolId, pos);
            if (goblin == null) continue;

            if (goblin.GetComponent<EnemySpecialBaseEntity>() != null)
            {
                WarnOncePool($"[{name}] Pool scout memunculkan musuh spesial, bukan minion biasa.");
                continue;
            }

            EnemyDataSO summonedData = goblin.entityData as EnemyDataSO;
            if (summonedData == null || summonedData.enemyType != EnemyType.Basic)
            {
                WarnOncePool($"[{name}] Scout summon pool sebaiknya berisi EnemyType.Basic.");
            }

            Remember(goblin);
            spawned++;
        }

        return spawned > 0;
    }

    Vector3 SpawnPosition(Vector3 origin, int index, int count, float radius)
    {
        if (count <= 1 || radius <= 0f)
            return origin;

        float t = index / (float)(count - 1);
        float x = Mathf.Lerp(-radius, radius, t);
        return origin + new Vector3(x, 0f, 0f);
    }

    void Remember(EnemyBaseEntity goblin)
    {
        if (goblin == null || _onDied.ContainsKey(goblin)) return;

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

        if (goblin != null)
            _onDied.Remove(goblin);
    }

    void WarnOncePool(string message)
    {
        if (_warnedPool) return;
        _warnedPool = true;
        Debug.LogError(message);
    }
}
