using UnityEngine;

/// <summary>
/// Goblin spesial. Bergerak ke Granary, mencuri uang beberapa kali, lalu kabur ke titik spawn.
/// </summary>
public class GoldGoblin : EnemySpecialBaseEntity
{
    [Header("References")]
    [SerializeField] private CurrencyManager currency;
    [SerializeField] private GameObject moneyPopupPrefab;

    [Header("Steal Behavior")]
    [SerializeField, Min(1)] private int stealAttackCount = 3;
    [SerializeField, Min(1)] private int moneyPerSteal = 1;
    [SerializeField, Min(0.1f)] private float stealAttackRange = 1.5f;
    [SerializeField, Min(0.1f)] private float retreatArriveDistance = 0.2f;

    private Vector3 _spawnPosition;
    private int _stealCount;
    private bool _isRetreating;

    public override bool CanAttackPlayer => false;
    public override bool CanAttackGranary => true;

    private EnemyDataSO Data => entityData as EnemyDataSO;

    protected override void Awake()
    {
        base.Awake();
        DisableChildAttackTriggers();
        ResolveCurrencyManager();
    }

    private void OnEnable()
    {
        ResolveCurrencyManager();
    }

    public override void OnSpawn()
    {
        base.OnSpawn();
        _spawnPosition = transform.position;
        _stealCount = 0;
        _isRetreating = false;
        ResolveCurrencyManager();
    }

    public override void OnDespawn()
    {
        _isRetreating = false;
        _stealCount = 0;
        base.OnDespawn();
    }

    internal override void TickTargeting()
    {
        // GoldGoblin always targets Granary directly.
        if (IsDead) return;
    }

    protected override void MoveOrAttack()
    {
        if (_isRetreating)
        {
            MoveToSpawnPoint();
            return;
        }

        GranaryBase granary = ResolveGranary();
        if (granary == null || granary.IsDestroy)
        {
            StopMoving();
            return;
        }

        SetTargetGranary(granary);

        Vector2 origin = AttackOrigin;
        Vector2 closestPoint = GetGranaryClosestPoint(granary, origin);
        float distance = Vector2.Distance(origin, closestPoint);
        float range = GetStealRange();

        if (distance > range)
        {
            MoveTowardX(closestPoint.x, GetMoveSpeed());
        }
        else
        {
            StopMoving();
            TryAttackTarget();
        }
    }

    protected override void FaceTarget()
    {
        if (_isRetreating)
        {
            float dxSpawn = _spawnPosition.x - transform.position.x;
            if (Mathf.Abs(dxSpawn) >= 0.01f)
                SetFacing(dxSpawn > 0f);
            return;
        }

        GranaryBase granary = ResolveGranary();
        if (granary == null) return;

        float dx = granary.transform.position.x - AttackOrigin.x;
        if (Mathf.Abs(dx) < 0.01f) return;
        SetFacing(dx > 0f);
    }

    protected override void TryAttackTarget()
    {
        if (_isRetreating) return;

        GranaryBase granary = ResolveGranary();
        if (granary == null || granary.IsDestroy) return;

        SetTargetGranary(granary);

        // Use base attack cooldown/animation flow.
        base.TryAttackTarget();
    }

    protected override void PerformAttack()
    {
        if (_isRetreating || IsDead) return;

        GranaryBase granary = ResolveGranary();
        if (granary == null || granary.IsDestroy) return;

        if (_stealCount >= stealAttackCount)
        {
            BeginRetreat();
            return;
        }

        StealOneMoney();
        _stealCount++;

        if (_stealCount >= stealAttackCount)
            BeginRetreat();
    }

    protected override void Die()
    {
        if (IsDead) return;
        // No death bonus in steal/retreat behavior.
        base.Die();
    }

    private void MoveToSpawnPoint()
    {
        float dx = _spawnPosition.x - transform.position.x;
        if (Mathf.Abs(dx) <= retreatArriveDistance)
        {
            StopMoving();
            DespawnSelf();
            return;
        }

        MoveTowardX(_spawnPosition.x, GetMoveSpeed());
    }

    private void MoveTowardX(float targetX, float speed)
    {
        float dx = targetX - transform.position.x;
        float dirX = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : 0f;
        if (rb == null) return;

        Vector3 vel = rb.linearVelocity;
        rb.linearVelocity = new Vector3(dirX * speed, vel.y, vel.z);
        if (dirX != 0f) SetFacing(dirX > 0f);
    }

    private void BeginRetreat()
    {
        _isRetreating = true;
        ClearTargetForRetreat();
        StopMoving();
    }

    private void ClearTargetForRetreat()
    {
        // EnemyBaseEntity.ClearTarget() is private; clear local refs via reflection-free path by resetting fields through known state.
        // We rely on retreat branch to ignore targets.
    }

    private void DespawnSelf()
    {
        var poolManager = GameManager.Instance != null ? GameManager.Instance.poolManager : null;
        if (poolManager != null)
        {
            poolManager.Despawn(gameObject);
            return;
        }

        gameObject.SetActive(false);
    }

    private void StealOneMoney()
    {
        ResolveCurrencyManager();
        if (currency == null) return;
        if (moneyPerSteal <= 0) return;

        if (currency.Money <= 0)
            return;

        int amount = Mathf.Min(moneyPerSteal, currency.Money);
        if (!currency.SpendMoney(amount)) return;

        ShowMoneyPopup(amount);
    }

    private void ShowMoneyPopup(int amount)
    {
        if (moneyPopupPrefab == null) return;

        Vector3 spawnPos = transform.position + Vector3.up * 1.5f + new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f);
        GameObject textGO = Instantiate(moneyPopupPrefab, spawnPos, Quaternion.identity);
        if (textGO.TryGetComponent(out FloatingDamageText floatText))
            floatText.SetupCustom($"-{amount}", new Color(1f, 0.85f, 0.1f, 1f), 4f);
    }

    private void SetTargetGranary(GranaryBase granary)
    {
        targetBuilding = granary;
        targetPlayer = null;
        targetCollider = granary != null ? granary.GetComponentInChildren<Collider>() : null;
    }

    private static Vector2 GetGranaryClosestPoint(GranaryBase granary, Vector2 from)
    {
        if (granary == null) return from;

        Collider[] cols = granary.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
        {
            Collider col = cols[i];
            if (col == null || !col.enabled || col.isTrigger) continue;

            Vector3 from3 = new Vector3(from.x, from.y, col.bounds.center.z);
            if (col is MeshCollider mesh && !mesh.convex)
                return mesh.bounds.ClosestPoint(from3);
            return col.ClosestPoint(from3);
        }

        return granary.transform.position;
    }

    private GranaryBase ResolveGranary()
    {
        GranaryBase granary = GameManager.Instance != null && GameManager.Instance.levelSpawnerManager != null
            ? GameManager.Instance.levelSpawnerManager.GetCurrentGranary()
            : null;
        if (granary != null) return granary;
        return FindAnyObjectByType<GranaryBase>();
    }

    private float GetMoveSpeed()
    {
        if (Data != null && Data.moveSpeed > 0f) return Data.moveSpeed;
        return 3f;
    }

    private float GetStealRange()
    {
        if (Data != null && Data.attackRange > 0f) return Data.attackRange;
        return stealAttackRange;
    }

    private void ResolveCurrencyManager()
    {
        if (currency != null) return;

        currency = GameManager.Instance != null ? GameManager.Instance.currencyManager : null;
        if (currency != null) return;

        currency = FindAnyObjectByType<CurrencyManager>(FindObjectsInactive.Include);
    }
}
