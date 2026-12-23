using System;
using UnityEngine;

/// <summary>
/// Musuh spesial, bukan minion biasa.
/// Minion tetap pakai EnemyBaseEntity saja (tanpa komponen ini).
///
/// Sebelum EnemyBaseEntity memberi damage / memilih target:
///   Transform preferred = EnemySpecialBaseEntity.GetPreferredTarget(this);
///   if (preferred != null) currentTarget = preferred;
///   if (!EnemySpecialBaseEntity.CanDealDamage(this, currentTarget)) return;
/// </summary>
public abstract class EnemySpecialBaseEntity : EnemyBaseEntity
{
    public bool IsSpecialEnemy => true;

    /// <summary>False = tidak boleh memukul player.</summary>
    public virtual bool CanAttackPlayer => true;

    /// <summary>False = tidak boleh memukul Granary.</summary>
    public virtual bool CanAttackGranary => true;

    /// <summary>True = player dipilih dulu, selama masih hidup dan boleh diserang.</summary>
    public virtual bool PrioritizePlayer => false;

    public Transform PreferredTarget { get; private set; }

    PlayerBaseEntity _player;
    Component _granary;
    float _searchTimer;

    public static bool IsRegularMinion(EnemyBaseEntity enemy)
    {
        return enemy != null && enemy.GetComponent<EnemySpecialBaseEntity>() == null;
    }

    /// <summary>
    /// Minion biasa selalu lolos. Special hanya lolos kalau targetnya diizinkan.
    /// </summary>
    public static bool CanDealDamage(Component attacker, Component target)
    {
        if (attacker == null || target == null) return false;
        return CanDealDamage(attacker, target.gameObject);
    }

    public static bool CanDealDamage(Component attacker, GameObject target)
    {
        if (attacker == null || target == null) return false;

        EnemySpecialBaseEntity special = attacker.GetComponent<EnemySpecialBaseEntity>();
        if (special == null) return true;

        return special.CanAttackTarget(target);
    }

    /// <summary>
    /// Target yang harus dipakai AI. Null = tidak ada preferensi (minion, atau special tanpa target sah).
    /// </summary>
    public static Transform GetPreferredTarget(Component enemy)
    {
        if (enemy == null) return null;

        EnemySpecialBaseEntity special = enemy.GetComponent<EnemySpecialBaseEntity>();
        if (special == null) return null;

        return special.PreferredTarget;
    }

    public bool CanAttackTarget(GameObject target)
    {
        if (target == null) return false;

        if (target.GetComponentInParent<PlayerBaseEntity>() != null)
            return CanAttackPlayer;

        if (IsGranaryObject(target))
            return CanAttackGranary;

        return false;
    }

    public virtual Transform SelectTarget(Transform player, Transform granary)
    {
        bool playerOk = CanAttackPlayer && IsLiving(player);
        bool granaryOk = CanAttackGranary && IsLiving(granary);

        if (PrioritizePlayer && playerOk)
            return player;

        if (granaryOk)
            return granary;

        if (playerOk)
            return player;

        return null;
    }

    protected override void Awake()
    {
        base.Awake();

        if (GetComponent<EnemySpecialTicker>() == null)
        {
            EnemySpecialTicker ticker = gameObject.AddComponent<EnemySpecialTicker>();
            ticker.hideFlags = HideFlags.HideInInspector;
        }
    }

    internal virtual void TickTargeting()
    {
        if (IsDead) return;
        RefreshPreferredTarget();
    }

    internal virtual void TickSpawn()
    {
    }

    protected void DisableChildAttackTriggers()
    {
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i].gameObject == gameObject) continue;
            if (!cols[i].isTrigger) continue;
            cols[i].enabled = false;
        }

        Collider2D[] cols2D = GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < cols2D.Length; i++)
        {
            if (cols2D[i].gameObject == gameObject) continue;
            if (!cols2D[i].isTrigger) continue;
            cols2D[i].enabled = false;
        }
    }

    void RefreshPreferredTarget()
    {
        if (_searchTimer <= 0f)
        {
            _searchTimer = 1f;
            if (_player == null)
                _player = FindAnyObjectByType<PlayerBaseEntity>();
            if (_granary == null)
                _granary = FindGranary();
        }
        else
        {
            _searchTimer -= Time.deltaTime;
        }

        Transform player = _player != null ? _player.transform : null;
        Transform granary = _granary != null ? _granary.transform : null;
        PreferredTarget = SelectTarget(player, granary);
    }

    static bool IsLiving(Transform target)
    {
        if (target == null) return false;

        BaseEntity entity = target.GetComponentInParent<BaseEntity>();
        if (entity != null) return !entity.IsDead;

        return target.gameObject.activeInHierarchy;
    }

    static bool IsGranaryObject(GameObject target)
    {
        Component[] components = target.GetComponentsInParent<Component>(true);
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] == null) continue;
            string typeName = components[i].GetType().Name;
            if (typeName.IndexOf("Granary", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    static Component FindGranary()
    {
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];
            if (behaviour == null) continue;

            string typeName = behaviour.GetType().Name;
            if (typeName.IndexOf("Granary", StringComparison.OrdinalIgnoreCase) >= 0)
                return behaviour;
        }

        return null;
    }
}