using UnityEngine;

/// <summary>
/// Goblin spesial. Tidak menyerang player maupun Granary.
/// Saat mati, menambah uang player di luar reward akhir battle.
/// </summary>
public class GoldGoblin : EnemySpecialBaseEntity
{
    [Header("Kill Bonus")]
    [SerializeField] int bonusMoney = 100;
    [SerializeField] CurrencyManager currency;

    public override bool CanAttackPlayer => false;
    public override bool CanAttackGranary => false;

    protected override void Awake()
    {
        base.Awake();
        DisableChildAttackTriggers();
    }

    protected override void Die()
    {
        if (IsDead) return;

        PayBonus();
        base.Die();
    }

    void PayBonus()
    {
        if (bonusMoney <= 0) return;

        if (currency == null)
            currency = FindAnyObjectByType<CurrencyManager>();

        if (currency == null)
        {
            Debug.LogError($"[{name}] CurrencyManager tidak ketemu. Bonus GoldGoblin tidak dibayar.");
            return;
        }

        currency.AddMoney(bonusMoney);
    }
}