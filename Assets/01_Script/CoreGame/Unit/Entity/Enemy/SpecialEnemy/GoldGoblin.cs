using UnityEngine;

/// <summary>
/// Goblin spesial. Tidak menyerang player maupun Granary.
/// Saat mati, memberikan bonus uang ke player yang datanya diambil dari EnemyDataSO.
/// </summary>
public class GoldGoblin : EnemySpecialBaseEntity
{
    [SerializeField] private CurrencyManager currency;

    public override bool CanAttackPlayer => false;
    public override bool CanAttackGranary => false;

    private EnemyDataSO Data => entityData as EnemyDataSO;
    private int BonusMoney => Data != null ? Data.killBonusMoney : 100;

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

    private void PayBonus()
    {
        int bonus = BonusMoney;
        if (bonus <= 0) return;

        if (currency == null)
            currency = FindAnyObjectByType<CurrencyManager>();

        if (currency == null)
        {
            Debug.LogError($"[{name}] CurrencyManager tidak ditemukan. Bonus GoldGoblin tidak dibayarkan.");
            return;
        }

        currency.AddMoney(bonus);
        Debug.Log($"[{name}] Memberikan kill bonus sebesar {bonus} koin.");
    }
}