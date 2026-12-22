using System;
using UnityEngine;

/// <summary>
/// Goblin Healer: Unit pendukung murni (support) untuk goblin penyerang.
/// - Tidak dapat menyerang player atau granary/bangunan.
/// - Menyembuhkan goblin reguler di sekitarnya dan mengikuti rekannya berdasarkan EnemyDataSO.
/// </summary>
public class GoblinHealer : EnemySpecialBaseEntity
{
    // Unit support tidak boleh menyerang player maupun granary/objek
    public override bool CanAttackPlayer => false;
    public override bool CanAttackGranary => false;
    public override bool PrioritizePlayer => false;

    private EnemyDataSO Data => entityData as EnemyDataSO;
    private float HealRadius => Data != null ? Data.healerHealRadius : 6f;
    private int HealAmount => Data != null ? Data.healerHealAmount : 30;
    private float HealInterval => Data != null ? Data.healerHealInterval : 10f;
    private float StopFollowDistance => Data != null ? Data.healerStopFollowDistance : 2.5f;

    private float _healTimer;
    private EnemyBaseEntity _frontlineGoblin;

    protected override void Awake()
    {
        base.Awake();
        _healTimer = HealInterval;
        DisableChildAttackTriggers();
    }

    private void Update()
    {
        if (IsDead) return;

        TickHealTimer();
        FollowRegularGoblins();
    }

    /// <summary>
    /// Menghitung mundur timer heal setiap frame dan memicu heal saat timer habis.
    /// </summary>
    private void TickHealTimer()
    {
        _healTimer -= Time.deltaTime;
        if (_healTimer <= 0f)
        {
            _healTimer = HealInterval;
            HealNearbyRegularGoblins();
        }
    }

    /// <summary>
    /// Menyembuhkan semua goblin reguler di dalam radius area heal.
    /// </summary>
    private void HealNearbyRegularGoblins()
    {
        var allEnemies = FindObjectsByType<EnemyBaseEntity>(FindObjectsSortMode.None);
        int healedCount = 0;
        float radius = HealRadius;
        int amount = HealAmount;

        foreach (var enemy in allEnemies)
        {
            if (enemy == null || enemy == this || enemy.IsDead) continue;

            // Pastikan hanya menyembuhkan goblin reguler yang terluka
            if (IsRegularGoblin(enemy) && enemy.CurrentHealth < enemy.MaxHealth)
            {
                float distance = Vector2.Distance(AttackOrigin, enemy.transform.position);
                if (distance <= radius)
                {
                    enemy.Heal(amount);
                    healedCount++;
                }
            }
        }

        if (healedCount > 0)
        {
            Debug.Log($"[{name}] Goblin Healer menyembuhkan {healedCount} goblin reguler sebesar {amount} HP!");
        }
    }

    /// <summary>
    /// Logika pergerakan: Mendampingi goblin reguler di garda depan menggunakan StopFollowDistance dari SO.
    /// </summary>
    private void FollowRegularGoblins()
    {
        if (_frontlineGoblin == null || _frontlineGoblin.IsDead)
            _frontlineGoblin = FindNearestRegularGoblin();

        if (_frontlineGoblin != null && rb != null)
        {
            float dx = _frontlineGoblin.transform.position.x - transform.position.x;
            float dist = Mathf.Abs(dx);

            if (dist > StopFollowDistance)
            {
                float moveSpeed = entityData != null ? entityData.moveSpeed : 2f;
                float dirX = Mathf.Sign(dx);
                Vector3 vel = rb.linearVelocity;
                rb.linearVelocity = new Vector3(dirX * moveSpeed, vel.y, vel.z);
            }
            else
            {
                // Sudah cukup dekat dengan rekannya, berhenti bergerak
                Vector3 vel = rb.linearVelocity;
                rb.linearVelocity = new Vector3(0f, vel.y, vel.z);
            }
        }
    }

    /// <summary>
    /// Mencari rekan goblin reguler terdekat untuk diikuti.
    /// </summary>
    private EnemyBaseEntity FindNearestRegularGoblin()
    {
        var enemies = FindObjectsByType<EnemyBaseEntity>(FindObjectsSortMode.None);
        EnemyBaseEntity closest = null;
        float minDistance = float.MaxValue;

        foreach (var enemy in enemies)
        {
            if (enemy == null || enemy == this || enemy.IsDead) continue;

            if (IsRegularGoblin(enemy))
            {
                float dist = Vector2.Distance(transform.position, enemy.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closest = enemy;
                }
            }
        }

        return closest;
    }

    private bool IsRegularGoblin(EnemyBaseEntity enemy)
    {
        if (enemy == null) return false;

        if (!IsRegularMinion(enemy)) return false;

        string typeName = enemy.GetType().Name;
        if (typeName.IndexOf("Regul", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        if (enemy.entityData is EnemyDataSO data && data.enemyType == EnemyType.Basic)
            return true;

        return true;
    }

    protected override void PerformAttack()
    {
        // Pure support unit: Dikosongkan agar tidak memberikan damage
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, HealRadius);
    }
}