using UnityEngine;

/// <summary>
/// Tick terpisah supaya Update milik EnemyBaseEntity tetap jalan.
/// Update jalan lebih dulu (execution order -50) supaya PreferredTarget siap dipakai AI.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public sealed class EnemySpecialTicker : MonoBehaviour
{
    EnemySpecialBaseEntity _owner;

    void Awake()
    {
        _owner = GetComponent<EnemySpecialBaseEntity>();
    }

    void Update()
    {
        if (_owner == null || !_owner.isActiveAndEnabled) return;
        _owner.TickTargeting();
    }

    void LateUpdate()
    {
        if (_owner == null || !_owner.isActiveAndEnabled) return;
        _owner.TickSpawn();
    }
}