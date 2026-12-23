using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class EnemyBaseEntity : BaseEntity, IPoolable
{
    [SerializeField] protected Transform attackPoint;

    [Header("Attack Animation")]
    [SerializeField, Min(0.1f)] private float _attackEventFallbackTime = 1.5f;

    [Header("Death Animation")]
    [SerializeField, Min(0f)] private float _deathDespawnDelay = 0.5f;

    [Header("Facing")]
    [SerializeField] private Transform _visualRoot;
    [SerializeField] private bool _spriteFacesRight = true;
    [SerializeField, Min(0f)] private float _facingDeadZone = 0.05f;

    [Header("Attack SFX")]
    [SerializeField] private AudioClip attackClipSfx;

    [Header("Events")]
    [SerializeField] private UnityEvent onHitEvent;
    [SerializeField] private UnityEvent onDieEvent;

    private float _patrolTimer;
    private float _patrolTargetX;
    private bool _hasPatrolPoint;

    private bool _isAttacking;
    private float _attackFallbackTimer;
    protected float attackCooldownRemaining;
    private float _attackPointBaseX;
    private bool _isAttackPointInsideVisual;

    public bool HasArmor => IsArmoredEnemy && _armorHealth > 0;
    public bool IsArmorDepleted => !IsArmoredEnemy || _armorHealth <= 0;
    private bool HasTarget => targetPlayer != null || targetBuilding != null;
    // Healer follows its own frontline logic; all other priorities (including SUPPORT)
    // acquire a movement target so they can advance without necessarily attacking.
    private bool ShouldAcquireTarget => enemyData != null && enemyData.enemyType != EnemyType.Healer;

    private EnemyAnimation _enemyAnimation;
    private EnemySpecialBaseEntity _special;
    private EnemyDataSO enemyData;
    protected EnemyDataSO EnemyData => enemyData;
    private int _armorHealth;
    protected BaseEntity targetPlayer;
    protected BuildingBase targetBuilding;
    protected Collider targetCollider;
    protected Vector2 AttackOrigin => attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;

    // Buffer bersama supaya GetSolidCollider tidak membuat array baru tiap dipanggil.
    private static readonly List<Collider> colliderBuffer = new List<Collider>();

    protected override void Awake()
    {
        base.Awake();
        enemyData = entityData as EnemyDataSO;
        ResetArmor();
        _enemyAnimation = GetComponentInChildren<EnemyAnimation>(true);
        _special = GetComponent<EnemySpecialBaseEntity>();

        if (_visualRoot == null)
            _visualRoot = _enemyAnimation != null ? _enemyAnimation.transform : transform;

        if (attackPoint != null)
        {
            _attackPointBaseX = attackPoint.localPosition.x;
            _isAttackPointInsideVisual = attackPoint.IsChildOf(_visualRoot);
        }
    }

    private void Update()
    {
        if (IsDead) return;

        TickAttackCooldown(Time.deltaTime);
        TickAttackFallback(Time.deltaTime);

        if (targetPlayer != null && targetPlayer.IsDead)
            ClearTarget();

        if (targetBuilding != null && targetBuilding.IsDestroy)
            ClearTarget();

        if (!HasTarget && ShouldAcquireTarget)
            AcquireTarget();
        else if (HasTarget)
            RefreshSpecialTarget();

        FaceTarget();
    }

    private void FixedUpdate()
    {
        if (IsDead) return;

        if (IsKnockedBack) return;

        if (_isAttacking)
        {
            StopMoving();
            return;
        }

        if (!HasTarget)
        {
            if (IsSupportEnemy)
                TryAttackTarget();
            else
                StopMoving();
            return;
        }

        MoveOrAttack();
    }

    public override void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0) return;

        if (IsArmoredEnemy && _armorHealth > 0)
        {
            int absorbedDamage = Mathf.Min(amount, _armorHealth);
            _armorHealth -= absorbedDamage;
            NotifyDamaged(absorbedDamage);
            TriggerOnHitEvent();

            int remainingDamage = amount - absorbedDamage;
            if (remainingDamage > 0)
                base.TakeDamage(remainingDamage);
            return;
        }

        base.TakeDamage(amount);

        TriggerOnHitEvent();
    }

    protected override void Die()
    {
        if (IsDead) return;

        CancelAttack();
        base.Die();

        TriggerOnDeathEvent();

        GameManager.Instance.trackerBattle?.RegisterEnemyKilled();

        // Notify WaveController untuk cek slowmo last enemy
        GameManager.Instance.waveController?.NotifyEnemyDied();

        if (rb != null)
            rb.linearVelocity = Vector3.zero;

        StartCoroutine(DeathSequence());
    }

    private IEnumerator DeathSequence()
    {
        if (_enemyAnimation != null && _enemyAnimation.PlayDeath())
        {
            yield return _enemyAnimation.WaitForDeathAnimation();
        }
        else
        {
            Debug.LogWarning($"[{name}] Death animation tidak dapat dimainkan. Pastikan Animator memiliki trigger 'Death'.", this);
        }

        if (_deathDespawnDelay > 0f)
            yield return new WaitForSeconds(_deathDespawnDelay);

        ReturnToPool();
    }

    public virtual void OnSpawn()
    {
        ResetState();
        CancelAttack();
        attackCooldownRemaining = 0f;
        ResetArmor();

        if (_enemyAnimation != null)
            _enemyAnimation.ResetAnimation();

        GameManager.Instance.trackerBattle?.RegisterEnemySpawned();
        if (ShouldAcquireTarget)
            AcquireTarget();
        FaceTarget();
    }

    public virtual void OnDespawn()
    {
        ClearTarget();
        CancelAttack();
        attackCooldownRemaining = 0f;

        if (rb != null)
            rb.linearVelocity = Vector3.zero;
    }

    private void ReturnToPool()
    {
        var poolManager = GameManager.Instance?.poolManager;

        if (poolManager != null)
        {
            poolManager.Despawn(gameObject);
            return;
        }

        // Fallback kalau PoolManager tidak ditemukan: tetap hilangkan objek
        Debug.LogWarning($"[{name}] PoolManager tidak ditemukan, objek dinonaktifkan manual.");
        OnDespawn();
        gameObject.SetActive(false);
    }

    #region Targeting
    private void ClearTarget()
    {
        targetPlayer = null;
        targetBuilding = null;
        targetCollider = null;
    }
    /// <summary>
    /// Set target sekaligus cache collider-nya. Panggil dengan null untuk menghapus target.
    /// </summary>
    protected void SetTargetPlayer(BaseEntity player)
    {
        targetPlayer = player;
        targetBuilding = null;
        targetCollider = GetSolidCollider(player);
    }
    protected void SetTargetBuilding(BuildingBase building)
    {
        targetBuilding = building;
        targetPlayer = null;
        targetCollider = GetSolidCollider(building);
    }

    /// <summary>
    /// Dipanggil saat spawn. Kalau EnemyDataSO.targetPriority == OBJECT, cari TargetBase
    /// terdekat di scene dan simpan sebagai target. Priority CLOSEST/PLAYER belum ditangani
    /// di sini (butuh sistem targeting musuh/player terpisah).
    /// </summary>
    private void AcquireTarget()
    {
        if (enemyData == null)
            return;

        if (TryApplySpecialPreferredTarget())
            return;

        switch (enemyData.targetPriority)
        {
            case EnemyTargetPriority.PLAYER:
                PlayerBaseEntity player = FindPlayer();
                if (player != null)
                    SetTargetPlayer(player);
                else
                    FindClosestTarget();
                break;

            case EnemyTargetPriority.OBJECT:
                SetTargetBuilding(FindClosestBuilding());
                break;

            case EnemyTargetPriority.CLOSEST:
                FindClosestTarget();
                break;

            case EnemyTargetPriority.SUPPORT:
                // Bergerak maju ke player/target terdekat untuk memakai skill tanpa menyerang
                FindClosestTarget();
                break;

            case EnemyTargetPriority.NONE:
                // Mengunci Granary sebagai titik pusat area patroli
                SetTargetBuilding(FindClosestBuilding());
                break;
        }
    }

    /// <summary>
    /// Uses the preferred target chosen by EnemySpecialBaseEntity (e.g. Scout prioritizing
    /// the player) as the movement target, falling back to normal priority if unavailable.
    /// </summary>
    private bool TryApplySpecialPreferredTarget()
    {
        if (_special == null) return false;

        Transform preferred = EnemySpecialBaseEntity.GetPreferredTarget(this);
        if (preferred == null) return false;

        PlayerBaseEntity player = preferred.GetComponentInParent<PlayerBaseEntity>();
        if (player != null && !player.IsDead)
        {
            SetTargetPlayer(player);
            return true;
        }

        BuildingBase building = preferred.GetComponentInParent<BuildingBase>();
        if (building != null && !building.IsDestroy)
        {
            SetTargetBuilding(building);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Keeps the movement target in sync when a special enemy's preferred target changes.
    /// </summary>
    private void RefreshSpecialTarget()
    {
        if (_special == null) return;

        Transform preferred = EnemySpecialBaseEntity.GetPreferredTarget(this);
        if (preferred == null) return;

        PlayerBaseEntity preferredPlayer = preferred.GetComponentInParent<PlayerBaseEntity>();
        if (preferredPlayer != null && targetPlayer != preferredPlayer && !preferredPlayer.IsDead)
        {
            SetTargetPlayer(preferredPlayer);
            return;
        }

        BuildingBase preferredBuilding = preferred.GetComponentInParent<BuildingBase>();
        if (preferredBuilding != null && targetBuilding != preferredBuilding && !preferredBuilding.IsDestroy)
        {
            SetTargetBuilding(preferredBuilding);
        }
    }

    private PlayerBaseEntity FindPlayer()
    {
        PlayerBaseEntity player = FindAnyObjectByType<PlayerBaseEntity>();
        if (player != null && !player.IsDead && player.CanAct)
            return player;

        return null;
    }

    private BuildingBase FindClosestBuilding()
    {
        var Buildings = FindObjectsByType<BuildingBase>(FindObjectsSortMode.None);
        if (Buildings == null || Buildings.Length == 0) return null;

        Vector2 origin = AttackOrigin;
        BuildingBase closest = null;
        float closestDistanceSqr = float.MaxValue;

        foreach (var building in Buildings)
        {
            if (building == null || building.IsDestroy) continue;

            // Ukur ke tepi collider, bukan ke pusat Target
            Collider col = GetSolidCollider(building);
            Vector2 point = col != null
                ? ClosestPointXY(col, origin)
                : (Vector2)building.transform.position;

            float distanceSqr = (point - origin).sqrMagnitude;
            if (distanceSqr < closestDistanceSqr)
            {
                closestDistanceSqr = distanceSqr;
                closest = building;
            }
        }

        return closest;
    }

    private void FindClosestTarget()
    {
        PlayerBaseEntity player = FindPlayer();
        BuildingBase building = FindClosestBuilding();

        if (player == null && building == null)
        {
            ClearTarget();
            return;
        }
        if (player == null)
        {
            SetTargetBuilding(building);
            return;
        }
        if (building == null)
        {
            SetTargetPlayer(player);
            return;
        }

        float distToPlayer = Vector2.Distance(AttackOrigin, player.transform.position);
        float distToBuilding = Vector2.Distance(AttackOrigin, building.transform.position);

        if (distToPlayer < distToBuilding)
            SetTargetPlayer(player);
        else
            SetTargetBuilding(building);

    }

    private Vector2 GetTargetClosestPoint(Vector2 from)
    {
        if (targetCollider != null && targetCollider.enabled)
            return ClosestPointXY(targetCollider, from);

        return from;
    }

    /// <summary>
    /// Ambil collider "padat" (bukan trigger) milik objek atau child-nya.
    /// Collider trigger (mis. area deteksi sign) sengaja dilewati supaya musuh
    /// tidak mengukur jarak ke area trigger yang lebih besar dari bangunannya.
    /// </summary>
    private static Collider GetSolidCollider(Component root)
    {
        if (root == null) return null;

        root.GetComponentsInChildren(colliderBuffer);
        foreach (var col in colliderBuffer)
        {
            if (col.enabled && !col.isTrigger)
                return col;
        }
        return null;
    }

    /// <summary>
    /// Titik terdekat di collider dari titik 'from', diukur di bidang XY (sumbu Z diabaikan
    /// karena game bergerak di bidang 2D). Untuk MeshCollider non-convex dipakai bounds,
    /// karena Collider.ClosestPoint tidak mendukungnya.
    /// </summary>
    private static Vector2 ClosestPointXY(Collider col, Vector2 from)
    {
        Vector3 from3 = new Vector3(from.x, from.y, col.bounds.center.z);

        if (col is MeshCollider mesh && !mesh.convex)
            return col.bounds.ClosestPoint(from3);

        return col.ClosestPoint(from3);
    }

    #endregion

    #region Movement & Attack

    protected virtual void MoveOrAttack()
    {
        // Jika prioritas NONE: Jalankan patroli di area Granary
        if (enemyData != null && enemyData.targetPriority == EnemyTargetPriority.NONE)
        {
            PatrolGranaryArea();
            return;
        }

        float attackRange = enemyData != null ? enemyData.attackRange : 1.5f;
        float moveSpeed = enemyData != null ? enemyData.moveSpeed : 2f;

        Vector2 origin = AttackOrigin;
        Vector2 closestPoint = GetTargetClosestPoint(origin);

        float distance = Vector2.Distance(origin, closestPoint);

        if (distance > attackRange)
        {
            float dx = closestPoint.x - origin.x;
            float dirX = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : 0f;
            Vector3 vel = rb.linearVelocity;
            rb.linearVelocity = new Vector3(dirX * moveSpeed, vel.y, vel.z);
        }
        else
        {
            StopMoving();
            TryAttackTarget();
        }
    }

    /// <summary>
    /// Logika patroli santai di sekitar Granary untuk musuh bertipe NONE (seperti GoldGoblin).
    /// </summary>
    private void PatrolGranaryArea()
    {
        if (targetBuilding == null)
        {
            SetTargetBuilding(FindClosestBuilding());
            if (targetBuilding == null)
            {
                StopMoving();
                return;
            }
        }

        float granaryX = targetBuilding.transform.position.x;
        float moveSpeed = enemyData != null ? enemyData.moveSpeed : 2f;
        float distToGranary = Mathf.Abs(transform.position.x - granaryX);

        // 1. Jika masih di luar radius Granary, dekati Granary terlebih dahulu
        if (distToGranary > enemyData.granaryPatrolRadius)
        {
            _hasPatrolPoint = false;
            float dirX = Mathf.Sign(granaryX - transform.position.x);
            Vector3 vel = rb.linearVelocity;
            rb.linearVelocity = new Vector3(dirX * moveSpeed, vel.y, vel.z);
            SetFacing(dirX > 0f);
            return;
        }

        // 2. Jika sudah berada di dalam area Granary, patroli mondar-mandir secara acak
        if (!_hasPatrolPoint)
        {
            _patrolTimer -= Time.fixedDeltaTime;
            StopMoving();

            if (_patrolTimer <= 0f)
            {
                _patrolTargetX = granaryX + Random.Range(-enemyData.granaryPatrolRadius, enemyData.granaryPatrolRadius);
                _hasPatrolPoint = true;
            }
            return;
        }

        float dx = _patrolTargetX - transform.position.x;
        if (Mathf.Abs(dx) <= 0.2f)
        {
            _hasPatrolPoint = false;
            _patrolTimer = enemyData.patrolWaitTime;
            StopMoving();
        }
        else
        {
            float dirX = Mathf.Sign(dx);
            Vector3 vel = rb.linearVelocity;
            rb.linearVelocity = new Vector3(dirX * (moveSpeed * 0.5f), vel.y, vel.z);
            SetFacing(dirX > 0f);
        }
    }

    protected void StopMoving()
    {
        if (rb != null)
        {
            Vector3 vel = rb.linearVelocity;
            rb.linearVelocity = new Vector3(0f, vel.y, vel.z); // Y dibiarkan
        }
    }

    private void TickAttackCooldown(float deltaTime)
    {
        if (attackCooldownRemaining > 0f)
            attackCooldownRemaining = Mathf.Max(0f, attackCooldownRemaining - deltaTime);
    }

    // private void TryAttackTarget()
    // {
    //     if (attackCooldownRemaining > 0f || enemyData == null) return;

    //     // int damage = Mathf.RoundToInt(enemyData.attackDamage);
    //     if (targetPlayer != null)
    //     {
    //         targetPlayer.TakeDamage(Mathf.RoundToInt(enemyData.attackDamage * 1.0f));
    //         targetPlayer.ApplyKnockback(transform.position, force: 7f);
    //         attackCooldownRemaining = enemyData.attackCooldown;
    //     }
    //     else if (targetBuilding != null)
    //     {
    //         targetBuilding.TakeDamage(Mathf.RoundToInt(enemyData.attackDamage * 0.2f));
    //         attackCooldownRemaining = enemyData.attackCooldown;
    //     }
    // }

    /// <summary>
    /// Starts an attack when the cooldown is ready. The damage is dealt later, on the Animation Event.
    /// </summary>
    /// 

    protected virtual void TryAttackTarget()
    {
        // Musuh NONE tidak boleh menyerang sama sekali
        if (enemyData != null && enemyData.targetPriority == EnemyTargetPriority.NONE)
            return;

        // Musuh SUPPORT tidak boleh menyerang player/Granary; ia hanya mendekat untuk
        // memakai skill (mis. Scout memanggil minion lewat TickSpawn, Healer menyembuhkan).
        if (enemyData != null && enemyData.targetPriority == EnemyTargetPriority.SUPPORT)
        {
            if (enemyData.enemyType == EnemyType.Healer && attackCooldownRemaining <= 0f)
            {
                HealInjuredEnemy();
                attackCooldownRemaining = enemyData.attackCooldown;
            }
            return;
        }

        if (_isAttacking || attackCooldownRemaining > 0f || enemyData == null) return;

        _isAttacking = true;
        _attackFallbackTimer = _attackEventFallbackTime;
        attackCooldownRemaining = enemyData.attackCooldown;

        if (_enemyAnimation == null || !_enemyAnimation.PlayAttack())
            ExecutePendingAttackFromAnimationEvent();
    }

    /// <summary>
    /// Called by EnemyAnimation on the hit frame, or by the fallback timer. Runs the attack effect.
    /// </summary>
    public void ExecutePendingAttackFromAnimationEvent()
    {
        if (!_isAttacking) return;

        CancelAttack();

        if (IsDead || enemyData == null) return;

        if (IsSupportEnemy)
        {
            PerformAttack();
            return;
        }

        // The target may have died or moved away while the attack animation was playing.
        if (!HasTarget || !IsTargetInRange()) return;

        PerformAttack();
    }

    /// <summary>
    /// The real effect of the attack, run on the hit frame of the animation.
    /// Melee damage by default; ranged enemies override this to fire a skill instead.
    /// </summary>
    protected virtual void PerformAttack()
    {
        PlayAttackSfx();

        switch (enemyData.enemyType)
        {
            case EnemyType.Healer:
                HealInjuredEnemy();
                break;

            case EnemyType.Scout:
                SummonBasicEnemies();
                break;

            case EnemyType.Basic:
            case EnemyType.Tanker:
            case EnemyType.MiniBoss:
            case EnemyType.Boss:
                DealDamageToTarget();
                break;
        }
    }

    private bool IsSupportEnemy =>
            enemyData != null &&
            (enemyData.enemyType == EnemyType.Healer || enemyData.targetPriority == EnemyTargetPriority.SUPPORT);

    private bool IsArmoredEnemy =>
        enemyData != null &&
        (enemyData.enemyType == EnemyType.Tanker ||
         enemyData.enemyType == EnemyType.MiniBoss ||
         enemyData.enemyType == EnemyType.Boss);

    private void ResetArmor()
    {
        _armorHealth = IsArmoredEnemy ? Mathf.Max(0, enemyData.armorHealth) : 0;
    }

    private void HealInjuredEnemy()
    {
        EnemyBaseEntity healTarget = FindInjuredEnemy();
        if (healTarget == null) return;

        healTarget.Heal(enemyData.healerHealAmount);
    }

    private EnemyBaseEntity FindInjuredEnemy()
    {
        var enemies = FindObjectsByType<EnemyBaseEntity>(FindObjectsSortMode.None);
        EnemyBaseEntity bestTarget = null;
        float lowestHealthRatio = 1f;

        foreach (var enemy in enemies)
        {
            if (enemy == null || enemy == this || enemy.IsDead || enemy.CurrentHealth >= enemy.MaxHealth)
                continue;

            float distance = Vector2.Distance(AttackOrigin, enemy.transform.position);
            if (distance > enemyData.attackRange)
                continue;

            float healthRatio = enemy.MaxHealth > 0
                ? (float)enemy.CurrentHealth / enemy.MaxHealth
                : 1f;

            if (healthRatio < lowestHealthRatio)
            {
                lowestHealthRatio = healthRatio;
                bestTarget = enemy;
            }
        }

        return bestTarget;
    }

    private void SummonBasicEnemies()
    {
        if (enemyData.scoutSummonPoolId == null)
        {
            Debug.LogWarning($"[{name}] Scout summon pool ID belum diisi.", this);
            return;
        }

        var poolManager = GameManager.Instance?.poolManager;
        if (poolManager == null)
        {
            Debug.LogWarning($"[{name}] PoolManager tidak ditemukan.", this);
            return;
        }

        int summonCount = Mathf.Max(0, enemyData.scoutSummonCount);
        Vector3 origin = attackPoint != null ? attackPoint.position : transform.position;

        for (int i = 0; i < summonCount; i++)
        {
            Vector2 offset = Random.insideUnitCircle * enemyData.scoutSummonRadius;
            Vector3 spawnPosition = origin + (Vector3)offset;
            GameObject summonedObject = poolManager.Spawn(
                enemyData.scoutSummonPoolId,
                spawnPosition,
                Quaternion.identity);

            if (summonedObject == null) continue;

            EnemyBaseEntity summonedEnemy = summonedObject.GetComponent<EnemyBaseEntity>();
            if (summonedEnemy == null) continue;

            EnemyDataSO summonedData = summonedEnemy.entityData as EnemyDataSO;
            if (summonedData == null || summonedData.enemyType != EnemyType.Basic)
            {
                Debug.LogWarning(
                    $"[{name}] Scout summon pool harus berisi EnemyType.Basic.", this);
            }

            GameManager.Instance?.levelSpawnerManager?.RegisterEnemy(summonedEnemy);
        }
    }

    protected void DealDamageToTarget()
    {
        // Proteksi ganda: Jangan berikan damage jika tipe SUPPORT atau NONE
        if (enemyData != null && (enemyData.targetPriority == EnemyTargetPriority.SUPPORT || 
                                  enemyData.targetPriority == EnemyTargetPriority.NONE))
            return;

        if (targetPlayer != null)
        {
            targetPlayer.TakeDamage(Mathf.RoundToInt(GetAttackDamage()));
            targetPlayer.ApplyKnockback(transform.position, force: 7f);
        }
        else if (targetBuilding != null)
        {
            targetBuilding.TakeDamage(Mathf.RoundToInt(GetAttackDamage() * 0.2f));
        }
    }

    private float GetAttackDamage()
    {
        float multiplier = 1f;

        if (enemyData.enemyType == EnemyType.MiniBoss)
            multiplier = enemyData.miniBossDamageMultiplier;
        else if (enemyData.enemyType == EnemyType.Boss)
            multiplier = enemyData.bossDamageMultiplier;

        return enemyData.attackDamage * multiplier;
    }

    private bool IsTargetInRange()
    {
        float attackRange = enemyData != null ? enemyData.attackRange : 1.5f;
        Vector2 origin = AttackOrigin;

        return Vector2.Distance(origin, GetTargetClosestPoint(origin)) <= attackRange;
    }

    private void TickAttackFallback(float deltaTime)
    {
        if (!_isAttacking) return;

        _attackFallbackTimer -= deltaTime;
        if (_attackFallbackTimer > 0f) return;

        Debug.LogWarning($"[{name}] Attack Animation Event tidak terpanggil; serangan dijalankan lewat fallback.", this);
        ExecutePendingAttackFromAnimationEvent();
    }

    private void CancelAttack()
    {
        _isAttacking = false;
        _attackFallbackTimer = 0f;
    }

    #endregion

    #region Facing

    /// <summary>
    /// Turns the enemy toward its current target. The facing is locked while an attack animation plays.
    /// </summary>
    protected virtual void FaceTarget()
    {
        // Tipe NONE rotasinya diatur otomatis oleh PatrolGranaryArea
        if (enemyData != null && enemyData.targetPriority == EnemyTargetPriority.NONE)
            return;

        if (_isAttacking || !HasTarget) return;

        Vector2 origin = AttackOrigin;
        float targetX = targetPlayer != null
            ? targetPlayer.transform.position.x
            : targetBuilding.transform.position.x;

        float dx = targetX - origin.x;
        if (Mathf.Abs(dx) < _facingDeadZone) return;

        SetFacing(dx > 0f);
    }

    /// <summary>
    /// Flips the visual so the enemy looks to the right (true) or to the left (false).
    /// </summary>
    protected void SetFacing(bool faceRight)
    {
        // Positive scale means "default direction", so the sign depends on which way the sprite was drawn.
        float desiredSign = faceRight == _spriteFacesRight ? 1f : -1f;

        Vector3 scale = _visualRoot.localScale;
        if (Mathf.Sign(scale.x) == desiredSign) return;

        scale.x = Mathf.Abs(scale.x) * desiredSign;
        _visualRoot.localScale = scale;

        MirrorAttackPoint(faceRight);
    }

    /// <summary>
    /// Keeps the attack point in front of the enemy when it is not part of the flipped visual.
    /// </summary>
    private void MirrorAttackPoint(bool faceRight)
    {
        if (attackPoint == null || _isAttackPointInsideVisual) return;

        Vector3 position = attackPoint.localPosition;
        position.x = faceRight == _spriteFacesRight ? _attackPointBaseX : -_attackPointBaseX;
        attackPoint.localPosition = position;
    }

    #endregion

    private void OnDrawGizmos()
    {
        if (this == null) return;

        float range = enemyData != null ? enemyData.attackRange : 1.5f;
        Vector2 origin = AttackOrigin;

        Gizmos.DrawWireSphere(origin, range);

        if (Application.isPlaying && HasTarget)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(origin, GetTargetClosestPoint(origin));
        }
    }

    #region Other Functions

    private void TriggerOnHitEvent()
    {
        onHitEvent?.Invoke();
    }

    private void TriggerOnDeathEvent()
    {
        onDieEvent?.Invoke();
    }

    public void PlayAttackSfx()
    {
        if (attackClipSfx == null)
        {
            Debug.LogWarning($"[{name}] Attack SFX clip is not assigned.");
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            Debug.LogWarning($"[{name}] AudioManager instance not found.");
            return;
        }

        Vector3 position = attackPoint != null ? attackPoint.position : transform.position;
        audioManager.PlaySfxAtPoint(attackClipSfx, position);
    }

    #endregion
}
