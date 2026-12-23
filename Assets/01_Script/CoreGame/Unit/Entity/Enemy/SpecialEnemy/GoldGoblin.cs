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
        ResolveCurrencyManager();
    }

    private void OnEnable()
    {
        // Pooled enemies can be spawned before/after scene wiring; resolve on each spawn/enable.
        ResolveCurrencyManager();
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

        ResolveCurrencyManager();

        if (currency == null)
        {
            Debug.LogError($"[{name}] CurrencyManager tidak ditemukan. Bonus GoldGoblin tidak dibayarkan.");
            return;
        }

        currency.AddMoney(bonus);
        Debug.Log($"[{name}] Memberikan kill bonus sebesar {bonus} koin.");
    }

    private void ResolveCurrencyManager()
    {
        if (currency != null) return;

        currency = GameManager.Instance != null ? GameManager.Instance.currencyManager : null;
        if (currency != null) return;

        currency = FindAnyObjectByType<CurrencyManager>(FindObjectsInactive.Include);
    }
}